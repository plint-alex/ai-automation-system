using System.Text.Json;
using System.Text;
using AutomationAPI.Shared.Models;
using System.Runtime.InteropServices;

namespace AutomationAPI
{
    /// <summary>
    /// MCP Server implementation for AutomationAPI
    /// Provides web browser automation and HTTP request capabilities
    /// </summary>
    public class AutomationAPIMcpServer : IDisposable
    {
        // Windows API declarations for window enumeration
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        
        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly JsonSerializerOptions _jsonOptions;
        private static readonly HttpClient _sharedHttpClient;
        private readonly IMcpLogger _logger;

        static AutomationAPIMcpServer()
        {
            _sharedHttpClient = new HttpClient()
            {
                Timeout = TimeSpan.FromMinutes(5),
                // Increase buffer as a safety net, but prefer streaming below
                MaxResponseContentBufferSize = 256 * 1024 * 1024
            };
        }

        public AutomationAPIMcpServer(string baseUrl = "http://localhost:7000", IMcpLogger? logger = null, HttpClient? httpClient = null)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _httpClient = httpClient ?? _sharedHttpClient;
            _jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = null, // Use exact property names
                PropertyNameCaseInsensitive = true,
                WriteIndented = false
            };
            _logger = logger ?? new ConsoleMcpLogger();
            
