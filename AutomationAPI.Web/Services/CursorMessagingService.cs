using System.Collections.Concurrent;
using System.Linq;
using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Role-based messaging and registration service for Cursor MCP processes.
    /// Manages Cursor instances by window title and role, stores messages, and routes commands.
    /// </summary>
    public class CursorMessagingService
    {
        public record RoleBasedCursorMessage(DateTime Time, int Number, string WindowTitle, string Role, string Command, string Response);
        public record OutboundCommand(DateTime Time, string Command);
        public record RegisteredWindow(string WindowTitle, string Role, int MessageCount, int CommandCount);

        // Windows API declarations for sending commands to Cursor
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        
        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        
        internal delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        
        [DllImport("user32.dll")]
        static extern int GetWindowTextLength(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        
        [DllImport("user32.dll")]
        static extern void SetCursorPos(int x, int y);
        
        [DllImport("user32.dll")]
        static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
        
        [DllImport("user32.dll")]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        
        [DllImport("user32.dll")]
        static extern short VkKeyScan(char ch);
        
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        private readonly object _lock = new();
        private int _nextMessageNumber = 1;
        
        // Role-based storage
        private readonly Dictionary<string, string> _windowTitleToRole = new(); // Maps window title to role
        private readonly Dictionary<string, List<RoleBasedCursorMessage>> _messagesByWindowTitle = new();
        private readonly Dictionary<string, List<OutboundCommand>> _commandsByWindowTitle = new();
        
        private readonly ILogger<CursorMessagingService> _logger;

        public CursorMessagingService(ILogger<CursorMessagingService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Register a Cursor window with a specific role
        /// </summary>
        public bool RegisterByWindowTitle(string windowTitle, string role)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role))
            {
                _logger.LogWarning("Registration failed: windowTitle and role are required");
                return false;
            }

            lock (_lock)
            {
                if (_windowTitleToRole.ContainsKey(windowTitle))
                {
                    _logger.LogWarning("Window '{WindowTitle}' is already registered with role '{Role}'", 
                        windowTitle, _windowTitleToRole[windowTitle]);
                    return false;
                }

                _windowTitleToRole[windowTitle] = role;
                _messagesByWindowTitle[windowTitle] = new List<RoleBasedCursorMessage>();
                _commandsByWindowTitle[windowTitle] = new List<OutboundCommand>();
                
                _logger.LogInformation("Registered window '{WindowTitle}' with role '{Role}'", windowTitle, role);
                return true;
            }
        }

        /// <summary>
        /// Unregister a Cursor window
        /// </summary>
        public bool UnregisterByWindowTitle(string windowTitle, string role)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role))
            {
                _logger.LogWarning("Unregistration failed: windowTitle and role are required");
                return false;
            }

            lock (_lock)
            {
                if (!_windowTitleToRole.TryGetValue(windowTitle, out var registeredRole) || registeredRole != role)
                {
                    _logger.LogWarning("Window '{WindowTitle}' is not registered with role '{Role}'", windowTitle, role);
                    return false;
                }

                _windowTitleToRole.Remove(windowTitle);
                _messagesByWindowTitle.Remove(windowTitle);
                _commandsByWindowTitle.Remove(windowTitle);
                
                _logger.LogInformation("Unregistered window '{WindowTitle}' with role '{Role}'", windowTitle, role);
                return true;
            }
        }

        /// <summary>
        /// Get all registered windows with their roles and message counts
        /// </summary>
        public List<RegisteredWindow> GetAllRegistered()
        {
            lock (_lock)
            {
                return _windowTitleToRole.Select(kvp => new RegisteredWindow(
                    kvp.Key,
                    kvp.Value,
                    _messagesByWindowTitle.GetValueOrDefault(kvp.Key, new List<RoleBasedCursorMessage>()).Count,
                    _commandsByWindowTitle.GetValueOrDefault(kvp.Key, new List<OutboundCommand>()).Count
                )).ToList();
            }
        }

        /// <summary>
        /// Get messages for a specific window and role
        /// </summary>
        public List<RoleBasedCursorMessage> GetMessagesByWindowTitle(string windowTitle, string role)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role))
            {
                _logger.LogWarning("GetMessages failed: windowTitle and role are required");
                return new List<RoleBasedCursorMessage>();
            }

            lock (_lock)
            {
                if (!_windowTitleToRole.TryGetValue(windowTitle, out var registeredRole) || registeredRole != role)
                {
                    _logger.LogWarning("Window '{WindowTitle}' is not registered with role '{Role}'", windowTitle, role);
                    return new List<RoleBasedCursorMessage>();
                }

                if (!_messagesByWindowTitle.TryGetValue(windowTitle, out var messages))
                {
                    return new List<RoleBasedCursorMessage>();
                }

                var result = messages.ToList();
                messages.Clear();
                return result;
            }
        }

        /// <summary>
        /// Add a message and route command to another Cursor window
        /// </summary>
        public (int number, string? targetWindowTitle, string? targetRole, bool enqueued) AddMessageByRole(
            string windowTitle, string role, string? command, string response)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role) || string.IsNullOrEmpty(response))
            {
                _logger.LogWarning("AddMessage failed: windowTitle, role, and response are required");
                return (0, null, null, false);
            }

            lock (_lock)
            {
                if (!_windowTitleToRole.TryGetValue(windowTitle, out var registeredRole) || registeredRole != role)
                {
                    _logger.LogWarning("Window '{WindowTitle}' is not registered with role '{Role}'", windowTitle, role);
                    return (0, null, null, false);
                }

                var messageNumber = _nextMessageNumber++;
                var message = new RoleBasedCursorMessage(DateTime.UtcNow, messageNumber, windowTitle, role, command ?? string.Empty, response);
                
                if (!_messagesByWindowTitle.TryGetValue(windowTitle, out var messages))
                {
                    messages = new List<RoleBasedCursorMessage>();
                    _messagesByWindowTitle[windowTitle] = messages;
                }
                messages.Add(message);

                // Find target window (different from source)
                var targetWindow = _windowTitleToRole.FirstOrDefault(kvp => kvp.Key != windowTitle);
                if (targetWindow.Key == null)
                {
                    _logger.LogInformation("No other registered windows found for command routing");
                    return (messageNumber, null, null, false);
                }

                // Send command to target window
                bool enqueued = false;
                if (!string.IsNullOrEmpty(command))
                {
                    enqueued = SendCommandToTargetCursorAsync(targetWindow.Key, targetWindow.Value, command).Result;
                }

                return (messageNumber, targetWindow.Key, targetWindow.Value, enqueued);
            }
        }

        /// <summary>
        /// Send command to target Cursor window
        /// </summary>
        private async Task<bool> SendCommandToTargetCursorAsync(string targetWindowTitle, string targetRole, string command)
        {
            try
            {
                _logger.LogInformation("Sending command to target window '{TargetWindow}' (role: {TargetRole}): {Command}", 
                    targetWindowTitle, targetRole, command);

                var success = await ActivateTargetCursorWindow(targetWindowTitle);
                if (!success)
                {
                    _logger.LogWarning("Failed to activate target window '{TargetWindow}'", targetWindowTitle);
                    return false;
                }

                // Add command to target window's queue
                lock (_lock)
                {
                    if (_commandsByWindowTitle.TryGetValue(targetWindowTitle, out var commands))
                    {
                        commands.Add(new OutboundCommand(DateTime.UtcNow, command));
                    }
                }

                // Skip Ctrl+I activation - it closes the chat if it's already open
                // Just type directly into the active window
                _logger.LogInformation("Skipping Ctrl+I activation, typing directly...");
                
                // Simulate typing the command
                await Task.Delay(500); // Wait for window to be ready
                TypeText(command);
                await Task.Delay(100);
                PressEnter();

                _logger.LogInformation("Command sent successfully to '{TargetWindow}'", targetWindowTitle);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send command to target window '{TargetWindow}'", targetWindowTitle);
                return false;
            }
        }

        /// <summary>
        /// Activate target Cursor window by exact title match
        /// </summary>
        private async Task<bool> ActivateTargetCursorWindow(string targetWindowTitle)
        {
            try
            {
                var targetHwnd = IntPtr.Zero;
                var foundWindows = new List<(IntPtr hwnd, string title, uint pid)>();

                EnumWindows((hWnd, lParam) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;

                    var length = GetWindowTextLength(hWnd);
                    if (length == 0) return true;

                    var title = new StringBuilder(length + 1);
                    GetWindowText(hWnd, title, title.Capacity);
                    var titleStr = title.ToString();

                    if (titleStr.Contains("Cursor", StringComparison.OrdinalIgnoreCase))
                    {
                        GetWindowThreadProcessId(hWnd, out uint pid);
                        foundWindows.Add((hWnd, titleStr, pid));
                        
                        if (titleStr.Equals(targetWindowTitle, StringComparison.OrdinalIgnoreCase))
                        {
                            targetHwnd = hWnd;
                        }
                    }

                    return true;
                }, IntPtr.Zero);

                _logger.LogInformation("Found {Count} Cursor windows: {Windows}", 
                    foundWindows.Count, 
                    string.Join(", ", foundWindows.Select(w => $"'{w.title}' (PID: {w.pid})")));

                if (targetHwnd == IntPtr.Zero)
                {
                    _logger.LogWarning("Target window '{TargetWindow}' not found among {Count} Cursor windows", 
                        targetWindowTitle, foundWindows.Count);
                    return false;
                }

                // Activate the target window with multiple retries
                _logger.LogInformation("Attempting to activate window '{TargetWindow}' (HWND: {Hwnd})", targetWindowTitle, targetHwnd);
                
                // Try multiple times to ensure activation succeeds
                bool activated = false;
                for (int i = 0; i < 5; i++)
                {
                    ShowWindow(targetHwnd, 3); // SW_SHOWMAXIMIZED - more aggressive than SW_RESTORE
                    activated = SetForegroundWindow(targetHwnd);
                    
                    await Task.Delay(100);
                    
                    // Verify that the window is actually in foreground
                    IntPtr foregroundWindow = GetForegroundWindow();
                    if (foregroundWindow == targetHwnd)
                    {
                        activated = true;
                        _logger.LogInformation("Window activation verified on attempt {Attempt}", i + 1);
                        break;
                    }
                    
                    _logger.LogWarning("Window activation failed on attempt {Attempt}, retrying...", i + 1);
                    await Task.Delay(200);
                }
                
                if (!activated)
                {
                    _logger.LogWarning("Failed to activate window '{TargetWindow}' after 5 attempts", targetWindowTitle);
                    return false;
                }
                
                await Task.Delay(200); // Wait for window to be ready
                _logger.LogInformation("Successfully activated window '{TargetWindow}'", targetWindowTitle);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to activate target window '{TargetWindow}'", targetWindowTitle);
                return false;
            }
        }

        /// <summary>
        /// Activate chat input using Ctrl+I keyboard shortcut
        /// </summary>
        private async Task ActivateChatInput()
        {
            try
            {
                _logger.LogInformation("Activating Cursor chat using Ctrl+I keyboard shortcut...");
                
                // Press Ctrl+I to open/activate Cursor chat input
                keybd_event(0x11, 0, 0, UIntPtr.Zero); // VK_CONTROL down
                await Task.Delay(50);
                keybd_event(0x49, 0, 0, UIntPtr.Zero); // VK_I down
                await Task.Delay(50);
                keybd_event(0x49, 0, 2, UIntPtr.Zero); // VK_I up
                keybd_event(0x11, 0, 2, UIntPtr.Zero); // VK_CONTROL up
                
                await Task.Delay(500); // Wait for chat to open/activate
                
                _logger.LogInformation("Ctrl+I shortcut executed successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to activate chat input with Ctrl+I");
            }
        }

        /// <summary>
        /// Type text using Windows API
        /// </summary>
        private void TypeText(string text)
        {
            foreach (char c in text)
            {
                var vk = VkKeyScan(c);
                var keyCode = (byte)(vk & 0xFF);
                var shiftState = (byte)((vk >> 8) & 0xFF);

                if (shiftState != 0)
                {
                    keybd_event(0x10, 0, 0, UIntPtr.Zero); // VK_SHIFT down
                }

                keybd_event(keyCode, 0, 0, UIntPtr.Zero); // Key down
                keybd_event(keyCode, 0, 2, UIntPtr.Zero); // Key up

                if (shiftState != 0)
                {
                    keybd_event(0x10, 0, 2, UIntPtr.Zero); // VK_SHIFT up
                }

                Thread.Sleep(10); // Small delay between keystrokes
            }
        }

        /// <summary>
        /// Press Enter key
        /// </summary>
        private void PressEnter()
        {
            keybd_event(0x0D, 0, 0, UIntPtr.Zero); // VK_RETURN down
            keybd_event(0x0D, 0, 2, UIntPtr.Zero); // VK_RETURN up
        }
    }
}