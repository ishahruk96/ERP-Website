using ERP.Common.Models;
using Microsoft.AspNet.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IAdminRepository
    {
        Task<IdentityResult> RegisterAsync(User model);
        Task<Guid> RegisterAsyncMembership(User model, string roleName, string email);
        Task<bool> LoginAsync(string userName, string password);
        Task LogoutAsync();
        Task<Membership> GetUserByIdAsync(Guid userId);
        Task<IdentityResult> UpdateUserAsync(Membership model);
        /// <summary>Activate / deactivate a user (aspnet_Membership.IsApproved only). False when the user does not exist.</summary>
        Task<bool> SetUserApprovedAsync(Guid userId, bool isApproved);
        Task<IdentityResult> DeleteUserAsync(Guid userId);
        Task<Guid> AddAsync(User user, string roleName, string email);
        Task<bool> UpdateUserAsync(User user);
        Task<bool> CheckUserNameExistAsync(User user);
        Task<(bool IsSuccess, Guid UserId, string RoleName, string UserName)> ValidateUser(string userName, string password);
        Task<List<UsersInRole>> GetUserInRolesByUserId(Guid id);
        Task<Guid> CreateContactAsync(Contact contact);
    }
}