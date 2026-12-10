using System;
using System.Web.Helpers;
using System.Web.Mvc;

namespace ERP.Web.Filters
{
    /// <summary>
    /// Anti-forgery check for MVC actions that are called with fetch / $.ajax and a JSON body.
    /// The token is taken from the "RequestVerificationToken" request header (JSON calls) or from the
    /// "__RequestVerificationToken" form field (normal form posts) and validated against the anti-forgery cookie.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class ValidateAjaxAntiForgeryTokenAttribute : FilterAttribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationContext filterContext)
        {
            if (filterContext == null) throw new ArgumentNullException(nameof(filterContext));

            var request = filterContext.HttpContext.Request;
            var cookie = request.Cookies[AntiForgeryConfig.CookieName];
            var token = request.Headers["RequestVerificationToken"];
            if (string.IsNullOrEmpty(token))
                token = request.Form["__RequestVerificationToken"];

            try
            {
                AntiForgery.Validate(cookie != null ? cookie.Value : null, token);
            }
            catch (HttpAntiForgeryException)
            {
                filterContext.Result = new JsonResult
                {
                    Data = new { Success = false, success = false, Message = "The request could not be verified. Reload the page and try again.", message = "The request could not be verified. Reload the page and try again." },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
                filterContext.HttpContext.Response.StatusCode = 400;
                filterContext.HttpContext.Response.TrySkipIisCustomErrors = true;
            }
        }
    }
}
