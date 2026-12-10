// App_Start/RouteConfig.cs
using System.Web.Mvc;
using System.Web.Routing;

namespace ERP.Web
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");
            // Ignore api routes
            //routes.IgnoreRoute("api/{*pathInfo}");

            // Default route
            routes.MapRoute(
                name: "Default",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Login", id = UrlParameter.Optional }
            );

            // Custom error routes
            routes.MapRoute(
                name: "Error",
                url: "Error/{action}",
                defaults: new { controller = "Common", action = "Error" }
            );

            routes.MapRoute(
                name: "PageNotFound",
                url: "PageNotFound",
                defaults: new { controller = "Common", action = "PageNotFound" }
            );

            routes.MapRoute(
                name: "AccessDenied",
                url: "AccessDenied",
                defaults: new { controller = "Common", action = "AccessDenied" }
            );
        }
    }
}