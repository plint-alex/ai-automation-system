using System.Text.RegularExpressions;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Handles file uploads using ssh_run (SSH.NET) with base64 encoding or scp command
    /// </summary>
    public class SshChunkUploader
    {
        // SSH.NET has a max packet size of ~68KB including command overhead
        // We use 24KB raw chunks (~32KB base64) to leave room for printf command overhead
        private const int ChunkSize = 24576; // 24KB chunks (base64 encoded will be ~32KB)
        private readonly SshService _sshCommandService;
        private readonly ILogger<SshChunkUploader> _logger;

        public SshChunkUploader(
            SshService sshCommandService,
            ILogger<SshChunkUploader> logger)
        {
            _sshCommandService = sshCommandService;
            _logger = logger;
        }

        /// <summary>
        /// Upload file using scp command - faster and simpler than base64 encoding
        /// </summary>
        public async Task UploadFileViaScpAsync(
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            bool strictHostKeyChecking,
            string? hostKeyFingerprint,
            string localPath,
            string remotePath,
            SshUploadProgress progress,
            CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;

            try
            {
                if (!File.Exists(localPath))
                {
                    throw new FileNotFoundException($"Local file not found: {localPath}");
                }

                var fileInfo = new FileInfo(localPath);
                progress.TotalBytes = fileInfo.Length;
                progress.LocalPath = localPath;
                progress.Status = "Uploading";

                _logger.LogInformation("Uploading file via scp: {LocalPath} -> {RemotePath}, Size: {Size} bytes", 
                    localPath, remotePath, fileInfo.Length);

                // Build scp command
                var scpArgs = new StringBuilder();
                scpArgs.Append("-P ").Append(port).Append(' ');
                
                // Host key checking
                if (!strictHostKeyChecking)
                {
                    var nullDevice = Environment.OSVersion.Platform == PlatformID.Win32NT ? "NUL" : "/dev/null";
                    scpArgs.Append("-o StrictHostKeyChecking=no -o UserKnownHostsFile=").Append(nullDevice).Append(' ');
                }
                else if (!string.IsNullOrWhiteSpace(hostKeyFingerprint))
                {
                    // Host key pinning with fingerprint
                    scpArgs.Append("-o StrictHostKeyChecking=yes ");
                    // Note: scp doesn't directly support fingerprint, but we can use known_hosts
                    // For now, we'll disable strict checking if fingerprint is provided but not in known_hosts
                    var nullDevice = Environment.OSVersion.Platform == PlatformID.Win32NT ? "NUL" : "/dev/null";
                    scpArgs.Append("-o UserKnownHostsFile=").Append(nullDevice).Append(' ');
                }

                // Private key authentication
                if (!string.IsNullOrWhiteSpace(privateKeyPath))
                {
                    var keyPath = Path.GetFullPath(privateKeyPath);
                    scpArgs.Append("-i \"").Append(keyPath.Replace("\"", "\\\"")).Append("\" ");
                }

                // Source and destination
                var escapedLocalPath = localPath.Replace("\"", "\\\"");
                var escapedRemotePath = remotePath.Replace("'", "'\\''");
                scpArgs.Append("\"").Append(escapedLocalPath).Append("\" ");
                scpArgs.Append(user).Append('@').Append(host).Append(":'").Append(escapedRemotePath).Append("'");

                var scpCommand = scpArgs.ToString();

                // For password authentication, we need to use sshpass or expect
                // For now, we'll use sshpass if available, otherwise fall back to base64 method
                string fileName;
                string arguments;
                
                if (!string.IsNullOrWhiteSpace(password) && string.IsNullOrWhiteSpace(privateKeyPath))
                {
                    // Try to use sshpass for password authentication
                    fileName = "sshpass";
                    arguments = $"-p \"{password.Replace("\"", "\\\"")}\" scp {scpCommandArgs}";
                    
                    // Check if sshpass is available (on Windows, it might not be)
                    // If not available, fall back to base64 method
                    try
                    {
                        var testProcess = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = fileName,
                            Arguments = "-V",
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            CreateNoWindow = true
                        });
                        if (testProcess != null)
                        {
                            testProcess.WaitForExit(1000);
                            testProcess.Dispose();
                        }
                    }
                    catch
                    {
                        // sshpass not available, fall back to base64 method
                        _logger.LogInformation("sshpass not available, falling back to base64 chunked upload");
                        await UploadFileViaSshRunAsync(host, port, user, password, privateKeyPath, strictHostKeyChecking, hostKeyFingerprint, localPath, remotePath, progress, cancellationToken);
                        return;
                    }
                }
                else
                {
                    // Use scp directly (key-based auth or no password)
                    fileName = "scp";
                    arguments = scpCommandArgs;
                }

                // Execute scp command
                var processStartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                System.Diagnostics.Process? process;
                try
                {
                    process = System.Diagnostics.Process.Start(processStartInfo);
                }
                catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 2) // File not found
                {
                    // scp command not found, fall back to base64 method
                    _logger.LogInformation("scp command not found ({FileName}), falling back to base64 chunked upload", fileName);
                    await UploadFileViaSshRunAsync(host, port, user, password, privateKeyPath, strictHostKeyChecking, hostKeyFingerprint, localPath, remotePath, progress, cancellationToken);
                    return;
                }

                if (process == null)
                {
                    throw new IOException("Failed to start scp process");
                }

                var output = new StringBuilder();
                var error = new StringBuilder();

                process.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        output.AppendLine(e.Data);
                        // Parse progress from scp output (format: "filename 50% 1234 2.3KB/s")
                        var progressMatch = System.Text.RegularExpressions.Regex.Match(e.Data, @"(\d+)%");
                        if (progressMatch.Success && int.TryParse(progressMatch.Groups[1].Value, out var percent))
                        {
                            progress.ProgressPercentage = percent;
                            progress.UploadedBytes = (long)(progress.TotalBytes * percent / 100.0);
                            
                            var speedMatch = System.Text.RegularExpressions.Regex.Match(e.Data, @"(\d+\.?\d*)\s*([KMGT]?B/s)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                            if (speedMatch.Success)
                            {
                                var speedValue = double.Parse(speedMatch.Groups[1].Value);
                                var unit = speedMatch.Groups[2].Value.ToUpper();
                                var multiplier = unit switch
                                {
                                    "KB/S" => 1024,
                                    "MB/S" => 1024 * 1024,
                                    "GB/S" => 1024L * 1024 * 1024,
                                    _ => 1
                                };
                                progress.UploadSpeedBytesPerSecond = speedValue * multiplier;
                            }
                        }
                    }
                };

                process.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        error.AppendLine(e.Data);
                    }
                };

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                await process.WaitForExitAsync(cancellationToken);

                if (process.ExitCode != 0)
                {
                    var errorMsg = error.ToString();
                    _logger.LogError("scp upload failed. ExitCode: {ExitCode}, Error: {Error}", process.ExitCode, errorMsg);
                    throw new IOException($"scp upload failed: {errorMsg}");
                }

                progress.UploadedBytes = progress.TotalBytes;
                progress.ProgressPercentage = 100;
                progress.Status = "Completed";
                progress.CompletedAt = DateTime.Now;

                var elapsed = (DateTime.Now - startTime).TotalSeconds;
                if (elapsed > 0)
                {
                    progress.UploadSpeedBytesPerSecond = progress.TotalBytes / elapsed;
                }

                _logger.LogInformation("File uploaded successfully via scp: {LocalPath} -> {RemotePath}, Size: {Size} bytes, Time: {Time}s", 
                    localPath, remotePath, progress.TotalBytes, elapsed);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "scp upload failed: {LocalPath} -> {RemotePath}", localPath, remotePath);
                throw;
            }
        }

        /// <summary>
        /// Upload file using ssh_run (SSH.NET) with base64 encoding - more reliable than interactive sessions
        /// </summary>
        public async Task UploadFileViaSshRunAsync(
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            bool strictHostKeyChecking,
            string? hostKeyFingerprint,
            string localPath,
            string remotePath,
            SshUploadProgress progress,
            CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;

            try
            {
                if (!File.Exists(localPath))
                {
                    throw new FileNotFoundException($"Local file not found: {localPath}");
                }

                var fileInfo = new FileInfo(localPath);
                progress.TotalBytes = fileInfo.Length;
                progress.LocalPath = localPath;
                progress.Status = "Uploading";

                // Create temp base64 file on remote
                var tempBase64File = $"/tmp/upload_{Guid.NewGuid():N}.b64";
                var quotedTempFile = tempBase64File.Replace("'", "'\\''");
                
                // Ensure directory exists
                var remoteDir = remotePath.Replace('\\', '/');
                var lastSlash = remoteDir.LastIndexOf('/');
                if (lastSlash > 0)
                {
                    var dirPath = remoteDir.Substring(0, lastSlash);
                    var mkdirCommand = $"mkdir -p '{dirPath.Replace("'", "'\\''")}'";
                    var mkdirRequest = new SshRunRequest
                    {
                        Host = host,
                        Port = port,
                        User = user,
                        Password = password,
                        PrivateKeyPath = privateKeyPath,
                        Command = mkdirCommand,
                        UseManaged = true,
                        StrictHostKeyChecking = strictHostKeyChecking,
                        HostKeyFingerprint = hostKeyFingerprint
                    };
                    
                    var mkdirResponse = await _sshCommandService.RunAsync(mkdirRequest, cancellationToken);
                    if (!mkdirResponse.Success)
                    {
                        var errorMsg = mkdirResponse.Error ?? mkdirResponse.Stderr ?? mkdirResponse.Stdout ?? "Unknown error";
                        _logger.LogError("Failed to create directory '{DirPath}': {Error}", dirPath, errorMsg);
                        throw new IOException($"Failed to create remote directory '{dirPath}': {errorMsg}");
                    }
                    else
                    {
                        _logger.LogDebug("Successfully created/verified directory: {DirPath}", dirPath);
                    }
                }

                // Initialize temp file (clear it if exists)
                var initCommand = $"rm -f '{quotedTempFile}' && touch '{quotedTempFile}'";
                var initRequest = new SshRunRequest
                {
                    Host = host,
                    Port = port,
                    User = user,
                    Password = password,
                    PrivateKeyPath = privateKeyPath,
                    Command = initCommand,
                    UseManaged = true,
                    StrictHostKeyChecking = strictHostKeyChecking,
                    HostKeyFingerprint = hostKeyFingerprint
                };
                
                var initResponse = await _sshCommandService.RunAsync(initRequest, cancellationToken);
                if (!initResponse.Success)
                {
                    _logger.LogWarning("Failed to initialize temp file: {Stdout}, {Stderr}", initResponse.Stdout, initResponse.Stderr);
                }

                // Read file in chunks, encode to base64, and append to remote temp file
                // Use pipeline: prepare next chunk (read + encode) while current one is uploading
                _logger.LogInformation("Uploading file via ssh_run (chunked with pipeline): {LocalPath} -> {RemotePath}, Size: {Size} bytes", 
                    localPath, remotePath, fileInfo.Length);
                
                using var fileStream = new FileStream(localPath, FileMode.Open, FileAccess.Read);
                long totalUploaded = 0;
                int chunkNumber = 0;
                // SSH.NET max packet size is ~68KB including command, so we limit base64 to ~40KB
                const int MaxChunkBase64Length = 40000; // 40KB base64 limit per command
                
                // Pipeline: prepare next chunk while current one uploads
                // Strategy: Read chunk 1, encode chunk 1, start uploading chunk 1
                //           While chunk 1 uploads, read and encode chunk 2
                //           When chunk 1 done, upload chunk 2, and prepare chunk 3, etc.
                Task<(string base64, int bytesRead)>? nextChunkTask = null;
                string? currentBase64Chunk = null;
                int currentBytesRead = 0;
                bool isFirstChunk = true;

                // Read and encode first chunk
                var firstBuffer = new byte[ChunkSize];
                var firstBytesRead = await fileStream.ReadAsync(firstBuffer, 0, ChunkSize, cancellationToken);
                if (firstBytesRead > 0)
                {
                    var firstChunk = new byte[firstBytesRead];
                    Array.Copy(firstBuffer, firstChunk, firstBytesRead);
                    currentBase64Chunk = Convert.ToBase64String(firstChunk);
                    currentBytesRead = firstBytesRead;
                }
                else
                {
                    return; // Empty file
                }

                while (currentBase64Chunk != null)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        progress.Status = "Cancelled";
                        progress.CompletedAt = DateTime.Now;
                        return;
                    }

                    // Start preparing next chunk in parallel (if we haven't already)
                    if (nextChunkTask == null)
                    {
                        var nextBuffer = new byte[ChunkSize];
                        nextChunkTask = Task.Run(async () =>
                        {
                            var bytesRead = await fileStream.ReadAsync(nextBuffer, 0, ChunkSize, cancellationToken);
                    if (bytesRead == 0)
                                return (string.Empty, 0);

                    var chunk = new byte[bytesRead];
                            Array.Copy(nextBuffer, chunk, bytesRead);
                            var base64 = Convert.ToBase64String(chunk);
                            return (base64, bytesRead);
                        }, cancellationToken);
                    }

                    // Upload current chunk (next chunk is being prepared in parallel)
                    var base64Chunk = currentBase64Chunk;
                    var bytesRead = currentBytesRead;
                    
                    // If base64 chunk is too large, split it further
                    if (base64Chunk.Length > MaxChunkBase64Length)
                    {
                        // Split into smaller sub-chunks
                        for (int i = 0; i < base64Chunk.Length; i += MaxChunkBase64Length)
                        {
                            var subChunk = base64Chunk.Substring(i, Math.Min(MaxChunkBase64Length, base64Chunk.Length - i));
                            var escapedSubChunk = subChunk.Replace("'", "'\\''");
                            var appendCommand = $"printf '%s' '{escapedSubChunk}' >> '{quotedTempFile}'";
                            
                            var appendRequest = new SshRunRequest
                            {
                                Host = host,
                                Port = port,
                                User = user,
                                Password = password,
                                PrivateKeyPath = privateKeyPath,
                                Command = appendCommand,
                                UseManaged = true,
                                StrictHostKeyChecking = strictHostKeyChecking,
                                HostKeyFingerprint = hostKeyFingerprint
                            };
                            
                            var appendResponse = await _sshCommandService.RunAsync(appendRequest, cancellationToken);
                            if (!appendResponse.Success)
                            {
                                var errorMsg = appendResponse.Error ?? appendResponse.Stderr ?? appendResponse.Stdout ?? "Unknown error";
                                _logger.LogError("Failed to append base64 sub-chunk. ExitCode: {ExitCode}, Stdout: {Stdout}, Stderr: {Stderr}, Error: {Error}, SubChunkLength: {SubChunkLength}", 
                                    appendResponse.ExitCode, appendResponse.Stdout, appendResponse.Stderr, appendResponse.Error, subChunk.Length);
                                throw new IOException($"Failed to append base64 chunk to temp file: {errorMsg}");
                            }
                        }
                    }
                    else
                    {
                        // Append entire chunk
                        var escapedChunk = base64Chunk.Replace("'", "'\\''");
                        var appendCommand = $"printf '%s' '{escapedChunk}' >> '{quotedTempFile}'";
                        
                        var appendRequest = new SshRunRequest
                        {
                            Host = host,
                            Port = port,
                            User = user,
                            Password = password,
                            PrivateKeyPath = privateKeyPath,
                            Command = appendCommand,
                            UseManaged = true,
                            StrictHostKeyChecking = strictHostKeyChecking,
                            HostKeyFingerprint = hostKeyFingerprint
                        };
                        
                        var appendResponse = await _sshCommandService.RunAsync(appendRequest, cancellationToken);
                        if (!appendResponse.Success)
                        {
                            var errorMsg = appendResponse.Error ?? appendResponse.Stderr ?? appendResponse.Stdout ?? "Unknown error";
                            _logger.LogError("Failed to append base64 chunk. ExitCode: {ExitCode}, Stdout: {Stdout}, Stderr: {Stderr}, Error: {Error}, ChunkLength: {ChunkLength}", 
                                appendResponse.ExitCode, appendResponse.Stdout, appendResponse.Stderr, appendResponse.Error, base64Chunk.Length);
                            throw new IOException($"Failed to append base64 chunk to temp file: {errorMsg}");
                        }
                    }

                    totalUploaded += bytesRead;
                    progress.UploadedBytes = totalUploaded;
                    progress.ProgressPercentage = progress.TotalBytes > 0 
                        ? (double)totalUploaded / progress.TotalBytes * 100 
                        : 0;

                    chunkNumber++;

                    // Update speed
                    var chunkElapsed = (DateTime.Now - startTime).TotalSeconds;
                    if (chunkElapsed > 0)
                    {
                        progress.UploadSpeedBytesPerSecond = totalUploaded / chunkElapsed;
                    }

                    // Get next chunk (should be ready by now since we started it before uploading)
                    if (nextChunkTask != null)
                    {
                        var (nextBase64, nextBytes) = await nextChunkTask;
                        if (nextBytes == 0)
                        {
                            // No more data
                            currentBase64Chunk = null;
                            nextChunkTask = null;
                        }
                        else
                        {
                            // Move to next chunk
                            currentBase64Chunk = nextBase64;
                            currentBytesRead = nextBytes;
                            nextChunkTask = null; // Will be set again at start of next loop
                        }
                    }
                    else
                    {
                        currentBase64Chunk = null;
                    }
                }

                // Verify temp file exists
                var verifyCommand = $"test -f '{quotedTempFile}' && echo 'EXISTS' || echo 'NOT_FOUND'";
                var verifyRequest = new SshRunRequest
                {
                    Host = host,
                    Port = port,
                    User = user,
                    Password = password,
                    PrivateKeyPath = privateKeyPath,
                    Command = verifyCommand,
                    UseManaged = true,
                    StrictHostKeyChecking = strictHostKeyChecking,
                    HostKeyFingerprint = hostKeyFingerprint
                };
                
                var verifyResponse = await _sshCommandService.RunAsync(verifyRequest, cancellationToken);
                
                if (!verifyResponse.Success || !verifyResponse.Stdout?.Contains("EXISTS") == true)
                {
                    throw new IOException($"Temp file was not created: {verifyResponse.Stdout}, {verifyResponse.Stderr}");
                }

                // Decode base64 to final file
                var quotedRemotePath = remotePath.Replace("'", "'\\''");
                var decodeCommand = $"base64 -d '{quotedTempFile}' > '{quotedRemotePath}' && echo 'DECODE_OK' || echo 'DECODE_FAILED'";
                
                var decodeRequest = new SshRunRequest
                {
                    Host = host,
                    Port = port,
                    User = user,
                    Password = password,
                    PrivateKeyPath = privateKeyPath,
                    Command = decodeCommand,
                    UseManaged = true,
                    StrictHostKeyChecking = strictHostKeyChecking,
                    HostKeyFingerprint = hostKeyFingerprint
                };
                
                var decodeResponse = await _sshCommandService.RunAsync(decodeRequest, cancellationToken);
                
                if (!decodeResponse.Success || !decodeResponse.Stdout?.Contains("DECODE_OK") == true)
                {
                    throw new IOException($"Failed to decode base64 file: {decodeResponse.Stdout}, {decodeResponse.Stderr}");
                }

                // Verify final file exists and has correct size
                var sizeCommand = $"stat -c%s '{quotedRemotePath}' 2>/dev/null || wc -c < '{quotedRemotePath}'";
                var sizeRequest = new SshRunRequest
                {
                    Host = host,
                    Port = port,
                    User = user,
                    Password = password,
                    PrivateKeyPath = privateKeyPath,
                    Command = sizeCommand,
                    UseManaged = true,
                    StrictHostKeyChecking = strictHostKeyChecking,
                    HostKeyFingerprint = hostKeyFingerprint
                };
                
                var sizeResponse = await _sshCommandService.RunAsync(sizeRequest, cancellationToken);
                
                if (sizeResponse.Success && long.TryParse(sizeResponse.Stdout?.Trim(), out var remoteSize))
                {
                    if (remoteSize != fileInfo.Length)
                    {
                        throw new IOException($"File size mismatch: expected {fileInfo.Length}, got {remoteSize}");
                    }
                }

                // Clean up temp file
                var cleanupCommand = $"rm -f '{quotedTempFile}'";
                var cleanupRequest = new SshRunRequest
                {
                    Host = host,
                    Port = port,
                    User = user,
                    Password = password,
                    PrivateKeyPath = privateKeyPath,
                    Command = cleanupCommand,
                    UseManaged = true,
                    StrictHostKeyChecking = strictHostKeyChecking,
                    HostKeyFingerprint = hostKeyFingerprint
                };
                
                await _sshCommandService.RunAsync(cleanupRequest, cancellationToken);

                var elapsed = (DateTime.Now - startTime).TotalSeconds;
                progress.UploadSpeedBytesPerSecond = elapsed > 0 ? fileInfo.Length / elapsed : 0;
                progress.Status = "Completed";
                progress.CompletedAt = DateTime.Now;
                
                _logger.LogInformation("File uploaded successfully via ssh_run: {LocalPath} -> {RemotePath}, Size: {Size} bytes, Time: {Time}s", 
                    localPath, remotePath, fileInfo.Length, elapsed);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "Upload failed via ssh_run: {LocalPath} -> {RemotePath}", localPath, remotePath);
                throw;
            }
        }

    }
}
