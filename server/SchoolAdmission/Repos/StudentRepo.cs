using SchoolAdmission.Repos.IRepos;
using SchoolAdmission.Models;
using SchoolAdmission.Data;
using Microsoft.EntityFrameworkCore;
using SchoolAdmission.DTOs;
namespace SchoolAdmission.Repos;

public class StudentRepo : GenericRepo<Account>, IStudentRepo {
    public StudentRepo(SchoolAdmissionDbContext db) : base(db)
    {
    }
    public async Task<Account?> getStudentByNationalIdWithIncludeAsync(string nationalId)
    {
        return await db.Accounts
            .Include(a => a.Role)
            .Include(a => a.AdmissionProfile)
            .FirstOrDefaultAsync(a =>
                a.NationalId == nationalId &&
                a.Role.RoleName == "Applicant");
    }

    public async Task<IEnumerable<object>> getAllStudentsAsync(){
        // Get applicant role ID
        var applicantRole = await db.Roles
            .FirstOrDefaultAsync(r => r.RoleName == "Applicant" && r.BusinessEntity == "Admission");
        
        if (applicantRole == null)
            return new List<object>();

        var students = await db.Accounts
            .Where(a => a.RoleId == applicantRole.Id && a.IsActive == true)
            .Select(a => new
            {
                id = a.Id,
                fullName = a.FullNameAr,
                nationalId = a.NationalId
            })
            .ToListAsync();
        return students;
    }

    public async Task<IEnumerable<object>> searchStudentsByNameAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new List<object>();

        var applicantRole = await db.Roles
            .FirstOrDefaultAsync(r => r.RoleName == "Applicant" && r.BusinessEntity == "Admission");

        if (applicantRole == null)
            return new List<object>();

        var nameTrimmed = query.Trim();

        var students = await db.Accounts
            .Where(a => a.RoleId == applicantRole.Id 
                     && a.IsActive == true 
                     && (a.FullNameAr.Contains(nameTrimmed) || a.FullNameEn.Contains(nameTrimmed)))
            .Take(20)
            .Select(a => new
            {
                id = a.Id,
                fullName = !string.IsNullOrEmpty(a.FullNameAr) ? a.FullNameAr : a.FullNameEn,
                nationalId = a.NationalId
            })
            .ToListAsync();

        return students;
    }

    public async Task<bool> getStudentByEmailAsync(string email){
        var student = await db.Accounts
        .FirstOrDefaultAsync(a => a.Email == email);
        return student != null;

    }

    public async Task<bool> hasStudentCompletedExamAsync(string nationalId){
        var student = await db.Accounts
            .Include(a => a.StudentExamResult)
            .FirstOrDefaultAsync(a =>
                a.NationalId == nationalId &&
                a.Role.RoleName == "Applicant");
        return student?.StudentExamResult != null;
    }
    
    public async Task<bool> studentExistsAsync(string nationalId){
        // NationalId is unique across Account, regardless of the account role.
        return await db.Accounts.AnyAsync(a => a.NationalId == nationalId);
    }

    public async Task<long> getStudentRoleIdAsync(string roleName){
        var student = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == roleName && r.BusinessEntity == "Admission");

        return student?.Id ?? -1;
    }












    public async Task<Account?> getStudentByStudentCodeAsync(string studentCode)
    {
        if (string.IsNullOrWhiteSpace(studentCode))
            return null;

        var trimmed = studentCode.Trim();
        return await db.Accounts
            .Include(a => a.Role)
            .Include(a => a.AdmissionProfile)
            .FirstOrDefaultAsync(a =>
                a.Role.RoleName == "Applicant" &&
                a.AdmissionProfile != null &&
                a.AdmissionProfile.StudentCode == trimmed);
    }

    public async Task UploadStudentDocumentAsync(string nationalId, string documentType, IFormFile file, string contentRootPath){
        var student = await getStudentByNationalIdWithIncludeAsync(nationalId);
        if(student == null)
            throw new InvalidOperationException("Student not found");

        if (string.IsNullOrWhiteSpace(documentType) || !new[]
            {
                "birthcertificate", "successreport", "tuitionfeereceipt", "preferencessheet"
            }.Contains(documentType.Trim().ToLowerInvariant()))
            throw new ArgumentException("Invalid document type");

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".pdf" };
        var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(fileExtension))
            throw new ArgumentException("Invalid file type. Only JPG, PNG, and PDF files are allowed.");

        if (file.Length > 10 * 1024 * 1024)
            throw new ArgumentException("File size too large. Maximum size is 10MB.");

        if (file.Length < 4)
            throw new ArgumentException("The uploaded file is invalid.");

        await using (var signatureStream = file.OpenReadStream())
        {
            var signature = new byte[8];
            var bytesRead = await signatureStream.ReadAsync(signature.AsMemory(0, signature.Length));
            var valid = fileExtension switch
            {
                ".pdf" => bytesRead >= 5 && signature.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
                ".png" => bytesRead >= 8 && signature.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                ".jpg" or ".jpeg" => bytesRead >= 3 && signature[0] == 0xFF && signature[1] == 0xD8 && signature[2] == 0xFF,
                _ => false
            };
            if (!valid)
                throw new ArgumentException("The file contents do not match the permitted file type.");
        }

        // Sensitive identity documents are stored outside wwwroot and are not
        // directly addressable over HTTP.
        var uploadsPath = Path.Combine(contentRootPath, "App_Data", "uploads", "documents");
        if (!Directory.Exists(uploadsPath))
            Directory.CreateDirectory(uploadsPath);

        // Save file
        var fileName = $"{Guid.NewGuid():N}{fileExtension}";
        var filePath = Path.Combine(uploadsPath, fileName);

        using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        // Update admission profile record
        var storageKey = $"documents/{fileName}";
        UpdateAdmissionProfileDocumentPath(student.AdmissionProfile, documentType, storageKey);

        await SaveChangesAsync();

    }

     private void UpdateAdmissionProfileDocumentPath(AdmissionProfile admissionProfile, string documentType, string path)
    {
        switch (documentType.ToLower())
        {
            case "birthcertificate":
                admissionProfile.BirthCertificatePath = path;
                break;
            case "successreport":
                admissionProfile.SuccessReportPath = path;
                break;
            case "tuitionfeereceipt":
                admissionProfile.TuitionFeeReceiptPath = path;
                break;
            case "preferencessheet":
                admissionProfile.PreferencesSheetPath = path;
                break;
            default:
                throw new ArgumentException("Invalid document type");
        }
    }

}
