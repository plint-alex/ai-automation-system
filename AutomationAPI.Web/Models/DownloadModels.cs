namespace AutomationAPI.Models
{
    /// <summary>
    /// Request to start a download
    /// </summary>
    public class StartDownloadRequest
    {
        public string DownloadId { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
    }

    /// <summary>
    /// Response for download operations
    /// </summary>
    public class DownloadResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string? Message { get; set; }
        public DownloadProgress? Progress { get; set; }
    }

    /// <summary>
    /// Download progress information
    /// </summary>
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

    /// <summary>
    /// Response for listing all downloads
    /// </summary>
    public class ListDownloadsResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public List<DownloadProgress> Downloads { get; set; } = new();
    }
}

