using ERP.Common.Models;
using Microsoft.AspNet.Identity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Dapper;

namespace ERP.Data.Repositories
{
    public class AdminRepository : IAdminRepository
    {
        private readonly string _connectionString;

        public AdminRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        private string GenerateSalt()
        {
            var saltBytes = new byte[16];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(saltBytes);
            }
            return Convert.ToBase64String(saltBytes);
        }

        private string HashPassword(string password, string salt)
        {
            using (var sha256 = SHA256.Create())
            {
                var combinedBytes = Encoding.UTF8.GetBytes(password + salt);
                var hashBytes = sha256.ComputeHash(combinedBytes);
                return Convert.ToBase64String(hashBytes);
            }
        }

        public async Task<Guid> RegisterAsyncMembership(User model, string roleName, string email = "")
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        // Step 1: Get or Create Application
                        var application = await connection.QueryFirstOrDefaultAsync<Application>(
                            "SELECT TOP 1 * FROM security.aspnet_Applications ORDER BY ApplicationId",
                            transaction: transaction);

                        if (application == null)
                        {
                            application = new Application
                            {
                                ApplicationId = Guid.NewGuid(),
                                ApplicationName = "CRMApp",
                                LoweredApplicationName = "CRMapp",
                                Description = "Default Application created automatically."
                            };

                            await connection.ExecuteAsync(
                                @"INSERT INTO security.aspnet_Applications 
                                (ApplicationId, ApplicationName, LoweredApplicationName, Description) 
                                VALUES (@ApplicationId, @ApplicationName, @LoweredApplicationName, @Description)",
                                application, transaction: transaction);
                        }

                        Guid applicationId = application.ApplicationId;

                        // Step 2: Generate password salt and hash
                        model.PasswordSalt = GenerateSalt();
                        model.Password = HashPassword(model.Password, model.PasswordSalt);

                        // Step 3: Check if role exists
                        var role = await connection.QueryFirstOrDefaultAsync<Role>(
                            @"SELECT * FROM security.aspnet_Roles 
                            WHERE ApplicationId = @ApplicationId AND LoweredRoleName = @LoweredRoleName",
                            new { ApplicationId = applicationId, LoweredRoleName = roleName.ToLower() },
                            transaction: transaction);

                        if (role == null)
                        {
                            role = new Role
                            {
                                ApplicationId = applicationId,
                                RoleId = Guid.NewGuid(),
                                RoleName = roleName,
                                LoweredRoleName = roleName.ToLower(),
                                Description = $"{roleName} role created by system."
                            };

                            await connection.ExecuteAsync(
                                @"INSERT INTO security.aspnet_Roles 
                                (ApplicationId, RoleId, RoleName, LoweredRoleName, Description) 
                                VALUES (@ApplicationId, @RoleId, @RoleName, @LoweredRoleName, @Description)",
                                role, transaction: transaction);
                        }

                        // Step 4: Create user using stored procedure
                        var parameters = new DynamicParameters();
                        parameters.Add("@ApplicationName", application.ApplicationName);
                        parameters.Add("@UserName", model.UserName);
                        parameters.Add("@Password", model.Password);
                        parameters.Add("@PasswordSalt", model.PasswordSalt);
                        parameters.Add("@Email", email);
                        parameters.Add("@PasswordQuestion", null);
                        parameters.Add("@PasswordAnswer", null);
                        parameters.Add("@IsApproved", true);
                        parameters.Add("@CurrentTimeUtc", DateTime.UtcNow);
                        parameters.Add("@CreateDate", DateTime.UtcNow);
                        parameters.Add("@UniqueEmail", 0);
                        parameters.Add("@PasswordFormat", 0);
                        parameters.Add("@UserId", dbType: DbType.Guid, direction: ParameterDirection.Output);

                        await connection.ExecuteAsync(
                            "dbo.aspnet_Membership_CreateUser",
                            parameters,
                            transaction: transaction,
                            commandType: CommandType.StoredProcedure);

                        var userId = parameters.Get<Guid>("@UserId");

                        if (userId == Guid.Empty)
                        {
                            transaction.Rollback();
                            return Guid.Empty;
                        }

                        // Step 5: Assign role to user
                        var usersInRole = new UsersInRole
                        {
                            UserId = userId,
                            RoleId = role.RoleId
                        };

