// ERP.Service/Implementations/JwtService.cs
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.IdentityModel.Tokens;
using ERP.Data.Repositories;
using System.IdentityModel.Tokens.Jwt;

namespace ERP.Service.Implementations
{
    public interface IJwtService
    {
        Task<JwtTokenResponse> GenerateTokenAsync(Guid userId, string userName, string roleName, List<UserProjectPermission> permissions);
        Task<(bool IsValid, Guid UserId)> ValidateTokenAsync(string token);
        string GenerateRefreshToken();
        Task<JwtTokenResponse> RefreshTokenAsync(string refreshToken);
    }

    public class JwtService : IJwtService
    {
        private readonly JwtSettings _jwtSettings;
        private readonly IAdminRepository _adminRepository;
        private readonly IUserPermissionRepository _permissionRepository;

        public JwtService(JwtSettings jwtSettings, IAdminRepository adminRepository, IUserPermissionRepository permissionRepository)
        {
            _jwtSettings = jwtSettings;
            _adminRepository = adminRepository;
            _permissionRepository = permissionRepository;
        }

        public async Task<JwtTokenResponse> GenerateTokenAsync(Guid userId, string userName, string roleName, List<UserProjectPermission> permissions)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, userName),
                new Claim(ClaimTypes.Role, roleName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Iat,
                    new DateTimeOffset(DateTime.UtcNow).ToUnixTimeSeconds().ToString(),
                    ClaimValueTypes.Integer64)
            };

            // Add project permissions as claims
            if (permissions != null && permissions.Any())
            {
                foreach (var perm in permissions)
                {
                    claims.Add(new Claim("project_" + perm.ProjectId, perm.CanView ? "View" : ""));
                    claims.Add(new Claim("project_create_" + perm.ProjectId, perm.CanCreate ? "Create" : ""));
                    claims.Add(new Claim("project_edit_" + perm.ProjectId, perm.CanEdit ? "Edit" : ""));
                    claims.Add(new Claim("project_delete_" + perm.ProjectId, perm.CanDelete ? "Delete" : ""));
                    claims.Add(new Claim("project_approve_" + perm.ProjectId, perm.CanApprove ? "Approve" : ""));
                }
            }

            var tokenExpiry = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes);
            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                expires: tokenExpiry,
                signingCredentials: credentials
            );

            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
            var refreshToken = GenerateRefreshToken();

            // Store refresh token
            await _permissionRepository.StoreRefreshTokenAsync(userId, refreshToken, DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays));

            return new JwtTokenResponse
            {
                Token = tokenString,
                RefreshToken = refreshToken,
                ExpiresAt = tokenExpiry,
                UserId = userId,
                UserName = userName,
                RoleName = roleName,
                ProjectPermissions = permissions
            };
        }

        public async Task<(bool IsValid, Guid UserId)> ValidateTokenAsync(string token)
        {
            try
            {
                var tokenHandler = new JwtSecurityTokenHandler();
                var key = Encoding.UTF8.GetBytes(_jwtSettings.Secret);

                var tokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = _jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = _jwtSettings.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };

                SecurityToken validatedToken;
                var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out validatedToken);
                var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier);

                if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out Guid userId))
                {
                    return (true, userId);
                }

                return (false, Guid.Empty);
            }
            catch
            {
                return (false, Guid.Empty);
            }
        }

        public string GenerateRefreshToken()
        {
            var randomNumber = new byte[64];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(randomNumber);
            }
            return Convert.ToBase64String(randomNumber);
        }

        public async Task<JwtTokenResponse> RefreshTokenAsync(string refreshToken)
        {
            var session = await _permissionRepository.GetSessionByRefreshTokenAsync(refreshToken);

            if (session == null || !session.IsActive || session.RefreshTokenExpiry < DateTime.UtcNow)
            {
                throw new UnauthorizedAccessException("Invalid or expired refresh token");
            }

            // Get user info
            var user = await _adminRepository.GetUserByIdAsync(session.UserId);
            var role = await _permissionRepository.GetUserRoleAsync(session.UserId);
            var permissions = await _permissionRepository.GetUserProjectPermissionsAsync(session.UserId);

            // Revoke old refresh token
            await _permissionRepository.RevokeRefreshTokenAsync(refreshToken);

            // Generate new token
            return await GenerateTokenAsync(session.UserId, user?.Email ?? "", role?.RoleName ?? "User", permissions);
        }
    }
}