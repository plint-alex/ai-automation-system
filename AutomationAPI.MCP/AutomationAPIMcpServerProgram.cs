using System.Text.Json;
using System.Text;
using AutomationAPI;

namespace AutomationAPIMcpServerProgram
{
    /// <summary>
    /// Standalone MCP Server program for AutomationAPI
    /// Provides web automation and HTTP request capabilities via MCP protocol
    /// </summary>
    class Program
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private static IMcpLogger? _logger;

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        public static async Task<int> Main(string[] args)
        {
            return await RunMcpServer(args);
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        public static async Task<int> RunMcpServer(string[] args)
        {
            try
            {
                var baseUrl = Environment.GetEnvironmentVariable("AUTOMATIONAPI_BASE_URL") ?? "http://localhost:7000";
                var disabledEnv = Environment.GetEnvironmentVariable("AUTOMATIONAPI_MCP_DISABLED");
                var isDisabled = string.Equals(disabledEnv, "1", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(disabledEnv, "true", StringComparison.OrdinalIgnoreCase);

                // CLI subcommands
                if (args.Length > 0)
                {
                    var sub = args[0];
                    if (sub == "ssh-fingerprint")
                    {
                        return await CliSshFingerprint(args.Skip(1).ToArray());
                    }
                    if (sub == "ssh-run")
                    {
                        return await CliSshRun(baseUrl, args.Skip(1).ToArray());
                    }
                }

                // Parse generic flags
                for (int i = 0; i < args.Length; i++)
                {
                    switch (args[i])
                    {
                        case "--base-url" when i + 1 < args.Length:
                            baseUrl = args[++i];
                            break;
                        case "--disabled":
                            isDisabled = true;
                            break;
                        case "--help":
                        case "-h":
                            ShowHelp();
                            return 0;
                    }
                }

                if (isDisabled)
                {
                    // Exit immediately when disabled via flag/env. Useful when Cursor disables MCP server.
                    return 0;
                }

                _logger = new ConsoleMcpLogger();
                var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "2.3.0.0";
                _logger.LogInfo($"AutomationAPI MCP Server v{version} starting...");
                _logger.LogInfo($"Base URL: {baseUrl}");

                using var mcpServer = new AutomationAPIMcpServer(baseUrl, _logger);
            
            // Test connection to AutomationAPI
                var testResponse = await mcpServer.TestConnection();
                if (!testResponse.Success)
                {
                    _logger.LogWarning($"Could not connect to AutomationAPI at {baseUrl}");
                    _logger.LogWarning($"Error: {testResponse.Error}");
                    _logger.LogWarning("Make sure AutomationAPI is running. Server will continue anyway...");
                }
                else
                {
                    _logger.LogInfo("✓ Successfully connected to AutomationAPI");
                }

                _logger.LogInfo($"MCP Server v{version} is ready to handle requests.");
                PrintAvailableTools();

                // Handle MCP requests
                await HandleMcpRequests(mcpServer);

                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[FATAL] {ex.Message}");
                Console.Error.WriteLine(ex.StackTrace);
                return 1;
            }
        }

        static void PrintAvailableTools()
        {
            _logger?.LogInfo("Available MCP Tools:");
            _logger?.LogInfo("  Web Automation:");
            _logger?.LogInfo("    - web_create_session: Create a new web automation session");
            _logger?.LogInfo("    - web_navigate: Navigate to URL");
            _logger?.LogInfo("    - web_click: Click elements on webpage");
            _logger?.LogInfo("    - web_fill_field: Fill form fields");
            _logger?.LogInfo("    - web_execute_script: Execute JavaScript");
            _logger?.LogInfo("    - web_screenshot: Take screenshot with auto-paste. Workflow: Use full page with grid=true to measure coordinates, then crop with grid=false to extract content. Rulers always present.");
            _logger?.LogInfo("    - web_get_page_info: Get page information");
            _logger?.LogInfo("    - web_close_session: Close the current web session");
            _logger?.LogInfo("  Process Management:");
            _logger?.LogInfo("    - process_start: Start console application");
            _logger?.LogInfo("    - process_start_powershell: Start PowerShell session");
            _logger?.LogInfo("    - process_send_input: Send input to process");
            _logger?.LogInfo("    - process_get_output: Get process output");
            _logger?.LogInfo("    - process_stop: Stop a process");
            _logger?.LogInfo("    - process_list: List all processes");
            _logger?.LogInfo("  HTTP Requests:");
            _logger?.LogInfo("    - web_curl: Execute HTTP requests (curl-like)");
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        static async Task HandleMcpRequests(AutomationAPIMcpServer mcpServer)
        {
            _logger?.LogInfo("Waiting for MCP requests...");
            
            // Configure console for optimal performance
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            
            while (true)
            {
                try
                {
                    // Use a timeout to prevent busy-waiting and high CPU usage
                    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
                    var input = await Console.In.ReadLineAsync().WaitAsync(cts.Token);
                    
                    if (input == null)
                    {
                        // STDIN closed (Cursor exited). Shut down gracefully.
                        _logger?.LogInfo("STDIN closed. Shutting down MCP server.");
                        break;
                    }
                    if (string.IsNullOrWhiteSpace(input))
                    {
                        continue;
                    }

                    // Parse JSON once and reuse for both checking and deserialization
                    using var doc = JsonDocument.Parse(input);
                    var root = doc.RootElement;
                    
                    // Check if this is a notification (no id field or null id means it's a notification)
                    // Notifications don't require responses in JSON-RPC
                    bool hasId = root.TryGetProperty("id", out var idElement);
                    bool isNullId = hasId && idElement.ValueKind == System.Text.Json.JsonValueKind.Null;
                    bool isNotification = !hasId || isNullId;
                    
                    // Deserialize the request from the JsonDocument root (reusing parsed JSON)
                    McpRequest? request;
                    try
                    {
                        request = JsonSerializer.Deserialize<McpRequest>(root, JsonOptions);
                    }
                    catch (JsonException ex)
                    {
                        WriteErrorResponse(null, -32700, $"Parse error: {ex.Message}");
                        continue;
                    }
                    
                    if (request == null)
                    {
                        WriteErrorResponse(null, -32700, "Parse error: Invalid JSON");
                        continue;
                    }
                    
                    if (isNotification)
                    {
                        // Handle notifications silently (they don't require responses)
                        if (request.Method == "notifications/initialized")
                        {
                            // This is the standard MCP notification sent after initialize
                            // Silently accept it - no response needed
                            continue;
                        }
                        // For other unknown notifications, also silently ignore
                        continue;
                    }

                    var response = await ProcessMcpRequest(mcpServer, request);
                    Console.WriteLine(JsonSerializer.Serialize(response, JsonOptions));
                }
                catch (OperationCanceledException)
                {
                    // Timeout occurred, back off a bit to reduce CPU
                    await Task.Delay(50);
                    continue;
                }
                catch (JsonException ex)
                {
                    WriteErrorResponse(null, -32700, $"Parse error: {ex.Message}");
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Unhandled error: {ex.Message}");
                    WriteErrorResponse(null, -32603, $"Internal error: {ex.Message}");
                }
            }
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        static async Task<McpResponse> ProcessMcpRequest(AutomationAPIMcpServer mcpServer, McpRequest request)
        {
            try
            {
                var response = new McpResponse { Id = request.Id };

                switch (request.Method)
                {
                    case "initialize":
                        response.Result = HandleInitialize();
                        break;

                    case "tools/list":
                        response.Result = GetAvailableTools();
                        break;

                    case "tools/call":
                        if (!request.Params.HasValue)
                        {
                            response.Error = new McpError { Code = -32602, Message = "Missing params" };
                            break;
                        }
                        response.Result = await HandleToolCall(mcpServer, request.Params.Value);
                        break;

                    case "notifications/initialized":
                        // This should have been handled as a notification earlier, but just in case
                        // Return success without error for requests with id
                        response.Result = new { };
                        break;

                    default:
                        response.Error = new McpError
                        {
                            Code = -32601,
                            Message = $"Unknown method: {request.Method}"
                        };
                        break;
                }

                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"Error processing request: {ex.Message}");
                return new McpResponse
                {
                    Id = request.Id,
                    Error = new McpError
                    {
                        Code = -32603,
                        Message = $"Internal error: {ex.Message}"
                    }
                };
            }
        }

        static object HandleInitialize()
        {
            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "2.3.0.0";
            return new
            {
                protocolVersion = "2024-11-05",
                capabilities = new { tools = new { } },
                serverInfo = new
                {
                    name = "automation-api-mcp",
                    version = version
                }
            };
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        static async Task<object> HandleToolCall(AutomationAPIMcpServer mcpServer, JsonElement @params)
        {
            var name = @params.GetProperty("name").GetString();
            var arguments = @params.TryGetProperty("arguments", out var args) ? args : new JsonElement();

            return name switch
            {
                "web_create_session" => await HandleWebCreateSession(mcpServer),
                "web_navigate" => await HandleWebNavigate(mcpServer, arguments),
                "web_click" => await HandleWebClick(mcpServer, arguments),
                "web_fill_field" => await HandleWebFillField(mcpServer, arguments),
                "web_execute_script" => await HandleWebExecuteScript(mcpServer, arguments),
                "web_screenshot" => await HandleWebScreenshot(mcpServer, arguments),
                "web_get_page_info" => await HandleWebGetPageInfo(mcpServer),
                "web_get_console_logs" => await HandleWebGetConsoleLogs(mcpServer),
                "web_get_network_requests" => await HandleWebGetNetworkRequests(mcpServer),
                "web_close_session" => await HandleWebCloseSession(mcpServer),
                "web_curl" => await HandleWebCurl(mcpServer, arguments),
                "process_start" => await HandleProcessStart(mcpServer, arguments),
                "process_start_powershell" => await HandleProcessStartPowerShell(mcpServer, arguments),
                "process_send_input" => await HandleProcessSendInput(mcpServer, arguments),
                "process_get_output" => await HandleProcessGetOutput(mcpServer, arguments),
                "process_stop" => await HandleProcessStop(mcpServer, arguments),
                "process_list" => await HandleProcessList(mcpServer),
                "ssh_run" => await HandleSshRun(mcpServer, arguments),
                "ssh_fingerprint" => await HandleSshFingerprintApi(mcpServer, arguments),
                "get_version" => await HandleGetVersion(mcpServer),
                "register" => await HandleRegister(mcpServer, arguments),
                "unregister" => await HandleUnregister(mcpServer, arguments),
                "list_registered" => await HandleListRegistered(mcpServer),
                "post_assistant_message" => await HandlePostAssistantMessage(mcpServer, arguments),
                "get_messages" => await HandleGetMessages(mcpServer, arguments),
                "download_start" => await HandleDownloadStart(mcpServer, arguments),
                "download_progress" => await HandleDownloadProgress(mcpServer, arguments),
                "download_cancel" => await HandleDownloadCancel(mcpServer, arguments),
                "download_list" => await HandleDownloadList(mcpServer),
                "ssh_download_start" => await HandleSshDownloadStart(mcpServer, arguments),
                "ssh_download_progress" => await HandleSshDownloadProgress(mcpServer, arguments),
                "ssh_download_cancel" => await HandleSshDownloadCancel(mcpServer, arguments),
                "ssh_download_list" => await HandleSshDownloadList(mcpServer),
                "ssh_upload_start" => await HandleSshUploadStart(mcpServer, arguments),
                "ssh_upload_progress" => await HandleSshUploadProgress(mcpServer, arguments),
                "ssh_upload_cancel" => await HandleSshUploadCancel(mcpServer, arguments),
                "ssh_upload_list" => await HandleSshUploadList(mcpServer),
                "ssh_interactive_start" => await HandleSshInteractiveStart(mcpServer, arguments),
                "ssh_interactive_input" => await HandleSshInteractiveInput(mcpServer, arguments),
                "ssh_interactive_output" => await HandleSshInteractiveOutput(mcpServer, arguments),
                "ssh_interactive_stop" => await HandleSshInteractiveStop(mcpServer, arguments),
                "ssh_interactive_list" => await HandleSshInteractiveList(mcpServer),
                "pdf_to_html" => await HandlePdfToHtml(mcpServer, arguments),
                "html_to_pdf" => await HandleHtmlToPdf(mcpServer, arguments),
                _ => throw new ArgumentException($"Unknown tool: {name}")
            };
        }

        #region Tool Handlers

        static async Task<object> HandleWebCreateSession(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.CreateWebSession();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebNavigate(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var url = GetRequiredString(arguments, "url");
            var waitSeconds = GetOptionalInt(arguments, "waitSeconds", 2);

            var result = await mcpServer.NavigateToUrl(url, waitSeconds);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebClick(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var selector = GetRequiredString(arguments, "selector");
            var result = await mcpServer.ClickElement(selector);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebFillField(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var selector = GetRequiredString(arguments, "selector");
            var value = GetRequiredString(arguments, "value");

            var result = await mcpServer.FillField(selector, value);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebExecuteScript(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var script = GetRequiredString(arguments, "script");
            var waitSeconds = GetOptionalInt(arguments, "waitSeconds", 1);

            var result = await mcpServer.ExecuteJavaScript(script, waitSeconds);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebScreenshot(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            // All parameters are required, but we allow empty strings for prompt and role
            if (!arguments.TryGetProperty("prompt", out var promptProp))
                throw new ArgumentException("Missing required parameter: prompt");
            var prompt = promptProp.GetString() ?? "";
            
            if (!arguments.TryGetProperty("role", out var roleProp))
                throw new ArgumentException("Missing required parameter: role");
            var role = roleProp.GetString() ?? "";
            
            var x1 = GetRequiredInt(arguments, "x1");
            var y1 = GetRequiredInt(arguments, "y1");
            var x2 = GetRequiredInt(arguments, "x2");
            var y2 = GetRequiredInt(arguments, "y2");
            var grid = GetRequiredBool(arguments, "grid");

            // Convert empty strings to null for optional parameters
            var promptValue = string.IsNullOrWhiteSpace(prompt) ? null : prompt;
            var roleValue = string.IsNullOrWhiteSpace(role) ? null : role;
            
            // Convert 0 coordinates to null for full page screenshots
            int? x1Value = (x1 == 0 && y1 == 0 && x2 == 0 && y2 == 0) ? null : x1;
            int? y1Value = (x1 == 0 && y1 == 0 && x2 == 0 && y2 == 0) ? null : y1;
            int? x2Value = (x1 == 0 && y1 == 0 && x2 == 0 && y2 == 0) ? null : x2;
            int? y2Value = (x1 == 0 && y1 == 0 && x2 == 0 && y2 == 0) ? null : y2;
            bool? gridValue = grid;

            var result = await mcpServer.TakeScreenshot(promptValue, roleValue, x1Value, y1Value, x2Value, y2Value, gridValue);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebGetLogs(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.CreateWebSession();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebTestLogging(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.CreateWebSession();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebGetConsoleLogs(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.GetConsoleLogs();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebGetConsoleErrors(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.CreateWebSession();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebGetNetworkRequests(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.GetNetworkRequests();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebGetPageInfo(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.GetPageInfo();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebCloseSession(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.CloseWebSession();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleWebCurl(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var url = GetRequiredString(arguments, "url");
            var method = GetOptionalString(arguments, "method", "GET") ?? "GET";
            var body = GetOptionalString(arguments, "body", null);
            var contentType = GetOptionalString(arguments, "contentType", "application/json") ?? "application/json";
            var timeout = GetOptionalInt(arguments, "timeout", 30);
            var followRedirects = GetOptionalBool(arguments, "followRedirects", true);

            Dictionary<string, string>? headers = null;
            if (arguments.TryGetProperty("headers", out var h))
            {
                headers = new Dictionary<string, string>();
                foreach (var header in h.EnumerateObject())
                {
                    headers[header.Name] = header.Value.GetString() ?? "";
                }
            }

            var result = await mcpServer.ExecuteHttpRequest(url, method, headers, body, contentType, timeout, followRedirects);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleProcessStart(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var processId = GetRequiredString(arguments, "processId");
            var fileName = GetRequiredString(arguments, "fileName");
            var argumentsStr = GetOptionalString(arguments, "arguments", null);
            var runAsAdministrator = GetOptionalBool(arguments, "runAsAdministrator", false);

            var result = await mcpServer.StartProcess(processId, fileName, argumentsStr, runAsAdministrator);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleProcessStartPowerShell(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var processId = GetOptionalString(arguments, "processId", null);
            var workingDirectory = GetOptionalString(arguments, "workingDirectory", null);
            var useLegacy = GetOptionalBool(arguments, "useLegacy", false);
            var runAsAdministrator = GetOptionalBool(arguments, "runAsAdministrator", false);
            var wait = GetOptionalInt(arguments, "wait", 0);

            var result = await mcpServer.StartInteractivePowerShell(processId, workingDirectory, useLegacy, runAsAdministrator, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleProcessSendInput(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var processId = GetRequiredString(arguments, "processId");
            var text = GetRequiredString(arguments, "text");
            var addNewline = GetOptionalBool(arguments, "addNewline", true);
            var wait = GetOptionalInt(arguments, "wait", 0);

            var result = await mcpServer.SendProcessInput(processId, text, addNewline, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleProcessGetOutput(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var processId = GetRequiredString(arguments, "processId");
            var wait = GetOptionalInt(arguments, "wait", 0);
            var result = await mcpServer.GetProcessOutput(processId, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleProcessStop(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var processId = GetRequiredString(arguments, "processId");
            var force = GetOptionalBool(arguments, "force", false);

            var result = await mcpServer.StopProcess(processId, force);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleProcessList(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.ListProcesses();
            return CreateToolResponse(result);
        }

        #endregion

        static async Task<object> HandleSshRun(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            try
            {
                var host = GetRequiredString(arguments, "host");
                var port = GetOptionalInt(arguments, "port", 22);
                var user = GetRequiredString(arguments, "user");
                var command = GetRequiredString(arguments, "command");
                var password = GetOptionalString(arguments, "password", null);
                var privateKeyPath = GetOptionalString(arguments, "privateKeyPath", null);
                var waitSeconds = GetOptionalInt(arguments, "waitSeconds", 0);
                var usePlink = GetOptionalBool(arguments, "usePlink", false);
                var strictHostKeyChecking = GetOptionalBool(arguments, "strictHostKeyChecking", false);
                var hostKeyFingerprint = GetOptionalString(arguments, "hostKeyFingerprint", null);

                _logger?.LogInfo($"SSH Run Request - Host: {host}, User: {user}, Command: {command}, UsePlink: {usePlink}");
                var result = await mcpServer.RunSsh(host, port, user, command, password, privateKeyPath, waitSeconds, usePlink, strictHostKeyChecking, hostKeyFingerprint);
                _logger?.LogInfo($"SSH Run Response - Success: {result.Success}, Data: {result.Data}, Error: {result.Error}");
                
                // Always try to extract and return stdout/stderr from the response
                if (!string.IsNullOrEmpty(result.Data))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(result.Data);
                        var root = doc.RootElement;
                        var success = root.TryGetProperty("success", out var s) ? s.GetBoolean() : 
                                     (root.TryGetProperty("Success", out var s2) ? s2.GetBoolean() : result.Success);
                        var stdout = root.TryGetProperty("stdout", out var so) ? (so.GetString() ?? "") :
                                    (root.TryGetProperty("Stdout", out var so2) ? (so2.GetString() ?? "") : "");
                        var stderr = root.TryGetProperty("stderr", out var se) ? (se.GetString() ?? "") :
                                    (root.TryGetProperty("Stderr", out var se2) ? (se2.GetString() ?? "") : "");
                        var exitCode = root.TryGetProperty("exitCode", out var ec) ? ec.GetInt32() :
                                      (root.TryGetProperty("ExitCode", out var ec2) ? ec2.GetInt32() : 0);
                        var error = root.TryGetProperty("error", out var err) ? (err.GetString() ?? "") :
                                   (root.TryGetProperty("Error", out var err2) ? (err2.GetString() ?? "") : result.Error ?? "");

                        var combined = new StringBuilder();
                        combined.AppendLine($"success={success} exitCode={exitCode}");
                        if (!string.IsNullOrEmpty(error))
                        {
                            combined.AppendLine($"ERROR: {error}");
                        }
                        
                        // Always show STDOUT section (even if empty) so user knows what was captured
                        combined.AppendLine("STDOUT:");
                        if (!string.IsNullOrEmpty(stdout))
                        {
                            combined.Append(stdout);
                        }
                        else
                        {
                            combined.AppendLine("(empty)");
                        }
                        
                        // Always show STDERR section (even if empty)
                        combined.AppendLine();
                        combined.AppendLine("STDERR:");
                        if (!string.IsNullOrEmpty(stderr))
                        {
                            combined.Append(stderr);
                        }
                        else
                        {
                            combined.AppendLine("(empty)");
                        }
                        
                        var responseText = combined.ToString();
                        _logger?.LogInfo($"SSH response formatted - Length: {responseText.Length}, Stdout length: {stdout?.Length ?? 0}, Stderr length: {stderr?.Length ?? 0}");
                        
                        return new
                        {
                            content = new[] { new { type = "text", text = responseText } }
                        };
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError($"Failed to parse SSH response: {ex.Message}");
                        // Fallback to generic response if parsing fails
                        return CreateToolResponse(result);
                    }
                }
                
                // If no data, return error or success message
                var fallbackText = result.Success 
                    ? "SSH command executed successfully (no output)"
                    : $"SSH command failed: {result.Error ?? "Unknown error"}";
                return new
                {
                    content = new[] { new { type = "text", text = fallbackText } }
                };
            }
            catch (ArgumentException ex)
            {
                _logger?.LogError($"SSH Run parameter error: {ex.Message}");
                return CreateToolResponse(new MCPResponse
                {
                    Success = false,
                    Error = $"Parameter error: {ex.Message}"
                });
            }
            catch (Exception ex)
            {
                _logger?.LogError($"SSH Run unexpected error: {ex.Message}");
                _logger?.LogError($"Stack trace: {ex.StackTrace}");
                return CreateToolResponse(new MCPResponse
                {
                    Success = false,
                    Error = $"SSH execution failed: {ex.Message}"
                });
            }
        }

        static async Task<object> HandleSshFingerprintApi(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var host = GetRequiredString(arguments, "host");
            var port = GetOptionalInt(arguments, "port", 22);
            var result = await mcpServer.GetSshFingerprint(host, port);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleGetVersion(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.GetVersionInfo();
            return CreateToolResponse(result);
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        static async Task<object> HandleRegister(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var role = GetRequiredString(arguments, "role");
            var result = await mcpServer.Register(role);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleUnregister(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var role = GetRequiredString(arguments, "role");
            var result = await mcpServer.Unregister(role);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleListRegistered(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.ListRegistered();
            return CreateToolResponse(result);
        }

        static async Task<object> HandlePostAssistantMessage(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            // Get new parameter names
            string? message = null;
            string? additionalInformation = null;
            string? role = null;
            
            // Try to get message - required parameter (small/short command indicating what to do)
            if (arguments.TryGetProperty("message", out var messageProp))
            {
                message = messageProp.GetString();
            }
            
            // Try to get additionalInformation - optional (what is happening, results, and summary)
            if (arguments.TryGetProperty("additionalInformation", out var additionalInfoProp))
            {
                additionalInformation = additionalInfoProp.GetString();
            }
            
            // Try to get role - optional (target agent role)
            if (arguments.TryGetProperty("role", out var roleProp))
            {
                role = roleProp.GetString();
            }
            
            // Backward compatibility: also check old parameter names
            if (string.IsNullOrEmpty(message))
            {
                if (arguments.TryGetProperty("command", out var commandProp))
                {
                    message = commandProp.GetString();
                }
                else if (arguments.TryGetProperty("response", out var responseProp))
                {
                    // Old response parameter was used as command, so use it as message
                    message = responseProp.GetString();
                }
            }
            
            if (string.IsNullOrEmpty(additionalInformation))
            {
                if (arguments.TryGetProperty("response", out var responseProp))
                {
                    var responseValue = responseProp.GetString();
                    // Only use response as additionalInformation if it's different from message
                    if (!string.IsNullOrEmpty(responseValue) && responseValue != message)
                    {
                        additionalInformation = responseValue;
                    }
                }
            }
            
            // Validate that message is provided (required)
            if (string.IsNullOrEmpty(message))
            {
                return CreateToolResponse(new MCPResponse
                {
                    Success = false,
                    Error = "Parameter 'message' is required. Please provide a small/short command indicating what to do."
                });
            }
            
            // Map new parameter names to API parameter names:
            // - message -> command (small/short command that gets typed into the Cursor window)
            // - additionalInformation -> response (what is happening, results, and summary - stored message content)
            // The API expects: response (stored), command (typed), role (target)
            var result = await mcpServer.PostAssistantMessage(additionalInformation ?? message, message, role);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleGetMessages(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            // Get new parameter name
            string? myRole = null;
            if (arguments.TryGetProperty("myRole", out var myRoleProp))
            {
                myRole = myRoleProp.GetString();
            }
            
            // Backward compatibility: also check old parameter name
            if (string.IsNullOrEmpty(myRole))
            {
                if (arguments.TryGetProperty("role", out var roleProp))
                {
                    myRole = roleProp.GetString();
                }
            }
            
            if (string.IsNullOrEmpty(myRole))
            {
                return CreateToolResponse(new MCPResponse
                {
                    Success = false,
                    Error = "Parameter 'myRole' is required. Please provide the role identifier of the current Cursor agent."
                });
            }
            
            var result = await mcpServer.GetMessages(myRole);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleDownloadStart(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var downloadId = GetRequiredString(arguments, "downloadId");
            var url = GetRequiredString(arguments, "url");
            var filePath = GetRequiredString(arguments, "filePath");
            var wait = GetOptionalInt(arguments, "wait", 0);

            var result = await mcpServer.StartDownload(downloadId, url, filePath, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleDownloadProgress(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var downloadId = GetRequiredString(arguments, "downloadId");
            var wait = GetOptionalInt(arguments, "wait", 0);

            var result = await mcpServer.GetDownloadProgress(downloadId, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleDownloadCancel(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var downloadId = GetRequiredString(arguments, "downloadId");

            var result = await mcpServer.CancelDownload(downloadId);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleDownloadList(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.ListDownloads();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshDownloadStart(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var downloadId = GetRequiredString(arguments, "downloadId");
            var host = GetRequiredString(arguments, "host");
            var port = GetOptionalInt(arguments, "port", 22);
            var user = GetRequiredString(arguments, "user");
            var password = GetOptionalString(arguments, "password", null);
            var privateKeyPath = GetOptionalString(arguments, "privateKeyPath", null);
            var remotePath = GetRequiredString(arguments, "remotePath");
            var localPath = GetRequiredString(arguments, "localPath");
            var useManaged = GetOptionalBool(arguments, "useManaged", true);
            var strictHostKeyChecking = GetOptionalBool(arguments, "strictHostKeyChecking", false);
            var hostKeyFingerprint = GetOptionalString(arguments, "hostKeyFingerprint", null);
            var wait = GetOptionalInt(arguments, "wait", 0);

            // Don't resolve paths here - let the API server resolve them relative to its working directory
            // Only resolve private key path if it's provided and needs resolution
            var resolvedPrivateKeyPath = privateKeyPath != null
                ? (System.IO.Path.IsPathRooted(privateKeyPath) 
                    ? privateKeyPath 
                    : System.IO.Path.GetFullPath(privateKeyPath))
                : null;

            var result = await mcpServer.StartSshDownload(downloadId, host, port, user, password, resolvedPrivateKeyPath, remotePath, localPath, useManaged, strictHostKeyChecking, hostKeyFingerprint, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshDownloadProgress(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var downloadId = GetRequiredString(arguments, "downloadId");
            var wait = GetOptionalInt(arguments, "wait", 0);

            var result = await mcpServer.GetSshDownloadProgress(downloadId, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshDownloadCancel(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var downloadId = GetRequiredString(arguments, "downloadId");

            var result = await mcpServer.CancelSshDownload(downloadId);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshDownloadList(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.ListSshDownloads();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshUploadStart(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var uploadId = GetRequiredString(arguments, "uploadId");
            var host = GetRequiredString(arguments, "host");
            var port = GetOptionalInt(arguments, "port", 22);
            var user = GetRequiredString(arguments, "user");
            var password = GetOptionalString(arguments, "password", null);
            var privateKeyPath = GetOptionalString(arguments, "privateKeyPath", null);
            var remotePath = GetRequiredString(arguments, "remotePath");
            var localPath = GetRequiredString(arguments, "localPath");
            var useManaged = GetOptionalBool(arguments, "useManaged", true);
            var strictHostKeyChecking = GetOptionalBool(arguments, "strictHostKeyChecking", false);
            var hostKeyFingerprint = GetOptionalString(arguments, "hostKeyFingerprint", null);
            var wait = GetOptionalInt(arguments, "wait", 0);

            // Don't resolve paths here - let the API server resolve them relative to its working directory
            // Only resolve private key path if it's provided and needs resolution
            var resolvedPrivateKeyPath = privateKeyPath != null
                ? (System.IO.Path.IsPathRooted(privateKeyPath) 
                    ? privateKeyPath 
                    : System.IO.Path.GetFullPath(privateKeyPath))
                : null;

            var result = await mcpServer.StartSshUpload(uploadId, host, port, user, password, resolvedPrivateKeyPath, remotePath, localPath, useManaged, strictHostKeyChecking, hostKeyFingerprint, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshUploadProgress(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var uploadId = GetRequiredString(arguments, "uploadId");
            var wait = GetOptionalInt(arguments, "wait", 0);

            var result = await mcpServer.GetSshUploadProgress(uploadId, wait);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshUploadCancel(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var uploadId = GetRequiredString(arguments, "uploadId");

            var result = await mcpServer.CancelSshUpload(uploadId);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshUploadList(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.ListSshUploads();
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshInteractiveStart(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var sessionId = GetRequiredString(arguments, "sessionId");
            var host = GetRequiredString(arguments, "host");
            var port = GetOptionalInt(arguments, "port", 22);
            var user = GetRequiredString(arguments, "user");
            var password = GetOptionalString(arguments, "password", null);
            var privateKeyPath = GetOptionalString(arguments, "privateKeyPath", null);
            var waitSeconds = GetOptionalInt(arguments, "waitSeconds", 0);
            var strictHostKeyChecking = GetOptionalBool(arguments, "strictHostKeyChecking", false);
            var hostKeyFingerprint = GetOptionalString(arguments, "hostKeyFingerprint", null);

            var result = await mcpServer.StartInteractiveSshSession(sessionId, host, port, user, password, privateKeyPath, waitSeconds, strictHostKeyChecking, hostKeyFingerprint);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshInteractiveInput(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var sessionId = GetRequiredString(arguments, "sessionId");
            var text = GetRequiredString(arguments, "text");
            var addNewline = GetOptionalBool(arguments, "addNewline", true);
            var waitSeconds = GetOptionalInt(arguments, "waitSeconds", 0);

            var result = await mcpServer.SendSshSessionInput(sessionId, text, addNewline, waitSeconds);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshInteractiveOutput(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var sessionId = GetRequiredString(arguments, "sessionId");
            var waitSeconds = GetOptionalInt(arguments, "waitSeconds", 0);

            var result = await mcpServer.GetSshSessionOutput(sessionId, waitSeconds);
            
            // Extract and return output/error from interactive session
            if (!string.IsNullOrEmpty(result.Data))
            {
                try
                {
                    using var doc = JsonDocument.Parse(result.Data);
                    var root = doc.RootElement;
                    var success = root.TryGetProperty("success", out var s) ? s.GetBoolean() : result.Success;
                    var output = root.TryGetProperty("output", out var o) ? (o.GetString() ?? "") : "";
                    var error = root.TryGetProperty("error", out var e) ? (e.GetString() ?? "") : "";
                    var isRunning = root.TryGetProperty("isRunning", out var ir) ? ir.GetBoolean() : false;

                    var combined = new StringBuilder();
                    combined.AppendLine($"success={success} isRunning={isRunning}");
                    
                    // Always show STDOUT section
                    combined.AppendLine("STDOUT:");
                    if (!string.IsNullOrEmpty(output))
                    {
                        combined.Append(output);
                    }
                    else
                    {
                        combined.AppendLine("(empty)");
                    }
                    
                    // Always show STDERR section
                    combined.AppendLine();
                    combined.AppendLine("STDERR:");
                    if (!string.IsNullOrEmpty(error))
                    {
                        combined.Append(error);
                    }
                    else
                    {
                        combined.AppendLine("(empty)");
                    }
                    
                    var responseText = combined.ToString();
                    _logger?.LogInfo($"Interactive SSH output formatted - Output length: {output?.Length ?? 0}, Error length: {error?.Length ?? 0}");
                    return new
                    {
                        content = new[] { new { type = "text", text = responseText } }
                    };
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Failed to parse interactive SSH output: {ex.Message}");
                    return CreateToolResponse(result);
                }
            }
            
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshInteractiveStop(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var sessionId = GetRequiredString(arguments, "sessionId");

            var result = await mcpServer.StopSshSession(sessionId);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleSshInteractiveList(AutomationAPIMcpServer mcpServer)
        {
            var result = await mcpServer.ListSshSessions();
            return CreateToolResponse(result);
        }

        static async Task<object> HandlePdfToHtml(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var inFilePath = GetRequiredString(arguments, "inFilePath");
            var outFilePath = GetOptionalString(arguments, "outFilePath", null);

            var result = await mcpServer.ConvertPdfToHtml(inFilePath, outFilePath);
            return CreateToolResponse(result);
        }

        static async Task<object> HandleHtmlToPdf(AutomationAPIMcpServer mcpServer, JsonElement arguments)
        {
            var inFilePath = GetRequiredString(arguments, "inFilePath");
            var outFilePath = GetOptionalString(arguments, "outFilePath", null);

            var result = await mcpServer.ConvertHtmlToPdf(inFilePath, outFilePath);
            return CreateToolResponse(result);
        }

        #region Helper Methods

        static object CreateToolResponse(MCPResponse result)
        {
            var responseText = JsonSerializer.Serialize(new
            {
                success = result.Success,
                data = result.Data,
                error = result.Error
            }, JsonOptions);
            
            return new
            {
                content = new[]
                {
                    new { type = "text", text = responseText }
                }
            };
        }

        static string GetRequiredString(JsonElement arguments, string propertyName)
        {
            if (!arguments.TryGetProperty(propertyName, out var prop))
                throw new ArgumentException($"Missing required parameter: {propertyName}");

            var value = prop.GetString();
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException($"Parameter '{propertyName}' cannot be empty");

            return value;
        }

        static string? GetOptionalString(JsonElement arguments, string propertyName, string? defaultValue)
        {
            return arguments.TryGetProperty(propertyName, out var prop) ? prop.GetString() : defaultValue;
        }

        static int GetOptionalInt(JsonElement arguments, string propertyName, int defaultValue)
        {
            return arguments.TryGetProperty(propertyName, out var prop) ? prop.GetInt32() : defaultValue;
        }

        static int? GetOptionalInt(JsonElement arguments, string propertyName, int? defaultValue)
        {
            if (!arguments.TryGetProperty(propertyName, out var prop))
                return defaultValue;
            return prop.GetInt32();
        }

        static bool GetOptionalBool(JsonElement arguments, string propertyName, bool defaultValue)
        {
            return arguments.TryGetProperty(propertyName, out var prop) ? prop.GetBoolean() : defaultValue;
        }


        static bool? GetOptionalBool(JsonElement arguments, string propertyName, bool? defaultValue)
        {
            if (!arguments.TryGetProperty(propertyName, out var prop))
                return defaultValue;
            return prop.GetBoolean();
        }

        static bool GetRequiredBool(JsonElement arguments, string propertyName)
        {
            if (!arguments.TryGetProperty(propertyName, out var prop))
                throw new ArgumentException($"Missing required parameter: {propertyName}");

            return prop.GetBoolean();
        }

        static int GetRequiredInt(JsonElement arguments, string propertyName)
        {
            if (!arguments.TryGetProperty(propertyName, out var prop))
                throw new ArgumentException($"Missing required parameter: {propertyName}");

            return prop.GetInt32();
        }

        static void WriteErrorResponse(JsonElement? id, int code, string message)
        {
            var errorResponse = new McpResponse
            {
                Id = id ?? JsonSerializer.SerializeToElement(""),
                Error = new McpError
                {
                    Code = code,
                    Message = message
                }
            };

            Console.WriteLine(JsonSerializer.Serialize(errorResponse, JsonOptions));
        }

        #endregion

        static object GetAvailableTools()
        {
            return new
            {
                tools = new object[]
                {
                    new {
                        name = "web_create_session",
                        description = "Create a new web automation session (required before other web operations)",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "web_navigate",
                        description = "Navigate to URL using browser automation",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                url = new { type = "string", description = "URL to navigate to" },
                                waitSeconds = new { type = "integer", description = "Seconds to wait after navigation (default: 2)" }
                            },
                            required = new[] { "url" }
                        }
                    },
                    new {
                        name = "web_click",
                        description = "Click elements on webpage",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                selector = new { type = "string", description = "CSS selector for the element to click" }
                            },
                            required = new[] { "selector" }
                        }
                    },
                    new {
                        name = "web_fill_field",
                        description = "Fill form fields",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                selector = new { type = "string", description = "CSS selector for the field to fill" },
                                value = new { type = "string", description = "Value to fill into the field" }
                            },
                            required = new[] { "selector", "value" }
                        }
                    },
                    new {
                        name = "web_execute_script",
                        description = "Execute JavaScript on page",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                script = new { type = "string", description = "JavaScript code to execute" },
                                waitSeconds = new { type = "integer", description = "Seconds to wait after execution (default: 1)" }
                            },
                            required = new[] { "script" }
                        }
                    },
                    new {
                        name = "web_screenshot",
                        description = @"Take screenshot with auto-paste to Cursor. Rulers with numbers are always present.

USAGE GUIDELINES:
1. Full page screenshot (coordinates all 0): Use to see the entire webpage layout and understand the overall structure. Use grid=true to measure and identify element coordinates.
2. Cropped screenshot (with x1, y1, x2, y2): Use to focus on specific areas of the page after identifying coordinates from a full page screenshot. Typically use grid=false for cropped screenshots to get cleaner content extraction.
3. Grid parameter:
   - Use grid=true with full page screenshots to measure coordinates and find element positions
   - Use grid=false with cropped screenshots for cleaner content capture when coordinates are already known

WORKFLOW: First take a full page screenshot with grid=true to see the site and measure coordinates. Then take cropped screenshots with grid=false to extract specific information from identified areas.

All parameters are required. Use empty string for prompt and role if not needed. Use 0 for all coordinates (x1, y1, x2, y2) for full page screenshots.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                prompt = new { type = "string", description = "Prompt for AI analysis (use empty string if not needed)" },
                                role = new { type = "string", description = "Role to send screenshot to (use empty string to send to first registered window)" },
                                x1 = new { type = "integer", description = "Top-left X coordinate for cropping (absolute from full page). Use 0 for full page screenshot." },
                                y1 = new { type = "integer", description = "Top-left Y coordinate for cropping (absolute from full page). Use 0 for full page screenshot." },
                                x2 = new { type = "integer", description = "Bottom-right X coordinate for cropping (absolute from full page, inclusive). Use 0 for full page screenshot." },
                                y2 = new { type = "integer", description = "Bottom-right Y coordinate for cropping (absolute from full page, inclusive). Use 0 for full page screenshot." },
                                grid = new { type = "boolean", description = "If true, adds red grid lines through the image every 50px with 1px width. Use grid=true for full page screenshots to measure coordinates. Use grid=false for cropped screenshots when you already know the coordinates. Rulers with numbers are always present regardless of this parameter." }
                            },
                            required = new[] { "prompt", "role", "x1", "y1", "x2", "y2", "grid" }
                        }
                    },
                    new {
                        name = "web_close_session",
                        description = "Close the current web automation session",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "web_get_page_info",
                        description = "Get current page information (title, URL)",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "web_get_console_logs",
                        description = "Get browser console logs from the current session",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "web_get_network_requests",
                        description = "Get network requests made by the browser",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "web_curl",
                        description = "Execute HTTP requests like curl for web APIs",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                url = new { type = "string", description = "URL to send request to" },
                                method = new { type = "string", description = "HTTP method (GET, POST, PUT, DELETE, etc.)" },
                                headers = new { type = "object", description = "Request headers as key-value pairs" },
                                body = new { type = "string", description = "Request body (for POST/PUT/PATCH)" },
                                contentType = new { type = "string", description = "Content-Type header (default: application/json)" },
                                timeout = new { type = "integer", description = "Request timeout in seconds (default: 30)" },
                                followRedirects = new { type = "boolean", description = "Follow redirects (default: true)" }
                            },
                            required = new[] { "url" }
                        }
                    },
                    new {
                        name = "process_start",
                        description = "Start a new process with stdin/stdout/stderr redirection",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                processId = new { type = "string", description = "Unique identifier for the process" },
                                fileName = new { type = "string", description = "Executable file name or path" },
                                arguments = new { type = "string", description = "Command line arguments (optional)" }
                            },
                            required = new[] { "processId", "fileName" }
                        }
                    },
                    new {
                        name = "process_start_powershell",
                        description = "Start an interactive PowerShell session",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                processId = new { type = "string", description = "Unique identifier for the process (optional, auto-generated if not provided)" },
                                workingDirectory = new { type = "string", description = "Working directory (optional)" },
                                useLegacy = new { type = "boolean", description = "Use Windows PowerShell instead of PowerShell Core (default: false)" },
                                wait = new { type = "integer", description = "Seconds to wait for command completion before returning (default: 0 - no wait)" }
                            },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "process_send_input",
                        description = "Send input to a process's stdin",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                processId = new { type = "string", description = "Process identifier" },
                                text = new { type = "string", description = "Text to send to the process" },
                                addNewline = new { type = "boolean", description = "Add newline after text (default: true)" },
                                wait = new { type = "integer", description = "Seconds to wait for output after sending input (default: 0)" }
                            },
                            required = new[] { "processId", "text" }
                        }
                    },
                    new {
                        name = "process_get_output",
                        description = "Get output from a process (stdout and stderr)",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                processId = new { type = "string", description = "Process identifier" },
                                wait = new { type = "integer", description = "Seconds to wait for output (default: 0)" }
                            },
                            required = new[] { "processId" }
                        }
                    },
                    new {
                        name = "process_stop",
                        description = "Stop a running process",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                processId = new { type = "string", description = "Process identifier" },
                                force = new { type = "boolean", description = "Force kill the process (default: false)" }
                            },
                            required = new[] { "processId" }
                        }
                    },
                    new {
                        name = "process_list",
                        description = "List all managed processes",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "ssh_run",
                        description = "Run a remote SSH command using OpenSSH or PuTTY plink (returns stdout/stderr)",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                host = new { type = "string", description = "Hostname or IP" },
                                port = new { type = "integer", description = "SSH port (default 22)" },
                                user = new { type = "string", description = "SSH username" },
                                command = new { type = "string", description = "Command to run on remote" },
                                password = new { type = "string", description = "Password (use with plink)" },
                                privateKeyPath = new { type = "string", description = "Private key path on host" },
                                waitSeconds = new { type = "integer", description = "Seconds to wait for command completion (default: 0 - no wait)" },
                                usePlink = new { type = "boolean", description = "Use PuTTY plink (supports -pw)" },
                                strictHostKeyChecking = new { type = "boolean", description = "Require strict host key checking" },
                                hostKeyFingerprint = new { type = "string", description = "Server host key fingerprint for plink -hostkey (e.g., ssh-ed25519 SHA256:...)" }
                            },
                            required = new[] { "host", "user", "command" }
                        }
                    },
                    new {
                        name = "ssh_fingerprint",
                        description = "Fetch SSH host key fingerprint via API (managed SSH)",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                host = new { type = "string", description = "Hostname or IP" },
                                port = new { type = "integer", description = "SSH port (default 22)" }
                            },
                            required = new[] { "host" }
                        }
                    },
                    new {
                        name = "get_version",
                        description = "Get version information for MCP server and API",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "register",
                        description = "Register this Cursor window with a role. Automatically detects the foreground Cursor window HWND. Must be called before using post_assistant_message.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                role = new { type = "string", description = "Role in the development process (e.g., 'developer', 'tester', 'team-lead', 'analyst')" }
                            },
                            required = new[] { "role" }
                        }
                    },
                    new {
                        name = "unregister",
                        description = "Unregister a Cursor window from the API using role parameter.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                role = new { type = "string", description = "Role identifier to unregister (e.g., 'developer', 'tester', 'team-lead')" }
                            },
                            required = new[] { "role" }
                        }
                    },
                    new {
                        name = "list_registered",
                        description = "List all currently registered Cursor windows with their roles, message counts, and command counts",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "post_assistant_message",
                        description = @"Post a message to another Cursor agent with additional context. This tool is used to tell another Cursor agent what to do and provide additional information that helps understand what to do.

- 'message' (REQUIRED): A small/short command indicating what to do (e.g., 'run tests', 'build project', 'implement feature X'). This is the brief instruction that gets typed into the Cursor window.
- 'additionalInformation' (OPTIONAL): Contains what is happening, results, and summary. This includes detailed information about the current state, outcomes, and context that helps the receiving agent understand the situation.
- 'role' (OPTIONAL): The role identifier of the target Cursor agent (e.g., 'developer', 'tester', 'team-lead'). If not provided, uses the role from registration.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                message = new { type = "string", description = "REQUIRED: A small/short command indicating what to do. This is the brief instruction that gets typed into the Cursor window (e.g., 'run tests', 'build project', 'implement feature X')." },
                                additionalInformation = new { type = "string", description = "OPTIONAL: Contains what is happening, results, and summary. This includes detailed information about the current state, outcomes, and context that helps the receiving agent understand the situation." },
                                role = new { type = "string", description = "OPTIONAL: The role identifier of the target Cursor agent (e.g., 'developer', 'tester', 'team-lead'). If not provided, uses the role from registration." }
                            },
                            required = new[] { "message" }
                        }
                    },
                    new {
                        name = "get_messages",
                        description = "Get and delete all messages for the current Cursor agent's role. This retrieves messages that were sent to this agent's role specifically. Each Cursor agent should only get messages for its own role.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                myRole = new { type = "string", description = "The role identifier of the current Cursor agent (e.g., 'developer', 'tester', 'team-lead'). This should be the role that this agent is registered with. Messages are retrieved only for this specific role." }
                            },
                            required = new[] { "myRole" }
                        }
                    },
                    new {
                        name = "download_start",
                        description = "Start an HTTP file download with progress tracking",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                downloadId = new { type = "string", description = "Unique identifier for the download" },
                                url = new { type = "string", description = "URL to download from" },
                                filePath = new { type = "string", description = "Local file path to save the download" },
                                wait = new { type = "integer", description = "Seconds to wait for download completion (default: 0)" }
                            },
                            required = new[] { "downloadId", "url", "filePath" }
                        }
                    },
                    new {
                        name = "download_progress",
                        description = "Get download progress. Use wait parameter to wait for completion.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                downloadId = new { type = "string", description = "Download identifier" },
                                wait = new { type = "integer", description = "Seconds to wait for download completion (default: 0)" }
                            },
                            required = new[] { "downloadId" }
                        }
                    },
                    new {
                        name = "download_cancel",
                        description = "Cancel a download",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                downloadId = new { type = "string", description = "Download identifier" }
                            },
                            required = new[] { "downloadId" }
                        }
                    },
                    new {
                        name = "download_list",
                        description = "List all downloads",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "ssh_download_start",
                        description = "Start an SSH file download using chunked transfers with base64 encoding and pipeline optimization. Downloads files in 24KB chunks (~32KB base64) to handle large files efficiently. Uses pipeline: decodes/writes current chunk while downloading next chunk in parallel.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                downloadId = new { type = "string", description = "Unique identifier for the download" },
                                host = new { type = "string", description = "SSH host" },
                                port = new { type = "integer", description = "SSH port (default: 22)" },
                                user = new { type = "string", description = "SSH username" },
                                password = new { type = "string", description = "Password for authentication" },
                                privateKeyPath = new { type = "string", description = "Private key path for authentication" },
                                remotePath = new { type = "string", description = "Remote file path" },
                                localPath = new { type = "string", description = "Local file path" },
                                useManaged = new { type = "boolean", description = "Use managed SSH client (default: true)" },
                                strictHostKeyChecking = new { type = "boolean", description = "Require strict host key checking" },
                                hostKeyFingerprint = new { type = "string", description = "SSH host key fingerprint" },
                                wait = new { type = "integer", description = "Seconds to wait for download completion (default: 0)" }
                            },
                            required = new[] { "downloadId", "host", "user", "remotePath", "localPath" }
                        }
                    },
                    new {
                        name = "ssh_download_progress",
                        description = "Get SSH download progress. Use wait parameter to wait for completion.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                downloadId = new { type = "string", description = "Download identifier" },
                                wait = new { type = "integer", description = "Seconds to wait for download completion (default: 0)" }
                            },
                            required = new[] { "downloadId" }
                        }
                    },
                    new {
                        name = "ssh_download_cancel",
                        description = "Cancel an SSH download",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                downloadId = new { type = "string", description = "Download identifier" }
                            },
                            required = new[] { "downloadId" }
                        }
                    },
                    new {
                        name = "ssh_download_list",
                        description = "List all SSH downloads",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "ssh_upload_start",
                        description = "Start an SSH file upload using chunked transfers with base64 encoding and pipeline optimization. Uploads files in 24KB chunks (~32KB base64) to handle large files efficiently. Uses pipeline: reads/encodes next chunk while current chunk uploads in parallel.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                uploadId = new { type = "string", description = "Unique identifier for the upload" },
                                host = new { type = "string", description = "SSH host" },
                                port = new { type = "integer", description = "SSH port (default: 22)" },
                                user = new { type = "string", description = "SSH username" },
                                password = new { type = "string", description = "Password for authentication" },
                                privateKeyPath = new { type = "string", description = "Private key path for authentication" },
                                remotePath = new { type = "string", description = "Remote file path" },
                                localPath = new { type = "string", description = "Local file path" },
                                useManaged = new { type = "boolean", description = "Use managed SSH client (default: true)" },
                                strictHostKeyChecking = new { type = "boolean", description = "Require strict host key checking" },
                                hostKeyFingerprint = new { type = "string", description = "SSH host key fingerprint" },
                                wait = new { type = "integer", description = "Seconds to wait for upload completion (default: 0)" }
                            },
                            required = new[] { "uploadId", "host", "user", "remotePath", "localPath" }
                        }
                    },
                    new {
                        name = "ssh_upload_progress",
                        description = "Get SSH upload progress. Use wait parameter to wait for completion.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                uploadId = new { type = "string", description = "Upload identifier" },
                                wait = new { type = "integer", description = "Seconds to wait for upload completion (default: 0)" }
                            },
                            required = new[] { "uploadId" }
                        }
                    },
                    new {
                        name = "ssh_upload_cancel",
                        description = "Cancel an SSH upload",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                uploadId = new { type = "string", description = "Upload identifier" }
                            },
                            required = new[] { "uploadId" }
                        }
                    },
                    new {
                        name = "ssh_upload_list",
                        description = "List all SSH uploads",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "ssh_interactive_start",
                        description = "Start an interactive SSH session for handling interactive commands like sudo prompts",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                sessionId = new { type = "string", description = "Unique session identifier" },
                                host = new { type = "string", description = "Hostname or IP address" },
                                port = new { type = "integer", description = "SSH port (default 22)" },
                                user = new { type = "string", description = "SSH username" },
                                password = new { type = "string", description = "Password for authentication" },
                                privateKeyPath = new { type = "string", description = "Private key path for authentication" },
                                waitSeconds = new { type = "integer", description = "Seconds to wait after starting session (default: 0 - no wait)" },
                                strictHostKeyChecking = new { type = "boolean", description = "Require strict host key checking (default: false). Set to false to automatically accept host keys in batch mode." },
                                hostKeyFingerprint = new { type = "string", description = "SSH host key fingerprint for automatic verification (e.g., ssh-ed25519 SHA256:...). Recommended when strictHostKeyChecking is enabled." }
                            },
                            required = new[] { "sessionId", "host", "user" }
                        }
                    },
                    new {
                        name = "ssh_interactive_input",
                        description = "Send input to an interactive SSH session. Use waitSeconds to wait for output.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                sessionId = new { type = "string", description = "Session identifier" },
                                text = new { type = "string", description = "Text to send" },
                                addNewline = new { type = "boolean", description = "Add newline after text (default: true)" },
                                waitSeconds = new { type = "integer", description = "Seconds to wait for output after sending (default: 0)" }
                            },
                            required = new[] { "sessionId", "text" }
                        }
                    },
                    new {
                        name = "ssh_interactive_output",
                        description = "Get output from an interactive SSH session. Use waitSeconds to wait for output.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                sessionId = new { type = "string", description = "Session identifier" },
                                waitSeconds = new { type = "integer", description = "Seconds to wait for output (default: 0)" }
                            },
                            required = new[] { "sessionId" }
                        }
                    },
                    new {
                        name = "ssh_interactive_stop",
                        description = "Stop an interactive SSH session",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                sessionId = new { type = "string", description = "Session identifier" }
                            },
                            required = new[] { "sessionId" }
                        }
                    },
                    new {
                        name = "ssh_interactive_list",
                        description = "List all active SSH sessions",
                        inputSchema = new {
                            type = "object",
                            properties = new { },
                            required = new string[] { }
                        }
                    },
                    new {
                        name = "pdf_to_html",
                        description = "Convert PDF file to HTML. If outFilePath is null or empty, returns HTML as string.",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                inFilePath = new { type = "string", description = "Path to input PDF file" },
                                outFilePath = new { type = "string", description = "Path to output HTML file (optional - if not provided, returns HTML as string)" }
                            },
                            required = new[] { "inFilePath" }
                        }
                    },
                    new {
                        name = "html_to_pdf",
                        description = "Convert HTML file to PDF",
                        inputSchema = new {
                            type = "object",
                            properties = new {
                                inFilePath = new { type = "string", description = "Path to input HTML file" },
                                outFilePath = new { type = "string", description = "Path to output PDF file (optional - defaults to same name as input with .pdf extension)" }
                            },
                            required = new[] { "inFilePath" }
                        }
                    }
                }
            };
        }

        static void ShowHelp()
        {
            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "2.3.0.0";
            Console.Error.WriteLine($"AutomationAPI MCP Server v{version} (.NET 9)");
            Console.Error.WriteLine("");
            Console.Error.WriteLine("Usage: AutomationAPIMcp [options] | <subcommand> [args]");
            Console.Error.WriteLine("");
            Console.Error.WriteLine("Options:");
            Console.Error.WriteLine("  --base-url <url>    Base URL for AutomationAPI (default: http://localhost:7000)");
            Console.Error.WriteLine("  --disabled          Exit immediately; useful when MCP is disabled by host");
            Console.Error.WriteLine("  --help, -h          Show this help message");
            Console.Error.WriteLine("");
            Console.Error.WriteLine("Subcommands:");
            Console.Error.WriteLine("  ssh-fingerprint --host <host> [--port <p>]   Fetch SSH host key fingerprint");
            Console.Error.WriteLine("  ssh-run --host <host> --user <u> --command <c> [--port <p>] [--password <pw>] [--private-key <path>] [--use-plink] [--strict] [--hostkey-fingerprint <fp>] [--timeout <sec>]  Run SSH via API");
            Console.Error.WriteLine("");
            Console.Error.WriteLine("Environment Variables:");
            Console.Error.WriteLine("  AUTOMATIONAPI_BASE_URL    Base URL for AutomationAPI");
            Console.Error.WriteLine("  AUTOMATIONAPI_MCP_DISABLED  '1' or 'true' to disable server");
            Console.Error.WriteLine("");
            Console.Error.WriteLine("This MCP server exposes web automation and HTTP request functionality");
            Console.Error.WriteLine("through the Model Context Protocol.");
        }

        // CLI: ssh-fingerprint
        static async Task<int> CliSshFingerprint(string[] args)
        {
            string host = ""; int port = 22;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--host" when i + 1 < args.Length: host = args[++i]; break;
                    case "--port" when i + 1 < args.Length: int.TryParse(args[++i], out port); break;
                    case "--help": case "-h":
                        Console.Error.WriteLine("Usage: AutomationAPIMcp ssh-fingerprint --host <host> [--port <p>]");
                        return 2;
                }
            }
            if (string.IsNullOrWhiteSpace(host))
            {
                Console.Error.WriteLine("Missing --host");
                return 2;
            }

            // Try ssh-keyscan | ssh-keygen -lf -
            try
            {
                var scan = await ExecCapture("ssh-keyscan", $"-p {port} {host}");
                if (scan.exitCode != 0 || string.IsNullOrWhiteSpace(scan.stdout))
                {
                    Console.Error.WriteLine(scan.stderr);
                    Console.Error.WriteLine("ssh-keyscan failed. Ensure OpenSSH is installed and in PATH.");
                    return 1;
                }
                var parse = await ExecCapture("ssh-keygen", "-lf -", scan.stdout);
                if (parse.exitCode != 0)
                {
                    Console.Error.WriteLine(parse.stderr);
                    return 1;
                }
                // Print lines as-is; user can copy SHA256 fingerprint
                Console.Write(parse.stdout);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        }

        // CLI: ssh-run via API
        static async Task<int> CliSshRun(string baseUrl, string[] args)
        {
            string host = ""; int port = 22; string user = ""; string command = ""; string? password = null; string? privateKey = null; int timeout = 120; bool usePlink = false; bool strict = false; string? hostKeyFingerprint = null;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--host" when i + 1 < args.Length: host = args[++i]; break;
                    case "--port" when i + 1 < args.Length: int.TryParse(args[++i], out port); break;
                    case "--user" when i + 1 < args.Length: user = args[++i]; break;
                    case "--command" when i + 1 < args.Length: command = args[++i]; break;
                    case "--password" when i + 1 < args.Length: password = args[++i]; break;
                    case "--private-key" when i + 1 < args.Length: privateKey = args[++i]; break;
                    case "--timeout" when i + 1 < args.Length: int.TryParse(args[++i], out timeout); break;
                    case "--use-plink": usePlink = true; break;
                    case "--strict": strict = true; break;
                    case "--hostkey-fingerprint" when i + 1 < args.Length: hostKeyFingerprint = args[++i]; break;
                    case "--help": case "-h":
                        Console.Error.WriteLine("Usage: AutomationAPIMcp ssh-run --host <h> --user <u> --command <c> [--port <p>] [--password <pw>] [--private-key <path>] [--use-plink] [--strict] [--hostkey-fingerprint <fp>] [--timeout <sec>]");
                        return 2;
                }
            }
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(command))
            {
                Console.Error.WriteLine("Missing required args. See --help.");
                return 2;
            }

            var logger = new ConsoleMcpLogger();
            using var mcp = new AutomationAPIMcpServer(baseUrl, logger);
            var result = await mcp.RunSsh(host, port, user, command, password, privateKey, timeout, usePlink, strict, hostKeyFingerprint);
            if (result.Success)
            {
                Console.WriteLine(result.Data ?? "");
                return 0;
            }
            Console.Error.WriteLine(result.Error ?? "Unknown error");
            Console.WriteLine(result.Data ?? "");
            return 1;
        }

        static async Task<(int exitCode, string stdout, string stderr)> ExecCapture(string fileName, string arguments, string? stdin = null)
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = stdin != null,
                CreateNoWindow = true
            };
            using var p = new System.Diagnostics.Process { StartInfo = psi };
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            p.OutputDataReceived += (s, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if (stdin != null)
            {
                await p.StandardInput.WriteAsync(stdin);
                p.StandardInput.Close();
            }
            await Task.Run(() => p.WaitForExit());
            return (p.ExitCode, stdout.ToString(), stderr.ToString());
        }
    }

    #region MCP Protocol Models

    public class McpRequest
    {
        public JsonElement Id { get; set; } = JsonSerializer.SerializeToElement("");
        public string Method { get; set; } = "";
        public JsonElement? Params { get; set; }
    }

    public class McpResponse
    {
        public string Jsonrpc { get; set; } = "2.0";
        public JsonElement Id { get; set; } = JsonSerializer.SerializeToElement("");
        public object? Result { get; set; }
        public McpError? Error { get; set; }
    }

    public class McpError
    {
        public int Code { get; set; }
        public string Message { get; set; } = "";
        public object? Data { get; set; }
    }

    #endregion
}
