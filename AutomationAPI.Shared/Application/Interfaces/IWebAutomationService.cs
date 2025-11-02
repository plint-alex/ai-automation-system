using AutomationAPI.Shared.Domain.Entities;
using AutomationAPI.Shared.Domain.ValueObjects;

namespace AutomationAPI.Shared.Application.Interfaces;

/// <summary>
/// Service for web automation operations
/// </summary>
public interface IWebAutomationService
{
    Task<WebSession> CreateSessionAsync();
    Task NavigateToUrlAsync(Guid sessionId, string url);
    Task ClickElementAsync(Guid sessionId, string selector);
    Task ClickByCoordinatesAsync(Guid sessionId, int x, int y);
    Task FillFormFieldAsync(Guid sessionId, string selector, string value);
    Task SubmitFormAsync(Guid sessionId, string formSelector = "form");
    Task ExecuteJavaScriptAsync(Guid sessionId, string script);
    /// <summary>
    /// Unified screenshot method with auto-paste (supports full page and cropped screenshots)
    /// Coordinates default to 0,0,0,0 for full page if not provided
    /// </summary>
    Task TakeScreenshotWithAutoPasteAsync(Guid sessionId, int x1 = 0, int y1 = 0, int x2 = 0, int y2 = 0, bool grid = false, string? prompt = null, string? role = null);
    Task WaitForElementAsync(Guid sessionId, string selector, int timeoutSeconds = 10);
    Task UploadFileAsync(Guid sessionId, string selector, string filePath);
    Task<string> GetPageTitleAsync(Guid sessionId);
    Task<string> GetPageUrlAsync(Guid sessionId);
    Task<string> GetRenderedHtmlAsync(Guid sessionId, int waitMilliseconds = 0);
    Task<List<NetworkRequest>> GetNetworkRequestsAsync(Guid sessionId);
    Task<List<ConsoleLog>> GetConsoleLogsAsync(Guid sessionId);
    Task<(byte[] Bytes, string? ContentType, string? FileName)> DownloadResourceBytesAsync(Guid sessionId, string url, string? baseUrl = null, int timeoutSeconds = 30);
    Task CloseSessionAsync(Guid sessionId);
    Task CloseAllSessionsAsync();
}
