using System.Collections.Concurrent;
using System.Security.Cryptography;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;
using Renci.SshNet;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing SSH file downloads with progress tracking
    /// </summary>
    public class SshDownloadService
    {
        private readonly ILogger<SshDownloadService> _logger;
        private readonly ConcurrentDictionary<string, SshDownloadProgress> _downloads = new();
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokens = new();

        public SshDownloadService(ILogger<SshDownloadService> logger)
        {
            _logger = logger;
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
        /// Download file implementation with chunked progress
        /// </summary>
        private async Task DownloadFileAsync(SshDownloadRequest request, SshDownloadProgress progress, CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;

            try
            {
                progress.Status = "Connecting";
                var connectionInfo = BuildConnectionInfo(request);

                using var client = new ScpClient(connectionInfo);
                try
                {
                    if (!string.IsNullOrWhiteSpace(request.HostKeyFingerprint))
                    {
                        var expected = NormalizeSha256Fingerprint(request.HostKeyFingerprint);
                        client.HostKeyReceived += (s, e) =>
                        {
                            var actual = ComputeSha256Fingerprint(e.HostKey);
                            e.CanTrust = string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
                        };
                    }

                    progress.Status = "Downloading";
                    client.Connect();

                    // Expand ~ in remote path
                    var remotePath = request.RemotePath;
                    if (remotePath.StartsWith("~/"))
                    {
                        using var sshClientForHome = new SshClient(connectionInfo);
                        sshClientForHome.Connect();
                        var homeDirResult = sshClientForHome.RunCommand("echo $HOME");
                        
                        if (homeDirResult.ExitStatus == 0 && !string.IsNullOrWhiteSpace(homeDirResult.Result))
                        {
                            remotePath = remotePath.Replace("~", homeDirResult.Result.Trim());
                        }
                        sshClientForHome.Disconnect();
                    }

                    using var sshClient = new SshClient(connectionInfo);
                    sshClient.Connect();
                    var sizeCommand = sshClient.RunCommand($"stat -f%z \"{remotePath}\" 2>/dev/null || stat -c%s \"{remotePath}\" 2>/dev/null || echo 0");
                    sshClient.Disconnect();

                    if (long.TryParse(sizeCommand.Result.Trim(), out var fileSize))
                    {
                        progress.TotalBytes = fileSize;
                    }

                    var directory = Path.GetDirectoryName(request.LocalPath);
                    if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    long downloadedBytes = 0;
                    var lastUpdateTime = DateTime.Now;
                    DateTime now = DateTime.Now;

                    var fileInfo = new FileInfo(request.LocalPath);
                    
                    client.Downloading += (sender, e) =>
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            progress.Status = "Cancelled";
                            return;
                        }

                        downloadedBytes = e.Size;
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
                    };

                    await Task.Run(() => client.Download(remotePath, fileInfo), cancellationToken);

                    progress.Status = "Completed";
                    progress.CompletedAt = DateTime.Now;
                    progress.ProgressPercentage = 100;
                    
                    var finalSize = new FileInfo(request.LocalPath).Length;
                    if ((now - startTime).TotalSeconds > 0)
                    {
                        progress.DownloadSpeedBytesPerSecond = finalSize / (now - startTime).TotalSeconds;
                    }

                    _logger.LogInformation("SSH download completed: {DownloadId} - {Bytes} bytes", request.DownloadId, finalSize);
                }
                finally
                {
                    try { if (client.IsConnected) client.Disconnect(); } catch { }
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

        private Renci.SshNet.ConnectionInfo BuildConnectionInfo(SshDownloadRequest request)
        {
            var authMethods = new List<AuthenticationMethod>();
            
            if (!string.IsNullOrWhiteSpace(request.PrivateKeyPath))
            {
                try
                {
                    var keyFile = new PrivateKeyFile(request.PrivateKeyPath);
                    authMethods.Add(new PrivateKeyAuthenticationMethod(request.User, keyFile));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Failed to load private key from '{request.PrivateKeyPath}': {ex.Message}");
                }
            }
            
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                authMethods.Add(new PasswordAuthenticationMethod(request.User, request.Password));
            }
            
            if (authMethods.Count == 0)
            {
                throw new InvalidOperationException("No authentication method provided. Please specify either a private key path or password.");
            }
            
            var ci = new Renci.SshNet.ConnectionInfo(request.Host, request.Port, request.User, authMethods.ToArray());
            return ci;
        }

        private static string NormalizeSha256Fingerprint(string fp)
        {
            var trimmed = (fp ?? string.Empty).Trim();
            var idx = trimmed.IndexOf("SHA256:", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return "SHA256:" + trimmed.Substring(idx + "SHA256:".Length).Trim();
            }
            return trimmed.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase) ? trimmed : "SHA256:" + trimmed;
        }

        private static string ComputeSha256Fingerprint(byte[] hostKey)
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(hostKey);
            var b64 = Convert.ToBase64String(hash);
            return "SHA256:" + b64;
        }
    }
}
