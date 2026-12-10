using ERP.Common.Models;
using ERP.Service.Implementations;
using System;
using System.Threading.Tasks;
using System.Web;

namespace ERP.Web.Filters
{
    /// <summary>
    /// Sign-in audit records for /Auth/Login and /api/auth/login (Phase 3, decision D8), in the same form that
    /// /Home/Login already writes ("Login" / "LoginFailed", module Security). Only the user name that was typed,
    /// the IP address and the browser are stored - never the password, a hash, a token or any other secret.
    /// Audit problems never break the login itself.
    /// Failed sign-ins are always recorded. A successful token request on /api/auth/login (clients request tokens
    /// repeatedly) is recorded at most once per user every <see cref="ApiSuccessWindow"/>, so the log is not flooded
    /// with identical "Login" rows.
    /// </summary>
    public static class LoginAudit
    {
        public static readonly TimeSpan ApiSuccessWindow = TimeSpan.FromMinutes(10);

        public static async Task WriteAsync(Guid? userId, string userName, string roleName, bool success, string channel)
        {
            try
            {
                if (success && userId.HasValue && channel != null && channel.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
                {
                    // Cache.Add returns the existing entry when the key is already present: already audited in this window
                    var key = "LoginAudit:api:" + userId.Value.ToString("N");
                    if (HttpRuntime.Cache.Add(key, DateTime.UtcNow, null, DateTime.UtcNow.Add(ApiSuccessWindow),
                            System.Web.Caching.Cache.NoSlidingExpiration, System.Web.Caching.CacheItemPriority.Normal, null) != null)
                        return;
                }

                var audit = (IAuditService)System.Web.Mvc.DependencyResolver.Current.GetService(typeof(IAuditService));
                if (audit == null) return;

                var name = (userName ?? "").Trim();
                if (name.Length > 100) name = name.Substring(0, 100);
                var request = HttpContext.Current != null ? HttpContext.Current.Request : null;

                await audit.LogAsAsync(new AuditActor
                {
                    UserId = userId,
                    UserName = name,
                    RoleName = roleName,
                    IPAddress = WebAuditContextProvider.GetClientIp(request),
                    UserAgent = request != null ? request.UserAgent : null
                }, AuditModules.Security, success ? "Login" : "LoginFailed", "User",
                   userId.HasValue ? userId.Value.ToString() : name,
                   success ? $"{name} signed in ({channel})" : $"Failed sign-in for user name '{name}' ({channel})",
                   null, null, success);
            }
            catch
            {
                // the audit service logs its own failures; a sign-in must not fail because of the audit trail
            }
        }
    }
}
