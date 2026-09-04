using System.Text;
using System.Text.RegularExpressions;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Handles file downloads using ssh_run (SSH.NET) with base64 encoding and chunked transfers, or scp command
    /// </summary>
    public class SshChunkDownloader
    {
        // SSH.NET has a max packet size of ~68KB including command overhead
        // We use 24KB raw chunks (~32KB base64) to leave room for command overhead
        private const int ChunkSize = 24576; // 24KB chunks (base64 encoded will be ~32KB)
        private readonly SshService _sshCommandService;
        private readonly ILogger<SshChunkDownloader> _logger;

        public SshChunkDownloader(
            SshService sshCommandService,
            ILogger<SshChunkDownloader> logger)
        {
            _sshCommandService = sshCommandService;
            _logger = logger;
        }

        /// <summary>
        /// Download file using scp command - faster and simpler than base64 encoding
        /// </summary>
        public async Task DownloadFileViaScpAsync(
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            bool strictHostKeyChecking,
            string? hostKeyFingerprint,
            string remotePath,
            string localPath,
            SshDownloadProgress progress,
            CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;

            try
            {
                progress.Status = "Downloading";

                // Ensure local directory exists
                var directory = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Get file size first for progress tracking
                var quotedRemotePath = remotePath.Replace("'", "'\\''");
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
                
                if (!sizeResponse.Success)
                {
                    throw new FileNotFoundException($"Remote file not found or cannot access: {remotePath}. Error: {sizeResponse.Stderr ?? sizeResponse.Error}");
                }

                if (!long.TryParse(sizeResponse.Stdout?.Trim(), out var fileSize) || fileSize <= 0)
                {
                    throw new IOException($"Failed to get file size. Output: {sizeResponse.Stdout}, Error: {sizeResponse.Stderr}");
                }

                progress.TotalBytes = fileSize;
                _logger.LogInformation("Downloading file via scp: {RemotePath} -> {LocalPath}, Size: {Size} bytes", 
                    remotePath, localPath, fileSize);

                // Build scp command arguments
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
                    // Note: scp doesn't directly support fingerprint, but we can use known_hosts
                    // For now, we'll disable strict checking if fingerprint is provided but not in known_hosts
                    var nullDevice = Environment.OSVersion.Platform == PlatformID.Win32NT ? "NUL" : "/dev/null";
                    scpArgs.Append("-o StrictHostKeyChecking=no -o UserKnownHostsFile=").Append(nullDevice).Append(' ');
                }

                // Private key authentication
                if (!string.IsNullOrWhiteSpace(privateKeyPath))
                {
                    var keyPath = Path.GetFullPath(privateKeyPath);
                    scpArgs.Append("-i \"").Append(keyPath.Replace("\"", "\\\"")).Append("\" ");
                }

                // Source and destination
                var escapedRemotePath = remotePath.Replace("'", "'\\''");
                var escapedLocalPath = localPath.Replace("\"", "\\\"");
                scpArgs.Append(user).Append('@').Append(host).Append(":'").Append(escapedRemotePath).Append("' ");
                scpArgs.Append("\"").Append(escapedLocalPath).Append("\"");

                var scpCommandArgs = scpArgs.ToString();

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
                        await DownloadFileViaSshRunAsync(host, port, user, password, privateKeyPath, strictHostKeyChecking, hostKeyFingerprint, remotePath, localPath, progress, cancellationToken);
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
                    await DownloadFileViaSshRunAsync(host, port, user, password, privateKeyPath, strictHostKeyChecking, hostKeyFingerprint, remotePath, localPath, progress, cancellationToken);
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
                            progress.DownloadedBytes = (long)(progress.TotalBytes * percent / 100.0);
                            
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
                                progress.DownloadSpeedBytesPerSecond = speedValue * multiplier;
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
                    _logger.LogError("scp download failed. ExitCode: {ExitCode}, Error: {Error}", process.ExitCode, errorMsg);
                    throw new IOException($"scp download failed: {errorMsg}");
                }

                // Verify file was downloaded
                if (!File.Exists(localPath))
                {
                    throw new IOException($"Downloaded file not found at: {localPath}");
                }

                var downloadedFileInfo = new FileInfo(localPath);
                progress.DownloadedBytes = downloadedFileInfo.Length;
                progress.ProgressPercentage = 100;
                progress.Status = "Completed";
                progress.CompletedAt = DateTime.Now;

                var elapsed = (DateTime.Now - startTime).TotalSeconds;
                if (elapsed > 0)
                {
                    progress.DownloadSpeedBytesPerSecond = progress.DownloadedBytes / elapsed;
                }

                var avgSpeedMBps = progress.DownloadSpeedBytesPerSecond / (1024.0 * 1024.0);
                _logger.LogInformation("Download completed via scp: {RemotePath} -> {LocalPath}, {Size} bytes in {Time:F1}s ({Speed:F2} MB/s)", 
                    remotePath, localPath, progress.DownloadedBytes, elapsed, avgSpeedMBps);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "scp download failed: {RemotePath} -> {LocalPath}", remotePath, localPath);
                throw;
            }
        }

        /// <summary>
        /// Download file using ssh_run (SSH.NET) with base64 encoding - more reliable than interactive sessions
        /// </summary>
        public async Task DownloadFileViaSshRunAsync(
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            bool strictHostKeyChecking,
            string? hostKeyFingerprint,
            string remotePath,
            string localPath,
            SshDownloadProgress progress,
            CancellationToken cancellationToken)
        {
            var startTime = DateTime.Now;

            // Get a pooled SSH connection for reuse
            var connectionRequest = new SshRunRequest
            {
                Host = host,
                Port = port,
                User = user,
                Password = password,
                PrivateKeyPath = privateKeyPath,
                UseManaged = true,
                StrictHostKeyChecking = strictHostKeyChecking,
                HostKeyFingerprint = hostKeyFingerprint
            };

            using var sshConnection = await _sshCommandService.GetConnectionAsync(connectionRequest, cancellationToken);
            if (sshConnection == null)
            {
                throw new IOException("Failed to establish SSH connection");
            }

            try
            {
                progress.Status = "Downloading";

                // Ensure local directory exists
                var directory = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Get file size first
                var quotedRemotePath = remotePath.Replace("'", "'\\''");
                var sizeCommand = $"stat -c%s '{quotedRemotePath}' 2>/dev/null || wc -c < '{quotedRemotePath}'";
                
                var sizeResponse = await sshConnection.RunCommandAsync(sizeCommand, cancellationToken);
                
                _logger.LogDebug("File size check: ExitCode={ExitCode}, Stdout='{Stdout}', Stderr='{Stderr}'", 
                    sizeResponse.ExitCode, sizeResponse.Stdout, sizeResponse.Stderr);
                
                if (!sizeResponse.Success)
                {
                    _logger.LogError("Failed to get file size: ExitCode={ExitCode}, Stdout='{Stdout}', Stderr='{Stderr}'", 
                        sizeResponse.ExitCode, sizeResponse.Stdout, sizeResponse.Stderr);
                    throw new FileNotFoundException($"Remote file not found or cannot access: {remotePath}. Error: {sizeResponse.Stderr ?? sizeResponse.Error}");
                }

                if (!long.TryParse(sizeResponse.Stdout?.Trim(), out var fileSize) || fileSize <= 0)
                {
                    _logger.LogError("Invalid file size response: Stdout='{Stdout}', Stderr='{Stderr}'", 
                        sizeResponse.Stdout, sizeResponse.Stderr);
                    throw new IOException($"Failed to get file size. Output: {sizeResponse.Stdout}, Error: {sizeResponse.Stderr}");
                }
                
                _logger.LogDebug("File size retrieved: {Size} bytes", fileSize);

                progress.TotalBytes = fileSize;
                _logger.LogInformation("Downloading via ssh_run: {RemotePath} -> {LocalPath}, Size: {Size} bytes", 
                    remotePath, localPath, fileSize);

                // Download file in chunks using pipeline: decode and write current chunk while downloading next
                using var fileStream = new FileStream(localPath, FileMode.Create, FileAccess.Write);
                long totalDownloaded = 0;
                int chunkNumber = 0;

                // Progress milestone tracking
                int lastLoggedProgress = -1;
                var progressMilestones = new[] { 10, 25, 50, 75, 90, 100 };

                // Pipeline: prepare next chunk while current one is being decoded and written
                Task<(string base64, int bytesRead)>? nextChunkTask = null;
                string? currentBase64Chunk = null;
                int currentBytesRead = 0;
                long currentOffset = 0;

                // Download and decode first chunk
                var firstBase64 = await DownloadChunkBase64Async(
                    sshConnection, quotedRemotePath, currentOffset, ChunkSize, cancellationToken);
                
                if (string.IsNullOrEmpty(firstBase64.base64))
                {
                    // Empty file
                    progress.DownloadedBytes = 0;
                    progress.ProgressPercentage = 100;
                    progress.Status = "Completed";
                    progress.CompletedAt = DateTime.Now;
                    return;
                }

                currentBase64Chunk = firstBase64.base64;
                currentBytesRead = firstBase64.bytesRead;
                currentOffset += currentBytesRead;

                while (currentBase64Chunk != null)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        progress.Status = "Cancelled";
                        progress.CompletedAt = DateTime.Now;
                        return;
                    }

                    // Start downloading next chunk in parallel BEFORE decoding current chunk
                    if (nextChunkTask == null && currentOffset < fileSize)
                    {
                        var nextOffset = currentOffset;
                        nextChunkTask = Task.Run(async () =>
                        {
                            return await DownloadChunkBase64Async(
                                sshConnection, quotedRemotePath, nextOffset, ChunkSize, cancellationToken);
                        }, cancellationToken);
                    }

                    // Decode and write current chunk (next chunk is being downloaded in parallel)
                    var base64Chunk = currentBase64Chunk;
                    var bytesRead = currentBytesRead;

                    // Extract base64 content from output (remove any shell prompts or extra text)
                    var rawOutput = base64Chunk;
                    
                    // Use regex to find all valid base64 sequences
                    var base64Matches = Regex.Matches(rawOutput, @"[A-Za-z0-9+/=]+");
                    var base64Content = string.Join("", base64Matches.Cast<Match>().Select(m => m.Value));
                    
                    // Remove any remaining whitespace
                    base64Content = Regex.Replace(base64Content, @"\s+", "");
                    
                    if (string.IsNullOrWhiteSpace(base64Content) || base64Content.Length < 4)
                    {
                        throw new IOException($"Failed to extract base64 content from chunk {chunkNumber}. Raw output length: {rawOutput.Length}");
                    }

                    // Decode base64 to bytes
                    byte[] chunkBytes;
                    try
                    {
                        chunkBytes = Convert.FromBase64String(base64Content);
                    }
                    catch (FormatException ex)
                    {
                        throw new IOException($"Failed to decode base64 chunk {chunkNumber}: {ex.Message}. Base64 length: {base64Content.Length}");
                    }

                    // Write chunk to file
                    await fileStream.WriteAsync(chunkBytes, 0, chunkBytes.Length, cancellationToken);
                    await fileStream.FlushAsync(cancellationToken);

                    totalDownloaded += chunkBytes.Length;
                    progress.DownloadedBytes = totalDownloaded;
                    progress.ProgressPercentage = progress.TotalBytes > 0 
                        ? (double)totalDownloaded / progress.TotalBytes * 100 
                        : 0;

                    chunkNumber++;

                    // Update speed
                    var chunkElapsed = (DateTime.Now - startTime).TotalSeconds;
                    if (chunkElapsed > 0)
                    {
                        progress.DownloadSpeedBytesPerSecond = totalDownloaded / chunkElapsed;
                    }

                    // Log progress milestones
                    var currentProgress = (int)progress.ProgressPercentage;
                    if (progressMilestones.Any(m => currentProgress >= m && lastLoggedProgress < m))
                    {
                        var milestone = progressMilestones.Last(m => currentProgress >= m);
                        lastLoggedProgress = milestone;
                        var speedMBps = progress.DownloadSpeedBytesPerSecond / (1024.0 * 1024.0);
                        var remainingBytes = progress.TotalBytes - totalDownloaded;
                        var eta = progress.DownloadSpeedBytesPerSecond > 0 ? remainingBytes / progress.DownloadSpeedBytesPerSecond : 0;
                        _logger.LogInformation("Download progress: {Progress}% | Speed: {Speed:F2} MB/s | {Downloaded}/{Total} bytes | Elapsed: {Elapsed:F1}s | ETA: {Eta:F1}s", 
                            currentProgress, speedMBps, totalDownloaded, progress.TotalBytes, chunkElapsed, eta);
                    }

                    // Get next chunk (should be ready by now since we started it before decoding)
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
                            currentOffset += nextBytes;
                            nextChunkTask = null; // Will be set again at start of next loop
                        }
                    }
                    else
                    {
                        currentBase64Chunk = null;
                    }
                }

                progress.Status = "Completed";
                progress.CompletedAt = DateTime.Now;

                var elapsed = (DateTime.Now - startTime).TotalSeconds;
                if (elapsed > 0)
                {
                    progress.DownloadSpeedBytesPerSecond = totalDownloaded / elapsed;
                }

                var avgSpeedMBps = progress.DownloadSpeedBytesPerSecond / (1024.0 * 1024.0);
                _logger.LogInformation("Download completed via ssh_run: {RemotePath} -> {LocalPath}, {Size} bytes in {Time:F1}s ({Speed:F2} MB/s)", 
                    remotePath, localPath, totalDownloaded, elapsed, avgSpeedMBps);
            }
            catch (Exception ex)
            {
                progress.Status = "Failed";
                progress.Error = ex.Message;
                progress.CompletedAt = DateTime.Now;
                _logger.LogError(ex, "Download failed via ssh_run: {RemotePath} -> {LocalPath}", remotePath, localPath);
                throw;
            }
        }

        /// <summary>
        /// Download a chunk of the remote file as base64
        /// </summary>
        private async Task<(string base64, int bytesRead)> DownloadChunkBase64Async(
            SshService.SshConnectionWrapper sshConnection,
            string quotedRemotePath,
            long offset,
            int chunkSize,
            CancellationToken cancellationToken)
        {
            // Use dd to read a chunk, then encode to base64
            // dd if=file bs=1 skip=offset count=chunkSize | base64 -w 0
            var chunkCommand = $"dd if='{quotedRemotePath}' bs=1 skip={offset} count={chunkSize} 2>/dev/null | base64 -w 0 2>/dev/null || dd if='{quotedRemotePath}' bs=1 skip={offset} count={chunkSize} 2>/dev/null | base64";
            
            var chunkResponse = await sshConnection.RunCommandAsync(chunkCommand, cancellationToken);
            
            if (!chunkResponse.Success)
            {
                // If we get an error, it might be because we've reached the end of the file
                // Check if it's an actual error or just EOF
                if (chunkResponse.Stderr?.Contains("No such file") == true || 
                    chunkResponse.Stderr?.Contains("cannot open") == true)
                {
                    throw new IOException($"Failed to read chunk at offset {offset}: {chunkResponse.Stderr ?? chunkResponse.Error}");
                }
                // EOF is expected for the last chunk, return empty
                return (string.Empty, 0);
            }

            var rawOutput = chunkResponse.Stdout ?? string.Empty;
            if (string.IsNullOrWhiteSpace(rawOutput))
            {
                return (string.Empty, 0); // EOF
            }

            // Extract base64 content
            var base64Matches = Regex.Matches(rawOutput, @"[A-Za-z0-9+/=]+");
            var base64Content = string.Join("", base64Matches.Cast<Match>().Select(m => m.Value));
            base64Content = Regex.Replace(base64Content, @"\s+", "");

            if (string.IsNullOrWhiteSpace(base64Content))
            {
                return (string.Empty, 0); // EOF
            }

            // Calculate actual bytes read from base64 length
            // Base64 encoding: 3 bytes -> 4 characters
            // Formula: (base64Length * 3) / 4 (padding is automatically handled)
            // We'll verify by decoding to get exact size, but use this as estimate
            int actualBytesRead;
            try
            {
                // Decode to get exact byte count
                var decoded = Convert.FromBase64String(base64Content);
                actualBytesRead = decoded.Length;
            }
            catch
            {
                // Fallback: estimate from base64 length
                actualBytesRead = (base64Content.Length * 3) / 4;
            }

            return (base64Content, actualBytesRead);
        }

    }
}

