using System.ComponentModel.DataAnnotations;

namespace SchoolAdmission.DTOs;

public sealed class StudentLoginDTO
{
    private string _nationalId = string.Empty;
    private string _studentCode = string.Empty;
    private string _email = string.Empty;

    [Required]
    [StringLength(14, MinimumLength = 14)]
    public string NationalId
    {
        get => _nationalId;
        set => _nationalId = value?.Trim() ?? string.Empty;
    }

    [Required]
    [StringLength(20)]
    public string StudentCode
    {
        get => _studentCode;
        set => _studentCode = value?.Trim() ?? string.Empty;
    }

    [Required]
    [EmailAddress]
    [StringLength(100)]
    public string Email
    {
        get => _email;
        set => _email = value?.Trim() ?? string.Empty;
    }
}
