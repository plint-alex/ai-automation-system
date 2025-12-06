using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Application.Services;
using AutomationAPI.Infrastructure.Repositories;
using AutomationAPI.Infrastructure.Services;
using AutomationAPI.Middleware;
using AutomationAPI.Services;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Add local configuration file (not committed to git)
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// Parse command line arguments
var port = ParsePort(args);
if (ShowHelpIfRequested(args))
    return;

// Configure JSON serialization
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
        options.JsonSerializerOptions.WriteIndented = false;
    });

var apiVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "2.3.0.0";
var versionParts = apiVersion.Split('.');
var apiVersionShort = versionParts.Length >= 2 ? $"{versionParts[0]}.{versionParts[1]}" : apiVersion; // Gets "2.3" from "2.3.0.0"

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AutomationAPI",
        Version = $"v{apiVersionShort}",
        Description = "Web Automation and Process Management API - Refactored with Clean Architecture (.NET 9)"
    });
});

// Register HttpClient
builder.Services.AddHttpClient();

// Register enhanced services
builder.Services.AddSingleton<WebDriverService>();
builder.Services.AddSingleton<EnhancedProcessService>();
builder.Services.AddSingleton<SshService>();
builder.Services.AddSingleton<SshDownloadService>();
builder.Services.AddSingleton<SshUploadService>();
builder.Services.AddSingleton<InteractiveSshService>();
builder.Services.AddSingleton<SshChunkUploader>();
builder.Services.AddSingleton<SshChunkDownloader>();
builder.Services.AddSingleton<CursorMessagingService>();
builder.Services.AddSingleton<IPdfConversionService, PdfConversionService>();
builder.Services.AddSingleton<DownloadService>();

// Register new services
builder.Services.AddSingleton<TelegramService>(provider =>
{
    var config = provider.GetRequiredService<IConfiguration>();
    var logger = provider.GetRequiredService<ILogger<TelegramService>>();
    
    var botToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN") ?? 
                   config["TelegramBot:BotToken"] ?? "";
    var chatId = Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID") ?? 
                 config["TelegramBot:ChatId"] ?? "";
    var enabled = bool.TryParse(Environment.GetEnvironmentVariable("TELEGRAM_ENABLED"), out var envEnabled) ? envEnabled :
                  bool.TryParse(config["TelegramBot:Enabled"], out var configEnabled) ? configEnabled : false;
    
    return new TelegramService(botToken, chatId, enabled, logger);
});

// Register new application services (keeping for web automation)
builder.Services.AddScoped<IWebAutomationService, WebAutomationService>();
builder.Services.AddScoped<ISshService, SshServiceAdapter>();

// Register infrastructure services
builder.Services.AddScoped<IWebDriverService, WebDriverServiceAdapter>();

// Register repositories (only for web automation)
builder.Services.AddSingleton<IRepository<AutomationAPI.Shared.Domain.Entities.WebSession>>(provider =>
    new InMemoryRepository<AutomationAPI.Shared.Domain.Entities.WebSession>(s => s.Id));

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Configure Serilog for structured logging
builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "AutomationAPI")
        .Enrich.WithProperty("Version", apiVersionShort);
});

var app = builder.Build();

// Configure middleware pipeline
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", $"AutomationAPI v{apiVersionShort}");
    c.RoutePrefix = string.Empty; // Serve Swagger UI at root
});

app.UseCors("AllowAll");
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAuthorization();
app.MapControllers();

// Get services for cleanup
var processService = app.Services.GetRequiredService<EnhancedProcessService>();
var webDriverService = app.Services.GetRequiredService<WebDriverService>();
var logger = app.Services.GetRequiredService<ILogger<Program>>();

// Register cleanup on application shutdown
RegisterShutdownHandler(app, processService, webDriverService, logger);

// Configure URLs
var urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? $"http://localhost:{port}";
builder.WebHost.UseUrls(urls);

// Startup logging
logger.LogInformation("🚀 AutomationAPI v{Version} starting on port {Port}", apiVersionShort, port);
logger.LogInformation("📖 API Documentation: http://localhost:{Port}", port);

