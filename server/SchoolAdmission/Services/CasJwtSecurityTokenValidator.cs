using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SchoolAdmission.Services;

/// <summary>
/// Validates CAS HS256 tokens while accepting numeric scalar registered claims
/// (notably `sub`). Current IdentityModel readers reject those tokens before
/// cryptographic validation even though JSON permits the numeric value.
/// </summary>
public sealed class CasJwtSecurityTokenValidator : ISecurityTokenValidator
{
    public bool CanValidateToken => true;

    public int MaximumTokenSizeInBytes { get; set; } = 1024 * 1024;

    public bool CanReadToken(string securityToken) =>
        !string.IsNullOrWhiteSpace(securityToken) &&
        securityToken.Length <= MaximumTokenSizeInBytes &&
        securityToken.Count(character => character == '.') == 2;

    public ClaimsPrincipal ValidateToken(
        string securityToken,
        TokenValidationParameters validationParameters,
        out SecurityToken validatedToken)
    {
        if (!CanReadToken(securityToken))
            throw new SecurityTokenMalformedException("The CAS token is not a compact JWS token.");

        var parts = securityToken.Split('.');
        var headerBytes = Base64UrlEncoder.DecodeBytes(parts[0]);
        var payloadBytes = Base64UrlEncoder.DecodeBytes(parts[1]);
        var signatureBytes = Base64UrlEncoder.DecodeBytes(parts[2]);

        using var headerDocument = JsonDocument.Parse(headerBytes);
        var algorithm = GetRequiredString(headerDocument.RootElement, "alg");
        if (!string.Equals(algorithm, SecurityAlgorithms.HmacSha256, StringComparison.Ordinal))
            throw new SecurityTokenInvalidAlgorithmException($"Unsupported CAS JWT algorithm '{algorithm}'.");

        ValidateSignature(parts[0], parts[1], signatureBytes, validationParameters);

        using var payloadDocument = JsonDocument.Parse(payloadBytes);
        var payload = payloadDocument.RootElement;
        var issuer = GetOptionalString(payload, JwtRegisteredClaimNames.Iss) ?? string.Empty;
        var audiences = GetAudiences(payload);
        var expires = GetUnixTime(payload, JwtRegisteredClaimNames.Exp);
        var notBefore = GetUnixTime(payload, JwtRegisteredClaimNames.Nbf);

        ValidateIssuer(issuer, validationParameters);
        ValidateAudience(audiences, validationParameters);
        ValidateLifetime(notBefore, expires, validationParameters);

        var claims = ReadClaims(payload);
        var identity = new ClaimsIdentity(
            claims,
            authenticationType: "CAS",
            nameType: validationParameters.NameClaimType,
            roleType: validationParameters.RoleClaimType);

        var validFrom = notBefore?.UtcDateTime ?? DateTime.MinValue;
        var validTo = expires?.UtcDateTime ?? DateTime.MaxValue;
        validatedToken = new JwtSecurityToken(
            issuer,
            audiences.FirstOrDefault(),
            claims,
            validFrom,
            validTo);

        return new ClaimsPrincipal(identity);
    }

    private static void ValidateSignature(
        string encodedHeader,
        string encodedPayload,
        byte[] receivedSignature,
        TokenValidationParameters parameters)
    {
        if (!parameters.ValidateIssuerSigningKey) return;

        if (parameters.IssuerSigningKey is not SymmetricSecurityKey signingKey)
            throw new SecurityTokenInvalidSigningKeyException("CAS requires a symmetric signing key.");

        var signedBytes = Encoding.ASCII.GetBytes($"{encodedHeader}.{encodedPayload}");
        using var hmac = new HMACSHA256(signingKey.Key);
        var expectedSignature = hmac.ComputeHash(signedBytes);

        if (!CryptographicOperations.FixedTimeEquals(expectedSignature, receivedSignature))
            throw new SecurityTokenInvalidSignatureException("The CAS token signature is invalid.");
    }

    private static void ValidateIssuer(string issuer, TokenValidationParameters parameters)
    {
        if (!parameters.ValidateIssuer) return;

        var validIssuers = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(parameters.ValidIssuer))
            validIssuers.Add(parameters.ValidIssuer);
        if (parameters.ValidIssuers != null)
            validIssuers.UnionWith(parameters.ValidIssuers.Where(value => !string.IsNullOrWhiteSpace(value)));

