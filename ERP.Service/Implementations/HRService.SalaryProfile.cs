using ERP.Common.Models;
using ERP.Common.Security;
using System;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    /// <summary>Employee salary profile: bank / payment details and leaving (termination) information.</summary>
    public partial class HRService
    {
        public Task<EmployeePaymentInfo> GetEmployeePaymentInfoAsync(int employeeId)
        {
            return _hrRepository.GetEmployeePaymentInfoAsync(employeeId);
        }

        /// <summary>
        /// Phase 3 (decision D6): full bank account / mobile wallet numbers only for SuperAdmin, HR and Accountant;
        /// every other role gets "********1234". Used by every page that shows payment details.
        /// </summary>
        public async Task<EmployeePaymentInfo> GetEmployeePaymentInfoForRoleAsync(int employeeId, string roleName)
        {
            var info = await _hrRepository.GetEmployeePaymentInfoAsync(employeeId);
            if (info != null && !ErpRoles.IsInGroup(roleName, ErpRoles.BankAccountFull))
            {
                info.AccountNumber = ErpRoles.MaskAccountNumber(info.AccountNumber);
                info.MobileWalletNumber = ErpRoles.MaskAccountNumber(info.MobileWalletNumber);
            }
            return info;
        }

        public async Task<bool> SaveEmployeePaymentInfoAsync(EmployeePaymentInfo info, Guid? userId)
        {
            if (info == null || info.EmployeeID <= 0)
                throw new InvalidOperationException("Employee is required.");
            var method = (info.PaymentMethod ?? "").Trim();
            if (method != "Bank" && method != "Cash" && method != "MobileBanking" && method != "Cheque")
                throw new InvalidOperationException("Payment method must be Bank, Cash, Mobile banking or Cheque.");
            if (method == "Bank" && (string.IsNullOrWhiteSpace(info.BankName) || string.IsNullOrWhiteSpace(info.AccountNumber)))
                throw new InvalidOperationException("Bank name and account number are required for bank payment.");
            if (method == "MobileBanking" && (string.IsNullOrWhiteSpace(info.MobileWalletProvider) || string.IsNullOrWhiteSpace(info.MobileWalletNumber)))
                throw new InvalidOperationException("Wallet provider and number are required for mobile banking.");
            if (await _hrRepository.GetEmployeeByIdAsync(info.EmployeeID) == null)
                throw new InvalidOperationException("Employee not found.");

            info.PaymentMethod = method;
            info.UpdatedBy = userId;
            var old = await _hrRepository.GetEmployeePaymentInfoAsync(info.EmployeeID);
            // A role that only sees the masked number (D6) re-submits "****1234": keep the stored number.
            if (old != null && (info.AccountNumber ?? "").Contains("*")) info.AccountNumber = old.AccountNumber;
            if (old != null && (info.MobileWalletNumber ?? "").Contains("*")) info.MobileWalletNumber = old.MobileWalletNumber;
            if ((info.AccountNumber ?? "").Contains("*") || (info.MobileWalletNumber ?? "").Contains("*"))
                throw new InvalidOperationException("Enter the full account / wallet number.");
            var ok = await _hrRepository.SaveEmployeePaymentInfoAsync(info);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "PaymentInfoUpdated", "Employee", info.EmployeeID,
                    "Employee bank / payment details changed", Masked(old), Masked(info));
            return ok;
        }

        /// <summary>Account numbers are masked in the audit log (only the last 4 digits are kept).</summary>
        private static object Masked(EmployeePaymentInfo i)
        {
            if (i == null) return null;
            return new
            {
                i.PaymentMethod, i.BankName, i.BranchName, i.AccountName,
                AccountNumber = Mask(i.AccountNumber), i.RoutingNumber, i.MobileWalletProvider,
                MobileWalletNumber = Mask(i.MobileWalletNumber), TaxIdentificationNo = Mask(i.TaxIdentificationNo)
            };
        }

        private static string Mask(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= 4 ? new string('*', value.Length) : new string('*', value.Length - 4) + value.Substring(value.Length - 4);
        }

        /// <summary>
        /// Records the last working day. Payroll keeps paying the employee (prorated) up to that day and excludes
        /// the employee from later periods. A null date re-activates the employee.
        /// </summary>
        public async Task<bool> SetEmployeeTerminationAsync(int employeeId, DateTime? terminationDate, string reason, bool deactivate)
        {
            var employee = await _hrRepository.GetEmployeeByIdAsync(employeeId);
            if (employee == null)
                throw new InvalidOperationException("Employee not found.");
            if (terminationDate.HasValue)
            {
                if (employee.HireDate.HasValue && terminationDate.Value.Date < employee.HireDate.Value.Date)
                    throw new InvalidOperationException("Last working day can not be before the joining date.");
                if (string.IsNullOrWhiteSpace(reason))
                    throw new InvalidOperationException("Enter the reason for leaving.");
            }

            var ok = await _hrRepository.UpdateEmployeeTerminationAsync(employeeId, terminationDate, reason, deactivate);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, terminationDate.HasValue ? "EmployeeTerminated" : "EmployeeReinstated", "Employee", employeeId,
                    terminationDate.HasValue
                        ? $"{employee.EmployeeCode} {employee.FirstName} {employee.LastName}: last working day {terminationDate:yyyy-MM-dd} ({reason})"
                        : $"{employee.EmployeeCode} {employee.FirstName} {employee.LastName}: termination removed",
                    new { employee.IsActive, employee.TerminationDate, employee.TerminationReason },
                    new { TerminationDate = terminationDate, TerminationReason = reason, Deactivated = deactivate });
            return ok;
        }
    }
}
