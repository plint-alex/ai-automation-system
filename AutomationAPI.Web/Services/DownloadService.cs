using System.Collections.Concurrent;
using System.Net.Http;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing file downloads with progress tracking
    /// </summary>
    public class DownloadService
    {
        private readonly ConcurrentDictionary<string, DownloadProgress> _downloads = new();
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokens = new();
        private readonly ILogger<DownloadService> _logger;
        private readonly HttpClient _httpClient;

        public DownloadService(ILogger<DownloadService> logger, IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.Timeout = TimeSpan.FromMinutes(30); // 30 minute timeout for downloads
        }

        /// <summary>
        /// Start a download
        /// </summary>
        public async Task<DownloadResponse> StartDownloadAsync(DownloadRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                _logger.LogInformation("Starting download: {DownloadId} from {Url}", request.DownloadId, request.Url);

                if (_downloads.ContainsKey(request.DownloadId))
                {
                    return new DownloadResponse
                    {
                        Success = false,
                        Error = $"Download with ID '{request.DownloadId}' already exists"
                    };
                }

                var progress = new DownloadProgress
                {
                    Id = request.DownloadId,
                    Url = request.Url,
                    FilePath = request.FilePath,
                    Status = "Starting",
                    StartedAt = DateTime.Now,
                    TotalBytes = 0,
                    DownloadedBytes = 0,
                    ProgressPercentage = 0
                };

                _downloads.TryAdd(request.DownloadId, progress);

                var cts = new CancellationTokenSource();
                _cancellationTokens.TryAdd(request.DownloadId, cts);

                _ = Task.Run(async () => await DownloadFileAsync(request, progress, cts.Token), cts.Token);

                if (request.WaitSeconds > 0)
                {
                    return await WaitForDownloadAsync(request.DownloadId, request.WaitSeconds, cancellationToken);
                }

                return new DownloadResponse
                {
                    Success = true,
                    Message = "Download started",
                    Progress = progress
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start download: {DownloadId}", request.DownloadId);
                return new DownloadResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Get download progress
        /// </summary>
        public async Task<DownloadResponse> GetProgressAsync(string downloadId, int waitSeconds = 0, CancellationToken cancellationToken = default)
        {
            try
            {
                if (!_downloads.TryGetValue(downloadId, out var progress))
                {
                    return new DownloadResponse
                    {
                        Success = false,
                        Error = $"Download with ID '{downloadId}' not found"
                    };
                }

                if (waitSeconds > 0)
                {
                    return await WaitForDownloadAsync(downloadId, waitSeconds, cancellationToken);
                }

                return new DownloadResponse
                {
                    Success = true,
                    Progress = progress
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get download progress: {DownloadId}", downloadId);
                return new DownloadResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Wait for download to complete or timeout
        /// </summary>
        private async Task<DownloadResponse> WaitForDownloadAsync(string downloadId, int waitSeconds, CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;
            var timeout = TimeSpan.FromSeconds(waitSeconds);

            while (true)
            {
                if (!_downloads.TryGetValue(downloadId, out var progress))
                {
                    return new DownloadResponse
                    {
                        Success = false,
                        Error = $"Download with ID '{downloadId}' not found"
                    };
                }

                if (progress.Status == "Completed")
                {
                    return new DownloadResponse
                    {
                        Success = true,
                        Progress = progress
                    };
                }

                if (progress.Status == "Failed")
                {
                    return new DownloadResponse
                    {
                        Success = false,
                        Error = progress.Error ?? "Download failed",
                        Progress = progress
                    };
                }

                if (DateTime.Now - startTime >= timeout)
                {
                    return new DownloadResponse
                    {
                        Success = true,
                        Message = "Wait timeout reached, download still in progress",
                        Progress = progress
                    };
                }

                await Task.Delay(100, cancellationToken);
            }
        }

        /// <summary>
        /// Cancel a download
        /// </summary>
        public Task<DownloadResponse> CancelDownloadAsync(string downloadId)
        {
            try
            {
                if (_cancellationTokens.TryGetValue(downloadId, out var cts))
                {
                    cts.Cancel();
                    cts.Dispose();
                    _cancellationTokens.TryRemove(downloadId, out _);

                    if (_downloads.TryGetValue(downloadId, out var progress))
                    {
                        progress.Status = "Cancelled";
                        progress.CompletedAt = DateTime.Now;
                    }

                    _logger.LogInformation("Download cancelled: {DownloadId}", downloadId);
                }

                return Task.FromResult(new DownloadResponse
                {
                    Success = true,
                    Message = "Download cancelled",
                    Progress = _downloads.GetValueOrDefault(downloadId)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to cancel download: {DownloadId}", downloadId);
                return Task.FromResult(new DownloadResponse
                {
                    Success = false,
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// List all downloads
        /// </summary>
        public ListDownloadsResponse ListDownloads()
        {
            try
            {
                return new ListDownloadsResponse
                {
                    Success = true,
                    Downloads = _downloads.Values.ToList()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to list downloads");
                return new ListDownloadsResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Download file implementation with progress
        /// </summary>
        private async Task DownloadFileAsync(DownloadRequest request, DownloadProgress progress, CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;

            try
            {
                progress.Status = "Downloading";

                var response = await _httpClient.GetAsync(request.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();

                progress.TotalBytes = response.Content.Headers.ContentLength ?? 0;

                var directory = Path.GetDirectoryName(request.FilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using var fileStream = new FileStream(request.FilePath, FileMode.Create, FileAccess.Write, FileShare.None);
                using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);

                long downloadedBytes = 0;
                var lastUpdateTime = DateTime.Now;
                DateTime now = DateTime.Now;

                var buffer = new byte[8192];
                int bytesRead;

                while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
                {
                    await fileStream.WriteAsync(buffer, 0, bytesRead, cancellationToken);
                    
                    downloadedBytes += bytesRead;
                    progress.DownloadedBytes = downloadedBytes;

                    if (progress.TotalBytes > 0)
                    {
                        progress.ProgressPercentage = (double)downloadedBytes / progress.TotalBytes * 100;
                    }

                    now = DateTime.Now;
                    if ((now - lastUpdateTime).TotalSeconds >= 1.0)
                    {
                        var elapsed = now.Subtract(startTime);
                        if (elapsed.TotalSeconds > 0)
                        {
                            progress.DownloadSpeedBytesPerSecond = downloadedBytes / elapsed.TotalSeconds;
                        }
                        lastUpdateTime = now;
                    }
                }

                progress.Status = "Completed";
                progress.CompletedAt = DateTime.Now;
                progress.ProgressPercentage = 100;
                
                if ((now - startTime).TotalSeconds > 0)
                {
                    progress.DownloadSpeedBytesPerSecond = downloadedBytes / (now - startTime).TotalSeconds;
                }

                _logger.LogInformation("Download completed: {DownloadId} - {Bytes} bytes", request.DownloadId, downloadedBytes);
            }
            catch (OperationCanceledException)
            {
                progress.Status = "Cancelled";
                progress.CompletedAt = DateTime.Now;
                _logger.LogInformation("Download cancelled: {DownloadId}", request.DownloadId);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "Download failed: {DownloadId}", request.DownloadId);
            }
            finally
            {
                _cancellationTokens.TryRemove(request.DownloadId, out _);
            }
        }
    }
}
