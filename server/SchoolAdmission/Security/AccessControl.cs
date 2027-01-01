using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;

namespace SchoolAdmission.Security;

/// <summary>
/// One permission AdminHub can grant or take away per role. <paramref name="Grantable"/> lists the roles it
/// may go to; null means only the roles that hold it by default, because the other roles have no screen for it.
/// </summary>
public sealed record PermissionDefinition(
    string Key, string Area, string Label, string[] DefaultRoles, string? Note = null, string[]? Grantable = null)
{
    public bool CanHave(string role) => (Grantable ?? DefaultRoles).Contains(role);
}

/// <summary>Where the saved permissions are read from.</summary>
public interface IPermissionRows
{
    /// <summary>The saved rows whose key starts with the prefix. No row means the default roles.</summary>
    Task<IReadOnlyDictionary<string, string>> ReadAsync(string prefix, CancellationToken cancellationToken);
}

/// <summary>Reads dbo.SystemSettings of the school database, where AdminHub saves them. It never writes.</summary>
public sealed class SqlPermissionRows(string? connectionString) : IPermissionRows
{
    public async Task<IReadOnlyDictionary<string, string>> ReadAsync(string prefix, CancellationToken cancellationToken)
    {
        var rows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(connectionString)) return rows;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "IF OBJECT_ID(N'dbo.SystemSettings', N'U') IS NOT NULL " +
            "SELECT [Key], [Value] FROM dbo.SystemSettings WHERE LEFT([Key], LEN(@prefix)) = @prefix";
        command.Parameters.Add(new SqlParameter("@prefix", System.Data.SqlDbType.NVarChar, 100) { Value = prefix });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rows[reader.GetString(0)] = reader.GetString(1);
        return rows;
    }
}

/// <summary>
/// Which roles hold each permission of <see cref="AccessCatalog"/>. AdminHub saves changes as rows of the shared
/// dbo.SystemSettings table (prefix + permission = comma-separated roles). A permission without a row keeps its
/// default roles, and an empty row means nobody. The rows are read again at most a minute after they change.
/// </summary>
public sealed class AccessControl(IPermissionRows rows, ILogger<AccessControl> logger, TimeProvider? clock = null)
{
    private static readonly TimeSpan RefreshAfter = TimeSpan.FromMinutes(1);
    private static readonly IReadOnlyDictionary<string, string[]> Defaults =
        AccessCatalog.All.ToDictionary(p => p.Key, p => p.DefaultRoles, StringComparer.OrdinalIgnoreCase);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private volatile Snapshot _snapshot = new(Defaults, DateTimeOffset.MinValue);
    private int _refreshing;

    private sealed record Snapshot(IReadOnlyDictionary<string, string[]> Roles, DateTimeOffset LoadedAt);

    /// <summary>The roles that hold a permission now. An unknown permission belongs to nobody.</summary>
    public IReadOnlyList<string> RolesOf(string permission)
    {
        RefreshIfStale();
        return _snapshot.Roles.TryGetValue(permission, out var roles) ? roles : [];
    }

    public bool Allows(IEnumerable<string> roles, string permission)
    {
        var holders = RolesOf(permission);
        return roles.Select(AccessCatalog.NormalizeRole).Any(role => role != null && holders.Contains(role));
    }

    public bool Allows(ClaimsPrincipal user, string permission) => Allows(AccessCatalog.RolesFrom(user), permission);

    /// <summary>Everything these roles may do now, for the menus.</summary>
    public IReadOnlyList<string> PermissionsOf(IEnumerable<string> roles)
    {
        var held = roles.ToArray();
        return AccessCatalog.All.Where(p => Allows(held, p.Key)).Select(p => p.Key).ToArray();
    }

    /// <summary>Reads the saved permissions. If that fails the last ones stay in use.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var saved = await rows.ReadAsync(AccessCatalog.KeyPrefix, cancellationToken);
            _snapshot = new Snapshot(AccessCatalog.All.ToDictionary(
                p => p.Key,
                p => saved.TryGetValue(AccessCatalog.KeyPrefix + p.Key, out var value) ? Parse(p, value) : p.DefaultRoles,
                StringComparer.OrdinalIgnoreCase), _clock.GetUtcNow());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Try again after the usual delay, not on every request.
            _snapshot = _snapshot with { LoadedAt = _clock.GetUtcNow() };
            logger.LogWarning(exception, "Could not read the role permissions; the last ones stay in use.");
        }
    }

    private void RefreshIfStale()
    {
        if (_clock.GetUtcNow() - _snapshot.LoadedAt < RefreshAfter) return;
        if (Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0) return;
        _ = Task.Run(async () =>
        {
            try { await LoadAsync(); }
            finally { Interlocked.Exchange(ref _refreshing, 0); }
        });
    }

    private static string[] Parse(PermissionDefinition permission, string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(AccessCatalog.NormalizeRole)
            .Where(role => role != null && permission.CanHave(role))
            .Select(role => role!)
            .Distinct()
            .ToArray();
}

/// <summary>Allows a request when one of the user's roles holds any of these permissions now.</summary>
public sealed record PermissionRequirement(params string[] Permissions) : IAuthorizationRequirement;

public sealed class PermissionHandler(AccessControl access) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true && requirement.Permissions.Any(p => access.Allows(context.User, p)))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public static class AccessControlSetup
{
    /// <summary>Registers one authorization policy per permission, named like the permission.</summary>
    public static IServiceCollection AddPermissions(this IServiceCollection services, string? connectionString)
    {
        services.AddSingleton<IPermissionRows>(new SqlPermissionRows(connectionString));
        services.AddSingleton<AccessControl>();
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddAuthorization(options =>
        {
            foreach (var permission in AccessCatalog.All)
                options.AddPolicy(permission.Key, policy => policy.RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(permission.Key)));
        });
        return services;
    }
}
