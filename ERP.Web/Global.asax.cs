// Global.asax.cs - Updated with Web API Configuration
using ERP.Common.Helpers;
using ERP.Data.Repositories;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Web;
using System.Web.Http;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using Unity;
using Unity.Injection;
using Unity.Mvc5;
using System.Web.Http.ExceptionHandling;
using System.Net.Http;
using System.Net;

// Use aliases to resolve ambiguity
using MvcUnity = Unity.Mvc5;
using WebApiUnity = Unity.WebApi;
using System.Web.Http.Results;

namespace ERP.Web
{
    public class MvcApplication : System.Web.HttpApplication
    {
        private static readonly ILog _logger = LogManager.GetLogger(typeof(MvcApplication));

        protected void Application_Start()
        {
            try
            {
                // Initialize log4net FIRST
                log4net.Config.XmlConfigurator.Configure();

                // Register dependencies
                RegisterDependencies();

                // Configure Web API FIRST before MVC routes
                GlobalConfiguration.Configure(ConfigureWebApi);

                // Register areas, filters, routes, bundles
                AreaRegistration.RegisterAllAreas();
                FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);

                // Register MVC routes AFTER Web API
                RouteConfig.RegisterRoutes(RouteTable.Routes);

                BundleConfig.RegisterBundles(BundleTable.Bundles);

                _logger.Info("Application started successfully");
            }
            catch (Exception ex)
            {
                _logger.Fatal("Application start failed", ex);
                throw;
            }
        }

        private void ConfigureWebApi(HttpConfiguration config)
        {
            // Web API routes - Attribute routing
            config.MapHttpAttributeRoutes();

            // Convention-based routing
            config.Routes.MapHttpRoute(
                name: "DefaultApi",
                routeTemplate: "api/{controller}/{id}",
                defaults: new { id = RouteParameter.Optional }
            );

            // Remove XML formatter, use JSON only
            config.Formatters.Remove(config.Formatters.XmlFormatter);
            config.Formatters.JsonFormatter.Indent = true;
            config.Formatters.JsonFormatter.SerializerSettings.ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore;

            // Enable CORS
            config.EnableCors();

            // Set default response format to JSON
            config.Formatters.JsonFormatter.MediaTypeMappings.Add(
                new System.Net.Http.Formatting.RequestHeaderMapping(
                    "Accept",
                    "text/html",
                    StringComparison.InvariantCultureIgnoreCase,
                    true,
                    "application/json"
                )
            );

            // Add global exception handling for Web API
            config.Services.Replace(typeof(IExceptionHandler), new GlobalExceptionHandler());
        }

        // Custom Exception Handler for Web API
        public class GlobalExceptionHandler : ExceptionHandler
        {
            public override void Handle(ExceptionHandlerContext context)
            {
                var exception = context.Exception;
                var logger = LogManager.GetLogger(typeof(GlobalExceptionHandler));
                logger.Error("Unhandled Web API exception", exception);

                var response = context.Request.CreateResponse(
                    HttpStatusCode.InternalServerError,
                    new { success = false, message = "An unexpected error occurred: " + exception.Message }
                );

                context.Result = new ResponseMessageResult(response);
            }
        }

        protected void Session_Start(object sender, EventArgs e)
        {
            _logger.Info($"Session started: {Session.SessionID}");
        }

        protected void Session_End(object sender, EventArgs e)
        {
            _logger.Info($"Session ended: {Session.SessionID}");
        }

