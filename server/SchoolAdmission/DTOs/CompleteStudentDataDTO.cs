using System.ComponentModel.DataAnnotations;

namespace SchoolAdmission.DTOs;

public sealed class CompleteStudentDataDTO
{
    [Required]
    [StringLength(100)]
    public string FullNameEn { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string FullNameAr { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Location { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [StringLength(100)]
    public string? ParentOccupation { get; set; }
}
