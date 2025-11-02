using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Domain.ValueObjects;
using AutomationAPI.Services;

namespace AutomationAPI.Infrastructure.Services;

/// <summary>
/// Adapter for the existing WebDriverService to implement the new interface
/// </summary>
public class WebDriverServiceAdapter : IWebDriverService
{
    private readonly WebDriverService _webDriverService;

    public WebDriverServiceAdapter(WebDriverService webDriverService)
    {
        _webDriverService = webDriverService;
    }

    public async Task NavigateToUrlAsync(string url)
    {
        await _webDriverService.NavigateToUrlAsync(url);
    }

    public async Task ClickElementAsync(string selector)
    {
        await _webDriverService.ClickElementAsync(selector);
    }

    public async Task ClickByCoordinatesAsync(int x, int y)
    {
        await _webDriverService.ClickByCoordinatesAsync(x, y);
    }

    public async Task FillFormFieldAsync(string selector, string value)
    {
        await _webDriverService.FillFormFieldAsync(selector, value);
    }

    public async Task SubmitFormAsync(string formSelector = "form")
    {
        await _webDriverService.SubmitFormAsync(formSelector);
    }

    public async Task ExecuteJavaScriptAsync(string script)
    {
        await _webDriverService.ExecuteJavaScriptAsync(script);
    }

    public async Task<byte[]> TakeScreenshotAsync(bool fullPage = false)
    {
        return await _webDriverService.TakeScreenshotAsync(fullPage);
    }

    public async Task<byte[]> TakeCroppedScreenshotAsync(int x1, int y1, int x2, int y2, bool grid)
    {
        return await _webDriverService.TakeCroppedScreenshotAsync(x1, y1, x2, y2, grid);
    }

    public async Task CopyScreenshotAndAutoPasteAsync(bool fullPage = false, string? prompt = null, string? role = null)
    {
        await _webDriverService.CopyScreenshotAndAutoPasteAsync(fullPage, prompt, role);
    }

    public async Task CopyCroppedScreenshotAndAutoPasteAsync(int x1, int y1, int x2, int y2, bool grid, string? prompt = null, string? role = null)
    {
        await _webDriverService.CopyCroppedScreenshotAndAutoPasteAsync(x1, y1, x2, y2, grid, prompt, role);
    }

    public async Task WaitForElementAsync(string selector, int timeoutSeconds = 10)
    {
        await _webDriverService.WaitForElementAsync(selector, timeoutSeconds);
    }

    public async Task UploadFileAsync(string selector, string filePath)
    {
        await _webDriverService.UploadFileAsync(selector, filePath);
    }

    public async Task<string> GetPageTitleAsync()
    {
        return await _webDriverService.GetPageTitleAsync();
    }

    public async Task<string> GetPageUrlAsync()
    {
        return await _webDriverService.GetPageUrlAsync();
    }

    public async Task<string> GetRenderedHtmlAsync(int waitMilliseconds = 0)
    {
        return await _webDriverService.GetRenderedHtmlAsync(waitMilliseconds);
    }

    public List<NetworkRequest> GetNetworkRequests()
    {
        var requests = _webDriverService.GetNetworkRequests();
        return requests.Select(r => new NetworkRequest
        {
            Url = r.Url,
            Method = r.Method,
            StatusCode = r.StatusCode,
            ResponseBody = r.ResponseBody,
            Headers = r.Headers,
            Timestamp = r.Timestamp
        }).ToList();
    }

    public List<ConsoleLog> GetConsoleLogs()
    {
        var logs = _webDriverService.GetConsoleLogs();
        return logs.Select(l => new ConsoleLog
        {
            Message = l.Message,
            Level = l.Level,
            Source = l.Source,
            LineNumber = l.LineNumber,
            Timestamp = l.Timestamp
        }).ToList();
    }

    public async Task<(byte[] Bytes, string? ContentType, string? FileName)> DownloadResourceBytesAsync(string url, string? baseUrl = null, int timeoutSeconds = 30)
    {
        return await _webDriverService.DownloadResourceBytesAsync(url, baseUrl, timeoutSeconds);
    }

    public int CloseAllSessions()
    {
        return _webDriverService.CloseAllSessions();
    }
}