            // No auto-registration - user must explicitly call Register tool
            _logger.LogInfo("MCP Server initialized. Call mcp_automation-api-mcp_register(role) to register this Cursor window.");
        }

        #region Web Automation Methods

        private string? _currentWebSessionId = null;

        /// <summary>
        /// Create a new web automation session
        /// </summary>
        public async Task<MCPResponse> CreateWebSession()
        {
            try
            {
                var response = await ExecutePostRequest("/api/web/sessions", new Dictionary<string, string>(), "Create web session");
                
                if (response.Success && response.Data != null)
                {
                    var sessionData = JsonSerializer.Deserialize<Dictionary<string, object>>(response.Data, _jsonOptions);
                    if (sessionData != null && sessionData.ContainsKey("Data"))
                    {
                        _currentWebSessionId = sessionData["Data"].ToString();
                        _logger.LogInfo($"Created web session: {_currentWebSessionId}");
                    }
                }
                
                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error creating web session: {ex.Message}");
                return new MCPResponse
                {
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        /// <summary>
        /// Navigate to a URL using web automation
        /// </summary>
        public async Task<MCPResponse> NavigateToUrl(string url, int waitSeconds = 2)
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                var createSessionResponse = await CreateWebSession();
                if (!createSessionResponse.Success)
                {
                    return createSessionResponse;
                }
            }

            return await ExecuteWebRequest(
                $"/api/web/sessions/{_currentWebSessionId}/navigate",
                new Dictionary<string, string>
                {
                    ["url"] = url,
                    ["waitSeconds"] = waitSeconds.ToString()
                },
                $"Navigate to {url}"
            );
        }

        /// <summary>
        /// Click an element by CSS selector
        /// </summary>
        public async Task<MCPResponse> ClickElement(string selector)
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            return await ExecuteWebRequest(
                $"/api/web/sessions/{_currentWebSessionId}/click",
                new Dictionary<string, string> { ["selector"] = selector },
                $"Click element: {selector}"
            );
        }

        /// <summary>
        /// Fill a form field with a value
        /// </summary>
        public async Task<MCPResponse> FillField(string selector, string value)
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            return await ExecuteWebRequest(
                $"/api/web/sessions/{_currentWebSessionId}/fill-field",
                new Dictionary<string, string>
                {
                    ["selector"] = selector,
                    ["value"] = value
                },
                $"Fill field: {selector}"
            );
        }

        /// <summary>
        /// Execute JavaScript on the current page
        /// </summary>
        public async Task<MCPResponse> ExecuteJavaScript(string script, int waitSeconds = 1)
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            return await ExecuteWebRequest(
                $"/api/web/sessions/{_currentWebSessionId}/execute-script",
                new Dictionary<string, string>
                {
                    ["script"] = script,
                    ["waitSeconds"] = waitSeconds.ToString()
                },
                "Execute JavaScript"
            );
        }

        /// <summary>
        /// Take a screenshot with auto-paste to Cursor
        /// Supports both full page screenshots and cropped screenshots with optional rulers
        /// </summary>
        public async Task<MCPResponse> TakeScreenshot(
            string? prompt = null, 
            string? role = null, 
            int? x1 = null, 
            int? y1 = null, 
            int? x2 = null, 
            int? y2 = null, 
            bool? grid = null)
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            var formData = BuildScreenshotFormData(prompt, role, x1, y1, x2, y2, grid);

            return await ExecuteWebRequest(
                $"/api/web/sessions/{_currentWebSessionId}/screenshot",
                formData,
                "Take screenshot"
            );
        }

        /// <summary>
        /// Build form data for unified screenshot request
        /// </summary>
        private static Dictionary<string, string> BuildScreenshotFormData(
            string? prompt, 
            string? role, 
            int? x1, int? y1, int? x2, int? y2, 
            bool? grid)
        {
            var formData = new Dictionary<string, string>();

            // Coordinates - default to 0,0,0,0 for full page if not provided
            bool hasCoordinates = x1.HasValue && y1.HasValue && x2.HasValue && y2.HasValue;
            
            if (hasCoordinates)
            {
                formData["x1"] = x1!.Value.ToString();
                formData["y1"] = y1!.Value.ToString();
                formData["x2"] = x2!.Value.ToString();
                formData["y2"] = y2!.Value.ToString();
            }
            // If no coordinates provided, API will default to 0,0,0,0 (full page)
            
            // Grid parameter
            if (grid.HasValue)
            {
                formData["grid"] = grid.Value.ToString();
            }

            // Add optional prompt and role
            if (!string.IsNullOrEmpty(prompt))
                formData["prompt"] = prompt;

            if (!string.IsNullOrEmpty(role))
                formData["role"] = role;

            return formData;
        }

        /// <summary>
        /// Get current page information
        /// </summary>
        public async Task<MCPResponse> GetPageInfo()
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            return await ExecuteGetRequest($"/api/web/sessions/{_currentWebSessionId}/page-info", "Get page info");
        }

        /// <summary>
        /// Get browser console logs
        /// </summary>
        public async Task<MCPResponse> GetConsoleLogs()
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            return await ExecuteGetRequest($"/api/web/sessions/{_currentWebSessionId}/console-logs", "Get console logs");
        }

        /// <summary>
        /// Get network requests made by the browser
        /// </summary>
        public async Task<MCPResponse> GetNetworkRequests()
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session. Create a session first."
                };
            }

            return await ExecuteGetRequest($"/api/web/sessions/{_currentWebSessionId}/network-requests", "Get network requests");
        }

        /// <summary>
        /// Close the current web session
        /// </summary>
        public async Task<MCPResponse> CloseWebSession()
        {
            if (string.IsNullOrEmpty(_currentWebSessionId))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "No active web session to close."
                };
            }

            var response = await ExecuteDeleteRequest($"/api/web/sessions/{_currentWebSessionId}", "Close web session");
            if (response.Success)
            {
                _currentWebSessionId = null;
            }
            return response;
        }

        #endregion

        #region Process Management Methods

        /// <summary>
        /// Start a new process with stdin/stdout/stderr redirection
        /// </summary>
        public async Task<MCPResponse> StartProcess(string processId, string fileName, string? arguments = null, bool runAsAdministrator = false)
        {
            var formData = new Dictionary<string, string>
            {
                ["processId"] = processId,
                ["fileName"] = fileName,
                ["runAsAdministrator"] = runAsAdministrator.ToString()
            };
            if (!string.IsNullOrEmpty(arguments))
                formData["arguments"] = arguments;

            return await ExecuteWebRequest(
                "/api/process/start",
                formData,
                $"Start process: {fileName}"
            );
        }

        /// <summary>
        /// Start an interactive PowerShell session
        /// </summary>
        public async Task<MCPResponse> StartInteractivePowerShell(string? processId = null, string? workingDirectory = null, bool useLegacy = false, bool runAsAdministrator = false, int wait = 0)
        {
            processId ??= $"pwsh-{Guid.NewGuid():N}";
            var formData = new Dictionary<string, string>
            {
                ["processId"] = processId,
                ["useLegacy"] = useLegacy.ToString(),
                ["runAsAdministrator"] = runAsAdministrator.ToString(),
                ["wait"] = wait.ToString()
            };
            if (!string.IsNullOrEmpty(workingDirectory))
                formData["workingDirectory"] = workingDirectory;

            return await ExecuteWebRequest(
                "/api/process/start-powershell",
                formData,
                "Start PowerShell session"
            );
        }

        /// <summary>
        /// Send input to a process's stdin
        /// </summary>
        public async Task<MCPResponse> SendProcessInput(string processId, string text, bool addNewline = true, int wait = 0)
        {
            return await ExecuteWebRequest(
                $"/api/process/{processId}/input",
                new Dictionary<string, string>
                {
                    ["text"] = text,
                    ["addNewline"] = addNewline.ToString(),
                    ["wait"] = wait.ToString()
                },
                $"Send input to process: {processId}"
            );
        }

        /// <summary>
        /// Get output from a process (stdout and stderr)
        /// </summary>
        public async Task<MCPResponse> GetProcessOutput(string processId, int wait = 0)
        {
            var url = wait > 0 
                ? $"/api/process/{processId}/output?wait={wait}"
                : $"/api/process/{processId}/output";
            
            return await ExecuteGetRequest(url, $"Get output from: {processId}");
        }

        /// <summary>
        /// Stop a process
        /// </summary>
        public async Task<MCPResponse> StopProcess(string processId, bool force = false)
        {
            return await ExecuteWebRequest(
                $"/api/process/{processId}/stop",
                new Dictionary<string, string> { ["force"] = force.ToString() },
                $"Stop process: {processId}"
            );
        }

        /// <summary>
        /// List all managed processes
        /// </summary>
        public async Task<MCPResponse> ListProcesses()
        {
            return await ExecuteGetRequest("/api/process/list", "List processes");
        }

        #endregion

        #region HTTP Request Methods

        /// <summary>
        /// Execute HTTP requests like curl for web APIs
        /// </summary>
        public async Task<MCPResponse> ExecuteHttpRequest(
            string url, 
            string method = "GET", 
            Dictionary<string, string>? headers = null, 
            string? body = null, 
            string contentType = "application/json",
            int timeout = 30,
            bool followRedirects = true)
        {
            try
            {
                _logger.LogInfo($"HTTP {method} request to {url}");

                var request = new HttpRequestMessage(new HttpMethod(method.ToUpper()), url);

                if (headers != null)
                {
                    foreach (var header in headers)
                    {
                        if (!header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                        {
                            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                        }
                    }
                }

                if (!string.IsNullOrEmpty(body) && IsBodyMethod(method))
                {
                    request.Content = new StringContent(body, Encoding.UTF8, contentType);
                }

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                var result = new
                {
                    StatusCode = (int)response.StatusCode,
                    StatusMessage = response.StatusCode.ToString(),
                    Headers = response.Headers.ToDictionary(h => h.Key, h => string.Join(", ", h.Value)),
                    Content = responseContent,
                    IsSuccess = response.IsSuccessStatusCode,
                    RequestUrl = url,
                    RequestMethod = method.ToUpper()
                };

                _logger.LogInfo($"HTTP {method} completed: {response.StatusCode}");

                return new MCPResponse
                {
                    Success = true,
                    Data = JsonSerializer.Serialize(result, _jsonOptions),
                    Error = response.IsSuccessStatusCode ? null : $"HTTP {response.StatusCode}"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"HTTP request failed: {ex.Message}");
                return CreateErrorResponse($"HTTP Request Error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError($"HTTP request timeout: {ex.Message}");
                return CreateErrorResponse($"Request Timeout (>{timeout}s): {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Unexpected error: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
        }

        #endregion

        #region SSH Methods

        /// <summary>
        /// Run a remote SSH command using OpenSSH or PuTTY plink via API
        /// </summary>
        public async Task<MCPResponse> RunSsh(
            string host,
            int port,
            string user,
            string command,
            string? password = null,
            string? privateKeyPath = null,
            int waitSeconds = 0,
            bool usePlink = false,
            bool strictHostKeyChecking = false,
            string? hostKeyFingerprint = null)
        {
            var formData = new Dictionary<string, string>
            {
                ["Host"] = host,
                ["Port"] = port.ToString(),
                ["User"] = user,
                ["Command"] = command,
                ["WaitSeconds"] = waitSeconds.ToString(),
                ["UsePlink"] = usePlink.ToString(),
                ["StrictHostKeyChecking"] = strictHostKeyChecking.ToString(),
                ["UseManaged"] = "true" // Use managed SSH service with connection pooling for better reliability
            };

            if (!string.IsNullOrEmpty(password)) formData["Password"] = password;
            if (!string.IsNullOrEmpty(privateKeyPath)) formData["PrivateKeyPath"] = privateKeyPath;
            if (!string.IsNullOrEmpty(hostKeyFingerprint)) formData["HostKeyFingerprint"] = hostKeyFingerprint;

            return await ExecuteWebRequest(
                "/api/ssh/run",
                formData,
                $"SSH run {user}@{host}:{port}"
            );
        }

        /// <summary>
        /// Fetch SSH host key fingerprint via API (managed client).
        /// </summary>
        public async Task<MCPResponse> GetSshFingerprint(string host, int port = 22, int waitSeconds = 0)
        {
            var formData = new Dictionary<string, string>
            {
                ["Host"] = host,
                ["Port"] = port.ToString(),
                ["WaitSeconds"] = waitSeconds.ToString()
            };

            return await ExecuteWebRequest(
                "/api/ssh/fingerprint",
                formData,
                $"SSH fingerprint {host}:{port}"
            );
        }

        #endregion

        #region Download Methods

        /// <summary>
        /// Start an HTTP download
        /// </summary>
        public async Task<MCPResponse> StartDownload(string downloadId, string url, string filePath, int waitSeconds = 0)
        {
            var formData = new Dictionary<string, string>
            {
                ["DownloadId"] = downloadId,
                ["Url"] = url,
                ["FilePath"] = filePath,
                ["WaitSeconds"] = waitSeconds.ToString()
            };

            return await ExecuteWebRequest(
                "/api/download/start",
                formData,
                $"Start download: {downloadId}"
            );
        }

        /// <summary>
        /// Get download progress
        /// </summary>
        public async Task<MCPResponse> GetDownloadProgress(string downloadId, int waitSeconds = 0)
        {
            var url = waitSeconds > 0 
                ? $"/api/download/progress/{downloadId}?wait={waitSeconds}"
                : $"/api/download/progress/{downloadId}";
            
            return await ExecuteGetRequest(url, $"Get download progress: {downloadId}");
        }

        /// <summary>
        /// Cancel a download
        /// </summary>
        public async Task<MCPResponse> CancelDownload(string downloadId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/download/cancel/{downloadId}");
            using var response = await _httpClient.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();
            
            return new MCPResponse
            {
                Success = response.IsSuccessStatusCode,
                Data = content
            };
        }

        /// <summary>
        /// List all downloads
        /// </summary>
        public async Task<MCPResponse> ListDownloads()
        {
            return await ExecuteGetRequest("/api/download/list", "List downloads");
        }

        #endregion

        #region SSH Download Methods

        /// <summary>
        /// Start an SSH download
        /// </summary>
        public async Task<MCPResponse> StartSshDownload(
            string downloadId,
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            string remotePath,
            string localPath,
            bool useManaged = true,
            bool strictHostKeyChecking = false,
            string? hostKeyFingerprint = null,
            int waitSeconds = 0)
        {
            var formData = new Dictionary<string, string>
            {
                ["DownloadId"] = downloadId,
                ["Host"] = host,
                ["Port"] = port.ToString(),
                ["User"] = user,
                ["RemotePath"] = remotePath,
                ["LocalPath"] = localPath,
                ["UseManaged"] = useManaged.ToString(),
                ["StrictHostKeyChecking"] = strictHostKeyChecking.ToString(),
                ["WaitSeconds"] = waitSeconds.ToString()
            };

            if (!string.IsNullOrEmpty(password)) formData["Password"] = password;
            if (!string.IsNullOrEmpty(privateKeyPath)) formData["PrivateKeyPath"] = privateKeyPath;
            if (!string.IsNullOrEmpty(hostKeyFingerprint)) formData["HostKeyFingerprint"] = hostKeyFingerprint;

            return await ExecuteWebRequest(
                "/api/ssh/download/start",
                formData,
                $"Start SSH download: {downloadId}"
            );
        }

        /// <summary>
        /// Get SSH download progress
        /// </summary>
        public async Task<MCPResponse> GetSshDownloadProgress(string downloadId, int waitSeconds = 0)
        {
            var url = waitSeconds > 0 
                ? $"/api/ssh/download/progress/{downloadId}?wait={waitSeconds}"
                : $"/api/ssh/download/progress/{downloadId}";
            
            return await ExecuteGetRequest(url, $"Get SSH download progress: {downloadId}");
        }

        /// <summary>
        /// Cancel an SSH download
        /// </summary>
        public async Task<MCPResponse> CancelSshDownload(string downloadId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/ssh/download/cancel/{downloadId}");
            using var response = await _httpClient.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();
            
            return new MCPResponse
            {
                Success = response.IsSuccessStatusCode,
                Data = content
            };
        }

        /// <summary>
        /// List all SSH downloads
        /// </summary>
        public async Task<MCPResponse> ListSshDownloads()
        {
            return await ExecuteGetRequest("/api/ssh/download/list", "List SSH downloads");
        }

        #endregion

        #region SSH Upload Methods

        /// <summary>
        /// Start an SSH upload
        /// </summary>
        public async Task<MCPResponse> StartSshUpload(
            string uploadId,
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            string remotePath,
            string localPath,
            bool useManaged = true,
            bool strictHostKeyChecking = false,
            string? hostKeyFingerprint = null,
            int waitSeconds = 0)
        {
            var formData = new Dictionary<string, string>
            {
                ["UploadId"] = uploadId,
                ["Host"] = host,
                ["Port"] = port.ToString(),
                ["User"] = user,
                ["RemotePath"] = remotePath,
                ["LocalPath"] = localPath,
                ["UseManaged"] = useManaged.ToString(),
                ["StrictHostKeyChecking"] = strictHostKeyChecking.ToString(),
                ["WaitSeconds"] = waitSeconds.ToString()
            };

            if (!string.IsNullOrEmpty(password)) formData["Password"] = password;
            if (!string.IsNullOrEmpty(privateKeyPath)) formData["PrivateKeyPath"] = privateKeyPath;
            if (!string.IsNullOrEmpty(hostKeyFingerprint)) formData["HostKeyFingerprint"] = hostKeyFingerprint;

            // Use appropriate timeout for SSH uploads
            // If waitSeconds=0, the start request should return immediately, so use a short timeout
            // If waitSeconds>0, we're waiting for completion, so use waitSeconds + buffer
            var timeout = waitSeconds > 0 
                ? TimeSpan.FromSeconds(Math.Max(waitSeconds + 120, 600)) // waitSeconds + 2 minute buffer, minimum 10 minutes
                : TimeSpan.FromSeconds(30); // 30 seconds should be enough for the start request to return
            
            return await ExecuteWebRequest(
                "/api/ssh/upload/start",
                formData,
                $"Start SSH upload: {uploadId}",
                timeout
            );
        }

        /// <summary>
        /// Get SSH upload progress
        /// </summary>
        public async Task<MCPResponse> GetSshUploadProgress(string uploadId, int waitSeconds = 0)
        {
            var url = waitSeconds > 0 
                ? $"/api/ssh/upload/progress/{uploadId}?wait={waitSeconds}"
                : $"/api/ssh/upload/progress/{uploadId}";
            
            // Use longer timeout when waiting for progress
            var timeout = waitSeconds > 0 
                ? TimeSpan.FromSeconds(waitSeconds + 30) // waitSeconds + 30 second buffer
                : (TimeSpan?)null; // Use default timeout for non-waiting requests
            
            if (timeout.HasValue)
            {
                return await ExecuteGetRequestWithTimeout(url, $"Get SSH upload progress: {uploadId}", timeout.Value);
            }
            
            return await ExecuteGetRequest(url, $"Get SSH upload progress: {uploadId}");
        }

        /// <summary>
        /// Cancel an SSH upload
        /// </summary>
        public async Task<MCPResponse> CancelSshUpload(string uploadId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/ssh/upload/cancel/{uploadId}");
            using var response = await _httpClient.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();
            
            return new MCPResponse
            {
                Success = response.IsSuccessStatusCode,
                Data = content
            };
        }

        /// <summary>
        /// List all SSH uploads
        /// </summary>
        public async Task<MCPResponse> ListSshUploads()
        {
            return await ExecuteGetRequest("/api/ssh/upload/list", "List SSH uploads");
        }

        #endregion

        #region Interactive SSH Methods

        /// <summary>
        /// Start an interactive SSH session
        /// </summary>
        public async Task<MCPResponse> StartInteractiveSshSession(
            string sessionId,
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            int waitSeconds = 0,
            bool strictHostKeyChecking = false,
            string? hostKeyFingerprint = null)
        {
            var formData = new Dictionary<string, string>
            {
                ["SessionId"] = sessionId,
                ["Host"] = host,
                ["Port"] = port.ToString(),
                ["User"] = user,
                ["WaitSeconds"] = waitSeconds.ToString(),
                ["StrictHostKeyChecking"] = strictHostKeyChecking.ToString()
            };

            if (!string.IsNullOrEmpty(password)) formData["Password"] = password;
            if (!string.IsNullOrEmpty(privateKeyPath)) formData["PrivateKeyPath"] = privateKeyPath;
            if (!string.IsNullOrEmpty(hostKeyFingerprint)) formData["HostKeyFingerprint"] = hostKeyFingerprint;

            return await ExecuteWebRequest(
                "/api/ssh/interactive/start",
                formData,
                $"Start interactive SSH session: {user}@{host}:{port}"
            );
        }

        /// <summary>
        /// Send input to an interactive SSH session
        /// </summary>
        public async Task<MCPResponse> SendSshSessionInput(
            string sessionId,
            string text,
            bool addNewline = true,
            int waitSeconds = 0)
        {
            var formData = new Dictionary<string, string>
            {
                ["Text"] = text,
                ["AddNewline"] = addNewline.ToString(),
                ["WaitSeconds"] = waitSeconds.ToString()
            };

            return await ExecuteWebRequest(
                $"/api/ssh/interactive/{sessionId}/input",
                formData,
                $"Send input to SSH session: {sessionId}"
            );
        }

        /// <summary>
        /// Get SSH session output
        /// </summary>
        public async Task<MCPResponse> GetSshSessionOutput(string sessionId, int waitSeconds = 0)
        {
            var url = waitSeconds > 0 
                ? $"/api/ssh/interactive/{sessionId}/output?waitSeconds={waitSeconds}"
                : $"/api/ssh/interactive/{sessionId}/output";
            
            return await ExecuteGetRequest(url, $"Get SSH session output: {sessionId}");
        }

        /// <summary>
        /// Stop an SSH session
        /// </summary>
        public async Task<MCPResponse> StopSshSession(string sessionId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/ssh/interactive/{sessionId}/stop");
            using var response = await _httpClient.SendAsync(request);
            var content = await response.Content.ReadAsStringAsync();
            
            return new MCPResponse
            {
                Success = response.IsSuccessStatusCode,
                Data = content
            };
        }

        /// <summary>
        /// List all SSH sessions
        /// </summary>
        public async Task<MCPResponse> ListSshSessions()
        {
            return await ExecuteGetRequest("/api/ssh/interactive/list", "List SSH sessions");
        }

        #endregion

        #region PDF Conversion Methods

        /// <summary>
        /// Convert PDF to HTML
        /// </summary>
        public async Task<MCPResponse> ConvertPdfToHtml(string inFilePath, string? outFilePath = null)
        {
            try
            {
                _logger.LogInfo($"Converting PDF to HTML: {inFilePath}");

                var requestBody = new
                {
                    InFilePath = inFilePath,
                    OutFilePath = outFilePath
                };

                var jsonBody = JsonSerializer.Serialize(requestBody, _jsonOptions);
                var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using var requestMessage = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/pdf/to-html")
                {
                    Content = content
                };

                var response = await _httpClient.SendAsync(requestMessage);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Successfully converted PDF to HTML: {inFilePath}");
                    return new MCPResponse
                    {
                        Success = true,
                        Data = responseContent
                    };
                }
                else
                {
                    _logger.LogWarning($"Failed to convert PDF to HTML: {response.StatusCode} - {responseContent}");
                    return new MCPResponse
                    {
                        Success = false,
                        Error = $"HTTP {response.StatusCode}: {responseContent}"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error converting PDF to HTML: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
        }

        /// <summary>
        /// Convert HTML to PDF
        /// </summary>
        public async Task<MCPResponse> ConvertHtmlToPdf(string inFilePath, string? outFilePath = null)
        {
            try
            {
                _logger.LogInfo($"Converting HTML to PDF: {inFilePath}");

                var requestBody = new
                {
                    InFilePath = inFilePath,
                    OutFilePath = outFilePath
                };

                var jsonBody = JsonSerializer.Serialize(requestBody, _jsonOptions);
                var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using var requestMessage = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/pdf/from-html")
                {
                    Content = content
                };

                var response = await _httpClient.SendAsync(requestMessage);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Successfully converted HTML to PDF: {inFilePath}");
                    return new MCPResponse
                    {
                        Success = true,
                        Data = responseContent
                    };
                }
                else
                {
                    _logger.LogWarning($"Failed to convert HTML to PDF: {response.StatusCode} - {responseContent}");
                    return new MCPResponse
                    {
                        Success = false,
                        Error = $"HTTP {response.StatusCode}: {responseContent}"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error converting HTML to PDF: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Create a temporary HttpClient with a short timeout for quick operations
        /// </summary>
        private HttpClient CreateShortTimeoutClient(TimeSpan timeout)
        {
            return new HttpClient
            {
                Timeout = timeout,
                MaxResponseContentBufferSize = 1024 * 1024 // 1MB should be enough for register/unregister responses
            };
        }

        /// <summary>
        /// Execute a POST request to web automation endpoint
        /// </summary>
        private async Task<MCPResponse> ExecuteWebRequest(
            string endpoint,
            Dictionary<string, string> formData,
            string operationName,
            TimeSpan? timeout = null)
        {
            HttpClient? clientToUse = null;
            try
            {
                _logger.LogInfo($"Executing: {operationName}");

                // Use streaming to avoid buffering large responses in memory
                var requestContent = new FormUrlEncodedContent(formData);
                using var requestMessage = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}{endpoint}")
                {
                    Content = requestContent
                };
                
                HttpResponseMessage response;
                if (timeout.HasValue)
                {
                    // Create a client with the specified timeout to ensure it's respected
                    clientToUse = CreateShortTimeoutClient(timeout.Value);
                    response = await clientToUse.SendAsync(
                        requestMessage,
                        HttpCompletionOption.ResponseHeadersRead);
                }
                else
                {
                    response = await _httpClient.SendAsync(
                        requestMessage,
                        HttpCompletionOption.ResponseHeadersRead);
                }

                string content;
                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 8192, leaveOpen: false))
                {
                    content = await reader.ReadToEndAsync();
                }

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Success: {operationName}");
                    
                    // For SSH endpoints, parse the JSON response to extract the actual success status
                    if (endpoint.Contains("/ssh/"))
                    {
                        _logger.LogInfo($"SSH endpoint detected: {endpoint}");
                        _logger.LogInfo($"Raw response content: {content}");
                        
                        try
                        {
                            var sshResponse = JsonSerializer.Deserialize<SshRunResponse>(content, _jsonOptions);
                            _logger.LogInfo($"Deserialized SSH response - Success: {sshResponse?.Success}, ExitCode: {sshResponse?.ExitCode}, Error: {sshResponse?.Error}");
                            
                            return new MCPResponse
                            {
                                Success = sshResponse?.Success ?? false,
                                Data = content,
                                Error = sshResponse?.Error
                            };
                        }
                        catch (JsonException ex)
                        {
                            _logger.LogError($"JSON deserialization failed: {ex.Message}");
                            _logger.LogError($"Content that failed to parse: {content}");
                            
                            // Fallback to original behavior if JSON parsing fails
                            return new MCPResponse
                            {
                                Success = true,
                                Data = content
                            };
                        }
                    }
                    
                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }

                _logger.LogError($"Failed: {operationName} - HTTP {response.StatusCode}");
                return new MCPResponse
                {
                    Success = false,
                    Error = $"HTTP {response.StatusCode}: {content}"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"HTTP error in {operationName}: {ex.Message}");
                return CreateErrorResponse($"HTTP Request Error: Cannot connect to AutomationAPI server at {_baseUrl}. Please ensure the server is running. Details: {ex.Message}");
            }
            catch (TaskCanceledException ex) when (ex.CancellationToken.IsCancellationRequested)
            {
                _logger.LogError($"Timeout in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Timeout: The AutomationAPI server at {_baseUrl} is not responding. Please ensure the server is running.");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError($"Request cancelled in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Cancelled: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in {operationName}: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
            finally
            {
                // Dispose the short-timeout client if we created one
                clientToUse?.Dispose();
            }
        }

        /// <summary>
        /// Execute a POST request to web automation endpoint
        /// </summary>
        private async Task<MCPResponse> ExecutePostRequest(
            string endpoint,
            Dictionary<string, string> formData,
            string operationName)
        {
            try
            {
                _logger.LogInfo($"Executing: {operationName}");

                var requestContent = new FormUrlEncodedContent(formData);
                using var requestMessage = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}{endpoint}")
                {
                    Content = requestContent
                };
                var response = await _httpClient.SendAsync(
                    requestMessage,
                    HttpCompletionOption.ResponseHeadersRead);

                string content;
                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 8192, leaveOpen: false))
                {
                    content = await reader.ReadToEndAsync();
                }

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Success: {operationName}");
                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }

                _logger.LogError($"Failed: {operationName} - HTTP {response.StatusCode}");
                return new MCPResponse
                {
                    Success = false,
                    Error = $"HTTP {response.StatusCode}: {content}"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"HTTP error in {operationName}: {ex.Message}");
                return CreateErrorResponse($"HTTP Request Error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError($"Timeout in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Timeout: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in {operationName}: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
        }

        /// <summary>
        /// Execute a DELETE request to web automation endpoint
        /// </summary>
        private async Task<MCPResponse> ExecuteDeleteRequest(string endpoint, string operationName)
        {
            try
            {
                _logger.LogInfo($"Executing: {operationName}");

                using var requestMessage = new HttpRequestMessage(HttpMethod.Delete, $"{_baseUrl}{endpoint}");
                var response = await _httpClient.SendAsync(
                    requestMessage,
                    HttpCompletionOption.ResponseHeadersRead);

                string content;
                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 8192, leaveOpen: false))
                {
                    content = await reader.ReadToEndAsync();
                }

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Success: {operationName}");
                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }

                _logger.LogError($"Failed: {operationName} - HTTP {response.StatusCode}");
                return new MCPResponse
                {
                    Success = false,
                    Error = $"HTTP {response.StatusCode}: {content}"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"HTTP error in {operationName}: {ex.Message}");
                return CreateErrorResponse($"HTTP Request Error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError($"Timeout in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Timeout: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in {operationName}: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
        }

        /// <summary>
        /// Execute a GET request to web automation endpoint with custom timeout
        /// </summary>
        private async Task<MCPResponse> ExecuteGetRequestWithTimeout(string endpoint, string operationName, TimeSpan timeout)
        {
            HttpClient? clientToUse = null;
            try
            {
                _logger.LogInfo($"Executing: {operationName} (timeout: {timeout.TotalSeconds}s)");

                // Create a client with the specified timeout
                clientToUse = CreateShortTimeoutClient(timeout);
                
                // Stream the response to avoid default buffering limits
                var response = await clientToUse.GetAsync($"{_baseUrl}{endpoint}", HttpCompletionOption.ResponseHeadersRead);
                string content;
                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 8192, leaveOpen: false))
                {
                    content = await reader.ReadToEndAsync();
                }

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Success: {operationName}");
                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }

                _logger.LogError($"Failed: {operationName} - HTTP {response.StatusCode}");
                return new MCPResponse
                {
                    Success = false,
                    Error = $"HTTP {response.StatusCode}: {content}"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"HTTP error in {operationName}: {ex.Message}");
                return CreateErrorResponse($"HTTP Request Error: {ex.Message}");
            }
            catch (TaskCanceledException ex) when (ex.CancellationToken.IsCancellationRequested)
            {
                _logger.LogError($"Timeout in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Timeout: The AutomationAPI server at {_baseUrl} is not responding within {timeout.TotalSeconds} seconds. Please ensure the server is running.");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError($"Request cancelled in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Timeout: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in {operationName}: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
            finally
            {
                clientToUse?.Dispose();
            }
        }

        /// <summary>
        /// Execute a GET request to web automation endpoint
        /// </summary>
        private async Task<MCPResponse> ExecuteGetRequest(string endpoint, string operationName)
        {
            try
            {
                _logger.LogInfo($"Executing: {operationName}");

                // Stream the response to avoid default buffering limits
                var response = await _httpClient.GetAsync($"{_baseUrl}{endpoint}", HttpCompletionOption.ResponseHeadersRead);
                string content;
                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 8192, leaveOpen: false))
                {
                    content = await reader.ReadToEndAsync();
                }

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInfo($"Success: {operationName}");
                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }

                _logger.LogError($"Failed: {operationName} - HTTP {response.StatusCode}");
                return new MCPResponse
                {
                    Success = false,
                    Error = $"HTTP {response.StatusCode}: {content}"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"HTTP error in {operationName}: {ex.Message}");
                return CreateErrorResponse($"HTTP Request Error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError($"Timeout in {operationName}: {ex.Message}");
                return CreateErrorResponse($"Request Timeout: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in {operationName}: {ex.Message}");
                return CreateErrorResponse(ex.Message);
            }
        }

        private static MCPResponse CreateErrorResponse(string errorMessage)
            {
                return new MCPResponse
                {
                    Success = false,
                Error = errorMessage
            };
        }

        private static bool IsBodyMethod(string method)
        {
            var upperMethod = method.ToUpper();
            return upperMethod == "POST" || upperMethod == "PUT" || upperMethod == "PATCH";
        }

        /// <summary>
        /// Test connection to AutomationAPI
        /// </summary>
        public async Task<MCPResponse> TestConnection()
        {
            return await ExecuteGetRequest("/api/process/list", "Test connection");
        }

        /// <summary>
        /// Get version information for MCP server and API
        /// </summary>
        public async Task<MCPResponse> GetVersionInfo()
        {
            try
            {
                var mcpVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "2.3.0.0";
                var apiVersion = "2.3.0";
                
                // Try to get API version from a simple endpoint
                var apiResponse = await ExecuteGetRequest("/api/process/list", "Get API version");
                
                var versionInfo = new
                {
                    McpServer = new
                    {
                        Name = "AutomationAPI MCP Server",
                        Version = mcpVersion,
                        Status = "Running"
                    },
                    ApiServer = new
                    {
                        Name = "AutomationAPI",
                        Version = apiVersion,
                        Status = apiResponse.Success ? "Connected" : "Disconnected",
                        BaseUrl = _baseUrl
                    },
                    Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                };

                return new MCPResponse
                {
                    Success = true,
                    Data = System.Text.Json.JsonSerializer.Serialize(versionInfo, new JsonSerializerOptions { WriteIndented = true })
                };
            }
            catch (Exception ex)
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = $"Failed to get version info: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// Register this Cursor instance with a role. Auto-detects HWND from foreground window and sends to API.
        /// </summary>
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        public async Task<MCPResponse> Register(string role)
        {
            // Auto-detect HWND from foreground window
            long hwnd = GetForegroundCursorWindowHwnd();
            if (hwnd == 0)
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "Failed to auto-detect foreground Cursor window HWND. Please ensure a Cursor window is in the foreground."
                };
            }
            
            var formData = new Dictionary<string, string> { 
                ["role"] = role,
                ["hwnd"] = hwnd.ToString()
            };
            
            return await ExecuteWebRequest("/api/cursor/register", formData, "Register Cursor", TimeSpan.FromSeconds(10));
        }

        /// <summary>
        /// Unregister this Cursor window using role parameter.
        /// </summary>
        public async Task<MCPResponse> Unregister(string role)
        {
            if (string.IsNullOrEmpty(role))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "Role parameter is required for unregister."
                };
            }
            
            var formData = new Dictionary<string, string>
            {
                ["role"] = role
            };
            
            return await ExecuteWebRequest("/api/cursor/unregister", formData, "Unregister Cursor", TimeSpan.FromSeconds(10));
        }

        /// <summary>
        /// Get all registered Cursor windows with their roles
        /// </summary>
        public async Task<MCPResponse> ListRegistered()
        {
            using var shortTimeoutClient = CreateShortTimeoutClient(TimeSpan.FromSeconds(10));
            try
            {
                var response = await shortTimeoutClient.GetAsync($"{_baseUrl}/api/cursor/list-registered");
                var content = await response.Content.ReadAsStringAsync();
                
                if (response.IsSuccessStatusCode)
                {
                    if (!TryParseSuccessResponse(content, out var apiSuccess, out var apiError))
                    {
                        return new MCPResponse
                        {
                            Success = false,
                            Error = "Failed to parse list_registered response from AutomationAPI."
                        };
                    }

                    if (!apiSuccess)
                    {
                        return new MCPResponse
                        {
                            Success = false,
                            Error = string.IsNullOrEmpty(apiError) ? "AutomationAPI returned an error when listing registered windows." : apiError
                        };
                    }

                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }
                else
                {
                    return new MCPResponse
                    {
                        Success = false,
                        Error = $"Failed to list registered windows: {content}"
                    };
                }
            }
            catch (TaskCanceledException)
            {
                // This will catch both timeout and cancellation
                return new MCPResponse
                {
                    Success = false,
                    Error = $"Request Timeout: The AutomationAPI server at {_baseUrl} is not responding within 10 seconds. Please ensure the server is running."
                };
            }
            catch (HttpRequestException ex)
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = $"HTTP Request Error: Cannot connect to AutomationAPI server at {_baseUrl}. Please ensure the server is running. Details: {ex.Message}"
                };
            }
            catch (Exception ex)
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = $"Failed to list registered windows: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// Post a message to another Cursor agent with additional context.
        /// Maps: additionalInformation -> response (stored), message -> command (typed), role -> role (target).
        /// </summary>
        /// <param name="additionalInformation">Contains what is happening, results, and summary. This includes detailed information about the current state, outcomes, and context.</param>
        /// <param name="message">A small/short command indicating what to do. This is the brief instruction that gets typed into the Cursor window.</param>
        /// <param name="role">The role identifier of the target Cursor agent. If not provided, uses the role from registration.</param>
        public async Task<MCPResponse> PostAssistantMessage(string additionalInformation, string? message = null, string? role = null)
        {
            if (string.IsNullOrEmpty(role))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "Role parameter is required for post_assistant_message."
                };
            }
            
            // Map to API parameter names:
            // - additionalInformation -> response (what is happening, results, and summary - stored message content)
            // - message -> command (small/short command that gets typed into the Cursor window)
            // If additionalInformation is not provided, use message for both stored content and command
            var storedContent = additionalInformation ?? message ?? string.Empty;
            var commandToType = message ?? string.Empty;
            
            var formData = new Dictionary<string, string>
            {
                ["response"] = storedContent,
                ["command"] = commandToType,
                ["role"] = role
            };
            
            return await ExecuteWebRequest("/api/cursor/message", formData, "Post assistant message");
        }

        /// <summary>
        /// Get and delete all messages for the current Cursor agent's role.
        /// Each Cursor agent should only get messages for its own role.
        /// </summary>
        /// <param name="myRole">The role identifier of the current Cursor agent. Messages are retrieved only for this specific role.</param>
        public async Task<MCPResponse> GetMessages(string myRole)
        {
            if (string.IsNullOrEmpty(myRole))
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = "myRole parameter is required for get_messages."
                };
            }
            
            try
            {
                var queryString = $"?role={Uri.EscapeDataString(myRole)}";
                var response = await _httpClient.GetAsync($"{_baseUrl}/api/cursor/messages{queryString}");
                var content = await response.Content.ReadAsStringAsync();
                
                if (response.IsSuccessStatusCode)
                {
                    return new MCPResponse
                    {
                        Success = true,
                        Data = content
                    };
                }
                else
                {
                    return new MCPResponse
                    {
                        Success = false,
                        Error = $"Failed to get messages: {content}"
                    };
                }
            }
            catch (Exception ex)
            {
                return new MCPResponse
                {
                    Success = false,
                    Error = $"Failed to get messages: {ex.Message}"
                };
            }
        }



        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static int? GetParentProcessId(System.Diagnostics.Process process)
        {
            try
            {
                // Use a timeout for WMI queries to prevent hanging
                using var search = new System.Management.ManagementObjectSearcher("SELECT ParentProcessId FROM Win32_Process WHERE ProcessId = " + process.Id);
                search.Options.Timeout = TimeSpan.FromSeconds(2); // 2 second timeout for WMI query
                foreach (var obj in search.Get())
                {
                    return Convert.ToInt32(obj["ParentProcessId"]);
                }
            }
            catch (Exception)
            {
                // WMI query failed or timed out, return null
            }
            return null;
        }

        /// <summary>
        /// Gets the foreground Cursor window handle (HWND) if it belongs to a Cursor process
        /// Returns the HWND as long, or 0 if not found
        /// </summary>
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static long GetForegroundCursorWindowHwnd()
        {
            try
            {
                // Get the window that currently has focus
                IntPtr foregroundWindow = GetForegroundWindow();
                if (foregroundWindow == IntPtr.Zero)
                {
                    Console.Error.WriteLine("No foreground window found");
                    return 0;
                }
                
                // Get the process ID of the foreground window
                uint foregroundPid;
                GetWindowThreadProcessId(foregroundWindow, out foregroundPid);
                
                // Check if foreground window belongs to a Cursor process
                try
                {
                    var foregroundProcess = System.Diagnostics.Process.GetProcessById((int)foregroundPid);
                    if (!foregroundProcess.ProcessName.Equals("Cursor", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.Error.WriteLine($"Foreground window (PID {foregroundPid}) does not belong to a Cursor process ({foregroundProcess.ProcessName})");
                        return 0;
                    }
                    Console.Error.WriteLine($"Foreground window confirmed to belong to Cursor process (PID {foregroundPid})");
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Could not verify foreground process: {ex.Message}");
                    return 0;
                }
                
                // Verify window is visible and has Cursor in title
                if (!IsWindowVisible(foregroundWindow))
                {
                    Console.Error.WriteLine("Foreground window is not visible");
                    return 0;
                }
                
                int windowTextLength = GetWindowTextLength(foregroundWindow);
                if (windowTextLength > 0)
                {
                    var windowTitle = new StringBuilder(windowTextLength + 1);
                    GetWindowText(foregroundWindow, windowTitle, windowTitle.Capacity);
                    string title = windowTitle.ToString();
                    
                    if (title.Contains("Cursor", StringComparison.OrdinalIgnoreCase))
                    {
                        long hwnd = foregroundWindow.ToInt64();
                        Console.Error.WriteLine($"Found foreground Cursor window: HWND {hwnd}, Title: '{title}'");
                        return hwnd;
                    }
                    else
                    {
                        Console.Error.WriteLine($"Foreground window title '{title}' does not contain 'Cursor'");
                    }
                }
                else
                {
                    Console.Error.WriteLine("Foreground window has no title");
                }
                
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error getting foreground Cursor window HWND: {ex.Message}");
                return 0;
            }
        }


        /// <summary>
        /// Walks up the process tree to find the Cursor process that launched this MCP server
        /// </summary>
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static int? FindCursorProcessId(int startProcessId)
        {
            try
            {
                var current = System.Diagnostics.Process.GetProcessById(startProcessId);
                var visited = new HashSet<int>();
                var processChain = new List<string>();
                
                while (current != null && !visited.Contains(current.Id))
                {
                    visited.Add(current.Id);
                    processChain.Add($"{current.ProcessName} (PID: {current.Id})");
                    
                    // Check if current process is Cursor
                    if (current.ProcessName.Equals("Cursor", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.Error.WriteLine($"Found Cursor process! Chain: {string.Join(" -> ", processChain)}");
                        return current.Id;
                    }
                    
                    // Get parent
                    var parentId = GetParentProcessId(current);
                    if (!parentId.HasValue) 
                    {
                        Console.Error.WriteLine($"No parent found for {current.ProcessName} (PID: {current.Id})");
                        break;
                    }
                    
                    try
                    {
                        current = System.Diagnostics.Process.GetProcessById(parentId.Value);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"Error getting process {parentId.Value}: {ex.Message}");
                        break;
                    }
                }
                
                Console.Error.WriteLine($"Process tree walking complete. Chain: {string.Join(" -> ", processChain)}");
            }
            catch (Exception ex)
            {
                // Log error but don't fail
                Console.Error.WriteLine($"Error finding Cursor process: {ex.Message}");
            }
            
            return null;
        }

        /// <summary>
        /// Fallback method to find any Cursor process if process tree walking fails
        /// </summary>
        private static int? FindAnyCursorProcess()
        {
            try
            {
                var processes = System.Diagnostics.Process.GetProcessesByName("Cursor");
                foreach (var process in processes)
                {
                    if (process.MainWindowHandle != IntPtr.Zero)
                    {
                        Console.Error.WriteLine($"Found Cursor process with window: PID {process.Id}");
                        return process.Id;
                    }
                }
                
                Console.Error.WriteLine("No Cursor process with valid window found");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error finding any Cursor process: {ex.Message}");
            }
            
            return null;
        }


        #endregion

        public void Dispose()
        {
            // Shared HttpClient is static, don't dispose
        }

        private static bool TryParseSuccessResponse(string? json, out bool success, out string? error)
        {
            success = false;
            error = null;

            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("success", out var successElement) && successElement.ValueKind == JsonValueKind.True)
                {
                    success = true;
                }
                else if (root.TryGetProperty("success", out var successFalseElement) && successFalseElement.ValueKind == JsonValueKind.False)
                {
                    success = false;
                }
                else
                {
                    // If there's no explicit success flag, treat as failure
                    success = false;
                }

                if (root.TryGetProperty("error", out var errorElement) && errorElement.ValueKind == JsonValueKind.String)
                {
                    error = errorElement.GetString();
                }

                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// MCP Response wrapper
    /// </summary>
    public class MCPResponse
    {
        public bool Success { get; set; }
        public string? Data { get; set; }
        public string? Error { get; set; }
    }

    /// <summary>
    /// MCP Logger interface for better testability
    /// </summary>
    public interface IMcpLogger
    {
        void LogInfo(string message);
        void LogError(string message);
        void LogWarning(string message);
    }

    /// <summary>
    /// Console logger implementation
    /// </summary>
    public class ConsoleMcpLogger : IMcpLogger
    {
        public void LogInfo(string message)
        {
            Console.Error.WriteLine($"[INFO] {DateTime.Now:HH:mm:ss} - {message}");
        }

        public void LogError(string message)
        {
            Console.Error.WriteLine($"[ERROR] {DateTime.Now:HH:mm:ss} - {message}");
        }

        public void LogWarning(string message)
        {
            Console.Error.WriteLine($"[WARN] {DateTime.Now:HH:mm:ss} - {message}");
        }
    }
}
