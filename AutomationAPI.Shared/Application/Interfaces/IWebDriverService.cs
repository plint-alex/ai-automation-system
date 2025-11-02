using AutomationAPI.Shared.Domain.ValueObjects;

namespace AutomationAPI.Shared.Application.Interfaces;

/// <summary>
/// Service for WebDriver operations
/// </summary>
public interface IWebDriverService
{
    Task NavigateToUrlAsync(string url);
    Task ClickElementAsync(string selector);
    Task ClickByCoordinatesAsync(int x, int y);
    Task FillFormFieldAsync(string selector, string value);
    Task SubmitFormAsync(string formSelector = "form");
    Task ExecuteJavaScriptAsync(string script);
    Task<byte[]> TakeScreenshotAsync(bool fullPage = false);
    Task<byte[]> TakeCroppedScreenshotAsync(int x1, int y1, int x2, int y2, bool grid);
    Task CopyScreenshotAndAutoPasteAsync(bool fullPage = false, string? prompt = null, string? role = null);
    Task CopyCroppedScreenshotAndAutoPasteAsync(int x1, int y1, int x2, int y2, bool grid, string? prompt = null, string? role = null);
    Task WaitForElementAsync(string selector, int timeoutSeconds = 10);
    Task UploadFileAsync(string selector, string filePath);
    Task<string> GetPageTitleAsync();
    Task<string> GetPageUrlAsync();
    Task<string> GetRenderedHtmlAsync(int waitMilliseconds = 0);
    List<NetworkRequest> GetNetworkRequests();
    List<ConsoleLog> GetConsoleLogs();
    Task<(byte[] Bytes, string? ContentType, string? FileName)> DownloadResourceBytesAsync(string url, string? baseUrl = null, int timeoutSeconds = 30);
    int CloseAllSessions();
}
