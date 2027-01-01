using SchoolAdmission.Security;
using Microsoft.AspNetCore.Mvc;
using SchoolAdmission.DTOs;
using SchoolAdmission.Repos.IRepos;
using SchoolAdmission.Services;
using SchoolAdmission.Data;
using SchoolAdmission.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;

[ApiController]
[Route("api/[controller]")]
public class StudentController : ControllerBase
{
    private readonly IStudentRepo _studentRepo;
    private readonly IWebHostEnvironment _environment;
    private readonly IExamRepo _examRepo;
    private readonly IAuthRepo _authRepo;
    private readonly SchoolAdmissionDbContext _db;
    private readonly AdmissionSettingsService _settingsService;
    private readonly ApplicantSessionService _applicantSession;

    private readonly AccessControl _access;

    public StudentController(IWebHostEnvironment environment, IStudentRepo studentRepo, IExamRepo examRepo, IAuthRepo authRepo, SchoolAdmissionDbContext db, AdmissionSettingsService settingsService, ApplicantSessionService applicantSession,
        AccessControl access)
    {
        _access = access;
        _environment = environment;
        _studentRepo = studentRepo;
        _examRepo = examRepo;
        _authRepo = authRepo;
        _db = db;
        _settingsService = settingsService;
        _applicantSession = applicantSession;
    }

    private bool CanAccessApplicant(string nationalId) =>
        _access.Allows(User, AccessCatalog.EditApplicants) ||
        (_applicantSession.TryRead(Request, out _, out var sessionNationalId) &&
         string.Equals(sessionNationalId, nationalId, StringComparison.Ordinal));

    private bool CanReadApplicant(string nationalId) =>
        User.Identity?.IsAuthenticated == true || CanAccessApplicant(nationalId);

