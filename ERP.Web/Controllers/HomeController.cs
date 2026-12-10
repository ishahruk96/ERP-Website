// ERP.Web/Controllers/HomeController.cs
using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using ERP.Web.Filters;
using log4net;
using System;
using System.Threading.Tasks;
using System.Web.Mvc;
using System.Web.Security;

namespace ERP.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILog _logger;
        private readonly IAdminService _adminService;
        private readonly IJwtService _jwtService;
        private readonly IUserPermissionRepository _permissionRepository;

        // Parameterless constructor for MVC
        public HomeController()
        {
            _logger = LogManager.GetLogger(typeof(HomeController));
            _adminService = DependencyResolver.Current.GetService<IAdminService>();
            _jwtService = DependencyResolver.Current.GetService<IJwtService>();
            _permissionRepository = DependencyResolver.Current.GetService<IUserPermissionRepository>();
        }

        // Constructor with dependencies for DI
        public HomeController(IAdminService adminService, IJwtService jwtService, IUserPermissionRepository permissionRepository, ILog logger)
        {
            _adminService = adminService;
            _jwtService = jwtService;
            _permissionRepository = permissionRepository;
            _logger = logger ?? LogManager.GetLogger(typeof(HomeController));
        }

        [Anonymous]
        public ActionResult Index()
        {
            if (Session["UserId"] != null)
            {
                return RedirectToAction("Dashboard", "Home");
            }
            return View();
        }

        [Anonymous]
        public ActionResult Login()
        {
            if (Session["UserId"] != null)
            {
                return RedirectToAction("Dashboard", "Home");
            }
            return View();
        }

        [HttpPost]
        [Anonymous]
        public async Task<JsonResult> Login(LoginRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Password))
                {
                    return Json(new { Success = false, Message = "Username and Password are required." });
                }

                if (_adminService == null)
                {
                    return Json(new { Success = false, Message = "Service not available. Please try again." });
                }

                var (isSuccess, userId, roleName, userName) = await _adminService.ValidateUser(request.UserName, request.Password);

                if (!isSuccess)
                {
                    await AuditLoginAsync(null, request.UserName, null, "LoginFailed", $"Failed sign-in for user name '{request.UserName}'", false);
                    return Json(new { Success = false, Message = "Invalid credentials or account is not approved/locked." });
                }

                // Get permissions and generate JWT
                var permissions = await _permissionRepository.GetUserProjectPermissionsAsync(userId);
                var tokenResponse = await _jwtService.GenerateTokenAsync(userId, userName, roleName, permissions);

                // Session save
                Session["UserId"] = userId.ToString();
                Session["UserName"] = userName;
                Session["RoleName"] = roleName;
                Session["Token"] = tokenResponse.Token;
                Session.Timeout = 30;

                FormsAuthentication.SetAuthCookie(userName, request.RememberMe);

                await _permissionRepository.UpdateLastActivityAsync(userId);
                await AuditLoginAsync(userId, userName, roleName, "Login", $"{userName} signed in", true);

                var user = new
                {
                    UserId = userId,
                    UserName = userName,
                    RoleName = roleName,
                    Token = tokenResponse.Token,
                    Message = "Login Successful."
                };
                return Json(new { Success = true, data = user });
            }
            catch (Exception ex)
            {
                _logger.Error("Error during login", ex);
                return Json(new { Success = false, Message = "An error occurred during login." });
            }
        }

        // Use CustomAuthorize for Dashboard
        [CustomAuthorize]
        public ActionResult Dashboard()
        {
            // Login and Index land here; the main dashboard lives in DashboardController.
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        public async Task<JsonResult> Logout()
        {
            try
            {
                var userIdStr = Session?["UserId"] as string;
                if (Guid.TryParse(userIdStr, out Guid userId))
                {
                    await _permissionRepository.RevokeAllUserSessionsAsync(userId);
                    await AuditLoginAsync(userId, Session["UserName"] as string, Session["RoleName"] as string, "Logout", "Signed out", true);
                }

                Session.Clear();
                Session.Abandon();
                FormsAuthentication.SignOut();

                return Json(new { Success = true, Message = "Logout successful", redirectUrl = Url.Action("Login", "Home") });
            }
            catch (Exception ex)
            {
                _logger.Error("Error during logout", ex);
                return Json(new { Success = false, Message = "Logout failed." });
            }
        }

        /// <summary>Sign-in / sign-out audit record (the password is never logged).</summary>
        private async Task AuditLoginAsync(Guid? userId, string userName, string roleName, string action, string description, bool success)
        {
            var audit = DependencyResolver.Current.GetService<IAuditService>();
            if (audit == null) return;
            await audit.LogAsAsync(new AuditActor
            {
                UserId = userId,
                UserName = userName,
                RoleName = roleName,
                IPAddress = WebAuditContextProvider.GetClientIp(System.Web.HttpContext.Current?.Request),
                UserAgent = Request?.UserAgent
            }, AuditModules.Security, action, "User", userId?.ToString() ?? userName, description, null, null, success);
        }

        public ActionResult Error()
        {
            var model = new ErrorViewModel();
            return View(model);
        }

        [HttpGet]
        public JsonResult CheckSession()
        {
            try
            {
                var userId = Session["UserId"] as string;
                var userName = Session["UserName"] as string;
                var roleName = Session["RoleName"] as string;

                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { IsAuthenticated = false }, JsonRequestBehavior.AllowGet);
                }

                return Json(new
                {
                    IsAuthenticated = true,
                    UserId = userId,
                    UserName = userName,
                    RoleName = roleName
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error checking session", ex);
                return Json(new { IsAuthenticated = false }, JsonRequestBehavior.AllowGet);
            }
        }
    }

    public class ErrorViewModel
    {
        public string RequestId { get; set; }
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}