// ERP.Common/Models/UserSession.cs
using System;

namespace ERP.Common.Models
{
    public class UserSession2
    {
        public Guid SessionId { get; set; }
        public Guid UserId { get; set; }
        public string Token { get; set; }
        public string RefreshToken { get; set; }
        public DateTime ExpiryDate { get; set; }
        public DateTime? RefreshTokenExpiry { get; set; }
        public string IPAddress { get; set; }
        public string UserAgent { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? LastActivityDate { get; set; }
    }
}