        if (!validIssuers.Contains(issuer))
            throw new SecurityTokenInvalidIssuerException($"The CAS token issuer '{issuer}' is invalid.");
    }

    private static void ValidateAudience(
        IReadOnlyCollection<string> audiences,
        TokenValidationParameters parameters)
    {
        if (!parameters.ValidateAudience) return;

        var validAudiences = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(parameters.ValidAudience))
            validAudiences.Add(parameters.ValidAudience);
        if (parameters.ValidAudiences != null)
            validAudiences.UnionWith(parameters.ValidAudiences.Where(value => !string.IsNullOrWhiteSpace(value)));

        if (!audiences.Any(validAudiences.Contains))
            throw new SecurityTokenInvalidAudienceException("The CAS token audience is invalid.");
    }

    private static void ValidateLifetime(
        DateTimeOffset? notBefore,
        DateTimeOffset? expires,
        TokenValidationParameters parameters)
    {
        if (!parameters.ValidateLifetime) return;
        if (parameters.RequireExpirationTime && expires == null)
            throw new SecurityTokenNoExpirationException("The CAS token has no expiration time.");

        var now = DateTimeOffset.UtcNow;
        if (notBefore.HasValue && notBefore.Value > now.Add(parameters.ClockSkew))
            throw new SecurityTokenNotYetValidException("The CAS token is not active yet.");
        if (expires.HasValue && expires.Value < now.Subtract(parameters.ClockSkew))
            throw new SecurityTokenExpiredException("The CAS token has expired.");
    }

    private static List<Claim> ReadClaims(JsonElement payload)
    {
        var claims = new List<Claim>();
        foreach (var property in payload.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in property.Value.EnumerateArray())
                    claims.Add(CreateClaim(property.Name, item));
            }
            else
            {
                claims.Add(CreateClaim(property.Name, property.Value));
            }
        }

        // Preserve compatibility with locally issued tokens that use the short
        // `role` claim instead of the Microsoft role-claim URI used by CAS.
        if (!claims.Any(claim => claim.Type == ClaimTypes.Role))
        {
            var shortRole = claims.FirstOrDefault(claim => claim.Type == "role");
            if (shortRole != null)
                claims.Add(new Claim(ClaimTypes.Role, shortRole.Value, ClaimValueTypes.String));
        }

        return claims;
    }

    private static Claim CreateClaim(string type, JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.String => new Claim(type, value.GetString() ?? string.Empty, ClaimValueTypes.String),
            JsonValueKind.Number => new Claim(type, value.GetRawText(), ClaimValueTypes.Integer64),
            JsonValueKind.True => new Claim(type, bool.TrueString, ClaimValueTypes.Boolean),
            JsonValueKind.False => new Claim(type, bool.FalseString, ClaimValueTypes.Boolean),
            _ => new Claim(type, value.GetRawText(), JsonClaimValueTypes.Json)
        };

    private static string GetRequiredString(JsonElement element, string name) =>
        GetOptionalString(element, name)
        ?? throw new SecurityTokenMalformedException($"The CAS token is missing '{name}'.");

    private static string? GetOptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DateTimeOffset? GetUnixTime(JsonElement payload, string claimName)
    {
        if (!payload.TryGetProperty(claimName, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
            return DateTimeOffset.FromUnixTimeSeconds(number);
        if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out number))
            return DateTimeOffset.FromUnixTimeSeconds(number);
        throw new SecurityTokenMalformedException($"The CAS token claim '{claimName}' is invalid.");
    }

    private static IReadOnlyCollection<string> GetAudiences(JsonElement payload)
    {
        if (!payload.TryGetProperty(JwtRegisteredClaimNames.Aud, out var audience))
            return Array.Empty<string>();
        if (audience.ValueKind == JsonValueKind.String)
            return new[] { audience.GetString() ?? string.Empty };
        if (audience.ValueKind == JsonValueKind.Array)
            return audience.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString() ?? string.Empty)
                .ToArray();
        return Array.Empty<string>();
    }
}
