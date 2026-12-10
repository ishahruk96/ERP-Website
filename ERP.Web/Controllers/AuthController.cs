// ERP.Web/Controllers/AuthController.cs
using ERP.Common.Models;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Threading.Tasks;
using System.Web.Mvc;
using ERP.Web.Filters;
using ERP.Data.Repositories;
using System.Web.Security;

namespace ERP.Web.Controllers
{
    [Anonymous]
    public class AuthController : Controller
    {
        private readonly IAdminService _adminService;
        private readonly IJwtService _jwtService;
        private readonly IUserPermissionRepository _permissionRepository;
        private readonly ILog _logger;

        // Parameterless constructor for MVC
        public AuthController()
        {
            _logger = DependencyResolver.Current.GetService<ILog>() ?? LogManager.GetLogger(typeof(AuthController));
            _adminService = DependencyResolver.Current.GetService<IAdminService>();
            _jwtService = DependencyResolver.Current.GetService<IJwtService>();
            _permissionRepository = DependencyResolver.Current.GetService<IUserPermissionRepository>();
        }

        // Constructor with dependencies for DI
        public AuthController(IAdminService adminService, IJwtService jwtService, IUserPermissionRepository permissionRepository, ILog logger)
        {
            _adminService = adminService;
            _jwtService = jwtService;
            _permissionRepository = permissionRepository;
            _logger = logger;
        }

        [HttpPost]
        public async Task<JsonResult> Login(LoginRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Password))
                {
                    return Json(new { success = false, message = "Username and password are required" });
                }

                var (isSuccess, userId, roleName, userName) = await _adminService.ValidateUser(request.UserName, request.Password);

                if (!isSuccess)
                {
                    _logger.Warn($"Failed login attempt for user: {request.UserName}");
                    await LoginAudit.WriteAsync(null, request.UserName, null, false, "/Auth/Login");
                    return Json(new { success = false, message = "Invalid credentials or account is not approved" });
                }

                var permissions = await _permissionRepository.GetUserProjectPermissionsAsync(userId);
                var tokenResponse = await _jwtService.GenerateTokenAsync(userId, userName, roleName, permissions);

                // Store in session for web app
                Session["UserId"] = userId.ToString();
                Session["UserName"] = userName;
                Session["RoleName"] = roleName;
                Session["Token"] = tokenResponse.Token;

                // Also set Forms Authentication cookie
                FormsAuthentication.SetAuthCookie(userName, request.RememberMe);

                await _permissionRepository.UpdateLastActivityAsync(userId);

                _logger.Info($"User logged in successfully: {userName}, Role: {roleName}");
                await LoginAudit.WriteAsync(userId, userName, roleName, true, "/Auth/Login");

                return Json(new
                {
                    success = true,
                    data = tokenResponse,
                    message = "Login successful"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error during login", ex);
                return Json(new { success = false, message = "An error occurred during login" });
            }
        }

        [HttpPost]
        public async Task<JsonResult> RefreshToken(RefreshTokenRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.RefreshToken))
                {
                    return Json(new { success = false, message = "Refresh token is required" });
                }

                var tokenResponse = await _jwtService.RefreshTokenAsync(request.RefreshToken);

                // Update session
                Session["Token"] = tokenResponse.Token;

                return Json(new
                {
                    success = true,
                    data = tokenResponse,
                    message = "Token refreshed successfully"
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
            catch (Exception ex)
            {
                _logger.Error("Error refreshing token", ex);
                return Json(new { success = false, message = "An error occurred while refreshing token" });
            }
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
                }

                Session.Clear();
                Session.Abandon();
                FormsAuthentication.SignOut();

                return Json(new { success = true, message = "Logout successful" });
            }
            catch (Exception ex)
            {
                _logger.Error("Error during logout", ex);
                return Json(new { success = false, message = "An error occurred during logout" });
            }
        }

        [HttpGet]
        public JsonResult CheckSession()
        {
            try
            {
                var userId = Session?["UserId"] as string;
                var userName = Session?["UserName"] as string;
                var roleName = Session?["RoleName"] as string;

                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { isAuthenticated = false }, JsonRequestBehavior.AllowGet);
                }

                return Json(new
                {
                    isAuthenticated = true,
                    userId = userId,
                    userName = userName,
                    roleName = roleName
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error checking session", ex);
                return Json(new { isAuthenticated = false }, JsonRequestBehavior.AllowGet);
            }
        }
    }
}