    [AllowAnonymous]
    [EnableRateLimiting("ApplicantVerification")]
    [HttpPost("session")]
    public async Task<IActionResult> CreateApplicantSession([FromBody] ApplicantSessionRequest request)
    {
        // Lookup by StudentCode
        if (!string.IsNullOrWhiteSpace(request.StudentCode) &&
            (string.IsNullOrWhiteSpace(request.NationalId) || request.NationalId.Length != 14))
        {
            var accountByCode = await _studentRepo.getStudentByStudentCodeAsync(request.StudentCode!);
            if (accountByCode == null)
                return Unauthorized("The supplied credentials are invalid.");
            _applicantSession.Issue(Response, accountByCode.Id, accountByCode.NationalId);
            return Ok(new { accountByCode.NationalId, name = accountByCode.FullNameEn });
        }

        // Lookup by NationalId — no access code required
        if (request == null || request.NationalId.Length != 14 || request.NationalId.Any(c => !char.IsDigit(c)))
            return Unauthorized("The supplied credentials are invalid.");

        var account = await _studentRepo.getStudentByNationalIdWithIncludeAsync(request.NationalId);
        if (account == null)
            return Unauthorized("The supplied credentials are invalid.");

        _applicantSession.Issue(Response, account.Id, account.NationalId);
        return Ok(new { account.NationalId, name = account.FullNameEn });
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public IActionResult EndApplicantSession()
    {
        _applicantSession.Revoke(Response);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting("ApplicantVerification")]
    [HttpPost("login")]
    public async Task<IActionResult> StudentLogin([FromBody] StudentLoginDTO dto)
    {
        if (dto == null ||
            dto.NationalId.Length != 14 ||
            dto.NationalId.Any(c => !char.IsDigit(c)) ||
            string.IsNullOrWhiteSpace(dto.StudentCode) ||
            string.IsNullOrWhiteSpace(dto.Email))
        {
            return BadRequest(new { message = "Please provide valid National ID, Student Code, and Email." });
        }

        if (!NationalIdDobHelper.TryExtractAndValidateDateOfBirth(
            dto.NationalId,
            DateOnly.FromDateTime(DateTime.Today),
            out _,
            out var dobError))
        {
            return BadRequest(new { message = dobError });
        }

        try
        {
            var nationalId = dto.NationalId.Trim();
            var studentCode = dto.StudentCode.Trim();
            var email = dto.Email.Trim();

            // Get Applicant role
            var applicantRole = await _db.Roles
                .FirstOrDefaultAsync(role => role.RoleName == "Applicant");
            if (applicantRole == null)
                return StatusCode(500, new { message = "Applicant role is not configured." });

            // Check if student exists with these credentials
            var account = await _db.Accounts
                .Include(a => a.AdmissionProfile)
                .FirstOrDefaultAsync(a =>
                    a.NationalId == nationalId &&
                    a.RoleId == applicantRole.Id);

            // First time registration
            if (account == null)
            {
                // Create new account
                var newAccount = new Account
                {
                    NationalId = nationalId,
                    Email = email,
                    PasswordHash = "N/A", // No password needed for this flow
                    RoleId = applicantRole.Id,
                    FullNameEn = "Student", // Will be updated in complete data page
                    FullNameAr = "طالب",
                    IsActive = true,
                    StatusId = 1, // Default status
                    CreatedAt = DateOnly.FromDateTime(DateTime.Now)
                };

                _db.Accounts.Add(newAccount);
                await _db.SaveChangesAsync();

                // Create admission profile with student code
                var admissionProfile = new AdmissionProfile
                {
                    AccountId = newAccount.Id,
                    StudentCode = studentCode,
                    Created_At = DateOnly.FromDateTime(DateTime.Now)
                };

                _db.AdmissionProfiles.Add(admissionProfile);
                await _db.SaveChangesAsync();

                // Issue session
                _applicantSession.Issue(Response, newAccount.Id, newAccount.NationalId);

                return Ok(new
                {
                    isFirstTime = true,
                    nationalId = newAccount.NationalId,
                    message = "Account created successfully. Please complete your information."
                });
            }

            // Existing account - validate email and student code
            if (!string.Equals(account.Email.Trim(), email, StringComparison.OrdinalIgnoreCase))
            {
                return Unauthorized(new { message = "Invalid credentials." });
            }
            
            if (account.AdmissionProfile == null || 
                string.IsNullOrWhiteSpace(account.AdmissionProfile.StudentCode) ||
                !string.Equals(account.AdmissionProfile.StudentCode.Trim(), studentCode, StringComparison.OrdinalIgnoreCase))
            {
                return Unauthorized(new { message = "Invalid credentials." });
            }

            // Check if student has completed data (has location as indicator)
            var hasCompletedData = !string.IsNullOrWhiteSpace(account.AdmissionProfile.Location);

            // Issue session
            _applicantSession.Issue(Response, account.Id, account.NationalId);

            return Ok(new
            {
                isFirstTime = false,
                hasCompletedData = hasCompletedData,
                nationalId = account.NationalId,
                name = account.FullNameEn,
                message = hasCompletedData ? "Login successful." : "Please complete your information."
            });
        }
        catch (SqlException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                code = "DATABASE_UNAVAILABLE",
                message = "Unable to connect to the database. Please check the database connection and try again."
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "An error occurred while processing your request.", error = ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpPost("complete-data")]
    public async Task<IActionResult> CompleteStudentData([FromBody] CompleteStudentDataDTO dto)
    {
        if (dto == null)
            return BadRequest(new { message = "Invalid data." });

        try
        {
            // Get student from session cookie
            if (!_applicantSession.TryRead(Request, out var accountId, out var nationalId))
                return Unauthorized(new { message = "Please login first." });

            var account = await _db.Accounts
                .Include(a => a.AdmissionProfile)
                .FirstOrDefaultAsync(a => a.Id == accountId);

            if (account == null)
                return NotFound(new { message = "Account not found." });

            // Update account info
            account.FullNameEn = dto.FullNameEn?.Trim() ?? account.FullNameEn;
            account.FullNameAr = dto.FullNameAr?.Trim() ?? account.FullNameAr;
            account.Phone = dto.PhoneNumber?.Trim();

            // Update admission profile
            if (account.AdmissionProfile != null)
            {
                account.AdmissionProfile.Location = dto.Location?.Trim();
                account.AdmissionProfile.PhoneNumber = dto.PhoneNumber?.Trim();
                account.AdmissionProfile.ParentOccupation = dto.ParentOccupation?.Trim();
            }

            await _db.SaveChangesAsync();

            return Ok(new { message = "Your information has been saved successfully." });
        }
        catch (SqlException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                code = "DATABASE_UNAVAILABLE",
                message = "Unable to connect to the database."
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "An error occurred while saving your data.", error = ex.Message });
        }
    }

    private static string[] GetRequiredExamSections(string schoolType)
        => ExamScoring.GetRequiredSections(schoolType);

