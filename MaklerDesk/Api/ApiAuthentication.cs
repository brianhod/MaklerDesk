using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace MaklerDesk.Api;

public sealed record TokenRequest(string ClientId, string ClientSecret);
public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);

public sealed class ApiTokenIssuer
{
    internal const string Read = "broker.read";
    internal const string Write = "broker.write";
    internal const string ReadPolicy = "ApiRead";
    internal const string WritePolicy = "ApiWrite";
    private readonly byte[] _readerHash;
    private readonly byte[] _writerHash;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly SymmetricSecurityKey _key;
    private readonly int _minutes;

    public ApiTokenIssuer(IConfiguration configuration)
    {
        _issuer = configuration["Jwt:Issuer"] ?? "MaklerDesk.Local";
        _audience = configuration["Jwt:Audience"] ?? "MaklerDesk.Api";
        _minutes = configuration.GetValue("Jwt:AccessTokenMinutes", 15);
        if (_minutes is < 1 or > 60)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes must be between 1 and 60.");

        var encoded = configuration["Jwt:SigningKey"] ?? "";
        byte[] key;

        try
        {
            key = Convert.FromBase64String(encoded);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be a Base64-encoded random key.");
        }

        if (key.Length < 32) throw new InvalidOperationException("Configure Jwt:SigningKey with at least 32 cryptographically random bytes in Base64. See README.");
        _key = new SymmetricSecurityKey(key);

        var reader = configuration["Jwt:ReaderSecret"] ?? "";
        var writer = configuration["Jwt:WriterSecret"] ?? "";

        if (reader.Length < 32 || writer.Length < 32 || reader == writer || reader == encoded || writer == encoded)
            throw new InvalidOperationException("Configure two distinct, random Jwt:ReaderSecret and Jwt:WriterSecret values of at least 32 characters. See README.");

        _readerHash = Hash(reader);
        _writerHash = Hash(writer);

    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = _issuer,
        ValidateAudience = true,
        ValidAudience = _audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = _key,
        RequireSignedTokens = true,
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidTypes = ["JWT"],
        ClockSkew = TimeSpan.Zero,
        NameClaimType = JwtRegisteredClaimNames.Sub,
        RoleClaimType = "role"
    };

    public TokenResponse? Issue(TokenRequest request)
    {
        if (request.ClientId is null || request.ClientSecret is null || request.ClientSecret.Length > 1024) return null;

        var hash = Hash(request.ClientSecret);
        var readerMatch = CryptographicOperations.FixedTimeEquals(hash, _readerHash);
        var writerMatch = CryptographicOperations.FixedTimeEquals(hash, _writerHash);
        var writer = request.ClientId == "broker" && writerMatch;

        if (!writer && !(request.ClientId == "reader" && readerMatch)) return null;

        var now = DateTime.UtcNow;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, request.ClientId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new("client_id", request.ClientId),
            new("role", writer ? "Broker" : "Reader"),
            new("permission", Read)
        };

        if (writer) claims.Add(new("permission", Write));

        var jwt = new JwtSecurityToken(_issuer, _audience, claims, now, now.AddMinutes(_minutes),
            new SigningCredentials(_key, SecurityAlgorithms.HmacSha256));

        return new(new JwtSecurityTokenHandler().WriteToken(jwt), "Bearer", _minutes * 60);
    }

    public static void Register(WebApplicationBuilder builder)
    {
        var issuer = new ApiTokenIssuer(builder.Configuration);
        builder.Services.AddSingleton(issuer);

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = issuer.ValidationParameters();
        });

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => policy.RequireAuthenticatedUser().RequireClaim("permission", Read))
            .AddPolicy(WritePolicy, policy => policy.RequireAuthenticatedUser().RequireClaim("permission", Read).RequireClaim("permission", Write));

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy("token", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
    }

    public static IResult Token(TokenRequest request, HttpContext context, ApiTokenIssuer issuer, IWebHostEnvironment env)
    {
        if (!env.IsDevelopment() ||
            context.Connection.RemoteIpAddress is not IPAddress remote || !IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote))
            return Results.NotFound();

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Pragma = "no-cache";

        var token = issuer.Issue(request);

        return token is null ? Results.Unauthorized() : Results.Ok(token);
    }
}
