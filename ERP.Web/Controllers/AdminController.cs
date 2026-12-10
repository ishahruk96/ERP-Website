using ERP.Common.Models;
using ERP.Common.Security;
using ERP.Web.Filters;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>
    /// Legacy user-administration endpoints. Security fix (audit 2026-12): every action that reads or changes
    /// user accounts is restricted to SuperAdmin on the server, JSON posts require an anti-forgery token,
    /// user data is returned without password / salt / PIN / security answer, and posts are audited.
    /// (Previously any signed-in user could read another user's password hash and create users.)
    /// </summary>
    [AuditAction(AuditModules.Security)]
    public class AdminController : Controller
    {
        private readonly IAdminService _adminService;
        private readonly ILog _logger;

        public AdminController(IAdminService adminService, ILog logger)
        {
            _adminService = adminService;
            _logger = logger;
        }

        // Parameterless constructor for dependency injection compatibility
        public AdminController() : this(
            DependencyResolver.Current.GetService<IAdminService>(),
            LogManager.GetLogger(typeof(AdminController))
        )
        {
        }

        #region Utility

        /// <summary>
        /// Check if the current user (from session) is Admin
        /// </summary>
        /// <returns>True if Admin, otherwise false</returns>
        private async Task<bool> CheckIsAdmin()
        {
            try
            {
                var userIdStr = Session?["UserId"] as string;
                var sesRoleName = Session?["RoleName"] as string;

                // Session check
                if (string.IsNullOrEmpty(userIdStr) || string.IsNullOrEmpty(sesRoleName))
                    return false;

                // Quick check using session RoleName
                if (!sesRoleName.Equals(RoleName.SuperAdmin.ToString(), StringComparison.OrdinalIgnoreCase))
                    return false;

                if (!Guid.TryParse(userIdStr, out Guid userId))
                    return false;

                // Fetch actual roles from DB
                var userRoleMap = await _adminService.GetUserInRolesByUserId(userId);

                // Check if any role is Admin
                return userRoleMap.Any(r => r.RoleName.Equals(RoleName.SuperAdmin.ToString(), StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                _logger.Error("Error in CheckIsAdmin", ex);
                return false;
            }
        }

        #endregion

        #region Method

        [HttpPost]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> Create(User user)
        {
            try
            {
                if (!await CheckIsAdmin())
                    return Json(new { Success = false, Message = "You do not have permission to create users." });

                var result = await _adminService.RegisterAsync(user);
                if (result.Succeeded)
                {
                    return Json(new { Success = true, Message = "User created successfully" });
                }
                else
                {
                    //var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    _logger.Warn($"User creation failed!");
                    return Json(new { Success = false, Message = "User creation failed!" });
                }
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred while adding a member.", ex);
                return Json(new { Success = false, Message = "An error occurred while creating user." });
            }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        public async Task<ActionResult> Register()
        {
            try
            {
                if (!await CheckIsAdmin())
                {
                    TempData["ErrorMessage"] = "You do not have permission to access this page.";
                    return RedirectToAction("Login", "Account");
                }
                var roleName = Session["RoleName"]?.ToString();

                // Pass RoleName to View
                ViewBag.RoleName = roleName;

                return View();
            }
            catch (Exception ex)
            {
                _logger.Error("Error in Register GET", ex);
                TempData["ErrorMessage"] = "An error occurred while loading the page.";
                return RedirectToAction("Index", "Home");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> Register(Contact contact)
        {
            try
            {
                if (contact == null || string.IsNullOrWhiteSpace(contact.UserName))
                {
                    return Json(new { Success = false, Message = "User value required!" });
                }

                if (!await CheckIsAdmin())
                {
                    return Json(new { Success = false, Message = "You do not have permission to access this page." });
                }

                var roleName = Session["RoleName"]?.ToString();

                if (roleName == RoleName.User.ToString())
                {
                    return Json(new { Success = false, Message = "User Can not register." });
                }

                User user = new User()
                {
                    UserName = contact.UserName,
                    LoweredUserName = contact.UserName.ToLower(),
                    RoleName = RoleName.SuperAdmin.ToString(),
                    Email = contact.Email,
                    Password = contact.Password,
                };

                bool IsExisted = await _adminService.CheckUserNameExistAsync(user);
                if (IsExisted)
                {
                    return Json(new { Success = false, Message = "UserName already exist. Please change user name" });
                }

                user.IsAnonymous = false;
                user.LastActivityDate = DateTime.Now;

                if (IsValidEmail(user.UserName))
                    user.Email = user.UserName;
                else if (IsPhoneNumber(user.UserName))
                    user.Email = "";
                else
                    user.Email = (contact.Email != null ? contact.Email : "");

                if (string.IsNullOrEmpty(user.RoleName))
                    return Json(new { Success = false, Message = "Please Give Role Name" });

                string regRoleName = string.Empty;
                switch (user.RoleName.ToLower())
                {
                    case "user":
                        regRoleName = RoleName.User.ToString();
                        break;

                    case "orgadmin":
                        regRoleName = RoleName.OrgAdmin.ToString();
                        break;

                    case "superadmin":
                        regRoleName = RoleName.SuperAdmin.ToString();
                        break;

                    default:
                        return Json(new { Success = false, Message = "Please Give Correct Role Name" });
                }

                Guid userId = await _adminService.RegisterAsyncMembership(user, regRoleName, user.Email);

                if (userId == Guid.Empty)
                {
                    return Json(new { Success = false, Message = "Register Unsuccessful!" });
                }

                contact.UserId = userId;
                Guid contactId = await _adminService.CreateContactAsync(contact);

                _logger.Info($"User registered successfully: {user.UserName}, ID: {userId}");
                return Json(new { id = userId, Success = true, Message = "Successfully Register" });
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred while adding a user.", ex);
                return Json(new { Success = false, Message = "An error occurred during registration." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<JsonResult> Login(User request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Password))
                {
                    return Json(new { Success = false, Message = "Username and Password are required." });
                }

                var (isSuccess, userId, roleName, userName) = await _adminService.ValidateUser(request.UserName, request.Password);

                if (!isSuccess)
                {
                    _logger.Warn($"Failed login attempt for user: {request.UserName}");
                    return Json(new { Success = false, Message = "Invalid credentials or account is not approved/locked." });
                }

                // Store in session for ASP.NET MVC
                Session["UserId"] = userId.ToString();
                Session["UserName"] = userName;
                Session["RoleName"] = roleName;

                _logger.Info($"User logged in successfully: {userName}, Role: {roleName}");

                var user = new
                {
                    UserId = userId,
                    UserName = userName,
                    RoleName = roleName,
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

        [HttpPost]
        public JsonResult Logout()
        {
            try
            {
                var userName = Session?["UserName"] as string;

                // Call service logout if needed
                _adminService.LogoutAsync().Wait();

                // Clear session and the forms-authentication ticket (previously the auth cookie stayed valid)
                Session.Clear();
                Session.Abandon();
                System.Web.Security.FormsAuthentication.SignOut();

                // Clear authentication cookie if using forms authentication
                if (Request.Cookies["ERP_Auth"] != null)
                {
                    var cookie = new HttpCookie("ERP_Auth")
                    {
                        Expires = DateTime.Now.AddDays(-1)
                    };
                    Response.Cookies.Add(cookie);
                }

                _logger.Info($"User logged out: {userName}");
                return Json(new { Success = true, Message = "Logout successful" });
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred during logout.", ex);
                return Json(new { Success = false, Message = "Logout failed." });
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

        private bool IsValidEmail(string email)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                    return false;

                string emailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
                return Regex.IsMatch(email, emailPattern);
            }
            catch (Exception ex)
            {
                _logger.Error("Error in IsValidEmail", ex);
                return false;
            }
        }

        private bool IsPhoneNumber(string phone)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(phone))
                    return false;

                string phonePattern = @"^\+?[0-9]{10,15}$";
                return Regex.IsMatch(phone, phonePattern);
            }
            catch (Exception ex)
            {
                _logger.Error("Error in IsPhoneNumber", ex);
                return false;
            }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        public async Task<JsonResult> GetUser(Guid id)
        {
            try
            {
                if (!await CheckIsAdmin())
                    return Json(new { Success = false, Message = "You do not have permission to view users." }, JsonRequestBehavior.AllowGet);
                var user = await _adminService.GetUserByIdAsync(id);
                if (user == null)
                {
                    return Json(new { Success = false, Message = "User not found" }, JsonRequestBehavior.AllowGet);
                }
                return Json(new { Success = true, Data = SafeUser(user) }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred while getting user.", ex);
                return Json(new { Success = false, Message = "An error occurred while retrieving user." }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        public async Task<JsonResult> Details(Guid id)
        {
            try
            {
                if (!await CheckIsAdmin())
                    return Json(new { Success = false, Message = "You do not have permission to view users." }, JsonRequestBehavior.AllowGet);
                var user = await _adminService.GetUserByIdAsync(id);
                if (user == null)
                {
                    return Json(new { Success = false, Message = "User not found" }, JsonRequestBehavior.AllowGet);
                }
                return Json(new { Success = true, Data = SafeUser(user) }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred while getting user.", ex);
                return Json(new { Success = false, Message = "An error occurred while retrieving user." }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> UpdateUser(Membership model)
        {
            try
            {
                if (!await CheckIsAdmin())
                    return Json(new { Success = false, Message = "You do not have permission to change users." });
                var result = await _adminService.UpdateUserAsync(model);
                if (result.Succeeded)
                {
                    return Json(new { Success = true, Message = "User updated successfully" });
                }

                return Json(new { Success = false, Message = "User updated Unsuccessful." });
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred while updating user.", ex);
                return Json(new { Success = false, Message = "An error occurred while updating user." });
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SuperAdmin)]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> DeleteUser(Guid userId)
        {
            try
            {
                if (!await CheckIsAdmin())
                    return Json(new { Success = false, Message = "You do not have permission to delete users." });
                var result = await _adminService.DeleteUserAsync(userId);
                if (result.Succeeded)
                {
                    _logger.Info($"User deleted successfully: {userId}");
                    return Json(new { Success = true, Message = "User deleted successfully" });
                }
                return Json(new { Success = false, Message = "User deleted unsuccessfully" });
            }
            catch (Exception ex)
            {
                _logger.Error("An error occurred while deleting user.", ex);
                return Json(new { Success = false, Message = "An error occurred while deleting user." });
            }
        }


        #region User Lists

        [CustomAuthorize(ErpRoles.SuperAdmin)]
        public ActionResult UserLists()
        {
            return View();
        }

        #endregion

        #region My Profile

        /// <summary>The profile page lives in SecurityController (this action had no view and showed the error page).</summary>
        public ActionResult MyProfile()
        {
            return RedirectToAction("MyProfile", "Security");
        }

        /// <summary>User data without password hash, salt, PIN or security question / answer.</summary>
        private static object SafeUser(Membership m)
        {
            return new
            {
                m.UserId,
                m.Email,
                m.IsApproved,
                m.IsLockedOut,
                m.CreateDate,
                m.LastLoginDate,
                m.LastPasswordChangedDate,
                m.LastLockoutDate,
                m.FailedPasswordAttemptCount,
                m.Comment
            };
        }

        #endregion
        #endregion
    }

}