using ERP.Common.Models;
using ERP.Service.Implementations;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using MvcFilters = System.Web.Mvc;
using HttpFilters = System.Web.Http.Filters;

namespace ERP.Web.Filters
{
    /// <summary>
    /// Writes an audit record for every state-changing request (POST / PUT / DELETE) of the decorated MVC
    /// controller or action: who, which action, the submitted values (passwords masked) and whether it succeeded.
    /// Used for user / role management, where each action otherwise would need its own audit code.
    /// </summary>
    public class AuditActionAttribute : MvcFilters.ActionFilterAttribute
    {
        private const string ParametersKey = "__AuditParameters";
        private readonly string _module;

        public AuditActionAttribute(string module)
        {
            _module = module;
        }

        public override void OnActionExecuting(MvcFilters.ActionExecutingContext filterContext)
        {
            filterContext.HttpContext.Items[ParametersKey] = filterContext.ActionParameters;
            base.OnActionExecuting(filterContext);
        }

        public override void OnActionExecuted(MvcFilters.ActionExecutedContext filterContext)
        {
            base.OnActionExecuted(filterContext);
            if (string.Equals(filterContext.HttpContext.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase)) return;

            var audit = (IAuditService)MvcFilters.DependencyResolver.Current.GetService(typeof(IAuditService));
            if (audit == null) return;

            var parameters = filterContext.HttpContext.Items[ParametersKey] as IDictionary<string, object>;
            var success = filterContext.Exception == null && !IsFailureResult((filterContext.Result as MvcFilters.JsonResult)?.Data);
            var controller = filterContext.ActionDescriptor.ControllerDescriptor.ControllerName;
            var action = filterContext.ActionDescriptor.ActionName;

            // The actor is read on the request thread; the insert runs on the thread pool so that waiting for it
            // can not dead-lock on the ASP.NET synchronization context. Audit failures are logged inside the service.
            var actor = new WebAuditContextProvider().GetCurrentActor();
            var recordId = FindRecordId(parameters);
            var values = AuditValues.Mask(parameters);
            System.Threading.Tasks.Task.Run(() => audit.LogAsAsync(actor, _module, action, controller, recordId,
                $"{controller}/{action}" + (success ? "" : " (failed)"), null, values, success)).Wait();
        }

        internal static bool IsFailureResult(object data)
        {
            if (data == null) return false;
            try
            {
                var token = JObject.FromObject(data);
                var flag = token["success"] ?? token["Success"];
                return flag != null && flag.Type == JTokenType.Boolean && !(bool)flag;
            }
            catch
            {
                return false;
            }
        }

        internal static string FindRecordId(IDictionary<string, object> parameters)
        {
            if (parameters == null) return null;
            foreach (var key in new[] { "id", "userId", "roleId" })
            {
                var match = parameters.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
                if (match.Value != null) return match.Value.ToString();
            }
            foreach (var p in parameters.Values.Where(v => v != null))
            {
                var obj = JObject.FromObject(p);
                var id = obj["UserId"] ?? obj["RoleId"] ?? obj["Id"] ?? obj["UserName"] ?? obj["RoleName"];
                if (id != null) return id.ToString();
            }
            return null;
        }
    }

    /// <summary>Same as <see cref="AuditActionAttribute"/> for Web API controllers.</summary>
    public class ApiAuditActionAttribute : HttpFilters.ActionFilterAttribute
    {
        private readonly string _module;

        public ApiAuditActionAttribute(string module)
        {
            _module = module;
        }

        public override void OnActionExecuted(HttpFilters.HttpActionExecutedContext ctx)
        {
            base.OnActionExecuted(ctx);
            if (ctx.Request.Method == HttpMethod.Get) return;

            var audit = (IAuditService)MvcFilters.DependencyResolver.Current.GetService(typeof(IAuditService));
            if (audit == null) return;

            var parameters = ctx.ActionContext.ActionArguments;
            var success = ctx.Exception == null && ctx.Response != null && ctx.Response.IsSuccessStatusCode;
            var controller = ctx.ActionContext.ControllerContext.ControllerDescriptor.ControllerName;
            var action = ctx.ActionContext.ActionDescriptor.ActionName;

            var actor = new WebAuditContextProvider().GetCurrentActor();
            var recordId = AuditActionAttribute.FindRecordId(parameters);
            var values = AuditValues.Mask(parameters);
            System.Threading.Tasks.Task.Run(() => audit.LogAsAsync(actor, _module, action, controller, recordId,
                $"API {controller}/{action}" + (success ? "" : " (failed)"), null, values, success)).Wait();
        }
    }

    internal static class AuditValues
    {
        /// <summary>Request values as JSON with every property whose name contains "password" or "token" masked.</summary>
        public static string Mask(IDictionary<string, object> parameters)
        {
            if (parameters == null || parameters.Count == 0) return null;
            try
            {
                var obj = JObject.FromObject(parameters.ToDictionary(p => p.Key, p => p.Value));
                foreach (var prop in obj.Descendants().OfType<JProperty>().ToList())
                {
                    var name = prop.Name.ToLowerInvariant();
                    if (name.Contains("password") || name.Contains("token") || name.Contains("secret"))
                        prop.Value = "***";
                }
                return obj.ToString(Formatting.None);
            }
            catch (Exception ex)
            {
                return "{\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}";
            }
        }
    }
}
