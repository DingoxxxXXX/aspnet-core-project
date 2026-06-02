using Microsoft.AspNetCore.Identity;

namespace Автосалон.Services
{
    public static class PasswordHelper
    {
        private static readonly PasswordHasher<object> _hasher = new PasswordHasher<object>();

        public static string HashPassword(string password)
        {
            return _hasher.HashPassword(null, password);
        }

        public static bool VerifyPassword(string hash, string password)
        {
            var result = _hasher.VerifyHashedPassword(null, hash, password);
            return result != PasswordVerificationResult.Failed;
        }
    }
}