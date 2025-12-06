using System.Collections.Concurrent;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing SSH file downloads with progress tracking using chunked transfers
    /// </summary>
    public class SshDownloadService
    {
        private readonly ILogger<SshDownloadService> _logger;
        private readonly SshChunkDownloader _chunkDownloader;
        private readonly ConcurrentDictionary<string, SshDownloadProgress> _downloads = new();
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokens = new();

        public SshDownloadService(
            ILogger<SshDownloadService> logger,
            SshChunkDownloader chunkDownloader)
        {
            _logger = logger;
            _chunkDownloader = chunkDownloader;
        }

        /// <summary>
        /// Start an SSH download
        /// </summary>
        public async Task<SshDownloadResponse> StartDownloadAsync(SshDownloadRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                _logger.LogInformation("Starting SSH download: {DownloadId} from {User}@{Host}:{RemotePath}", 
                    request.DownloadId, request.User, request.Host, request.RemotePath);

                if (_downloads.ContainsKey(request.DownloadId))
                {
                    return new SshDownloadResponse
                    {
                        Success = false,
                        Error = $"Download with ID '{request.DownloadId}' already exists"
                    };
                }

                var progress = new SshDownloadProgress
                {
                    Id = request.DownloadId,
                    Host = request.Host,
                    RemotePath = request.RemotePath,
                    LocalPath = request.LocalPath,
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

                return new SshDownloadResponse
                {
                    Success = true,
                    Message = "Download started",
                    Progress = progress
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start SSH download: {DownloadId}", request.DownloadId);
                return new SshDownloadResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Get SSH download progress
        /// </summary>
        public async Task<SshDownloadResponse> GetProgressAsync(string downloadId, int waitSeconds = 0, CancellationToken cancellationToken = default)
        {
            try
            {
                if (!_downloads.TryGetValue(downloadId, out var progress))
                {
                    return new SshDownloadResponse
                    {
                        Success = false,
                        Error = $"Download with ID '{downloadId}' not found"
                    };
                }

                if (waitSeconds > 0)
                {
                    return await WaitForDownloadAsync(downloadId, waitSeconds, cancellationToken);
                }

                return new SshDownloadResponse
                {
                    Success = true,
                    Progress = progress
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get SSH download progress: {DownloadId}", downloadId);
                return new SshDownloadResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Wait for download to complete or timeout
        /// </summary>
        private async Task<SshDownloadResponse> WaitForDownloadAsync(string downloadId, int waitSeconds, CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;
            var timeout = TimeSpan.FromSeconds(waitSeconds);

            while (true)
            {
                if (!_downloads.TryGetValue(downloadId, out var progress))
                {
                    return new SshDownloadResponse
                    {
                        Success = false,
                        Error = $"Download with ID '{downloadId}' not found"
                    };
                }

                if (progress.Status == "Completed")
                {
                    return new SshDownloadResponse
                    {
                        Success = true,
                        Progress = progress
                    };
                }

                if (progress.Status == "Failed")
                {
                    return new SshDownloadResponse
                    {
                        Success = false,
                        Error = progress.Error ?? "Download failed",
                        Progress = progress
                    };
                }

                if (DateTime.Now - startTime >= timeout)
                {
                    return new SshDownloadResponse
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
        /// Cancel an SSH download
        /// </summary>
        public Task<SshDownloadResponse> CancelDownloadAsync(string downloadId)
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

                    _logger.LogInformation("SSH download cancelled: {DownloadId}", downloadId);
                }

                return Task.FromResult(new SshDownloadResponse
                {
                    Success = true,
                    Message = "Download cancelled",
                    Progress = _downloads.GetValueOrDefault(downloadId)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to cancel SSH download: {DownloadId}", downloadId);
                return Task.FromResult(new SshDownloadResponse
                {
                    Success = false,
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// List all SSH downloads
        /// </summary>
        public ListSshDownloadsResponse ListDownloads()
        {
            try
            {
                return new ListSshDownloadsResponse
                {
                    Success = true,
                    Downloads = _downloads.Values.ToList()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to list SSH downloads");
                return new ListSshDownloadsResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Download file implementation using ssh_run (SSH.NET) with base64 encoding
        /// </summary>
        private async Task DownloadFileAsync(SshDownloadRequest request, SshDownloadProgress progress, CancellationToken cancellationToken)
        {
            try
            {
                progress.Status = "Connecting";

                // Resolve local path
                var resolvedLocalPath = Path.IsPathRooted(request.LocalPath) 
                    ? request.LocalPath 
                    : Path.GetFullPath(request.LocalPath);
                
                progress.LocalPath = resolvedLocalPath;

                // Ensure directory exists
                var directory = Path.GetDirectoryName(resolvedLocalPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Use ssh_run (SSH.NET) for more reliable downloads
                // Try scp first (faster, no base64 overhead), fall back to base64 chunked download if scp not available
                try
                {
                    await _chunkDownloader.DownloadFileViaScpAsync(
                        request.Host,
                        request.Port,
                        request.User,
                        request.Password,
                        request.PrivateKeyPath,
                        request.StrictHostKeyChecking,
                        request.HostKeyFingerprint,
                        request.RemotePath,
                        resolvedLocalPath,
                        progress,
                        cancellationToken);
                }
                catch (FileNotFoundException) when (File.Exists(resolvedLocalPath) == false)
                {
                    // scp command not found, fall back to base64 chunked download
                    _logger.LogInformation("scp command not available, using base64 chunked download");
                    await _chunkDownloader.DownloadFileViaSshRunAsync(
                        request.Host,
                        request.Port,
                        request.User,
                        request.Password,
                        request.PrivateKeyPath,
                        request.StrictHostKeyChecking,
                        request.HostKeyFingerprint,
                        request.RemotePath,
                        resolvedLocalPath,
                        progress,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                progress.Status = "Cancelled";
                progress.CompletedAt = DateTime.Now;
                _logger.LogInformation("SSH download cancelled: {DownloadId}", request.DownloadId);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "SSH download failed: {DownloadId}", request.DownloadId);
            }
            finally
            {
                _cancellationTokens.TryRemove(request.DownloadId, out _);
            }
        }

    }
}
