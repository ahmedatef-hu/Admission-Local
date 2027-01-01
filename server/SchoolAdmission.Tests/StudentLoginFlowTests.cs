using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SchoolAdmission.Data;
using SchoolAdmission.DTOs;
using SchoolAdmission.Models;
using SchoolAdmission.Repos;
using SchoolAdmission.Services;
using Xunit;

namespace SchoolAdmission.Tests;

public sealed class StudentLoginFlowTests
{
    private const string NationalId = "30101011234567";
    private const string StudentCode = "STU-2026";
    private const string Email = "446206701@giza6.moe.edu.eg";

    [Fact]
    public async Task MatchingThreeFieldsIssuesApplicantSession()
    {
        await using var fixture = await CreateFixtureAsync();
        var dto = new StudentLoginDTO
        {
            NationalId = $" {NationalId} ",
            StudentCode = $" {StudentCode.ToLowerInvariant()} ",
            Email = $" {Email.ToUpperInvariant()} "
        };
        var validationResults = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(
            dto,
            new ValidationContext(dto),
            validationResults,
            validateAllProperties: true), string.Join("; ", validationResults));

        var result = await fixture.Controller.StudentLogin(dto);

        Assert.IsType<OkObjectResult>(result);
        Assert.True(fixture.HttpContext.Response.Headers.ContainsKey("Set-Cookie"));

        var cookie = fixture.HttpContext.Response.Headers.SetCookie.ToString().Split(';')[0];
        fixture.HttpContext.Request.Headers.Cookie = cookie;
        Assert.True(fixture.Session.TryRead(fixture.HttpContext.Request, out var accountId, out var nationalId));
        Assert.Equal(42, accountId);
        Assert.Equal(NationalId, nationalId);
    }

    [Fact]
    public async Task ApplicantLookupsIncludeAdminhubAccounts()
    {
        await using var fixture = await CreateFixtureAsync();

        Assert.NotNull(await fixture.StudentRepo.getStudentByNationalIdWithIncludeAsync(NationalId));
        Assert.NotNull(await fixture.StudentRepo.getStudentByStudentCodeAsync(StudentCode));
    }

    [Theory]
    [InlineData("30101011234568", StudentCode, Email)]
    [InlineData(NationalId, "WRONG-CODE", Email)]
    [InlineData(NationalId, StudentCode, "wrong@moe.gov.eg")]
    public async Task ExistingStudentWithAnyIncorrectFieldIsRejected(string nationalId, string studentCode, string email)
    {
        await using var fixture = await CreateFixtureAsync();

        var result = await fixture.Controller.StudentLogin(new StudentLoginDTO
        {
            NationalId = nationalId,
            StudentCode = studentCode,
            Email = email
        });

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.False(fixture.HttpContext.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public async Task UnregisteredStudentGetsExplicitNotRegisteredResult()
    {
        await using var fixture = await CreateFixtureAsync();

        var result = await fixture.Controller.StudentLogin(new StudentLoginDTO
        {
            NationalId = "30101011234569",
            StudentCode = "UNREGISTERED-CODE",
            Email = "unregistered@moe.gov.eg"
        });

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal(
            "STUDENT_NOT_REGISTERED",
            notFound.Value?.GetType().GetProperty("code")?.GetValue(notFound.Value));
        Assert.False(fixture.HttpContext.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public async Task DatabaseConnectionFailureIsNotReportedAsUnregistered()
    {
        await using var fixture = CreateUnavailableDatabaseFixture();

        var result = await fixture.Controller.StudentLogin(new StudentLoginDTO
        {
            NationalId = NationalId,
            StudentCode = StudentCode,
            Email = Email
        });

        var unavailable = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, unavailable.StatusCode);
        Assert.False(fixture.HttpContext.Response.Headers.ContainsKey("Set-Cookie"));
    }

    private static async Task<TestFixture> CreateFixtureAsync()
    {
        var options = new DbContextOptionsBuilder<SchoolAdmissionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new SchoolAdmissionDbContext(options);
        var role = new Role
        {
            Id = 3,
            RoleName = "Applicant",
            BusinessEntity = "Adminhub"
        };
        db.Accounts.Add(new Account
        {
            Id = 42,
            NationalId = NationalId,
            Email = Email,
            PasswordHash = "not-used",
            RoleId = role.Id,
            Role = role,
            FullNameEn = "Test Student",
            FullNameAr = "Test Student",
            IsActive = true,
            StatusId = 4,
            AdmissionProfile = new AdmissionProfile
            {
                AccountId = 42,
                StudentCode = StudentCode,
                StatusId = 4
            }
        });
        await db.SaveChangesAsync();

        return CreateControllerFixture(db);
    }

    private static TestFixture CreateUnavailableDatabaseFixture()
    {
        var options = new DbContextOptionsBuilder<SchoolAdmissionDbContext>()
            .UseSqlServer(
                "Server=127.0.0.1,1;Database=AdmissionUnavailable;User Id=invalid;Password=invalid;TrustServerCertificate=True;Connect Timeout=1")
            .Options;
        return CreateControllerFixture(new SchoolAdmissionDbContext(options));
    }

    private static TestFixture CreateControllerFixture(SchoolAdmissionDbContext db)
    {
        var environment = new TestWebHostEnvironment();
        var session = new ApplicantSessionService(
            DataProtectionProvider.Create($"SchoolAdmission.Tests.{Guid.NewGuid()}"),
            environment);
        var httpContext = new DefaultHttpContext();
        var controller = new StudentController(
            environment,
            new StudentRepo(db),
            null!,
            null!,
            db,
            new AdmissionSettingsService(db),
            session,
            null!)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        return new TestFixture(db, controller, new StudentRepo(db), httpContext, session);
    }

    private sealed class TestFixture(
        SchoolAdmissionDbContext database,
        StudentController controller,
        StudentRepo studentRepo,
        DefaultHttpContext httpContext,
        ApplicantSessionService session) : IAsyncDisposable
    {
        public StudentController Controller { get; } = controller;
        public StudentRepo StudentRepo { get; } = studentRepo;
        public DefaultHttpContext HttpContext { get; } = httpContext;
        public ApplicantSessionService Session { get; } = session;

        public ValueTask DisposeAsync() => database.DisposeAsync();
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "SchoolAdmission.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
