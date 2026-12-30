using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using PilatesStudio.Web.Components;
using PilatesStudio.Web.Endpoints;
using PilatesStudio.Web.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddDataProtection()
    .SetApplicationName("SoraPilates");

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DetailedErrors = builder.Environment.IsDevelopment();
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(5);
    });

builder.Services.AddSignalR(options =>
{
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
    options.MaximumReceiveMessageSize = 2 * 1024 * 1024;
});

builder.Services
    .AddStudioRateLimiting()
    .AddStudioJwtAuthentication(builder.Configuration, builder.Environment)
    .AddStudioApplicationServices();
builder.Services.AddHostedService<RenderKeepAliveService>();

var app = builder.Build();
app.TriggerFirestoreStartupSync();

// Đợi xả hết hàng đợi ghi Firestore (tối đa 15 giây) trước khi tắt container (DATA-001)
app.Lifetime.ApplicationStopping.Register(() =>
{
    var fs = app.Services.GetRequiredService<PilatesStudio.Infrastructure.Persistence.FirestoreSyncService>();
    fs.FlushPendingWritesAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
});

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStudioSecurityHeaders();
app.UseRateLimiter();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapStudioAuthEndpoints(app.Configuration);
app.MapStudioFaceIdEndpoints();
app.MapStudioPaymentWebhookEndpoints();
app.MapStudioCalendarEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
