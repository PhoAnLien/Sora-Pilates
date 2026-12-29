using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Infrastructure.Persistence;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Web.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddStudioApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton(new FirestoreSyncService());
        services.AddSingleton(sp =>
        {
            // Ứng dụng Web KHÔNG nạp dữ liệu mẫu; toàn bộ dữ liệu lấy trực tiếp từ Firestore
            var store = new InMemoryStudioStore(seedSampleData: false);
            var firestore = sp.GetRequiredService<FirestoreSyncService>();
            store.AttachPersistence(firestore);
            return store;
        });
        services.AddSingleton<JwtTokenService>();
        services.AddScoped<ICurrentUserContext, CurrentUserContext>();
        services.AddScoped<IStudioScheduleService, StudioScheduleService>();
        services.AddScoped<ICrmAndPackageService, CrmAndPackageService>();
        services.AddScoped<IStudioOperationsService, StudioOperationsService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IRatingService, RatingService>();
        services.AddScoped<INewsService, NewsService>();
        services.AddScoped<IFaceIdAttendanceService, FaceIdAttendanceService>();
        services.AddScoped<SoraDialogService>();
        return services;
    }

    public static IServiceCollection AddStudioRateLimiting(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Chính sách chặt riêng cho endpoint đăng nhập /api/auth/token (SEC-002: tối đa 10 lần/phút/IP)
            options.AddPolicy("auth-strict", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var path = httpContext.Request.Path.Value ?? "";
                // Không giới hạn SignalR circuit (_blazor), tài nguyên tĩnh và health check để tránh lỗi 429 qua Reverse Proxy (Render)
                if (path.StartsWith("/_blazor", StringComparison.OrdinalIgnoreCase)
                    || path.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase)
                    || path.StartsWith("/css/", StringComparison.OrdinalIgnoreCase)
                    || path.StartsWith("/images/", StringComparison.OrdinalIgnoreCase)
                    || path.StartsWith("/api/health", StringComparison.OrdinalIgnoreCase))
                {
                    return RateLimitPartition.GetNoLimiter("static-and-blazor");
                }

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 180,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 20,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    });
            });
        });

        return services;
    }

    public static IServiceCollection AddStudioJwtAuthentication(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        var configuredSecret = config["Jwt:SecretKey"];
        var jwtSecret = JwtTokenService.ResolveSigningKey(configuredSecret, env.IsProduction());
        var jwtIssuer = config["Jwt:Issuer"] ?? "SoraPilatesStudio";
        var jwtAudience = config["Jwt:Audience"] ?? "SoraPilatesClients";

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtIssuer,
                    ValidAudience = jwtAudience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                    ClockSkew = TimeSpan.Zero
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("RequireManager", p => p.RequireRole("Manager"));
            options.AddPolicy("RequireStaffOrManager", p => p.RequireRole("Manager", "Staff"));
            options.AddPolicy("RequireInstructor", p => p.RequireRole("Instructor", "Manager"));
            options.AddPolicy("RequireMember", p => p.RequireRole("Member", "Staff", "Manager"));
        });

        return services;
    }
}

