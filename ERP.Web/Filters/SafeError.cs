using System;
using System.Data.Common;

namespace ERP.Web.Filters
{
    /// <summary>
    /// Text that may be shown to the user for an exception. Business-rule exceptions thrown by the services
    /// (InvalidOperationException / ArgumentException / UnauthorizedAccessException) carry a message written for
    /// the user and are returned as-is. Anything else - SQL errors, null references, framework errors - would leak
    /// table / column names or internals, so a generic text is returned instead (the full error is logged by the caller).
    /// </summary>
    public static class SafeError
    {
        public const string Generic = "An unexpected error occurred. It has been logged; please try again or contact the administrator.";

        public static bool IsBusinessError(Exception ex)
        {
            while (ex is AggregateException && ex.InnerException != null)
                ex = ex.InnerException;
            if (ex == null) return false;
            for (var e = ex; e != null; e = e.InnerException)
                if (e is DbException) return false;   // SqlException and other provider errors are never shown
            return ex is InvalidOperationException || ex is ArgumentException || ex is UnauthorizedAccessException;
        }

        public static string Message(Exception ex)
        {
            if (!IsBusinessError(ex)) return Generic;
            while (ex is AggregateException && ex.InnerException != null)
                ex = ex.InnerException;
            return ex.Message;
        }
    }
}
