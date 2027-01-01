namespace SchoolAdmission.Services;

public static class SecurityConstants
{
    public const string StaffSessionCookie = "__Host-AdmissionStaffSession";
    public const string DevelopmentStaffSessionCookie = "AdmissionStaffSession";

    public static string GetStaffSessionCookieName(IWebHostEnvironment environment) =>
        environment.IsDevelopment()
            ? DevelopmentStaffSessionCookie
            : StaffSessionCookie;
}
