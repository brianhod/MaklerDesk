using MaklerDesk.Components;
using MaklerDesk.Infrastructure;
using Syncfusion.Blazor;
using System.Globalization;
using Asp.Versioning;
using MaklerDesk.Api;
using MaklerDesk.Mcp;
using ModelContextProtocol.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var culture = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var key = builder.Configuration["Syncfusion:LicenseKey"];
if (!string.IsNullOrWhiteSpace(key))
    Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(key);
else
    Console.WriteLine("Syncfusion license key not configured. See README.");

builder.Services.AddRazorComponents().AddInteractiveServerComponents()
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 32 * 1024 * 1024);
builder.Services.AddSyncfusionBlazor();
var connection = builder.Configuration.GetConnectionString("Firebird");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Set ConnectionStrings:Firebird. Follow the Docker Compose setup in README.md.");
builder.Services.AddMaklerDeskCqrs(connection);
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.RespectRequiredConstructorParameters = true);
builder.Services.AddApiVersioning(options =>
{
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
    options.ReportApiVersions = true;
    options.AssumeDefaultVersionWhenUnspecified = false;
});
ApiTokenIssuer.Register(builder);
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .AddAuthorizationFilters()
    .WithTools<BrokerReadTools>()
    .WithTools<BrokerWriteTools>();

builder.Services.AddMemoryCache();

var app = builder.Build();



if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/error", createScopeForErrors: true);

app.Use(async (context, next) =>
{
    var remote = context.Connection.RemoteIpAddress;
    if (remote is null || !System.Net.IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

await app.Services.InitializeMaklerDeskAsync();

BrokerEndpoints.Register(app);

app.MapMcp("/mcp").RequireAuthorization(ApiTokenIssuer.ReadPolicy);

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
