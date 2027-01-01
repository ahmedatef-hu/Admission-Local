using System.Security.Claims;
using SchoolAdmission.Security;

namespace SchoolAdmission.Tests;

internal static class AccessControlTestUser
{
    /// <summary>A signed-in user as this system's sign-in builds them.</summary>
    public static ClaimsPrincipal WithRole(string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));
}
