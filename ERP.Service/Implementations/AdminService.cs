using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using Microsoft.AspNet.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public class AdminService : IAdminService
    {
        private readonly IAdminRepository _adminRepository;

        public AdminService(IAdminRepository adminRepository)
        {
            _adminRepository = adminRepository;
        }

        public async Task<IdentityResult> RegisterAsync(User model)
        {
            var result = await _adminRepository.RegisterAsync(model);
            return result;
        }

        public async Task<Guid> RegisterAsyncMembership(User model, string roleName, string email)
        {
            return await _adminRepository.RegisterAsyncMembership(model, roleName, email);
        }

        public async Task<Guid> CreateUserAsync(User model, string roleName, string email)
        {
            return await _adminRepository.RegisterAsyncMembership(model, roleName, email);
        }

        public async Task<bool> UpdateUserNameAsync(User user)
        {
            return await _adminRepository.UpdateUserAsync(user);
        }

        public async Task<bool> CheckUserNameExistAsync(User user)
        {
            return await _adminRepository.CheckUserNameExistAsync(user);
        }

        // Changed from SignInResult to bool
        public async Task<bool> LoginAsync(string userName, string password)
        {
            return await _adminRepository.LoginAsync(userName, password);
        }

        public async Task LogoutAsync()
        {
            await _adminRepository.LogoutAsync();
        }

        public async Task<Membership> GetUserByIdAsync(Guid userId)
        {
            return await _adminRepository.GetUserByIdAsync(userId);
        }

        public async Task<IdentityResult> UpdateUserAsync(Membership model)
        {
            return await _adminRepository.UpdateUserAsync(model);
        }

        public Task<bool> SetUserApprovedAsync(Guid userId, bool isApproved)
        {
            return _adminRepository.SetUserApprovedAsync(userId, isApproved);
        }

        public async Task<IdentityResult> DeleteUserAsync(Guid userId)
        {
            return await _adminRepository.DeleteUserAsync(userId);
        }

        public async Task<(bool IsSuccess, Guid UserId, string RoleName, string UserName)> ValidateUser(string userName, string password)
        {
            return await _adminRepository.ValidateUser(userName, password);
        }

        public async Task<List<UsersInRole>> GetUserInRolesByUserId(Guid id)
        {
            return await _adminRepository.GetUserInRolesByUserId(id);
        }

        public async Task<Guid> CreateContactAsync(Contact contact)
        {
            return await _adminRepository.CreateContactAsync(contact);
        }
    }
}