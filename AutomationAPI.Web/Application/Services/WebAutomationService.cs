using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Domain.Entities;
using AutomationAPI.Shared.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Application.Services;

/// <summary>
/// Service for web automation operations
/// </summary>
public class WebAutomationService : IWebAutomationService
{
    private readonly IRepository<WebSession> _sessionRepository;
    private readonly IWebDriverService _webDriverService;
    private readonly ILogger<WebAutomationService> _logger;

    public WebAutomationService(
        IRepository<WebSession> sessionRepository,
        IWebDriverService webDriverService,
        ILogger<WebAutomationService> logger)
    {
        _sessionRepository = sessionRepository;
        _webDriverService = webDriverService;
        _logger = logger;
    }

    public async Task<WebSession> CreateSessionAsync()
    {
        var session = new WebSession
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        await _sessionRepository.AddAsync(session);
        _logger.LogInformation("Created new web session: {SessionId}", session.Id);
        
        return session;
    }

    public async Task NavigateToUrlAsync(Guid sessionId, string url)
    {
        var session = await GetSessionAsync(sessionId);
        await _webDriverService.NavigateToUrlAsync(url);
        
        session.Url = url;
        session.LastAccessedAt = DateTime.UtcNow;
        await _sessionRepository.UpdateAsync(session);
        
        _logger.LogInformation("Navigated to URL: {Url} for session: {SessionId}", url, sessionId);
    }

    public async Task ClickElementAsync(Guid sessionId, string selector)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.ClickElementAsync(selector);
        _logger.LogInformation("Clicked element: {Selector} for session: {SessionId}", selector, sessionId);
    }

    public async Task ClickByCoordinatesAsync(Guid sessionId, int x, int y)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.ClickByCoordinatesAsync(x, y);
        _logger.LogInformation("Clicked at coordinates: ({X}, {Y}) for session: {SessionId}", x, y, sessionId);
    }

    public async Task FillFormFieldAsync(Guid sessionId, string selector, string value)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.FillFormFieldAsync(selector, value);
        _logger.LogInformation("Filled field: {Selector} for session: {SessionId}", selector, sessionId);
    }

    public async Task SubmitFormAsync(Guid sessionId, string formSelector = "form")
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.SubmitFormAsync(formSelector);
        _logger.LogInformation("Submitted form: {FormSelector} for session: {SessionId}", formSelector, sessionId);
    }

    public async Task ExecuteJavaScriptAsync(Guid sessionId, string script)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.ExecuteJavaScriptAsync(script);
        _logger.LogInformation("Executed JavaScript for session: {SessionId}", sessionId);
    }

    public async Task<Screenshot> TakeScreenshotAsync(Guid sessionId, bool fullPage = false)
    {
        await GetSessionAsync(sessionId);
        var screenshotData = await _webDriverService.TakeScreenshotAsync(fullPage);
        
        var screenshot = new Screenshot
        {
            Data = screenshotData,
            Format = "PNG",
            IsFullPage = fullPage,
            TakenAt = DateTime.UtcNow
        };
        
        _logger.LogInformation("Took screenshot for session: {SessionId}", sessionId);
        return screenshot;
    }

    public async Task<Screenshot> TakeCroppedScreenshotAsync(Guid sessionId, int x, int y, int width, int height, bool fullPage = false)
    {
        await GetSessionAsync(sessionId);
        var screenshotData = await _webDriverService.TakeCroppedScreenshotAsync(x, y, width, height, fullPage);
        
        var screenshot = new Screenshot
        {
            Data = screenshotData,
            Format = "PNG",
            Width = width,
            Height = height,
            IsFullPage = fullPage,
            TakenAt = DateTime.UtcNow
        };
        
        _logger.LogInformation("Took cropped screenshot for session: {SessionId}", sessionId);
        return screenshot;
    }

    public async Task TakeScreenshotWithAutoPasteAsync(Guid sessionId, bool fullPage = false, string? prompt = null)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.CopyScreenshotAndAutoPasteAsync(fullPage, prompt);
        _logger.LogInformation("Took screenshot with auto-paste for session: {SessionId}", sessionId);
    }

    public async Task WaitForElementAsync(Guid sessionId, string selector, int timeoutSeconds = 10)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.WaitForElementAsync(selector, timeoutSeconds);
        _logger.LogInformation("Waited for element: {Selector} for session: {SessionId}", selector, sessionId);
    }

    public async Task UploadFileAsync(Guid sessionId, string selector, string filePath)
    {
        await GetSessionAsync(sessionId);
        await _webDriverService.UploadFileAsync(selector, filePath);
        _logger.LogInformation("Uploaded file to: {Selector} for session: {SessionId}", selector, sessionId);
    }

    public async Task<string> GetPageTitleAsync(Guid sessionId)
    {
        await GetSessionAsync(sessionId);
        return await _webDriverService.GetPageTitleAsync();
    }

    public async Task<string> GetPageUrlAsync(Guid sessionId)
    {
        await GetSessionAsync(sessionId);
        return await _webDriverService.GetPageUrlAsync();
    }

    public async Task<string> GetRenderedHtmlAsync(Guid sessionId, int waitMilliseconds = 0)
    {
        await GetSessionAsync(sessionId);
        return await _webDriverService.GetRenderedHtmlAsync(waitMilliseconds);
    }

    public async Task<List<NetworkRequest>> GetNetworkRequestsAsync(Guid sessionId)
    {
        await GetSessionAsync(sessionId);
        return _webDriverService.GetNetworkRequests();
    }

    public async Task<List<ConsoleLog>> GetConsoleLogsAsync(Guid sessionId)
    {
        await GetSessionAsync(sessionId);
        return _webDriverService.GetConsoleLogs();
    }

    public async Task<(byte[] Bytes, string? ContentType, string? FileName)> DownloadResourceBytesAsync(Guid sessionId, string url, string? baseUrl = null, int timeoutSeconds = 30)
    {
        await GetSessionAsync(sessionId);
        return await _webDriverService.DownloadResourceBytesAsync(url, baseUrl, timeoutSeconds);
    }

    public async Task CloseSessionAsync(Guid sessionId)
    {
        var session = await GetSessionAsync(sessionId);
        session.IsActive = false;
        await _sessionRepository.UpdateAsync(session);
        _logger.LogInformation("Closed session: {SessionId}", sessionId);
    }

    public async Task CloseAllSessionsAsync()
    {
        var sessions = await _sessionRepository.FindAsync(s => s.IsActive);
        foreach (var session in sessions)
        {
            session.IsActive = false;
            await _sessionRepository.UpdateAsync(session);
        }
        
        _webDriverService.CloseAllSessions();
        _logger.LogInformation("Closed all sessions");
    }

    private async Task<WebSession> GetSessionAsync(Guid sessionId)
    {
        var session = await _sessionRepository.GetByIdAsync(sessionId);
        if (session == null || !session.IsActive)
        {
            throw new InvalidOperationException($"Session {sessionId} not found or inactive");
        }
        
        session.LastAccessedAt = DateTime.UtcNow;
        await _sessionRepository.UpdateAsync(session);
        
        return session;
    }
}