                        await connection.ExecuteAsync(
                            @"INSERT INTO security.aspnet_UsersInRoles (UserId, RoleId) 
                            VALUES (@UserId, @RoleId)",
                            usersInRole, transaction: transaction);

                        transaction.Commit();
                        return userId;
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        return Guid.Empty;
                    }
                }
            }
        }

        public async Task<List<UsersInRole>> GetUserInRolesByUserId(Guid id)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                var result = await connection.QueryAsync<UsersInRole>(
                    @"SELECT ur.UserId, ur.RoleId, r.RoleName 
                    FROM security.aspnet_UsersInRoles ur
                    INNER JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                    WHERE ur.UserId = @UserId",
                    new { UserId = id });

                return result.ToList();
            }
        }

        public async Task<Guid> CreateContactAsync(Contact contact)
        {
            if (contact == null)
                throw new ArgumentNullException(nameof(contact));

            contact.ContactId = Guid.NewGuid();

            if (contact.CreateDate == default)
                contact.CreateDate = DateTime.UtcNow;

            using (var connection = new SqlConnection(_connectionString))
            {
                await connection.ExecuteAsync(
                    @"INSERT INTO security.Contacts 
                    (ContactId, UserId, FullName, UserName, Phone, Email, CreateDate) 
                    VALUES (@ContactId, @UserId, @FullName, @UserName, @Phone, @Email, @CreateDate)",
                    contact);
            }

            return contact.ContactId;
        }

        public async Task<IdentityResult> RegisterAsync(User model)
        {
            try
            {
                // For ASP.NET Identity, you might need to use different approach
                // This is a simplified version
                var userId = Guid.NewGuid();

                using (var connection = new SqlConnection(_connectionString))
                {
                    // Create user in aspnet_Users table
                    var user = new
                    {
                        UserId = userId,
                        ApplicationId = await GetDefaultApplicationId(connection),
                        UserName = model.Email,
                        LoweredUserName = model.Email.ToLower(),
                        MobileAlias = (string)null,
                        IsAnonymous = false,
                        LastActivityDate = DateTime.UtcNow
                    };

                    await connection.ExecuteAsync(
                        @"INSERT INTO security.aspnet_Users 
                        (UserId, ApplicationId, UserName, LoweredUserName, MobileAlias, IsAnonymous, LastActivityDate) 
                        VALUES (@UserId, @ApplicationId, @UserName, @LoweredUserName, @MobileAlias, @IsAnonymous, @LastActivityDate)",
                        user);

                    // Create membership
                    var passwordSalt = GenerateSalt();
                    var hashedPassword = HashPassword(model.Password, passwordSalt);

                    var membership = new
                    {
                        UserId = userId,
                        ApplicationId = user.ApplicationId,
                        Password = hashedPassword,
                        PasswordFormat = 0,
                        PasswordSalt = passwordSalt,
                        Email = model.Email,
                        LoweredEmail = model.Email.ToLower(),
                        IsApproved = true,
                        IsLockedOut = false,
                        CreateDate = DateTime.UtcNow,
                        LastLoginDate = DateTime.UtcNow,
                        FailedPasswordAttemptCount = 0,
                        FailedPasswordAnswerAttemptCount = 0
                    };

                    await connection.ExecuteAsync(
                        @"INSERT INTO security.aspnet_Membership 
                        (UserId, ApplicationId, Password, PasswordFormat, PasswordSalt, Email, LoweredEmail, 
                         IsApproved, IsLockedOut, CreateDate, LastLoginDate, FailedPasswordAttemptCount, 
                         FailedPasswordAnswerAttemptCount) 
                        VALUES (@UserId, @ApplicationId, @Password, @PasswordFormat, @PasswordSalt, @Email, 
                                @LoweredEmail, @IsApproved, @IsLockedOut, @CreateDate, @LastLoginDate, 
                                @FailedPasswordAttemptCount, @FailedPasswordAnswerAttemptCount)",
                        membership);
                }

                return IdentityResult.Success;
            }
            catch (Exception ex)
            {
                //return IdentityResult.Failed(new IdentityError { Description = ex.Message });
                throw;
            }
        }

        private async Task<Guid> GetDefaultApplicationId(SqlConnection connection)
        {
            var application = await connection.QueryFirstOrDefaultAsync<Application>(
                "SELECT TOP 1 ApplicationId FROM security.aspnet_Applications ORDER BY ApplicationId");

            if (application != null)
                return application.ApplicationId;

            // Create default application if not exists
            var newApplication = new Application
            {
                ApplicationId = Guid.NewGuid(),
                ApplicationName = "CRMApp",
                LoweredApplicationName = "CRMapp",
                Description = "Default Application"
            };

            await connection.ExecuteAsync(
                @"INSERT INTO security.aspnet_Applications 
                (ApplicationId, ApplicationName, LoweredApplicationName, Description) 
                VALUES (@ApplicationId, @ApplicationName, @LoweredApplicationName, @Description)",
                newApplication);

            return newApplication.ApplicationId;
        }

        public async Task<bool> LoginAsync(string userName, string password)
        {
            var result = await ValidateUser(userName, password);
            return result.IsSuccess;
        }

        public Task LogoutAsync()
        {
            // Logout logic would be handled in the controller
            return Task.CompletedTask;
        }

        public async Task<Membership> GetUserByIdAsync(Guid userId)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                var membership = await connection.QueryFirstOrDefaultAsync<Membership>(
                    "SELECT * FROM security.aspnet_Membership WHERE UserId = @UserId",
                    new { UserId = userId });

                return membership;
            }
        }

        public async Task<IdentityResult> UpdateUserAsync(Membership model)
        {
            try
            {
                if (model == null || model.UserId == Guid.Empty || string.IsNullOrWhiteSpace(model.Email))
                    return IdentityResult.Failed("User and e-mail are required.");

                var email = model.Email.Trim();
                using (var connection = new SqlConnection(_connectionString))
                {
                    // Only the e-mail changes. The user name (sign-in name) is kept: it used to be overwritten
                    // with the e-mail, which changed the user's login name without notice.
                    var rows = await connection.ExecuteAsync(
                        @"UPDATE security.aspnet_Membership
                        SET Email = @Email, LoweredEmail = @LoweredEmail
                        WHERE UserId = @UserId",
                        new { Email = email, LoweredEmail = email.ToLowerInvariant(), model.UserId });
                    if (rows == 0)
                        return IdentityResult.Failed("User not found.");
                }

                return IdentityResult.Success;
            }
            catch (Exception ex)
            {
                //return IdentityResult.Failed(new IdentityError { Description = ex.Message });
                throw;
            }
        }

        /// <summary>
        /// Activate / deactivate: changes only IsApproved. (UpdateUserAsync(Membership) is not used for this because it
        /// rewrites the e-mail and user name and failed with a NullReferenceException when only IsApproved was given.)
        /// </summary>
        public async Task<bool> SetUserApprovedAsync(Guid userId, bool isApproved)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                var rows = await connection.ExecuteAsync(
                    "UPDATE security.aspnet_Membership SET IsApproved = @isApproved WHERE UserId = @userId",
                    new { userId, isApproved });
                return rows > 0;
            }
        }

        public async Task<IdentityResult> DeleteUserAsync(Guid userId)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    using (var transaction = connection.BeginTransaction())
                    {
                        // Delete from related tables first
                        await connection.ExecuteAsync(
                            "DELETE FROM security.aspnet_UsersInRoles WHERE UserId = @UserId",
                            new { UserId = userId }, transaction: transaction);

                        await connection.ExecuteAsync(
                            "DELETE FROM security.aspnet_Membership WHERE UserId = @UserId",
                            new { UserId = userId }, transaction: transaction);

                        await connection.ExecuteAsync(
                            "DELETE FROM security.aspnet_Users WHERE UserId = @UserId",
                            new { UserId = userId }, transaction: transaction);

                        transaction.Commit();
                    }
                }

                return IdentityResult.Success;
            }
            catch (Exception ex)
            {
                //return IdentityResult.Failed(new IdentityError { Description = ex.Message });
                throw;
            }
        }

        public async Task<Guid> AddAsync(User user, string roleName, string email)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        // Get ApplicationId
                        var applicationId = await GetDefaultApplicationId(connection);

                        // Create User
                        user.UserId = Guid.NewGuid();
                        user.ApplicationId = applicationId;
                        user.LoweredUserName = user.UserName.ToLower();
                        user.LastActivityDate = DateTime.UtcNow;

                        await connection.ExecuteAsync(
                            @"INSERT INTO security.aspnet_Users 
                            (UserId, ApplicationId, UserName, LoweredUserName, MobileAlias, IsAnonymous, LastActivityDate) 
                            VALUES (@UserId, @ApplicationId, @UserName, @LoweredUserName, @MobileAlias, @IsAnonymous, @LastActivityDate)",
                            user, transaction: transaction);

                        // Create Membership
                        var password = GenerateRandomPassword();
                        var passwordSalt = GenerateSalt();
                        var hashedPassword = HashPassword(password, passwordSalt);

                        var membership = new
                        {
                            UserId = user.UserId,
                            ApplicationId = applicationId,
                            Password = hashedPassword,
                            PasswordFormat = 1,
                            PasswordSalt = passwordSalt,
                            Email = email,
                            LoweredEmail = email.ToLower(),
                            IsApproved = true,
                            IsLockedOut = false,
                            CreateDate = DateTime.UtcNow,
                            LastLoginDate = DateTime.UtcNow,
                            FailedPasswordAttemptCount = 0,
                            FailedPasswordAnswerAttemptCount = 0,
                            LastPasswordChangedDate = DateTime.UtcNow
                        };

                        await connection.ExecuteAsync(
                            @"INSERT INTO security.aspnet_Membership 
                            (UserId, ApplicationId, Password, PasswordFormat, PasswordSalt, Email, LoweredEmail, 
                             IsApproved, IsLockedOut, CreateDate, LastLoginDate, FailedPasswordAttemptCount, 
                             FailedPasswordAnswerAttemptCount, LastPasswordChangedDate) 
                            VALUES (@UserId, @ApplicationId, @Password, @PasswordFormat, @PasswordSalt, @Email, 
                                    @LoweredEmail, @IsApproved, @IsLockedOut, @CreateDate, @LastLoginDate, 
                                    @FailedPasswordAttemptCount, @FailedPasswordAnswerAttemptCount, @LastPasswordChangedDate)",
                            membership, transaction: transaction);

                        // Get RoleId
                        var roleId = await GetRoleIdByNameAsync(roleName, applicationId, connection, transaction);
                        if (roleId == Guid.Empty)
                        {
                            transaction.Rollback();
                            return Guid.Empty;
                        }

                        // Assign Role
                        var isAssigned = await AssignRoleToUserAsync(user.UserId, roleId, connection, transaction);
                        if (!isAssigned)
                        {
                            transaction.Rollback();
                            return Guid.Empty;
                        }

                        transaction.Commit();
                        return user.UserId;
                    }
                    catch (Exception)
                    {
                        transaction.Rollback();
                        return Guid.Empty;
                    }
                }
            }
        }

        public async Task<bool> UpdateUserAsync(User user)
        {
            if (user?.UserId == null)
                return false;

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    var existingUser = await connection.QueryFirstOrDefaultAsync<User>(
                        "SELECT * FROM security.aspnet_Users WHERE UserId = @UserId",
                        new { user.UserId });

                    if (existingUser == null)
                        return false;

                    if (existingUser.UserName == user.UserName)
                        return true;

                    await connection.ExecuteAsync(
                        @"UPDATE security.aspnet_Users 
                        SET UserName = @UserName, LoweredUserName = @LoweredUserName 
                        WHERE UserId = @UserId",
                        new { user.UserName, LoweredUserName = user.UserName.ToLower(), user.UserId });

                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> CheckUserNameExistAsync(User user)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                var userNameExists = await connection.ExecuteScalarAsync<bool>(
                    @"SELECT COUNT(1) FROM security.aspnet_Users 
                    WHERE UserName = @UserName OR LoweredUserName = @LoweredUserName",
                    new { user.UserName, LoweredUserName = user.UserName.ToLower() });

                return userNameExists;
            }
        }

        public async Task<(bool IsSuccess, Guid UserId, string RoleName, string UserName)> ValidateUser(string userName, string password)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    var user = await connection.QueryFirstOrDefaultAsync<User>(
                        "SELECT * FROM security.aspnet_Users WHERE LoweredUserName = @LoweredUserName",
                        new { LoweredUserName = userName.ToLower() });

                    if (user == null || user.UserId == Guid.Empty)
                        return (false, Guid.Empty, string.Empty, string.Empty);

                    var membership = await connection.QueryFirstOrDefaultAsync<Membership>(
                        "SELECT * FROM security.aspnet_Membership WHERE UserId = @UserId",
                        new { user.UserId });

                    if (membership == null || !membership.IsApproved)
                        return (false, Guid.Empty, string.Empty, string.Empty);

                    var hashedPassword = HashPassword(password, membership.PasswordSalt ?? string.Empty);
                    if (membership.Password != hashedPassword)
                        return (false, Guid.Empty, string.Empty, string.Empty);

                    var userRole = await connection.QueryFirstOrDefaultAsync<string>(
                        @"SELECT TOP 1 r.RoleName FROM security.aspnet_UsersInRoles ur
                        INNER JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                        WHERE ur.UserId = @UserId
                        -- one role per user; for older data with several roles the least privileged one is used
                        -- (previously no ORDER BY: the login role was unpredictable)
                        ORDER BY CASE r.LoweredRoleName
                            WHEN 'auditor' THEN 1 WHEN 'user' THEN 2 WHEN 'hr' THEN 3 WHEN 'payrollpreparer' THEN 4
                            WHEN 'payrollreviewer' THEN 5 WHEN 'payrollapprover' THEN 6 WHEN 'accountant' THEN 7
                            WHEN 'orgadmin' THEN 8 WHEN 'superadmin' THEN 9 ELSE 0 END, r.RoleName",
                        new { user.UserId });

                    if (string.IsNullOrEmpty(userRole))
                        return (false, Guid.Empty, string.Empty, string.Empty);

                    // Update last activity date
                    await connection.ExecuteAsync(
                        "UPDATE security.aspnet_Users SET LastActivityDate = @LastActivityDate WHERE UserId = @UserId",
                        new { LastActivityDate = DateTime.UtcNow, user.UserId });

                    return (true, user.UserId, userRole, user.UserName);
                }
            }
            catch (Exception ex)
            {
                return (false, Guid.Empty, string.Empty, string.Empty);
            }
        }

        private async Task UpdateLastActivityDateAsync(Guid userId)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                await connection.ExecuteAsync(
                    "UPDATE security.aspnet_Users SET LastActivityDate = @LastActivityDate WHERE UserId = @UserId",
                    new { LastActivityDate = DateTime.UtcNow, UserId = userId });
            }
        }

        private string GenerateRandomPassword()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var random = new Random();
            return new string(Enumerable.Repeat(chars, 8)
                .Select(s => s[random.Next(s.Length)]).ToArray());
        }

        private static string GenerateRandomPassword(int length)
        {
            const string validChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890";
            var passwordBuilder = new StringBuilder();
            using (var rng = new RNGCryptoServiceProvider())
            {
                byte[] randomBytes = new byte[1];
                for (int i = 0; i < length; i++)
                {
                    rng.GetBytes(randomBytes);
                    int randomIndex = randomBytes[0] % validChars.Length;
                    passwordBuilder.Append(validChars[randomIndex]);
                }
            }
            return passwordBuilder.ToString();
        }

        private async Task<bool> AssignRoleToUserAsync(Guid userId, Guid roleId, SqlConnection connection, SqlTransaction transaction = null)
        {
            var userInRole = new UsersInRole
            {
                UserId = userId,
                RoleId = roleId
            };

            var result = await connection.ExecuteAsync(
                "INSERT INTO security.aspnet_UsersInRoles (UserId, RoleId) VALUES (@UserId, @RoleId)",
                userInRole, transaction: transaction);

            return result > 0;
        }

        private async Task<Guid> GetRoleIdByNameAsync(string roleName, Guid applicationId, SqlConnection connection, SqlTransaction transaction = null)
        {
            var role = await connection.QueryFirstOrDefaultAsync<Role>(
                "SELECT * FROM security.aspnet_Roles WHERE RoleName = @RoleName AND ApplicationId = @ApplicationId",
                new { RoleName = roleName, ApplicationId = applicationId },
                transaction: transaction);

            return role?.RoleId ?? Guid.Empty;
        }

        public static (string hashedPassword, string salt, string plainPassword) CreateRandomHashedPassword()
        {
            string password = GenerateRandomPassword(12);
            byte[] saltBytes = new byte[16];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(saltBytes);
            }
            string salt = Convert.ToBase64String(saltBytes);

            using (var sha256 = SHA256.Create())
            {
                var combinedPasswordSalt = password + salt;
                byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(combinedPasswordSalt));
                string hashedPassword = Convert.ToBase64String(hashBytes);

                return (hashedPassword, salt, password);
            }
        }
    }
}