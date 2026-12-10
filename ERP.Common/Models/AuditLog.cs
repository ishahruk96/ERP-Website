using System;

namespace ERP.Common.Models
{
    /// <summary>Row of security.AuditLogs (append-only).</summary>
    public class AuditLog
    {
        public long AuditLogID { get; set; }
        public DateTime EventTime { get; set; }
        public Guid? UserId { get; set; }
        public string UserName { get; set; }
        public string RoleName { get; set; }
        public string Module { get; set; }
        public string Action { get; set; }
        public string EntityName { get; set; }
        public string RecordId { get; set; }
        public string Description { get; set; }
        public string OldValues { get; set; }
        public string NewValues { get; set; }
        public bool IsSuccess { get; set; } = true;
        public string IPAddress { get; set; }
        public string UserAgent { get; set; }
    }

    public class AuditLogFilter
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string UserName { get; set; }
        public Guid? UserId { get; set; }
        public string Module { get; set; }
        public string Action { get; set; }
        public string EntityName { get; set; }
        public string RecordId { get; set; }
        public string Search { get; set; }
        public bool? IsSuccess { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    /// <summary>Who is performing the current request (filled by the web layer).</summary>
    public class AuditActor
    {
        public Guid? UserId { get; set; }
        public string UserName { get; set; }
        public string RoleName { get; set; }
        public string IPAddress { get; set; }
        public string UserAgent { get; set; }
    }

    /// <summary>Supplies the current actor to the audit service (implemented in ERP.Web from session / JWT).</summary>
    public interface IAuditContextProvider
    {
        AuditActor GetCurrentActor();
    }

    /// <summary>Audit module names (kept constant so the log can be filtered reliably).</summary>
    public static class AuditModules
    {
        public const string Security = "Security";
        public const string HR = "HR";
        public const string Payroll = "Payroll";
        public const string Accounting = "Accounting";
        public const string Transaction = "Transaction";
    }
}
