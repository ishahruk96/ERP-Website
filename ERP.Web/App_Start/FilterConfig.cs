//using ERP.Web.Filters;
//using System.Web;
//using System.Web.Mvc;

//namespace ERP.Web
//{
//    public class FilterConfig
//    {
//        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
//        {
//            filters.Add(new CustomAuthorizeAttribute());
//            filters.Add(new HandleErrorAttribute());
//        }
//    }
//}

// App_Start/FilterConfig.cs
using System.Web.Mvc;

namespace ERP.Web
{
    public class FilterConfig
    {
        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
        {
            filters.Add(new HandleErrorAttribute());
            // Do NOT add CustomAuthorizeAttribute globally
            // It will be applied per controller/action as needed
        }
    }
}