using System.Collections.Concurrent;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing SSH file uploads with progress tracking using chunked transfers
    /// </summary>
    public class SshUploadService
    {
        private readonly ILogger<SshUploadService> _logger;
        private readonly SshChunkUploader _chunkUploader;
        private readonly ConcurrentDictionary<string, SshUploadProgress> _uploads = new();
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokens = new();

        public SshUploadService(
            ILogger<SshUploadService> logger,
            SshChunkUploader chunkUploader)
        {
            _logger = logger;
            _chunkUploader = chunkUploader;
        }
        
        /// <summary>
        /// Resolve file path - if relative, resolve relative to current directory (workspace)
        /// </summary>
        private static string ResolveFilePath(string filePath)
        {
            if (Path.IsPathRooted(filePath))
                return filePath;
            
            // Resolve relative to current working directory
            return Path.GetFullPath(filePath);
        }

        /// <summary>
        /// Start an SSH upload
        /// </summary>
        public async Task<SshUploadResponse> StartUploadAsync(SshUploadRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                _logger.LogInformation("Starting SSH upload: {UploadId} from {LocalPath} to {User}@{Host}:{RemotePath}", 
                    request.UploadId, request.LocalPath, request.User, request.Host, request.RemotePath);

                if (_uploads.ContainsKey(request.UploadId))
                {
                    return new SshUploadResponse
                    {
                        Success = false,
                        Error = $"Upload with ID '{request.UploadId}' already exists"
                    };
                }

                var progress = new SshUploadProgress
                {
                    Id = request.UploadId,
                    Host = request.Host,
                    RemotePath = request.RemotePath,
                    LocalPath = request.LocalPath,
                    Status = "Starting",
                    StartedAt = DateTime.Now,
                    TotalBytes = 0,
                    UploadedBytes = 0,
                    ProgressPercentage = 0
                };

                _uploads.TryAdd(request.UploadId, progress);

                var cts = new CancellationTokenSource();
                _cancellationTokens.TryAdd(request.UploadId, cts);

                _ = Task.Run(async () => await UploadFileAsync(request, progress, cts.Token), cts.Token);

                if (request.WaitSeconds > 0)
                {
                    return await WaitForUploadAsync(request.UploadId, request.WaitSeconds, cancellationToken);
                }

                return new SshUploadResponse
                {
                    Success = true,
                    Message = "Upload started",
                    Progress = progress
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start SSH upload: {UploadId}", request.UploadId);
                return new SshUploadResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Get SSH upload progress
        /// </summary>
        public async Task<SshUploadResponse> GetProgressAsync(string uploadId, int waitSeconds = 0, CancellationToken cancellationToken = default)
        {
            try
            {
                if (!_uploads.TryGetValue(uploadId, out var progress))
                {
                    return new SshUploadResponse
                    {
                        Success = false,
                        Error = $"Upload with ID '{uploadId}' not found"
                    };
                }

                if (waitSeconds > 0)
                {
                    return await WaitForUploadAsync(uploadId, waitSeconds, cancellationToken);
                }

                return new SshUploadResponse
                {
                    Success = true,
                    Progress = progress
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get SSH upload progress: {UploadId}", uploadId);
                return new SshUploadResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Wait for upload to complete or timeout
        /// </summary>
        private async Task<SshUploadResponse> WaitForUploadAsync(string uploadId, int waitSeconds, CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;
            var timeout = TimeSpan.FromSeconds(waitSeconds);

            while (true)
            {
                if (!_uploads.TryGetValue(uploadId, out var progress))
                {
                    return new SshUploadResponse
                    {
                        Success = false,
                        Error = $"Upload with ID '{uploadId}' not found"
                    };
                }

                if (progress.Status == "Completed")
                {
                    return new SshUploadResponse
                    {
                        Success = true,
                        Progress = progress
                    };
                }

                if (progress.Status == "Failed")
                {
                    return new SshUploadResponse
                    {
                        Success = false,
                        Error = progress.Error ?? "Upload failed",
                        Progress = progress
                    };
                }

                if (DateTime.Now - startTime >= timeout)
                {
                    return new SshUploadResponse
                    {
                        Success = true,
                        Message = "Wait timeout reached, upload still in progress",
                        Progress = progress
                    };
                }

                await Task.Delay(100, cancellationToken);
            }
        }

        /// <summary>
        /// Cancel an SSH upload
        /// </summary>
        public Task<SshUploadResponse> CancelUploadAsync(string uploadId)
        {
            try
            {
                if (_cancellationTokens.TryGetValue(uploadId, out var cts))
                {
                    cts.Cancel();
                    cts.Dispose();
                    _cancellationTokens.TryRemove(uploadId, out _);

                    if (_uploads.TryGetValue(uploadId, out var progress))
                    {
                        progress.Status = "Cancelled";
                        progress.CompletedAt = DateTime.Now;
                    }

                    _logger.LogInformation("SSH upload cancelled: {UploadId}", uploadId);
                }

                return Task.FromResult(new SshUploadResponse
                {
                    Success = true,
                    Message = "Upload cancelled",
                    Progress = _uploads.GetValueOrDefault(uploadId)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to cancel SSH upload: {UploadId}", uploadId);
                return Task.FromResult(new SshUploadResponse
                {
                    Success = false,
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// List all SSH uploads
        /// </summary>
        public ListSshUploadsResponse ListUploads()
        {
            try
            {
                return new ListSshUploadsResponse
                {
                    Success = true,
                    Uploads = _uploads.Values.ToList()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to list SSH uploads");
                return new ListSshUploadsResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Upload file implementation using ssh_run (SSH.NET) with base64 encoding
        /// </summary>
        private async Task UploadFileAsync(SshUploadRequest request, SshUploadProgress progress, CancellationToken cancellationToken)
        {
            try
            {
                progress.Status = "Connecting";

                // Resolve local path to absolute path
                var localPath = ResolveFilePath(request.LocalPath);
                
                progress.LocalPath = localPath;

                // Get local file size
                if (!File.Exists(localPath))
                {
                    throw new FileNotFoundException($"Local file not found: {localPath}");
                }

                // Try scp first (faster, no base64 overhead), fall back to base64 chunked upload if scp not available
                try
                {
                    await _chunkUploader.UploadFileViaScpAsync(
                        request.Host,
                        request.Port,
                        request.User,
                        request.Password,
                        request.PrivateKeyPath,
                        request.StrictHostKeyChecking,
                        request.HostKeyFingerprint,
                        localPath,
                        request.RemotePath,
                        progress,
                        cancellationToken);
                }
                catch (FileNotFoundException) when (File.Exists(localPath))
                {
                    // scp command not found, fall back to base64 chunked upload
                    _logger.LogInformation("scp command not available, using base64 chunked upload");
                    await _chunkUploader.UploadFileViaSshRunAsync(
                        request.Host,
                        request.Port,
                        request.User,
                        request.Password,
                        request.PrivateKeyPath,
                        request.StrictHostKeyChecking,
                        request.HostKeyFingerprint,
                        localPath,
                        request.RemotePath,
                        progress,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                progress.Status = "Cancelled";
                progress.CompletedAt = DateTime.Now;
                _logger.LogInformation("SSH upload cancelled: {UploadId}", request.UploadId);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "SSH upload failed: {UploadId}", request.UploadId);
            }
            finally
            {
                _cancellationTokens.TryRemove(request.UploadId, out _);
            }
        }
    }
}