    private async Task<List<ExamSectionReadiness>> GetExamSectionReadinessAsync(
        string schoolType,
        SchoolAdmission.Models.HubSettings settings)
    {
        var requiredSections = GetRequiredExamSections(schoolType);
        var sectionQuestionCounts = await _db.Sections
            .Where(section => requiredSections.Contains(section.SectionName))
            .Select(section => new
            {
                section.SectionName,
                QuestionCount = section.ExamQuestions.Count
            })
            .ToListAsync();

        var questionCountBySection = sectionQuestionCounts.ToDictionary(
            section => section.SectionName,
            section => section.QuestionCount,
            StringComparer.OrdinalIgnoreCase
        );

        return requiredSections
            .Select(sectionName =>
            {
                questionCountBySection.TryGetValue(sectionName, out var availableQuestions);
                var isReady = settings.RequireFullQuestionSet != 0
                    ? availableQuestions >= settings.QuestionsPerSection
                    : availableQuestions > 0;

                return new ExamSectionReadiness
                {
                    SectionName = sectionName,
                    AvailableQuestions = availableQuestions,
                    RequiredQuestions = settings.RequireFullQuestionSet != 0
                        ? settings.QuestionsPerSection
                        : Math.Min(availableQuestions, settings.QuestionsPerSection),
                    IsReady = isReady
                };
            })
            .ToList();
    }

    private sealed class ExamSectionReadiness
    {
        public string SectionName { get; set; } = "";
        public int AvailableQuestions { get; set; }
        public int RequiredQuestions { get; set; }
        public bool IsReady { get; set; }
    }

