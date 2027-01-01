using Microsoft.AspNetCore.DataProtection;

namespace SchoolAdmission.Services;

public sealed class ApplicantSessionService
{
    private const string ProductionCookieName = "__Host-AdmissionApplicantSession";
    private const string DevelopmentCookieName = "AdmissionApplicantSession";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private readonly IDataProtector _protector;
    private readonly IWebHostEnvironment _environment;

    public ApplicantSessionService(IDataProtectionProvider provider, IWebHostEnvironment environment)
    {
        _protector = provider.CreateProtector("SchoolAdmission.ApplicantSession.v1");
        _environment = environment;
    }

    private string CookieName => _environment.IsDevelopment()
        ? DevelopmentCookieName
        : ProductionCookieName;

    public void Issue(HttpResponse response, long accountId, string nationalId)
    {
        var expiresAt = DateTimeOffset.UtcNow.Add(Lifetime);
        var protectedValue = _protector.Protect($"{accountId}|{nationalId}|{expiresAt.ToUnixTimeSeconds()}");
        response.Cookies.Append(CookieName, protectedValue, new CookieOptions
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment(),
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expiresAt,
            IsEssential = true
        });
    }

    public bool TryRead(HttpRequest request, out long accountId, out string nationalId)
    {
        accountId = 0;
        nationalId = string.Empty;
        if (!request.Cookies.TryGetValue(CookieName, out var value) || string.IsNullOrWhiteSpace(value))
            return false;

        try
        {
            var parts = _protector.Unprotect(value).Split('|');
            return parts.Length == 3 &&
                   long.TryParse(parts[0], out accountId) &&
                   !string.IsNullOrWhiteSpace(nationalId = parts[1]) &&
                   long.TryParse(parts[2], out var expiresAt) &&
                   DateTimeOffset.UtcNow.ToUnixTimeSeconds() <= expiresAt;
        }
        catch
        {
            return false;
        }
    }

    public void Revoke(HttpResponse response) => response.Cookies.Delete(CookieName, new CookieOptions
    {
        Secure = !_environment.IsDevelopment(),
        SameSite = SameSiteMode.Strict,
        Path = "/"
    });
}
