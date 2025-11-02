namespace AutomationAPI.Shared.Application.DTOs;

/// <summary>
/// Request DTO for web navigation
/// </summary>
public class NavigateRequestDto
{
    public string Url { get; set; } = string.Empty;
    public int WaitSeconds { get; set; } = 2;
}

/// <summary>
/// Request DTO for clicking elements
/// </summary>
public class ClickRequestDto
{
    public string? Selector { get; set; }
    public int? X { get; set; }
    public int? Y { get; set; }
}

/// <summary>
/// Request DTO for filling form fields
/// </summary>
public class FillFormRequestDto
{
    public string Selector { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

/// <summary>
/// Request DTO for form submission
/// </summary>
public class SubmitFormRequestDto
{
    public string FormSelector { get; set; } = "form";
}

/// <summary>
/// Request DTO for JavaScript execution
/// </summary>
public class ExecuteScriptRequestDto
{
    public string Script { get; set; } = string.Empty;
    public int WaitSeconds { get; set; } = 1;
}

/// <summary>
/// Unified request DTO for screenshots (supports full page, cropped, with/without grid, auto-paste)
/// </summary>
public class ScreenshotRequestDto
{
    /// <summary>
    /// Top-left X coordinate for cropping (optional). If not provided or all coordinates are 0, takes full page screenshot.
    /// </summary>
    public int? X1 { get; set; }
    
    /// <summary>
    /// Top-left Y coordinate for cropping (optional). If not provided or all coordinates are 0, takes full page screenshot.
    /// </summary>
    public int? Y1 { get; set; }
    
    /// <summary>
    /// Bottom-right X coordinate for cropping (optional, inclusive). If not provided or all coordinates are 0, takes full page screenshot.
    /// </summary>
    public int? X2 { get; set; }
    
    /// <summary>
    /// Bottom-right Y coordinate for cropping (optional, inclusive). If not provided or all coordinates are 0, takes full page screenshot.
    /// </summary>
    public int? Y2 { get; set; }
    
    /// <summary>
    /// If true, adds grid lines through the image every 50px with 1px width. Rulers with numbers are always present regardless of this parameter.
    /// </summary>
    public bool? Grid { get; set; }
    
    /// <summary>
    /// Optional prompt for AI analysis (used with auto-paste)
    /// </summary>
    public string? Prompt { get; set; }
    
    /// <summary>
    /// Optional role to send screenshot to (used with auto-paste). If not specified, sends to first registered window.
    /// </summary>
    public string? Role { get; set; }
}

/// <summary>
/// Request DTO for waiting for elements
/// </summary>
public class WaitForElementRequestDto
{
    public string Selector { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 10;
}

/// <summary>
/// Request DTO for getting rendered HTML
/// </summary>
public class GetRenderedHtmlRequestDto
{
    public int WaitSeconds { get; set; } = 2;
}

/// <summary>
/// Request DTO for downloading resource bytes
/// </summary>
public class GetBytesRequestDto
{
    public string Url { get; set; } = string.Empty;
    public string? BaseUrl { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// Response DTO for web actions
/// </summary>
public class WebActionResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Data { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for page information
/// </summary>
public class PageInfoResponseDto
{
    public bool Success { get; set; }
    public string? Title { get; set; }
    public string? Url { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for network requests
/// </summary>
public class NetworkRequestsResponseDto
{
    public bool Success { get; set; }
    public List<NetworkRequestDto> NetworkRequests { get; set; } = new();
    public int Count { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for console errors
/// </summary>
public class ConsoleErrorsResponseDto
{
    public bool Success { get; set; }
    public List<ConsoleErrorDto> ConsoleErrors { get; set; } = new();
    public int Count { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for console logs
/// </summary>
public class ConsoleLogsResponseDto
{
    public bool Success { get; set; }
    public List<ConsoleLogDto> ConsoleLogs { get; set; } = new();
    public int Count { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for detailed logs
/// </summary>
public class DetailedLogsResponseDto
{
    public bool Success { get; set; }
    public List<NetworkRequestDto> NetworkRequests { get; set; } = new();
    public List<NetworkRequestDto> ApiCalls { get; set; } = new();
    public List<ConsoleErrorDto> ConsoleErrors { get; set; } = new();
    public List<ConsoleErrorDto> ActualErrors { get; set; } = new();
    public int NetworkCount { get; set; }
    public int ApiCallsCount { get; set; }
    public int ConsoleErrorsCount { get; set; }
    public int ActualErrorsCount { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for rendered HTML
/// </summary>
public class RenderedHtmlResponseDto
{
    public bool Success { get; set; }
    public string? Html { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response DTO for resource bytes
/// </summary>
public class ResourceBytesResponseDto
{
    public bool Success { get; set; }
    public string? Base64 { get; set; }
    public string? ContentType { get; set; }
    public string? FileName { get; set; }
    public int Length { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// DTO for network requests
/// </summary>
public class NetworkRequestDto
{
    public string Url { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public Dictionary<string, string> Headers { get; set; } = new();
    public long Timestamp { get; set; }
}

/// <summary>
/// DTO for console errors
/// </summary>
public class ConsoleErrorDto
{
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int LineNumber { get; set; }
    public long Timestamp { get; set; }
}

/// <summary>
/// DTO for console logs
/// </summary>
public class ConsoleLogDto
{
    public string Message { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int LineNumber { get; set; }
    public long Timestamp { get; set; }
}
