using SchoolAdmission.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using SchoolAdmission.DTOs;
using SchoolAdmission.Services;
using SchoolAdmission.Repos.IRepos;
using SchoolAdmission.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Cryptography;

[ApiController]
[Route("api/reception-coordinator")]
[Authorize(Policy = AccessCatalog.RegisterApplicants)]
public class ReceptionCoordinatorController : ControllerBase
{
    private readonly IStudentRepo _studentRepo;
    private readonly IGenericRepo<AdmissionProfile> _admissionProfileRepo;

    public ReceptionCoordinatorController(IStudentRepo studentRepo, IGenericRepo<AdmissionProfile> admissionProfileRepo)
    {
        _studentRepo = studentRepo;
        _admissionProfileRepo = admissionProfileRepo;
    }

    private static string CreateApplicantAccessCode() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(6));

    [HttpPost("register-student")]
    public async Task<IActionResult> RegisterStudent([FromBody] StudentRegisterDTO dto)
    {
        try
        {
            var nationalId = dto.NationalId?.Trim() ?? string.Empty;
            if (nationalId.Length != 14 || !nationalId.All(char.IsDigit))
            {
                return BadRequest("National ID must be 14 digits.");
            }

            if (!NationalIdDobHelper.TryExtractAndValidateDateOfBirth(
                nationalId,
                DateOnly.FromDateTime(DateTime.Today),
                out var extractedDob,
                out var dobError))
            {
                return BadRequest(dobError);
            }

            if (!string.IsNullOrWhiteSpace(dto.DateOfBirth))
            {
                if (!DateOnly.TryParseExact(
                        dto.DateOfBirth.Trim(),
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var submittedDob) ||
                    submittedDob != extractedDob)
                {
                    return BadRequest("Date of Birth must match the Date of Birth extracted from the National ID.");
                }
            }

            var studentExists = await _studentRepo.studentExistsAsync(nationalId);
            if (studentExists)
            {
                return BadRequest("Student with this National ID already exists.");
            }
            if (dto.StudentNameAr.Length < 3)
            {
                return BadRequest("Arabic student name must be at least 3 characters.");
            }
            if (dto.StudentNameAr.Length > 100)
            {
                return BadRequest("Arabic student name must be less than 100 characters.");
            }
            if (dto.IsAcceptanceLetterReceived && dto.MinistryExamPercentage == 0)
            {
                return BadRequest("Ministry exam percentage is required when acceptance letter is received.");
            }

            if (dto.MinistryExamPercentage < 0 || dto.MinistryExamPercentage > 100)
            {
                return BadRequest("Ministry exam percentage must be between 0 and 100.");
            }

            if (string.IsNullOrWhiteSpace(dto.StudentCode))
            {
                return BadRequest("Student Code is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.UnifiedMinistryEmail))
            {
                return BadRequest("Unified Ministry Email is required.");
            }

            // Verify no other account already holds this email
            var emailTaken = await _studentRepo.getStudentByEmailAsync(dto.UnifiedMinistryEmail.Trim());
            if (emailTaken)
            {
                return BadRequest("An account with this email already exists.");
            }


            var roleId = await _studentRepo.getStudentRoleIdAsync("Applicant");
            if (roleId == -1)
            {
                return BadRequest("Student role not found.");
            }
            var newStudent = new Account
            {
                NationalId = nationalId,
                Email = dto.UnifiedMinistryEmail.Trim(),
                FullNameEn = dto.StudentNameAr,
                FullNameAr = dto.StudentNameAr,
                RoleId = roleId,
                IsActive = true,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            };
            await _studentRepo.AddAsync(newStudent);
            await _studentRepo.SaveChangesAsync();

            var applicantAccessCode = CreateApplicantAccessCode();
            var admissionProfile = new AdmissionProfile
            {
                AccountId = newStudent.Id,
                DateOfBirth = extractedDob,
                MathScore = dto.MathScore,
                EnglishScore = dto.EnglishScore,
                ThirdPrepScore = dto.FinalYearScore,
                IsAcceptanceLetterReceived = dto.IsAcceptanceLetterReceived,
                MinistryExamPercentage = dto.MinistryExamPercentage,
                StatusId = (long)AdmissionStatus.Pending, // ID 4 = Pending in Status table (BusinessEntity='AdmissionProfile')
                StudentCode = string.IsNullOrWhiteSpace(dto.StudentCode) ? null : dto.StudentCode.Trim(),
                Metadata = JsonMetadataHelper.MergeProperty(
                    JsonMetadataHelper.MergeProperty(
                        null,
                        "applicantAccessCodeHash",
                        BCrypt.Net.BCrypt.HashPassword(applicantAccessCode)),
                    "studentCode",
                    string.IsNullOrWhiteSpace(dto.StudentCode) ? null : dto.StudentCode.Trim())
            };
            await _admissionProfileRepo.AddAsync(admissionProfile);
            await _admissionProfileRepo.SaveChangesAsync();



            return Ok(ApiResponse.SuccessResult(new
            {
                accountId = newStudent.Id,
                email = newStudent.Email,
                studentName = dto.StudentNameAr,
                studentNameAr = dto.StudentNameAr,
                dateOfBirth = extractedDob.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                isAcceptanceLetterReceived = dto.IsAcceptanceLetterReceived,
                ministryExamPercentage = dto.MinistryExamPercentage,
                applicationAccessCode = applicantAccessCode
            }, "Student registered successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sqlException && (sqlException.Number == 2601 || sqlException.Number == 2627))
        {
            return Conflict("A student or account with this National ID already exists.");
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while registering student"));
        }
    }

    [HttpPost("student/{nationalId}/reset-access-code")]
    public async Task<IActionResult> ResetApplicantAccessCode(string nationalId)
    {
        var student = await _studentRepo.getStudentByNationalIdWithIncludeAsync(nationalId);
        if (student?.AdmissionProfile == null)
            return NotFound("Student not found.");

        var applicantAccessCode = CreateApplicantAccessCode();
        student.AdmissionProfile.Metadata = JsonMetadataHelper.MergeProperty(
            student.AdmissionProfile.Metadata,
            "applicantAccessCodeHash",
            BCrypt.Net.BCrypt.HashPassword(applicantAccessCode));
        _studentRepo.Update(student);
        await _studentRepo.SaveChangesAsync();

        return Ok(new
        {
            applicationAccessCode = applicantAccessCode,
            message = "A new one-time-displayed applicant access code was generated."
        });
    }

    [HttpGet("students")]
    public async Task<IActionResult> GetStudents()
    {
        // i should have gim him less data rather than giving him the whole record of account
        try
        {
            var students = await _studentRepo.getAllStudentsAsync();

            return Ok(students);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while retrieving students"));
        }
    }
}
