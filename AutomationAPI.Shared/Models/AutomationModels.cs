namespace AutomationAPI.Shared.Models
{
    // Web Automation Models
    public class NavigateRequest
    {
        public string Url { get; set; } = string.Empty;
        public int WaitSeconds { get; set; } = 2;
    }

    public class ClickRequest
    {
        public string? Selector { get; set; }
        public int? X { get; set; }
        public int? Y { get; set; }
    }

    public class FillFormRequest
    {
        public string Selector { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class SubmitFormRequest
    {
        public string FormSelector { get; set; } = "form";
    }

    public class ExecuteScriptRequest
    {
        public string Script { get; set; } = string.Empty;
        public int WaitSeconds { get; set; } = 1;
    }

    public class ScreenshotRequest
    {
        public bool FullPage { get; set; } = false;
        // Optional message to type after auto-paste
        public string? Prompt { get; set; }
    }

    public class CroppedScreenshotRequest
    {
        /// <summary>
        /// Top-left X coordinate (absolute from full page). Use 0 with y1=0, x2=0, y2=0 for full page.
        /// </summary>
        public int X1 { get; set; }
        
        /// <summary>
        /// Top-left Y coordinate (absolute from full page). Use 0 with x1=0, x2=0, y2=0 for full page.
        /// </summary>
        public int Y1 { get; set; }
        
        /// <summary>
        /// Bottom-right X coordinate (absolute from full page, inclusive). Use 0 with x1=0, y1=0, y2=0 for full page.
        /// </summary>
        public int X2 { get; set; }
        
        /// <summary>
        /// Bottom-right Y coordinate (absolute from full page, inclusive). Use 0 with x1=0, y1=0, x2=0 for full page.
        /// </summary>
        public int Y2 { get; set; }
        
        /// <summary>
        /// If true, adds rulers outside the image showing absolute coordinates. If false, returns image without rulers.
        /// </summary>
        public bool Grid { get; set; }
    }

    public class WebActionResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Data { get; set; }
        public string? Error { get; set; }
    }

    public class ScreenshotResponse
    {
        public bool Success { get; set; }
        public string? Base64Image { get; set; }
        public string? FileName { get; set; }
        public string? Error { get; set; }
    }

    public class PageInfoResponse
    {
        public bool Success { get; set; }
        public string? Title { get; set; }
        public string? Url { get; set; }
        public string? Error { get; set; }
    }

    public class NetworkRequestsResponse
    {
        public bool Success { get; set; }
        public List<NetworkRequest> NetworkRequests { get; set; } = new List<NetworkRequest>();
        public int Count { get; set; }
        public string? Error { get; set; }
    }

    public class ConsoleErrorsResponse
    {
        public bool Success { get; set; }
        public List<ConsoleError> ConsoleErrors { get; set; } = new List<ConsoleError>();
        public int Count { get; set; }
        public string? Error { get; set; }
    }

    public class NetworkRequest
    {
        public string Url { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public int StatusCode { get; set; }
        public string ResponseBody { get; set; } = string.Empty;
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
        public long Timestamp { get; set; }
    }

    public class ConsoleError
    {
        public string Message { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public int LineNumber { get; set; }
        public long Timestamp { get; set; }
    }

    public class DetailedLogsResponse
    {
        public bool Success { get; set; }
        public List<NetworkRequest> NetworkRequests { get; set; } = new List<NetworkRequest>();
        public List<NetworkRequest> ApiCalls { get; set; } = new List<NetworkRequest>();
        public List<ConsoleError> ConsoleErrors { get; set; } = new List<ConsoleError>();
        public List<ConsoleError> ActualErrors { get; set; } = new List<ConsoleError>();
        public int NetworkCount { get; set; }
        public int ApiCallsCount { get; set; }
        public int ConsoleErrorsCount { get; set; }
        public int ActualErrorsCount { get; set; }
        public string? Error { get; set; }
    }

    public class ConsoleLogsResponse
    {
        public bool Success { get; set; }
        public List<ConsoleLog> ConsoleLogs { get; set; } = new List<ConsoleLog>();
        public int Count { get; set; }
        public string? Error { get; set; }
    }

    public class ConsoleLog
    {
        public string Message { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public int LineNumber { get; set; }
        public long Timestamp { get; set; }
    }

    // Automation Workflow Models
    public class FormAutomationRequest
    {
        public string Url { get; set; } = string.Empty;
        public List<FormField> FormFields { get; set; } = new();
        public string FormSelector { get; set; } = "form";
        public int WaitSeconds { get; set; } = 2;
    }

    public class FormField
    {
        public string Selector { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class CompleteWorkflowRequest
    {
        public string Url { get; set; } = string.Empty;
        public List<FormField>? FormFields { get; set; }
        public string? JavaScript { get; set; }
        public List<string>? ClickSelectors { get; set; }
        public List<ClickCoordinate>? ClickCoordinates { get; set; }
        public string? FormSelector { get; set; }
        public bool FullPageScreenshot { get; set; } = false;
        public int WaitSeconds { get; set; } = 2;
    }

    public class ClickCoordinate
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public class MultiStepRequest
    {
        public string Url { get; set; } = string.Empty;
        public List<AutomationStep> Steps { get; set; } = new();
        public int WaitSeconds { get; set; } = 2;
    }

    public class AutomationStep
    {
        public string Action { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Selector { get; set; }
        public string? Value { get; set; }
        public string? Script { get; set; }
        public int? X { get; set; }
        public int? Y { get; set; }
        public int WaitSeconds { get; set; } = 1;
    }

    public class MultiStepResponse
    {
        public bool Success { get; set; }
        public List<StepResult> Results { get; set; } = new();
        public List<string> Screenshots { get; set; } = new();
        public string? Error { get; set; }
    }

    public class StepResult
    {
        public string Step { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string? Error { get; set; }
    }

    public class WaitForElementRequest
    {
        public string Selector { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; } = 10;
    }

    public class GetRenderedHtmlRequest
    {
        public int WaitSeconds { get; set; } = 2;
    }

    public class RenderedHtmlResponse
    {
        public bool Success { get; set; }
        public string? Html { get; set; }
        public string? Error { get; set; }
    }

    public class GetBytesRequest
    {
        public string Url { get; set; } = string.Empty; // absolute or relative
        public string? BaseUrl { get; set; } // optional fallback to resolve relative URLs
        public int TimeoutSeconds { get; set; } = 30;
    }

    public class ResourceBytesResponse
    {
        public bool Success { get; set; }
        public string? Base64 { get; set; }
        public string? ContentType { get; set; }
        public string? FileName { get; set; }
        public int Length { get; set; }
        public string? Error { get; set; }
    }

    // Process Management Models
    public class StartProcessRequest
    {
        public string ProcessId { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string? Arguments { get; set; }
        public bool RunAsAdministrator { get; set; } = false;
    }

    public class StartProcessResponse
    {
        public bool Success { get; set; }
        public string? ProcessId { get; set; }
        public string? Message { get; set; }
        public string? Error { get; set; }
    }

    public class ProcessInputRequest
    {
        public string? Text { get; set; }
        public bool AddNewline { get; set; } = true;
        public int TimeoutSeconds { get; set; } = 0;
    }

    public class ProcessOutputResponse
    {
        public bool Success { get; set; }
        public string? Output { get; set; }
        public bool IsRunning { get; set; }
        public string? Error { get; set; }
    }

    public class ProcessOutputRequest
    {
        public int TimeoutSeconds { get; set; } = 0;
    }

    public class StopProcessRequest
    {
        public bool Force { get; set; } = false;
    }

    public class ProcessSummary
    {
        public string ProcessId { get; set; } = string.Empty;
        public int Pid { get; set; }
        public bool IsRunning { get; set; }
    }

    public class ProcessListResponse
    {
        public bool Success { get; set; }
        public List<ProcessSummary> Processes { get; set; } = new List<ProcessSummary>();
        public int Count { get; set; }
        public string? Error { get; set; }
    }

    public class StartPowerShellRequest
    {
        public string? ProcessId { get; set; }
        public string? WorkingDirectory { get; set; }
        public bool UseLegacy { get; set; } = false;
        public bool RunAsAdministrator { get; set; } = false;
        public int TimeoutSeconds { get; set; } = 0;
    }

    // SSH Models
    public class SshRunRequest
    {
        public string Host { get; set; } = string.Empty; // hostname or IP
        public int Port { get; set; } = 22;
        public string User { get; set; } = string.Empty;
        public string Command { get; set; } = string.Empty;
        public string? Password { get; set; } // optional; requires plink for non-interactive usage
        public string? PrivateKeyPath { get; set; } // optional OpenSSH/PPK key path
        public int WaitSeconds { get; set; } = 0;
        public bool UsePlink { get; set; } = false; // force PuTTY plink usage (useful when only password is available)
        public bool StrictHostKeyChecking { get; set; } = false; // if false, auto-accepts host key
        // Optional PuTTY host key fingerprint to pin server identity when using plink (-hostkey)
        public string? HostKeyFingerprint { get; set; }
        // Use managed SSH client (SSH.NET) instead of external ssh/plink
        public bool UseManaged { get; set; } = false;
    }

    public class SshRunResponse
    {
        public bool Success { get; set; }
        public string Stdout { get; set; } = string.Empty;
        public string Stderr { get; set; } = string.Empty;
        public int ExitCode { get; set; }
        public string? Error { get; set; }
    }

    public class SshFingerprintRequest
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 22;
        public int WaitSeconds { get; set; } = 0;
    }

    public class SshFingerprintResponse
    {
        public bool Success { get; set; }
        public string? Sha256 { get; set; }
        public string? Md5 { get; set; }
        public string? Algorithm { get; set; }
        public string? Error { get; set; }
    }

    public class SshFileTransferRequest
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 22;
        public string User { get; set; } = string.Empty;
        public string? Password { get; set; }
        public string? PrivateKeyPath { get; set; }
        public string LocalPath { get; set; } = string.Empty;
        public string RemotePath { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; } = 300;
        public bool UseManaged { get; set; } = true;
        public bool StrictHostKeyChecking { get; set; } = false;
        public string? HostKeyFingerprint { get; set; }
    }

    public class SshFileTransferResponse
    {
        public bool Success { get; set; }
        public long BytesTransferred { get; set; }
        public string? Error { get; set; }
    }

    // Download Models
    public class DownloadRequest
    {
        public string DownloadId { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public int WaitSeconds { get; set; } = 0;
    }

    public class DownloadResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string? Message { get; set; }
        public DownloadProgress? Progress { get; set; }
    }

    public class DownloadProgress
    {
        public string Id { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public long TotalBytes { get; set; }
        public long DownloadedBytes { get; set; }
        public double ProgressPercentage { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Error { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public TimeSpan? Duration => CompletedAt?.Subtract(StartedAt);
        public double? DownloadSpeedBytesPerSecond { get; set; }
    }

    public class ListDownloadsResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public List<DownloadProgress> Downloads { get; set; } = new();
    }

    // SSH Download Models
    public class SshDownloadRequest
    {
        public string DownloadId { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 22;
        public string User { get; set; } = string.Empty;
        public string? Password { get; set; }
        public string? PrivateKeyPath { get; set; }
        public string RemotePath { get; set; } = string.Empty;
        public string LocalPath { get; set; } = string.Empty;
        public bool UseManaged { get; set; } = true;
        public bool StrictHostKeyChecking { get; set; } = false;
        public string? HostKeyFingerprint { get; set; }
        public int WaitSeconds { get; set; } = 0;
    }

    public class SshDownloadResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string? Message { get; set; }
        public SshDownloadProgress? Progress { get; set; }
    }

    public class SshDownloadProgress
    {
        public string Id { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public string RemotePath { get; set; } = string.Empty;
        public string LocalPath { get; set; } = string.Empty;
        public long TotalBytes { get; set; }
        public long DownloadedBytes { get; set; }
        public double ProgressPercentage { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Error { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public TimeSpan? Duration => CompletedAt?.Subtract(StartedAt);
        public double? DownloadSpeedBytesPerSecond { get; set; }
    }

    public class ListSshDownloadsResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public List<SshDownloadProgress> Downloads { get; set; } = new();
    }

    // SSH Upload Models
    public class SshUploadRequest
    {
        public string UploadId { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 22;
        public string User { get; set; } = string.Empty;
        public string? Password { get; set; }
        public string? PrivateKeyPath { get; set; }
        public string RemotePath { get; set; } = string.Empty;
        public string LocalPath { get; set; } = string.Empty;
        public bool UseManaged { get; set; } = true;
        public bool StrictHostKeyChecking { get; set; } = false;
        public string? HostKeyFingerprint { get; set; }
        public int WaitSeconds { get; set; } = 0;
    }

    public class SshUploadResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string? Message { get; set; }
        public SshUploadProgress? Progress { get; set; }
    }

    public class SshUploadProgress
    {
        public string Id { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public string RemotePath { get; set; } = string.Empty;
        public string LocalPath { get; set; } = string.Empty;
        public long TotalBytes { get; set; }
        public long UploadedBytes { get; set; }
        public double ProgressPercentage { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Error { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public TimeSpan? Duration => CompletedAt?.Subtract(StartedAt);
        public double? UploadSpeedBytesPerSecond { get; set; }
    }

    public class ListSshUploadsResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public List<SshUploadProgress> Uploads { get; set; } = new();
    }

    // PDF/HTML Conversion Models
    public class PdfToHtmlRequest
    {
        public string InFilePath { get; set; } = string.Empty;
        public string? OutFilePath { get; set; }
    }

    public class PdfToHtmlResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string? HtmlContent { get; set; }
        public string? OutFilePath { get; set; }
    }

    public class HtmlToPdfRequest
    {
        public string InFilePath { get; set; } = string.Empty;
        public string? OutFilePath { get; set; }
    }

    public class HtmlToPdfResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string? OutFilePath { get; set; }
        public long? FileSizeBytes { get; set; }
    }
}
