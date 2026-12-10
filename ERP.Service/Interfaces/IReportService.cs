using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    public interface IReportService
    {
        Task<IEnumerable<FinancialReportItem>> GetIncomeStatement(int? orgId, int? projectId, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<FinancialReportItem>> GetBalanceSheetAsync(int? orgId, int? projectId, DateTime? fromDate, DateTime? toDate);
        //Task<IEnumerable<CashFlowItem>> GetCashFlowReportAsync(int? orgId, int? projectId, DateTime? startDate, DateTime? endDate);

        //Task<CashFlowReport> GetCashFlowReportAsync(ReportFilter filter); 
        Task<List<CashFlowReport>> GetCashFlowReportAsync(ReportFilter filter);
        Task<IEnumerable<Project>> GetProjectsAsync();
        Task<IEnumerable<Organization>> GetOrganizationsAsync();
        Task<BalanceSheetReport> GetBalanceSheetReportAsync(ReportFilter filter);

        Task<IEnumerable<string>> GetAccountCategoriesAsync();
        Task<List<CashFlowAll>> GetCashFlowAllAsync(ReportFilter filter);
        Task<IEnumerable<CashFlowAll>> GetCashFlowAllByFucAsync(ReportFilter filter);
        Task<decimal> GetCashAtBeginningAsync(ReportFilter filter);
        Task<GLReportResponse> GetGeneralLedgerReport(GLFilterModel filter);
        Task<GLFilterData> GetFilterData();
        Task<GLReportResponse> GetGeneralLedgerReportWithPagination(GLFilterModel filter);
        Task<JournalEntryResponse> GetJournalEntries(JournalEntryFilterModel filter);
        //Task<JournalEntryResponse> GetJournalEntriesForExcel(JournalEntryFilterModel filter);
        Task<ARAgingResponse> GetARAgingReportAsync(ARAgingFilterModel filter);

    }
}