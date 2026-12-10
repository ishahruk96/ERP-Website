using ERP.Common.Models;
using System;
using System.Security.Claims;
using System.Web;

namespace ERP.Web.Filters
{
    /// <summary>
    /// Supplies "who did it" for audit records: the MVC session (UserId / UserName / RoleName set at login)
    /// or, for Web API calls, the JWT claims. IP address honours a single X-Forwarded-For hop.
    /// </summary>
    public class WebAuditContextProvider : IAuditContextProvider
    {
        public AuditActor GetCurrentActor()
        {
            var ctx = HttpContext.Current;
            if (ctx == null) return new AuditActor { UserName = "system" };

            var actor = new AuditActor
            {
                IPAddress = GetClientIp(ctx.Request),
                UserAgent = ctx.Request.UserAgent
            };

            var session = ctx.Session;
            if (session != null && session["UserId"] != null)
            {
                Guid id;
                if (Guid.TryParse(session["UserId"] as string, out id)) actor.UserId = id;
                actor.UserName = session["UserName"] as string;
                actor.RoleName = session["RoleName"] as string;
                return actor;
            }

            var principal = ctx.User as ClaimsPrincipal ?? System.Threading.Thread.CurrentPrincipal as ClaimsPrincipal;
            if (principal != null && principal.Identity != null && principal.Identity.IsAuthenticated)
            {
                Guid id;
                if (Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out id)) actor.UserId = id;
                actor.UserName = principal.Identity.Name;
                actor.RoleName = principal.FindFirst(ClaimTypes.Role)?.Value;
            }
            return actor;
        }

        public static string GetClientIp(HttpRequest request)
        {
            if (request == null) return null;
            var forwarded = request.Headers["X-Forwarded-For"];
            if (!string.IsNullOrWhiteSpace(forwarded))
                return forwarded.Split(',')[0].Trim();
            return request.UserHostAddress;
        }
    }
}