    [HttpGet("validate/{nationalId}")]
    public async Task<IActionResult> ValidateNationalId(string nationalId)
    {
        if (!CanReadApplicant(nationalId)) return Unauthorized();
        try
        {
            var account = await _studentRepo.getStudentByNationalIdWithIncludeAsync(nationalId);
            if (account == null)
                return NotFound("Student not found");

            // Check if student already completed info (using the same logic as the profile completion check)
            var hasCompletedInfo = !string.IsNullOrWhiteSpace(account.AdmissionProfile?.PhoneNumber) &&
                                  !string.IsNullOrWhiteSpace(account.AdmissionProfile?.ParentPhoneNumber) &&
                                  !string.IsNullOrWhiteSpace(account.AdmissionProfile?.BuildingNo) &&
                                  !string.IsNullOrWhiteSpace(account.AdmissionProfile?.ParentOccupation);

            return Ok(new
            {
                nationalId = account.NationalId,
                name = account.FullNameEn,
                mathScore = account.AdmissionProfile?.MathScore,
                english = account.AdmissionProfile?.EnglishScore,
                prepScore = account.AdmissionProfile?.ThirdPrepScore,
                ministryPercentage = account.AdmissionProfile?.MinistryExamPercentage,
                dateOfBirth = account.AdmissionProfile?.DateOfBirth,
                hasOnlineTrainingCourses = account.AdmissionProfile?.HasOnlineTrainingCourses,
                hasICDLLicense = account.AdmissionProfile?.HasIcdllicense,
                hasLaptop = account.AdmissionProfile?.HasLaptop,
                hasCompletedInfo = hasCompletedInfo,
                // Include existing data if already completed
                parentOccupation = hasCompletedInfo ? account.AdmissionProfile?.ParentOccupation : null,
                location = hasCompletedInfo ? account.AdmissionProfile?.Location : null,
                city = hasCompletedInfo ? account.AdmissionProfile?.City : null,
                district = hasCompletedInfo ? account.AdmissionProfile?.District : null,
                streetName = hasCompletedInfo ? account.AdmissionProfile?.StreetName : null,
                buildingNo = hasCompletedInfo ? account.AdmissionProfile?.BuildingNo : null,
                phoneNumber = hasCompletedInfo ? account.AdmissionProfile?.PhoneNumber : null,
                parentPhoneNumber = hasCompletedInfo ? account.AdmissionProfile?.ParentPhoneNumber : null,
                email = account.Email,

                previousSchoolType = hasCompletedInfo ? account.AdmissionProfile?.PreviousSchoolType : null,
                studentCode = account.AdmissionProfile?.StudentCode,
                gender = JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "gender"),
                religion = JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "religion"),
                fatherNationalty = JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "fatherNationalty"),
                motherNationalty = JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "motherNationalty"),
                fatherNationality = JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "fatherNationalty") ?? JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "fatherNationality"),
                motherNationality = JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "motherNationalty") ?? JsonMetadataHelper.GetProperty(account.AdmissionProfile?.Metadata, "motherNationality"),
                interviewEvaluations = JsonMetadataHelper.GetInterviewEvaluations(account.AdmissionProfile?.Metadata)
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while validating student"));
        }
    }



    [HttpPost("complete-info")]
    public async Task<IActionResult> CompleteStudentInfo([FromBody] StudentCompleteInfoDTO dto)
    {
        if (dto == null || !CanAccessApplicant(dto.NationalId)) return Unauthorized();
        try
        {
            if(dto == null){
                return BadRequest("Student information is required");
            }
            var student = await _studentRepo.getStudentByNationalIdWithIncludeAsync(dto.NationalId);
            if(student == null){
                return BadRequest("Student not found");
            }
            if (!NationalIdDobHelper.TryExtractAndValidateDateOfBirth(
                dto.NationalId,
                DateOnly.FromDateTime(DateTime.Today),
                out var extractedDob,
                out var dobError))
            {
                return BadRequest(dobError);
            }

            if (student.AdmissionProfile == null)
            {
                return BadRequest("Student admission profile not found.");
            }

            var missingDocuments = new List<string>();
            if (string.IsNullOrWhiteSpace(student.AdmissionProfile.BirthCertificatePath))
                missingDocuments.Add("Birth Certificate");
            if (string.IsNullOrWhiteSpace(student.AdmissionProfile.SuccessReportPath))
                missingDocuments.Add("Success Report");
            if (string.IsNullOrWhiteSpace(student.AdmissionProfile.TuitionFeeReceiptPath))
                missingDocuments.Add("Tuition Fee Receipt");
            if (string.IsNullOrWhiteSpace(student.AdmissionProfile.PreferencesSheetPath))
                missingDocuments.Add("Preferences Sheet");

            if (missingDocuments.Count > 0)
            {
                return BadRequest($"Missing required documents: {string.Join(", ", missingDocuments)}.");
            }
            if (!string.IsNullOrWhiteSpace(dto.Email))
            {
                if (student.Email != dto.Email)
                {
                    var emailExists = await _studentRepo.getStudentByEmailAsync(dto.Email);
                    if (emailExists)
                    {
                        return BadRequest("Email already exists");
                    }
                }
                student.Email = dto.Email;
            }
            student.FullNameEn = dto.StudentNameEn;
            if (!string.IsNullOrWhiteSpace(dto.StudentNameAr))
            {
                student.FullNameAr = dto.StudentNameAr.Trim();
                student.AdmissionProfile.StudentName = dto.StudentNameAr.Trim();
            }
            else
            {
                student.AdmissionProfile.StudentName = dto.StudentNameEn;
            }
            student.AdmissionProfile.DateOfBirth = extractedDob;
            if (dto.MathScore.HasValue)
                student.AdmissionProfile.MathScore = dto.MathScore.Value;
            if (dto.EnglishScore.HasValue)
                student.AdmissionProfile.EnglishScore = dto.EnglishScore.Value;
            if (dto.ThirdPrepScore.HasValue)
                student.AdmissionProfile.ThirdPrepScore = dto.ThirdPrepScore.Value;
            if (dto.MinistryExamPercentage.HasValue)
                student.AdmissionProfile.MinistryExamPercentage = dto.MinistryExamPercentage.Value;
            student.AdmissionProfile.ParentOccupation = dto.ParentOccupation;
            student.AdmissionProfile.Location = dto.Location;
            student.AdmissionProfile.City = dto.City;
            student.AdmissionProfile.District = dto.District;
            student.AdmissionProfile.StreetName = dto.StreetName;
            student.AdmissionProfile.BuildingNo = dto.BuildingNo;
            student.AdmissionProfile.PhoneNumber = dto.PhoneNumber;
            student.AdmissionProfile.ParentPhoneNumber = dto.ParentPhoneNumber;
            student.AdmissionProfile.PreviousSchoolType = dto.PreviousSchoolType;
            student.AdmissionProfile.HasOnlineTrainingCourses = dto.HasOnlineTrainingCourses;
            student.AdmissionProfile.HasIcdllicense = dto.HasICDLLicense;
            student.AdmissionProfile.HasLaptop = dto.HasLaptop;
            // Document paths are server-managed by the upload endpoint. Never
            // accept storage paths from an untrusted client payload.

            if (student.AdmissionProfile != null)
            {
                if (dto.StudentCode != null)
                {
                    student.AdmissionProfile.Metadata = JsonMetadataHelper.MergeProperty(
                        student.AdmissionProfile.Metadata,
                        "studentCode",
                        string.IsNullOrWhiteSpace(dto.StudentCode) ? null : dto.StudentCode.Trim());
                    student.AdmissionProfile.StudentCode = string.IsNullOrWhiteSpace(dto.StudentCode) ? null : dto.StudentCode.Trim();
                }
                if (dto.Gender != null)
                {
                    student.AdmissionProfile.Metadata = JsonMetadataHelper.MergeProperty(
                        student.AdmissionProfile.Metadata, "gender", dto.Gender);
                }
                if (dto.Religion != null)
                {
                    student.AdmissionProfile.Metadata = JsonMetadataHelper.MergeProperty(
                        student.AdmissionProfile.Metadata, "religion", dto.Religion);
                }
                if (dto.FatherNationalty != null)
                {
                    student.AdmissionProfile.Metadata = JsonMetadataHelper.MergeProperty(
                        student.AdmissionProfile.Metadata, "fatherNationalty", dto.FatherNationalty);
                }
                if (dto.MotherNationalty != null)
                {
                    student.AdmissionProfile.Metadata = JsonMetadataHelper.MergeProperty(
                        student.AdmissionProfile.Metadata, "motherNationalty", dto.MotherNationalty);
                }
            }

            _studentRepo.Update(student);
            await _studentRepo.SaveChangesAsync();

            return Ok(ApiResponse.SuccessResult("Student information updated successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while updating student information"));
        }
    }





    [HttpPost("upload-document")]
    public async Task<IActionResult> UploadDocument(IFormFile file, [FromQuery] string nationalId, [FromQuery] string documentType)
    {
        if (!CanAccessApplicant(nationalId)) return Unauthorized();
        try
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file uploaded");

            await _studentRepo.UploadStudentDocumentAsync(nationalId, documentType, file, _environment.ContentRootPath);

            return Ok(ApiResponse.SuccessResult(new
            {
                documentType = documentType
            }, "Document uploaded successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("Error uploading file"));
        }
    }




    [HttpGet("validate-exam/{nationalId}")]
    public async Task<IActionResult> ValidateForExam(string nationalId)
    {
        if (!CanAccessApplicant(nationalId)) return Unauthorized();
        try
        {
            var account = await _studentRepo.getStudentByNationalIdWithIncludeAsync(nationalId);
            if (account == null)
                return NotFound("Student not found");

            // Check if account is an applicant - applicants don't have Login records
            var isApplicant = await _authRepo.IsApplicantAsync(account.Id);
            if (!isApplicant)
                return BadRequest("Only applicants can take exams");

            var hasCompletedExam = await _studentRepo.hasStudentCompletedExamAsync(nationalId);

            if (hasCompletedExam)
            {
                return Ok(new
                {
                    nationalId = account.NationalId,
                    name = account.FullNameEn,
                    examCompleted = true
                });
            }

            if(account.AdmissionProfile.PhoneNumber == null || account.AdmissionProfile.ParentPhoneNumber == null || account.AdmissionProfile.BuildingNo == null || account.AdmissionProfile.ParentOccupation == null){
                return BadRequest(new
                {
                    error = "Profile Incomplete",
                    message = "Please complete your information first before taking the exam."
                });
            }

              

            // Check if student has school type specified
            var schoolType = account.AdmissionProfile?.PreviousSchoolType;
            if (string.IsNullOrEmpty(schoolType))
            {
                return BadRequest(new
                {
                    error = "School Type Not Specified",
                    message = "Please complete your information and specify your school type before taking the exam."
                });
            }

            if (ExamScoring.ResolveMathSection(schoolType) == null)
            {
                return BadRequest(new
                {
                    error = "Invalid School Type",
                    message = "Invalid school type. Please contact administration."
                });
            }

            var settings = await _settingsService.GetForExamValidationAsync(account.Id);
            var examReadiness = await GetExamSectionReadinessAsync(schoolType, settings);
            var unavailableSections = examReadiness.Where(section => !section.IsReady).ToList();
            if (unavailableSections.Any())
            {
                return BadRequest(new
                {
                    error = "Exam Not Ready",
                    message = "The exam is not ready yet. Some required sections do not have enough questions.",
                    questionsPerSection = settings.QuestionsPerSection,
                    requireFullQuestionSet = settings.RequireFullQuestionSet,
                    sections = unavailableSections
                });
            }

            return Ok(new
            {
                nationalId = account.NationalId,
                name = account.FullNameEn,
                examCompleted = false,
                accountId = account.Id,
                schoolType = schoolType,
                questionsPerSection = settings.QuestionsPerSection,
                requireFullQuestionSet = settings.RequireFullQuestionSet,
                examDurationMinutes = settings.ExamDurationMinutes,
                settingsVersion = settings.VersionNumber,
                sections = examReadiness
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while validating student for exam"));
        }
    }

    [HttpGet("portal/{nationalId}")]
    public async Task<IActionResult> GetStudentPortal(string nationalId)
    {
        if (!CanAccessApplicant(nationalId)) return Unauthorized();
        try
        {
            var account = await _studentRepo.getStudentByNationalIdWithIncludeAsync(nationalId);
            if (account == null)
                return NotFound("Student not found");

            var profile = account.AdmissionProfile;
            var hasCompletedInfo = !string.IsNullOrWhiteSpace(profile?.PhoneNumber) &&
                                  !string.IsNullOrWhiteSpace(profile?.ParentPhoneNumber) &&
                                  !string.IsNullOrWhiteSpace(profile?.BuildingNo) &&
                                  !string.IsNullOrWhiteSpace(profile?.ParentOccupation);

            var examResult = await _db.StudentExamResults
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.AccountId == account.Id);

            var examSectionScores = new Dictionary<string, int>
            {
                ["Arabic"] = examResult?.ExamArabicScore ?? 0,
                ["English"] = examResult?.ExamEnglishScore ?? 0,
                ["Math"] = examResult?.ExamMathScore ?? 0,
                ["Software"] = examResult?.ExamSoftwareScore ?? 0
            };
            if (examResult?.ExamIqScore.HasValue == true)
                examSectionScores["IQ"] = examResult.ExamIqScore.Value;

            var hasCompletedExam = await _db.StudentExamAnswers.AnyAsync(a => a.AccountId == account.Id);
            var settings = await _settingsService.GetForStudentAsync(account.Id, examResult);
            var examTotal = AdmissionSettingsService.GetExamTotal(examResult);
            var examMax = AdmissionSettingsService.GetExamMaximum(settings);
            var examPercentage = AdmissionSettingsService.GetExamPercentage(examResult, settings);

            var cohortExamResults = await _db.StudentExamResults
                .AsNoTracking()
                .ToListAsync();
            var cohortExamPercentages = new List<double>();
            foreach (var cohortResult in cohortExamResults)
            {
                var cohortSettings = await _settingsService.GetForStudentAsync(
                    cohortResult.AccountId,
                    cohortResult);
                cohortExamPercentages.Add(AdmissionSettingsService.GetExamPercentage(
                    cohortResult,
                    cohortSettings));
            }

            var cohortAverage = cohortExamPercentages.Any()
                ? Math.Round(cohortExamPercentages.Average() * (double)examMax / 100, 2)
                : 0;

            var percentileRank = hasCompletedExam && cohortExamPercentages.Any()
                ? Math.Round(
                    (double)cohortExamPercentages.Count(score => score <= examPercentage) *
                    100 /
                    cohortExamPercentages.Count,
                    2)
                : 0;

            var interviewScores = await _db.InterviewScores
                .AsNoTracking()
                .Where(i => i.AccountId == account.Id)
                .Select(i => i.Score)
                .ToListAsync();

            var interviewCount = interviewScores.Count;
            var interviewMaxCount = 3;
            var interviewAverage = interviewCount > 0
                ? Math.Round(interviewScores.Average(), 2)
                : 0;

            var missingFields = new List<string>();
            if (string.IsNullOrWhiteSpace(profile?.ParentOccupation)) missingFields.Add("Parent Occupation");
            if (string.IsNullOrWhiteSpace(profile?.Location)) missingFields.Add("Address");
            if (string.IsNullOrWhiteSpace(profile?.City)) missingFields.Add("City");
            if (string.IsNullOrWhiteSpace(profile?.District)) missingFields.Add("District");
            if (string.IsNullOrWhiteSpace(profile?.StreetName)) missingFields.Add("Street");
            if (string.IsNullOrWhiteSpace(profile?.BuildingNo)) missingFields.Add("Building Number");
            if (string.IsNullOrWhiteSpace(profile?.PhoneNumber)) missingFields.Add("Student Phone");
            if (string.IsNullOrWhiteSpace(profile?.ParentPhoneNumber)) missingFields.Add("Parent Phone");
            if (string.IsNullOrWhiteSpace(profile?.PreviousSchoolType)) missingFields.Add("School Type");

            var documents = new[]
            {
                new { key = "birthCertificate", label = "Birth Certificate", uploaded = !string.IsNullOrWhiteSpace(profile?.BirthCertificatePath) },
                new { key = "successReport", label = "Success Report", uploaded = !string.IsNullOrWhiteSpace(profile?.SuccessReportPath) },
                new { key = "tuitionFeeReceipt", label = "Tuition Fee Receipt", uploaded = !string.IsNullOrWhiteSpace(profile?.TuitionFeeReceiptPath) },
                new { key = "preferencesSheet", label = "Preferences Sheet", uploaded = !string.IsNullOrWhiteSpace(profile?.PreferencesSheetPath) }
            };

            var uploadedDocumentCount = documents.Count(d => d.uploaded);
            var statusText = MapStatus((long)(profile?.StatusId ?? account.StatusId));
            var nextAction = DetermineNextAction(hasCompletedInfo, hasCompletedExam, interviewCount, statusText);

            return Ok(new
            {
                student = new
                {
                    id = account.Id,
                    fullName = account.FullNameEn,
                    nationalId = account.NationalId,
                    email = account.Email,
                    createdAt = account.CreatedAt,
                    status = new
                    {
                        id = (long)(profile?.StatusId ?? account.StatusId),
                        text = statusText
                    }
                },
                stageProgress = new
                {
                    registered = true,
                    profileCompleted = hasCompletedInfo,
                    examCompleted = hasCompletedExam,
                    interviewsCompletedCount = interviewCount,
                    interviewsExpectedCount = interviewMaxCount,
                    finalDecisionPublished = statusText == "Accepted" || statusText == "Rejected" || statusText == "Waitlisted"
                },
                profile = new
                {
                    isCompleted = hasCompletedInfo,
                    missingFields,
                    schoolType = profile?.PreviousSchoolType,
                    parentOccupation = profile?.ParentOccupation,
                    location = profile?.Location,
                    city = profile?.City,
                    district = profile?.District,
                    streetName = profile?.StreetName,
                    buildingNo = profile?.BuildingNo,
                    studentPhone = profile?.PhoneNumber,
                    parentPhone = profile?.ParentPhoneNumber,
                    hasLaptop = profile?.HasLaptop ?? false,
                    hasOnlineTrainingCourses = profile?.HasOnlineTrainingCourses ?? false,
                    hasICDLLicense = profile?.HasIcdllicense ?? false
                },
                documents = new
                {
                    uploadedCount = uploadedDocumentCount,
                    totalCount = documents.Length,
                    items = documents
                },
                exam = new
                {
                    isCompleted = hasCompletedExam,
                    total = examTotal,
                    max = examMax,
                    percentage = examPercentage,
                    sections = examSectionScores,
                    benchmark = new
                    {
                        cohortAverageTotal = cohortAverage,
                        percentileRank = percentileRank
                    }
                },
                interviews = new
                {
                    count = interviewCount,
                    expected = interviewMaxCount,
                    average = interviewAverage
                },
                insights = new
                {
                    nextAction = nextAction
                }
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while loading student portal data"));
        }
    }

    private static string MapStatus(long statusId)
    {
        // Status IDs match the shared Status table (BusinessEntity = 'AdmissionProfile'):
        //   4 = Pending, 6 = Rejected, 7 = Approved
        return statusId switch
        {
            (long)AdmissionStatus.Approved => "Approved",
            (long)AdmissionStatus.Rejected => "Rejected",
            _ => "Pending"
        };
    }

    private static string DetermineNextAction(bool hasCompletedInfo, bool hasCompletedExam, int interviewCount, string statusText)
    {
        if (!hasCompletedInfo)
            return "Complete your profile details to unlock exam access.";

        if (!hasCompletedExam)
            return "Proceed to exam verification and complete the admission exam.";

        if (statusText == "Approved" || statusText == "Rejected")
            return $"Your final decision is published: {statusText}.";

        if (interviewCount < 3)
            return "Wait for interview scheduling. Keep your contact channels active.";

        return "Your interviews are completed. Await final board decision.";
    }


}
