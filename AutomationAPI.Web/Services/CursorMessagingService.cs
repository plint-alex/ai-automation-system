using System.Collections.Concurrent;
using System.Linq;
using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;
using System.Text;
using System.Runtime;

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
        private static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        
        [DllImport("user32.dll", EntryPoint = "SetForegroundWindow", SetLastError = true)]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "ShowWindow", SetLastError = true)]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        
        [DllImport("user32.dll", EntryPoint = "EnumWindows", SetLastError = true)]
        static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        
        internal delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetWindowTextW", SetLastError = true)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        
        [DllImport("user32.dll", EntryPoint = "GetWindowTextLength", SetLastError = true)]
        static extern int GetWindowTextLength(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "IsWindowVisible", SetLastError = true)]
        static extern bool IsWindowVisible(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId", SetLastError = true)]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        
        [DllImport("user32.dll", EntryPoint = "SetCursorPos", SetLastError = true)]
        static extern void SetCursorPos(int x, int y);
        
        [DllImport("user32.dll", EntryPoint = "mouse_event", SetLastError = true)]
        static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
        
        [DllImport("user32.dll", EntryPoint = "keybd_event", SetLastError = true)]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "VkKeyScanW", SetLastError = true)]
        static extern short VkKeyScan(char ch);
        
        [DllImport("user32.dll", EntryPoint = "GetForegroundWindow", SetLastError = true)]
        static extern IntPtr GetForegroundWindow();
        
        [DllImport("kernel32.dll", EntryPoint = "GetCurrentThreadId", SetLastError = true)]
        static extern uint GetCurrentThreadId();
        
        [DllImport("user32.dll", EntryPoint = "AttachThreadInput", SetLastError = true)]
        static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        
        [DllImport("user32.dll", EntryPoint = "BringWindowToTop", SetLastError = true)]
        static extern bool BringWindowToTop(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "AllowSetForegroundWindow", SetLastError = true)]
        static extern bool AllowSetForegroundWindow(int dwProcessId);
        
        [DllImport("user32.dll", EntryPoint = "IsIconic", SetLastError = true)]
        static extern bool IsIconic(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "SetActiveWindow", SetLastError = true)]
        static extern IntPtr SetActiveWindow(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "SetFocus", SetLastError = true)]
        static extern IntPtr SetFocus(IntPtr hWnd);
        
        [DllImport("user32.dll", EntryPoint = "SetWindowPos", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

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
        /// Find the first available Cursor window by enumerating all windows
        /// Returns the window title if found, null otherwise
        /// </summary>
        public string? FindFirstCursorWindow()
        {
            try
            {
                string? firstWindowTitle = null;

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
                        firstWindowTitle = titleStr;
                        return false; // Stop enumeration
                    }

                    return true;
                }, IntPtr.Zero);

                if (firstWindowTitle != null)
                {
                    _logger.LogInformation("Found first Cursor window: '{WindowTitle}'", firstWindowTitle);
                }
                else
                {
                    _logger.LogWarning("No Cursor window found");
                }

                return firstWindowTitle;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error finding first Cursor window");
                return null;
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
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return false;
            }
            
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

                // Activate chat using Ctrl+Shift+Y before typing command
                _logger.LogInformation("Activating chat with Ctrl+Shift+Y before typing command...");
                await ActivateChatInput();
                await Task.Delay(500);
                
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
        /// Activate target Cursor window by exact title match (public method for use by other services)
        /// Returns the window handle if successful, IntPtr.Zero if failed
        /// </summary>
        public async Task<(bool success, IntPtr hwnd)> ActivateTargetCursorWindowWithHandle(string targetWindowTitle)
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return (false, IntPtr.Zero);
            }
            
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
                    return (false, IntPtr.Zero);
                }

                // Activate the target window with a single attempt
                _logger.LogInformation("Attempting to activate window '{TargetWindow}' (HWND: {Hwnd})", targetWindowTitle, targetHwnd);
                
                // Get the process ID and thread ID for the target window
                uint targetThreadId = GetWindowThreadProcessId(targetHwnd, out uint targetProcessId);
                uint currentThreadId = GetCurrentThreadId();
                
                // Check if window is minimized
                if (IsIconic(targetHwnd))
                {
                    _logger.LogInformation("Window is minimized, restoring...");
                    ShowWindow(targetHwnd, 9); // SW_RESTORE
                    await Task.Delay(100);
                }
                
                // Single activation attempt
                bool threadAttached = false;
                if (targetThreadId != currentThreadId)
                {
                    _logger.LogDebug("Attaching thread input to target window thread {ThreadId}...", targetThreadId);
                    threadAttached = AttachThreadInput(currentThreadId, targetThreadId, true);
                }
                
                try
                {
                    // Request permission to set foreground window
                    AllowSetForegroundWindow((int)targetProcessId);
                    
                    // Restore/show and maximize the window
                    ShowWindow(targetHwnd, 9); // SW_RESTORE if minimized
                    await Task.Delay(50);
                    ShowWindow(targetHwnd, 3); // SW_SHOWMAXIMIZED - make it fullscreen
                    await Task.Delay(100);
                    
                    // Bring window to top
                    BringWindowToTop(targetHwnd);
                    await Task.Delay(50);
                    
                    // Set foreground window (don't set as topmost to allow clicking other windows)
                    SetForegroundWindow(targetHwnd);
                    await Task.Delay(50);
                    
                    // Set active window and focus
                    SetActiveWindow(targetHwnd);
                    await Task.Delay(50);
                    SetFocus(targetHwnd);
                    await Task.Delay(50);
                }
                finally
                {
                    // Always detach thread input
                    if (threadAttached && targetThreadId != currentThreadId)
                    {
                        _logger.LogDebug("Detaching thread input...");
                        AttachThreadInput(currentThreadId, targetThreadId, false);
                    }
                }
                
                await Task.Delay(200);
                
                // Verify that the window is actually in foreground
                IntPtr verifiedForeground = GetForegroundWindow();
                bool activated = verifiedForeground == targetHwnd;
                
                if (activated)
                {
                    _logger.LogInformation("Successfully activated window '{TargetWindow}'", targetWindowTitle);
                    return (true, targetHwnd);
                }
                else
                {
                    _logger.LogWarning("Window activation failed. Expected HWND: {Expected}, Got: {Actual}", 
                        targetHwnd, verifiedForeground);
                    return (false, IntPtr.Zero);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to activate target window '{TargetWindow}'", targetWindowTitle);
                return (false, IntPtr.Zero);
            }
        }

        /// <summary>
        /// Activate target Cursor window by exact title match (public method for use by other services)
        /// </summary>
        public async Task<bool> ActivateTargetCursorWindow(string targetWindowTitle)
        {
            var (success, _) = await ActivateTargetCursorWindowWithHandle(targetWindowTitle);
            return success;
        }

        /// <summary>
        /// Activate chat input using Ctrl+Shift+Y keyboard shortcut (public method for use by other services)
        /// </summary>
        public async Task ActivateChatInput()
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return;
            }
            
            try
            {
                _logger.LogInformation("Activating Cursor chat using Ctrl+Shift+Y keyboard shortcut...");
                
                // Press Ctrl+Shift+Y to open/activate Cursor chat input
                keybd_event(0x11, 0, 0, UIntPtr.Zero); // VK_CONTROL down
                await Task.Delay(50);
                keybd_event(0x10, 0, 0, UIntPtr.Zero); // VK_SHIFT down
                await Task.Delay(50);
                keybd_event(0x59, 0, 0, UIntPtr.Zero); // VK_Y down
                await Task.Delay(50);
                keybd_event(0x59, 0, 2, UIntPtr.Zero); // VK_Y up
                keybd_event(0x10, 0, 2, UIntPtr.Zero); // VK_SHIFT up
                keybd_event(0x11, 0, 2, UIntPtr.Zero); // VK_CONTROL up
                
                await Task.Delay(500); // Wait for chat to open/activate
                
                _logger.LogInformation("Ctrl+Shift+Y shortcut executed successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to activate chat input with Ctrl+Shift+Y");
            }
        }

        /// <summary>
        /// Activate Cursor window and type message text (similar to screenshot but without image)
        /// Uses role-based targeting to find the target window
        /// </summary>
        public async Task<bool> TypeMessageToCursorAsync(string windowTitle, string role, string response)
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return false;
            }
            
            try
            {
                _logger.LogInformation("Typing message to window '{WindowTitle}' (role: {Role}): {Response}", 
                    windowTitle, role, response);

                // Find target window by role (like screenshot does)
                var registeredWindows = GetAllRegistered();
                string? targetWindowTitle = null;
                
                if (!string.IsNullOrEmpty(role))
                {
                    var roleWindow = registeredWindows.FirstOrDefault(w => w.Role.Equals(role, StringComparison.OrdinalIgnoreCase));
                    if (roleWindow != null)
                    {
                        _logger.LogInformation("Role '{Role}' is registered with window: '{WindowTitle}'", role, roleWindow.WindowTitle);
                        targetWindowTitle = roleWindow.WindowTitle;
                    }
                    else
                    {
                        _logger.LogWarning("Role '{Role}' is not registered with any window. Using provided windowTitle: '{WindowTitle}'", role, windowTitle);
                        targetWindowTitle = windowTitle;
                    }
                }
                else
                {
                    _logger.LogInformation("No role specified, using provided windowTitle: '{WindowTitle}'", windowTitle);
                    targetWindowTitle = windowTitle;
                }
                
                if (string.IsNullOrEmpty(targetWindowTitle))
                {
                    _logger.LogWarning("No target window found for typing message");
                    return false;
                }

                var (activationSuccess, windowHandle) = await ActivateTargetCursorWindowWithHandle(targetWindowTitle);
                if (!activationSuccess)
                {
                    _logger.LogWarning("Failed to activate target window '{WindowTitle}'", targetWindowTitle);
                    return false;
                }

                // Activate chat using Ctrl+Shift+Y before typing
                _logger.LogInformation("Activating chat with Ctrl+Shift+Y before typing message...");
                await ActivateChatInput();
                await Task.Delay(500);
                
                // Wait for window to be ready
                await Task.Delay(500);
                
                // Type the response text with "Check message." prefix
                var textToType = "Check message. " + response;
                TypeText(textToType);
                await Task.Delay(100);
                
                // Send message (Enter)
                PressEnter();
                
                // Remove topmost flag if it was set, so window can be clicked away
                // Use HWND_NOTOPMOST (-2) to remove topmost status
                if (windowHandle != IntPtr.Zero)
                {
                    SetWindowPos(windowHandle, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004); // SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE
                    await Task.Delay(100);
                }

                _logger.LogInformation("Message typed and sent successfully to '{WindowTitle}'", targetWindowTitle);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to type message to window '{WindowTitle}'", windowTitle);
                return false;
            }
        }

        /// <summary>
        /// Type text using Windows API
        /// </summary>
        private void TypeText(string text)
        {
            if (!IsWindows) return;
            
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
            if (!IsWindows) return;
            
            keybd_event(0x0D, 0, 0, UIntPtr.Zero); // VK_RETURN down
            keybd_event(0x0D, 0, 2, UIntPtr.Zero); // VK_RETURN up
        }
    }
}