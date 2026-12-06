using Microsoft.AspNetCore.HttpOverrides;
using PilatesStudio.Web.Components;
using PilatesStudio.Web.Endpoints;
using PilatesStudio.Web.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services
    .AddStudioRateLimiting()
    .AddStudioJwtAuthentication(builder.Configuration, builder.Environment)
    .AddStudioApplicationServices();

var app = builder.Build();
app.TriggerFirestoreStartupSync();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStudioSecurityHeaders();
app.UseRateLimiter();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStudioAuthEndpoints(app.Configuration);
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
