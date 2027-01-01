using System;
using System.ComponentModel.DataAnnotations;

namespace SchoolAdmission.DTOs
{
    public class StudentRegisterDTO
    {
        [Required]
        public string StudentNameAr { get; set; }
        
        [Required]
        public string NationalId { get; set; }
        
        [Required]
        public decimal MathScore { get; set; }
        
        [Required]
        public decimal EnglishScore { get; set; }
        
        [Required]
        public decimal FinalYearScore { get; set; }
        
        [Required]
        public bool IsAcceptanceLetterReceived { get; set; }
        
        public decimal MinistryExamPercentage { get; set; }
        
        public string? DateOfBirth { get; set; }

        [Required]
        [MaxLength(20)]
        public string StudentCode { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(100)]
        public string UnifiedMinistryEmail { get; set; }

        public string GetValidatedStudentCode() =>
            string.IsNullOrWhiteSpace(StudentCode) ? throw new InvalidOperationException("Student Code is required.") : StudentCode.Trim();
    }
} 