using SchoolAdmission.DTOs;
using SchoolAdmission.Models;

namespace SchoolAdmission.Repos.IRepos;
public interface IStudentRepo : IGenericRepo<Account> {

    Task<Account?> getStudentByNationalIdWithIncludeAsync(string nationalId);
    Task<Account?> getStudentByStudentCodeAsync(string studentCode);
    Task<bool> getStudentByEmailAsync(string email);
    Task<bool> hasStudentCompletedExamAsync(string nationalId);
    Task UploadStudentDocumentAsync(string nationalId, string documentType, IFormFile file, string contentRootPath);
    Task<bool> studentExistsAsync(string nationalId);
    Task<long> getStudentRoleIdAsync(string roleName);
    Task<IEnumerable<object>> getAllStudentsAsync();
    Task<IEnumerable<object>> searchStudentsByNameAsync(string query);



}

