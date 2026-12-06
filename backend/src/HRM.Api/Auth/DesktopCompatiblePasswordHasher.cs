using HRM.Next.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace HRM.Next.Api.Auth;

public sealed class DesktopCompatiblePasswordHasher : PasswordHasher<HrmUser>
{
    public override PasswordVerificationResult VerifyHashedPassword(HrmUser user, string hashedPassword, string providedPassword)
    {
        if (hashedPassword.Length == 60 && (hashedPassword.StartsWith("$2a$") ||
            hashedPassword.StartsWith("$2b$") || hashedPassword.StartsWith("$2y$")))
            return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.Success : PasswordVerificationResult.Failed;
        return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}
