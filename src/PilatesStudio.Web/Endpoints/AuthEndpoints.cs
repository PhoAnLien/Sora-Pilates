using PilatesStudio.Application.Interfaces;
using PilatesStudio.Web.Extensions;

namespace PilatesStudio.Web.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapStudioAuthEndpoints(this IEndpointRouteBuilder endpoints, IConfiguration config)
    {
        endpoints.MapPost("/api/auth/token", (IAccountService accountService, JwtTokenService jwtService, LoginTokenRequest req) =>
        {
            var res = accountService.Authenticate(req.PhoneOrEmail, req.Password);
            if (!res.Success || res.Data is null)
                return Results.Unauthorized();

            var acc = res.Data;
            return Results.Ok(new
            {
                accessToken = jwtService.GenerateToken(acc),
                expiresInSeconds = 3600,
                role = acc.Role.ToString(),
                fullName = acc.FullName
            });
        }).RequireRateLimiting("auth-strict");

        return endpoints;
    }
}

public sealed record LoginTokenRequest(string PhoneOrEmail, string Password);

