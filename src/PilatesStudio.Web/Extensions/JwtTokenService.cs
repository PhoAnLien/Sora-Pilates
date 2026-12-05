using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using PilatesStudio.Domain.Entities;

namespace PilatesStudio.Web.Extensions;

public sealed class JwtTokenService
{
    private const string LegacyDevPlaceholder = "SoraPilates2026_SuperSecret_JwtSigningKey_Min32Chars!";
    private static readonly string EphemeralDevFallbackKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    private readonly string _secret;
    private readonly string _issuer;
    private readonly string _audience;

    public JwtTokenService(IConfiguration config, IHostEnvironment env)
    {
        _secret = ResolveSigningKey(config["Jwt:SecretKey"], env.IsProduction());
        _issuer = config["Jwt:Issuer"] ?? "SoraPilatesStudio";
        _audience = config["Jwt:Audience"] ?? "SoraPilatesClients";
    }

    public static string ResolveSigningKey(string? configuredSecret, bool isProduction)
    {
        var isPlaceholder = string.IsNullOrWhiteSpace(configuredSecret)
            || string.Equals(configuredSecret, LegacyDevPlaceholder, StringComparison.Ordinal)
            || configuredSecret.Contains("CHANGE_THIS", StringComparison.OrdinalIgnoreCase)
            || configuredSecret.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase);

        if (!isPlaceholder && configuredSecret!.Length >= 32)
        {
            return configuredSecret;
        }

        if (isProduction)
        {
            throw new InvalidOperationException(
                "Thiếu cấu hình bảo mật bắt buộc 'Jwt:SecretKey' (tối thiểu 32 ký tự, không dùng khóa mẫu) cho môi trường Production.");
        }

        return string.IsNullOrWhiteSpace(configuredSecret) ? EphemeralDevFallbackKey : configuredSecret;
    }

    public string GenerateToken(UserAccount acc)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, acc.Id),
            new Claim(ClaimTypes.Name, acc.FullName),
            new Claim(ClaimTypes.Role, acc.Role.ToString()),
            new Claim("branchId", acc.BranchId)
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            _issuer,
            _audience,
            claims,
            expires: DateTime.UtcNow.AddHours(1), // Hạn token 1 giờ
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string? ValidateTokenAndGetAccountId(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _issuer,
                ValidAudience = _audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret)),
                ClockSkew = TimeSpan.Zero
            }, out _);

            return principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }
        catch
        {
            return null;
        }
    }
}

