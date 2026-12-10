using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http.Controllers;
using ERP.Web.Handlers;

namespace ERP.Web.Filters
{
    /// <summary>
    /// MVC: GET requests are left to the controller's read authorization; every other request (POST / PUT / DELETE)
    /// additionally requires one of the given roles. Lets a controller be viewable by many roles while only the
    /// owning roles can change data, without an attribute on each action.
    /// </summary>
    public class WriteAuthorizeAttribute : CustomAuthorizeAttribute
    {
        public WriteAuthorizeAttribute(string roles) : base(roles)
        {
        }

        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
            if (string.Equals(httpContext.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
                return true;
            return base.AuthorizeCore(httpContext);
        }
    }

    /// <summary>
    /// Web API: JWT authentication where GET needs one of <c>readRoles</c> and any other verb one of <c>writeRoles</c>.
    /// </summary>
    public class JwtAuthenticationWriteAttribute : JwtAuthenticationAttribute
    {
        private readonly JwtAuthenticationAttribute _read;

        public JwtAuthenticationWriteAttribute(string readRoles, string writeRoles) : base(writeRoles)
        {
            _read = new JwtAuthenticationAttribute(readRoles);
        }

        public override Task OnAuthorizationAsync(HttpActionContext actionContext, CancellationToken cancellationToken)
        {
            return actionContext.Request.Method == HttpMethod.Get
                ? _read.OnAuthorizationAsync(actionContext, cancellationToken)
                : base.OnAuthorizationAsync(actionContext, cancellationToken);
        }
    }
}
