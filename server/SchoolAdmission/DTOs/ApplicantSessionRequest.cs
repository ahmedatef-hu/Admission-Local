namespace SchoolAdmission.DTOs;

public sealed class ApplicantSessionRequest
{
    public string NationalId { get; set; } = string.Empty;
    public string AccessCode { get; set; } = string.Empty;
    public string? StudentCode { get; set; }
}