        protected void Application_Error(object sender, EventArgs e)
        {
            Exception exception = Server.GetLastError();
            HttpException httpException = exception as HttpException;

            // Check if it's a Web API request
            var isApiRequest = Request.Path.StartsWith("/api/", StringComparison.InvariantCultureIgnoreCase);

            if (isApiRequest)
            {
                // For Web API, just log and let Web API handle it
                _logger.Error($"Web API Error: {exception.Message}", exception);
                Server.ClearError();

                // Send proper JSON response for API errors
                Response.Clear();
                Response.ContentType = "application/json";
                Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                Response.Write($"{{\"success\":false,\"message\":\"{exception.Message}\"}}");
                Response.End();
                return;
            }

            _logger.Fatal("Application error occurred", exception);

            Response.Clear();
            Server.ClearError();

            bool isAuthenticated = User.Identity.IsAuthenticated && Session["UserId"] != null;

            if (httpException != null)
            {
                switch (httpException.GetHttpCode())
                {
                    case 404:
                        Response.Redirect(isAuthenticated ? "~/Common/PageNotFound" : "~/Home/Login");
                        return;
                    case 403:
                        Response.Redirect(isAuthenticated ? "~/Common/AccessDenied" : "~/Home/Login");
                        return;
                    default:
                        Response.Redirect("~/Common/Error");
                        return;
                }
            }
            else
            {
                Response.Redirect("~/Common/Error");
            }
        }

        private void RegisterDependencies()
        {
            try
            {
                var container = new UnityContainer();

                string connectionString = System.Configuration.ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

                if (string.IsNullOrEmpty(connectionString))
                {
                    throw new Exception("DefaultConnection connection string not found in Web.config");
                }

                // Register JWT Settings
                var jwtSettings = ConfigurationHelper.GetJwtSettings();
                container.RegisterInstance(jwtSettings);

                // Register connection string
                container.RegisterInstance("DefaultConnection", connectionString);

                // Register Repositories
                container.RegisterType<IAdminRepository, AdminRepository>(new InjectionConstructor(connectionString));
                container.RegisterType<IUserPermissionRepository, UserPermissionRepository>();
                container.RegisterType<ITransactionsRepository, TransactionsRepository>();
                container.RegisterType<IAccountRepository, AccountRepository>();
                container.RegisterType<IReportRepository, ReportRepository>();
                container.RegisterType<IHRRepository, HRRepository>();
                container.RegisterType<IAccountMappingRepository, AccountMappingRepository>();
                container.RegisterType<ISalesRepository, SalesRepository>();
                container.RegisterType<IDashboardRepository, DashboardRepository>();
                container.RegisterType<ERP.Data.Repositories.IPayrollRepository, ERP.Data.Repositories.PayrollRepository>();
                container.RegisterType<IAuditRepository, AuditRepository>();
                container.RegisterType<ERP.Common.Models.IAuditContextProvider, ERP.Web.Filters.WebAuditContextProvider>();
                container.RegisterType<IAuditService, AuditService>();

                // Register Services
                container.RegisterType<IAccountService, AccountService>();
                container.RegisterType<IAdminService, AdminService>();
                container.RegisterType<ITransactionsService, TransactionsService>();
                container.RegisterType<IReportService, ReportService>();
                container.RegisterType<IJwtService, JwtService>();
                container.RegisterType<IHRService, HRService>();
                container.RegisterType<IPostingService, PostingService>();
                container.RegisterType<ISalesService, SalesService>();
                container.RegisterType<IDashboardService, DashboardService>();
                container.RegisterType<ERP.Service.Interfaces.IPayrollService, ERP.Service.Implementations.PayrollService>();
                container.RegisterType<ERP.Service.Interfaces.IPayrollXService, ERP.Service.Implementations.PayrollXService>();

                // Register Log4Net
                container.RegisterInstance<ILog>(LogManager.GetLogger(typeof(MvcApplication)));

                // Set dependency resolver for MVC - Use fully qualified name
                System.Web.Mvc.DependencyResolver.SetResolver(new MvcUnity.UnityDependencyResolver(container));

                // Set dependency resolver for Web API - Use fully qualified name
                GlobalConfiguration.Configuration.DependencyResolver = new WebApiUnity.UnityDependencyResolver(container);

                _logger.Info("Dependency injection configured successfully");
            }
            catch (Exception ex)
            {
                _logger.Fatal("Error configuring dependency injection", ex);
                throw;
            }
        }
    }
}