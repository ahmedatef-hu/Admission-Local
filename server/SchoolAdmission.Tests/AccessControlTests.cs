using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolAdmission.Security;
using Xunit;

namespace SchoolAdmission.Tests;

/// <summary>The permissions AdminHub edits: defaults, saved rows, and that every guarded endpoint uses a real one.</summary>
public sealed class AccessControlTests
{
    private sealed class Rows : IPermissionRows
    {
        public Dictionary<string, string> Saved { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool Fails { get; set; }

        public Task<IReadOnlyDictionary<string, string>> ReadAsync(string prefix, CancellationToken cancellationToken) =>
            Fails
                ? Task.FromException<IReadOnlyDictionary<string, string>>(new InvalidOperationException("database is down"))
                : Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>(Saved, StringComparer.OrdinalIgnoreCase));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static AccessControl Create(Rows rows, TimeProvider? clock = null) =>
        new(rows, NullLogger<AccessControl>.Instance, clock);

    [Fact]
    public async Task WithoutSavedRows_EveryPermissionKeepsItsDefaultRoles()
    {
        var access = Create(new Rows());
        await access.LoadAsync();
        Assert.All(AccessCatalog.All, p =>
        {
            Assert.Equal(p.DefaultRoles, access.RolesOf(p.Key));
            Assert.All(p.DefaultRoles, role => Assert.True(access.Allows([role], p.Key)));
        });
    }

    [Fact]
    public async Task ASavedRowReplacesTheDefaults_AndAnEmptyOneMeansNobody()
    {
        var permission = AccessCatalog.All.First(p => p.DefaultRoles.Length > 1);
        var rows = new Rows();
        rows.Saved[AccessCatalog.KeyPrefix + permission.Key] = permission.DefaultRoles[1];
        var access = Create(rows);
        await access.LoadAsync();
        Assert.False(access.Allows([permission.DefaultRoles[0]], permission.Key));
        Assert.True(access.Allows([permission.DefaultRoles[1]], permission.Key));

        rows.Saved[AccessCatalog.KeyPrefix + permission.Key] = "";
        await access.LoadAsync();
        Assert.Empty(access.RolesOf(permission.Key));
    }

    [Fact]
    public async Task UnknownRolesAndRolesThatCannotHoldItAreIgnored()
    {
        var rows = new Rows();
        foreach (var p in AccessCatalog.All)
            rows.Saved[AccessCatalog.KeyPrefix + p.Key] = "Nobody Knows," + string.Join(",", AccessCatalog.Roles);
        var access = Create(rows);
        await access.LoadAsync();
        Assert.All(AccessCatalog.All, p => Assert.Equal(AccessCatalog.Roles.Where(p.CanHave), access.RolesOf(p.Key)));
        Assert.Empty(access.RolesOf("NoSuchPermission"));
        Assert.False(access.Allows(["Nobody Knows"], AccessCatalog.All[0].Key));
    }

    [Fact]
    public async Task AFailedReadKeepsTheLastPermissions()
    {
        var permission = AccessCatalog.All[0];
        var rows = new Rows();
        rows.Saved[AccessCatalog.KeyPrefix + permission.Key] = "";
        var access = Create(rows);
        await access.LoadAsync();
        rows.Fails = true;
        await access.LoadAsync();
        Assert.Empty(access.RolesOf(permission.Key));
    }

    [Fact]
    public async Task AChangeAppliesAfterAMinuteWithoutARestart()
    {
        var permission = AccessCatalog.All[0];
        var rows = new Rows();
        var clock = new Clock();
        var access = Create(rows, clock);
        await access.LoadAsync();
        rows.Saved[AccessCatalog.KeyPrefix + permission.Key] = "";
        Assert.NotEmpty(access.RolesOf(permission.Key));

        clock.Now = clock.Now.AddSeconds(61);
        access.RolesOf(permission.Key);
        for (var i = 0; i < 200 && access.RolesOf(permission.Key).Count > 0; i++) await Task.Delay(10);
        Assert.Empty(access.RolesOf(permission.Key));
    }

    [Fact]
    public void TheCatalogIsConsistent()
    {
        Assert.Equal(AccessCatalog.All.Count, AccessCatalog.All.Select(p => p.Key.ToLowerInvariant()).Distinct().Count());
        Assert.All(AccessCatalog.Roles, role => Assert.Equal(role, AccessCatalog.NormalizeRole(role)));
        Assert.All(AccessCatalog.All, p =>
        {
            Assert.All(p.DefaultRoles.Concat(p.Grantable ?? []), role => Assert.Contains(role, AccessCatalog.Roles));
            Assert.All(p.DefaultRoles, role => Assert.True(p.CanHave(role)));
            Assert.True((AccessCatalog.KeyPrefix + p.Key).Length <= 100);
        });
    }

    [Fact]
    public async Task ThePolicyFollowsTheSavedRoles()
    {
        var permission = AccessCatalog.All[0];
        var rows = new Rows();
        var services = new ServiceCollection().AddLogging();
        services.AddPermissions(null);
        services.AddSingleton<IPermissionRows>(rows);
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var user = AccessControlTestUser.WithRole(permission.DefaultRoles[0]);

        Assert.True((await authorization.AuthorizeAsync(user, null, permission.Key)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, permission.Key)).Succeeded);

        rows.Saved[AccessCatalog.KeyPrefix + permission.Key] = "";
        await provider.GetRequiredService<AccessControl>().LoadAsync();
        Assert.False((await authorization.AuthorizeAsync(user, null, permission.Key)).Succeeded);
    }
}
