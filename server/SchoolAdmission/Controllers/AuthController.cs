using SchoolAdmission.Security;
using Microsoft.AspNetCore.Mvc;
using SchoolAdmission.DTOs;
using SchoolAdmission.Services;
using SchoolAdmission.Repos.IRepos;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthRepo _authRepo;
    private readonly IWebHostEnvironment _environment;
    public AuthController(IAuthRepo authRepo, IWebHostEnvironment environment)
    {
        _authRepo = authRepo;
        _environment = environment;
    }

    //new login 
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> StaffLogin(
    [FromBody] AdminLoginDTO credentials)
    {
        try
        {
            if (credentials == null ||
                string.IsNullOrWhiteSpace(credentials.Email) ||
                string.IsNullOrWhiteSpace(credentials.Password))
            {
                return BadRequest("Email and password are required");
            }

            var login = await _authRepo.isValidLoginWithInclude(
                credentials.Email,
                credentials.Password);

            if (login?.Account == null)
            {
                return BadRequest("Invalid email or password");
            }

            var roleName =
                await _authRepo.GetEffectiveRoleNameForLoginAsync(
                    login.Account.Id);

            var allowedRoles = new[]
            {
            "SuperAdmin",
            "ReceptionCoordinator",
            "Interviewer",
            "Board",
            "StudentAffair"
        };

            if (roleName == null || !allowedRoles.Contains(roleName))
            {
                return BadRequest("Invalid account type");
            }

            var token = await _authRepo.GenerateJwtTokenAsync(
                login.Account);

            return Ok(new
            {
                token,
                role = roleName
            });
        }
        catch (Exception)
        {
            return StatusCode(
                500,
                ApiResponse.ErrorResult("An error occurred during login"));
        }
    }

    [HttpPost("sso/exchange")]
    [Authorize]
    public IActionResult ExchangeSsoToken()
    {
        var authorization = Request.Headers.Authorization.ToString();
        const string bearerPrefix = "Bearer ";
        if (!authorization.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
            return Unauthorized("A CAS bearer token is required for session exchange.");

        var token = authorization[bearerPrefix.Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
            return Unauthorized("A CAS bearer token is required for session exchange.");

        var expirationClaim = User.FindFirst("exp")?.Value;
        var expiresAt = long.TryParse(expirationClaim, out var expirationSeconds)
            ? DateTimeOffset.FromUnixTimeSeconds(expirationSeconds)
            : DateTimeOffset.UtcNow.AddHours(1);

        Response.Cookies.Append(
            SecurityConstants.GetStaffSessionCookieName(_environment),
            token,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !_environment.IsDevelopment(),
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Expires = expiresAt,
                IsEssential = true
            });

        return Ok(BuildStaffSession());
    }

    [HttpGet("session")]
    [Authorize]
    public IActionResult GetSession() => Ok(BuildStaffSession());

    [HttpPost("logout")]
    [AllowAnonymous]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(
            SecurityConstants.GetStaffSessionCookieName(_environment),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !_environment.IsDevelopment(),
                SameSite = SameSiteMode.Strict,
                Path = "/"
            });
        return NoContent();
    }

    private object BuildStaffSession()
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value
            ?? User.FindFirst("role")?.Value
            ?? string.Empty;
        var name = User.FindFirst(ClaimTypes.Name)?.Value
            ?? User.FindFirst("FullNameEn")?.Value
            ?? User.FindFirst("name")?.Value
            ?? string.Empty;
        var email = User.FindFirst(ClaimTypes.Email)?.Value
            ?? User.FindFirst("Email")?.Value
            ?? User.FindFirst("email")?.Value
            ?? string.Empty;
        var userId = User.FindFirst("AccountId")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? string.Empty;
        var expiresAt = User.FindFirst("exp")?.Value;

        return new { role, name, email, userId, expiresAt };
    }











    //[HttpPost("reception-coordinator/login")]
    //public async Task<IActionResult> ReceptionCoordinatorLogin([FromBody] ReceptionCoordinatorLoginDTO coordinator)
    //{
    //    try
    //    {
    //        if (string.IsNullOrEmpty(coordinator.Email) || string.IsNullOrEmpty(coordinator.Password))
    //            return BadRequest("Email and password are required");

    //        var isValidLogin = await _authRepo
    //        .isValidLoginWithInclude(coordinator.Email, coordinator.Password);

    //        if (isValidLogin == null)
    //        {
    //            return BadRequest("Invalid email or password");
    //        }

    //        var roleName = await _authRepo.GetEffectiveRoleNameForLoginAsync(isValidLogin.Account.Id);

    //        if (roleName != "ReceptionCoordinator")
    //        {
    //            return BadRequest("Invalid account type");
    //        }

    //        var token = await _authRepo.GenerateJwtTokenAsync(isValidLogin.Account);
    //        return Ok(new { token, role = roleName });
    //    }
    //    catch (Exception ex)
    //    {
    //        return StatusCode(500, ApiResponse.ErrorResult("An error occurred during login", ex.Message));
    //    }
    //}


    //[HttpPost("admin/login")]
    //public async Task<IActionResult> AdminLogin([FromBody] AdminLoginDTO admin)
    //{
    //    try
    //    {
    //        if (string.IsNullOrEmpty(admin.Email) || string.IsNullOrEmpty(admin.Password))
    //            return BadRequest("Email and password are required");

    //        // check for email, password
    //        var isValidLogin = await _authRepo
    //        .isValidLoginWithInclude(admin.Email, admin.Password);

    //        if (isValidLogin == null)
    //        {
    //            return BadRequest("Invalid email or password");
    //        }

    //        var roleName = await _authRepo.GetEffectiveRoleNameForLoginAsync(isValidLogin.Account.Id);

    //        if (roleName == null || (roleName != "Interviewer" && roleName != "Board" && roleName != "SuperAdmin" && roleName != "StudentAffair"))
    //        {
    //            return BadRequest("Invalid account type");
    //        }

    //        var token = await _authRepo.GenerateJwtTokenAsync(isValidLogin.Account);
    //        return Ok(new { token, role = roleName });
    //    }
    //    catch (Exception ex)
    //    {
    //        return StatusCode(500, ApiResponse.ErrorResult("An error occurred during login", ex.Message));
    //    }
    //}






    [HttpPost("create-reception-coordinator")]
    [Authorize(Policy = AccessCatalog.CreateStaff)]
    public async Task<IActionResult> CreateReceptionCoordinator([FromBody] CreateReceptionCoordinatorDTO dto)
    {
        try
        {
            if (string.IsNullOrEmpty(dto.Email) || string.IsNullOrEmpty(dto.Password))
                return BadRequest("Email and password are required");

            var account = await _authRepo.CreateReceptionCoordinatorAccount(dto);
            return Ok(ApiResponse.SuccessResult(new { accountId = account }, "Reception Coordinator account created successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while creating reception coordinator account"));
        }
    }


    [HttpPost("create-interviewer")]
    [Authorize(Policy = AccessCatalog.CreateStaff)]
    public async Task<IActionResult> CreateInterviewer([FromBody] CreateInterviewerDTO dto)
    {
        try
        {
            if (string.IsNullOrEmpty(dto.Email) || string.IsNullOrEmpty(dto.Password))
                return BadRequest("Email and password are required");

            var account = await _authRepo.CreateInterviewerAccount(dto);
            return Ok(ApiResponse.SuccessResult(new { accountId = account }, "Interviewer account created successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while creating interviewer account"));
        }
    }



    [HttpPost("create-superadmin")]
    [Authorize(Policy = AccessCatalog.CreateStaff)]
    public async Task<IActionResult> CreateSuperAdmin([FromBody] CreateSuperAdminDTO dto)
    {
        try
        {
            if (string.IsNullOrEmpty(dto.Email) || string.IsNullOrEmpty(dto.Password))
                return BadRequest("Email and password are required");

            var account = await _authRepo.CreateSuperAdminAccount(dto);
            return Ok(ApiResponse.SuccessResult(new { accountId = account }, "Board account created successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while creating superadmin account"));
        }
    }

    [HttpPost("create-board")]
    [Authorize(Policy = AccessCatalog.CreateStaff)]
    public async Task<IActionResult> CreateBoard([FromBody] CreateBoardDTO dto)
    {
        try
        {
            if (string.IsNullOrEmpty(dto.Email) || string.IsNullOrEmpty(dto.Password))
                return BadRequest("Email and password are required");

            var account = await _authRepo.CreateBoardAccount(dto);
            return Ok(ApiResponse.SuccessResult(new { accountId = account }, "Board account created successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while creating board account"));
        }
    }

    [HttpPost("create-student-affair")]
    [Authorize(Policy = AccessCatalog.CreateStaff)]
    public async Task<IActionResult> CreateStudentAffair([FromBody] CreateStudentAffairDTO dto)
    {
        try
        {
            if (string.IsNullOrEmpty(dto.Email) || string.IsNullOrEmpty(dto.Password))
                return BadRequest("Email and password are required");

            var account = await _authRepo.CreateStudentAffairAccount(dto);
            return Ok(ApiResponse.SuccessResult(new { accountId = account }, "Student Affair account created successfully"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse.ErrorResult("An error occurred while creating student affair account"));
        }
    }





}
