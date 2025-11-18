using System.Collections.Concurrent;
using System.Security.Cryptography;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;
using Renci.SshNet;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing SSH file uploads with progress tracking
    /// </summary>
    public class SshUploadService
    {
        private readonly ILogger<SshUploadService> _logger;
        private readonly ConcurrentDictionary<string, SshUploadProgress> _uploads = new();
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokens = new();

        public SshUploadService(ILogger<SshUploadService> logger)
        {
            _logger = logger;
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
        /// Upload file implementation with chunked progress
        /// </summary>
        private async Task UploadFileAsync(SshUploadRequest request, SshUploadProgress progress, CancellationToken cancellationToken)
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

                    progress.Status = "Uploading";
                    client.Connect();

                    // Get local file size
                    if (!File.Exists(request.LocalPath))
                    {
                        throw new FileNotFoundException($"Local file not found: {request.LocalPath}");
                    }

                    var fileInfo = new FileInfo(request.LocalPath);
                    progress.TotalBytes = fileInfo.Length;

                    // Expand ~ in remote path
                    var remotePath = request.RemotePath;
                    if (remotePath.StartsWith("~/"))
                    {
                        using var sshClient = new SshClient(connectionInfo);
                        sshClient.Connect();
                        var homeDirResult = sshClient.RunCommand("echo $HOME");
                        sshClient.Disconnect();
                        
                        if (homeDirResult.ExitStatus == 0 && !string.IsNullOrWhiteSpace(homeDirResult.Result))
                        {
                            remotePath = remotePath.Replace("~", homeDirResult.Result.Trim());
                        }
                    }

                    long uploadedBytes = 0;
                    var lastUpdateTime = DateTime.Now;
                    DateTime now = DateTime.Now;

                    client.Uploading += (sender, e) =>
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            progress.Status = "Cancelled";
                            return;
                        }

                        uploadedBytes = e.Uploaded;
                        progress.UploadedBytes = uploadedBytes;

                        if (progress.TotalBytes > 0)
                        {
                            progress.ProgressPercentage = (double)uploadedBytes / progress.TotalBytes * 100;
                        }

                        now = DateTime.Now;
                        if ((now - lastUpdateTime).TotalSeconds >= 1.0)
                        {
                            var elapsed = now.Subtract(startTime);
                            if (elapsed.TotalSeconds > 0)
                            {
                                progress.UploadSpeedBytesPerSecond = uploadedBytes / elapsed.TotalSeconds;
                            }
                            lastUpdateTime = now;
                        }
                    };

                    await Task.Run(() => client.Upload(fileInfo, remotePath), cancellationToken);

                    progress.Status = "Completed";
                    progress.CompletedAt = DateTime.Now;
                    progress.ProgressPercentage = 100;
                    progress.UploadedBytes = progress.TotalBytes;
                    
                    if ((now - startTime).TotalSeconds > 0)
                    {
                        progress.UploadSpeedBytesPerSecond = progress.TotalBytes / (now - startTime).TotalSeconds;
                    }

                    _logger.LogInformation("SSH upload completed: {UploadId} - {Bytes} bytes", request.UploadId, progress.TotalBytes);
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

        private Renci.SshNet.ConnectionInfo BuildConnectionInfo(SshUploadRequest request)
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




