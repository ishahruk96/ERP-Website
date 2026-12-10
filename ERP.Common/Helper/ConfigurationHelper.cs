// ERP.Common/Helpers/ConfigurationHelper.cs
using ERP.Common.Models;
using System;
using System.Configuration;

namespace ERP.Common.Helpers
{
    public static class ConfigurationHelper
    {
        public static JwtSettings GetJwtSettings()
        {
            return new JwtSettings
            {
                Secret = ConfigurationManager.AppSettings["JwtSecret"] ?? "DefaultSecretKey123456789012345678901234567890",
                Issuer = ConfigurationManager.AppSettings["JwtIssuer"] ?? "ERP_System",
                Audience = ConfigurationManager.AppSettings["JwtAudience"] ?? "ERP_API_Users",
                AccessTokenExpirationMinutes = int.TryParse(ConfigurationManager.AppSettings["JwtAccessTokenExpirationMinutes"], out int at) ? at : 60,
                RefreshTokenExpirationDays = int.TryParse(ConfigurationManager.AppSettings["JwtRefreshTokenExpirationDays"], out int rt) ? rt : 7
            };
        }
    }
}