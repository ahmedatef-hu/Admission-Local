using System.Security.Claims;

namespace SchoolAdmission.Security;

/// <summary>
/// What AdminHub can grant or take away per role in Admission. AdminHub keeps the same list in
/// Authorization/ManagedSystemCatalog.cs, so change both together. A permission goes only to roles whose
/// workspace has the page for it.
/// </summary>
public static class AccessCatalog
{
    public const string KeyPrefix = "Admission.Access.";

    public const string ViewApplicants = "Applicants.View";
    public const string RegisterApplicants = "Applicants.Register";
    public const string EditApplicants = "Applicants.Edit";
    public const string DecideApplicants = "Applicants.Decide";
    public const string ExportApplicants = "Applicants.Export";
    public const string ScoreReport = "Applicants.Report";
    public const string ScoreInterviews = "Interviews.Score";
    public const string ExtendExams = "Exams.Extend";
    public const string ManageQuestions = "Exams.Questions";
    public const string ManageSettings = "Settings.Manage";
    public const string CreateStaff = "Accounts.Create";

    private const string Super = "SuperAdmin", Reception = "ReceptionCoordinator", Interviewer = "Interviewer",
        Board = "Board", Affairs = "StudentAffair";

    public static readonly IReadOnlyList<string> Roles = [Super, Reception, Interviewer, Board, Affairs];

    public static readonly IReadOnlyList<PermissionDefinition> All =
    [
        new(ViewApplicants, "Applicants", "See the applicants on the dashboard", [Super, Board, Interviewer]),
        new(RegisterApplicants, "Applicants", "Register applicants and reset their access codes", [Super, Reception]),
        new(EditApplicants, "Applicants", "Search and edit applicants' details", [Super, Affairs]),
        new(DecideApplicants, "Applicants", "Accept, reject or change an applicant's status", [Super]),
        new(ExportApplicants, "Applicants", "Export applicants to Excel", [Super, Board]),
        new(ScoreReport, "Applicants", "Print an applicant's score report", [Super]),
        new(ScoreInterviews, "Interviews and exams", "Enter interview scores", [Super, Interviewer]),
        new(ExtendExams, "Interviews and exams", "Give an applicant more exam time", [Super, Reception]),
        new(ManageQuestions, "Interviews and exams", "Upload exam questions", [Super]),
        new(ManageSettings, "Administration", "Change the admission settings", [Super]),
        new(CreateStaff, "Administration", "Create staff accounts", [Super],
            "Includes creating other Super Admins, so it leads to full access."),
    ];

    /// <summary>Admission matches role names exactly.</summary>
    public static string? NormalizeRole(string role) => Roles.FirstOrDefault(r => r == role.Trim());

    public static IEnumerable<string> RolesFrom(ClaimsPrincipal user) => user.FindAll(ClaimTypes.Role).Select(c => c.Value);
}