app.Run();

// Ensure Serilog is properly disposed
Serilog.Log.CloseAndFlush();

// Helper methods
static int ParsePort(string[] args)
{
    var port = 7000; // Default port
    var portIndex = Array.IndexOf(args, "--port");
    
    if (portIndex >= 0 && portIndex + 1 < args.Length)
    {
        if (int.TryParse(args[portIndex + 1], out var parsedPort) && parsedPort > 0 && parsedPort <= 65535)
        {
            port = parsedPort;
        }
        else
        {
            Console.WriteLine($"⚠️  Invalid port: {args[portIndex + 1]}. Using default port 7000.");
        }
    }
    
    return port;
}

static bool ShowHelpIfRequested(string[] args)
{
    if (!args.Contains("--help") && !args.Contains("-h"))
        return false;

    var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "2.3.0.0";
    var versionParts = version.Split('.');
    var versionShort = versionParts.Length >= 2 ? $"{versionParts[0]}.{versionParts[1]}" : version;
    Console.WriteLine("╔════════════════════════════════════════════════════════════╗");
    Console.WriteLine($"║           AutomationAPI v{versionShort} - Help                       ║");
    Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
    Console.WriteLine();
    Console.WriteLine("Description:");
    Console.WriteLine("  Web Automation and Process Management API");
    Console.WriteLine("  Refactored with Clean Architecture, DDD, and SOLID principles (.NET 9)");
    Console.WriteLine();
    Console.WriteLine("Usage:");
    Console.WriteLine("  dotnet run [options]");
    Console.WriteLine();
    Console.WriteLine("Options:");
    Console.WriteLine("  --port <number>    Set the port number (default: 7000)");
    Console.WriteLine("  --help, -h         Show this help message");
    Console.WriteLine();
    Console.WriteLine("Environment Variables:");
    Console.WriteLine("  ASPNETCORE_URLS    Override port configuration");
    Console.WriteLine();
    Console.WriteLine("Examples:");
    Console.WriteLine("  dotnet run                    # Run on default port 7000");
    Console.WriteLine("  dotnet run --port 8080        # Run on port 8080");
    Console.WriteLine();
    Console.WriteLine("API Features:");
    Console.WriteLine("  • Web automation (Selenium WebDriver)");
    Console.WriteLine("  • Process management (stdin/stdout)");
    Console.WriteLine("  • Interactive console applications");
    Console.WriteLine("  • Screenshot capture");
    Console.WriteLine("  • SSH operations");
    Console.WriteLine();
    Console.WriteLine("Architecture:");
    Console.WriteLine("  • Domain-Driven Design (DDD)");
    Console.WriteLine("  • Clean Architecture");
    Console.WriteLine("  • SOLID principles");
    Console.WriteLine("  • Repository pattern");
    Console.WriteLine("  • Dependency injection");
    Console.WriteLine();
    Console.WriteLine("Documentation:");
    Console.WriteLine("  Swagger UI available at: http://localhost:7000/");
    Console.WriteLine();

    return true;
}

static void RegisterShutdownHandler(
    WebApplication app,
    EnhancedProcessService processService,
    WebDriverService webDriverService,
    Microsoft.Extensions.Logging.ILogger logger)
{
    var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
    
    lifetime.ApplicationStopping.Register(() =>
    {
        logger.LogInformation("🛑 Shutting down AutomationAPI...");

        try
        {
            // Stop interactive processes
            var processCount = processService.StopAllProcesses();
            if (processCount > 0)
            {
                logger.LogInformation("⚙️  Stopped {ProcessCount} interactive process(es)", processCount);
            }

            // Close web browser sessions
            var sessionCount = webDriverService.CloseAllSessions();
            if (sessionCount > 0)
            {
                logger.LogInformation("🌐 Closed {SessionCount} browser session(s)", sessionCount);
            }

            logger.LogInformation("✅ Cleanup completed successfully");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Error during cleanup: {ErrorMessage}", ex.Message);
        }
    });
}