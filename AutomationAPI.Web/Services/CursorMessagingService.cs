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
    /// Manages Cursor instances by window handle (HWND) and role, stores messages, and routes commands.
    /// </summary>
    public class CursorMessagingService
    {
        public record RoleBasedCursorMessage(DateTime Time, int Number, long Hwnd, string Role, string Command, string Response);
        public record OutboundCommand(DateTime Time, string Command);
        public record RegisteredWindow(long Hwnd, string Role, int MessageCount, int CommandCount);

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
        
        // Semaphore to ensure only one typing/window activation operation at a time
        private readonly SemaphoreSlim _typingSemaphore = new SemaphoreSlim(1, 1);
        
        // Role-based storage
        private readonly Dictionary<long, string> _hwndToRole = new(); // Maps window handle (HWND) to role
        private readonly Dictionary<long, List<RoleBasedCursorMessage>> _messagesByHwnd = new();
        private readonly Dictionary<long, List<OutboundCommand>> _commandsByHwnd = new();
        
        private readonly ILogger<CursorMessagingService> _logger;

        public CursorMessagingService(ILogger<CursorMessagingService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Get the foreground Cursor window handle (HWND) if it belongs to a Cursor process
        /// Returns the HWND as long, or 0 if not found
        /// </summary>
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        public long GetForegroundCursorWindowHwnd()
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return 0;
            }

            try
            {
                IntPtr foregroundWindow = GetForegroundWindow();
                if (foregroundWindow == IntPtr.Zero)
                {
                    _logger.LogWarning("No foreground window found");
                    return 0;
                }

                // Get the process ID of the foreground window
                GetWindowThreadProcessId(foregroundWindow, out uint foregroundPid);

                // Check if foreground window belongs to a Cursor process
                try
                {
                    var foregroundProcess = System.Diagnostics.Process.GetProcessById((int)foregroundPid);
                    if (!foregroundProcess.ProcessName.Equals("Cursor", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("Foreground window (PID {Pid}) does not belong to a Cursor process ({ProcessName})", 
                            foregroundPid, foregroundProcess.ProcessName);
                        return 0;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not verify foreground process");
                    return 0;
                }

                // Verify window is visible and has Cursor in title
                if (!IsWindowVisible(foregroundWindow))
                {
                    _logger.LogWarning("Foreground window is not visible");
                    return 0;
                }

                var length = GetWindowTextLength(foregroundWindow);
                if (length > 0)
                {
                    var title = new StringBuilder(length + 1);
                    GetWindowText(foregroundWindow, title, title.Capacity);
                    var titleStr = title.ToString();

                    if (titleStr.Contains("Cursor", StringComparison.OrdinalIgnoreCase))
                    {
                        long hwnd = foregroundWindow.ToInt64();
                        _logger.LogInformation("Found foreground Cursor window: HWND {Hwnd}, Title: '{Title}'", hwnd, titleStr);
                        return hwnd;
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting foreground Cursor window HWND");
                return 0;
            }
        }

        /// <summary>
        /// Register a Cursor window with a specific role
        /// </summary>
        public bool RegisterByHwnd(long hwnd, string role)
        {
            if (hwnd == 0 || string.IsNullOrEmpty(role))
            {
                _logger.LogWarning("Registration failed: hwnd and role are required");
                return false;
            }

            lock (_lock)
            {
                if (_hwndToRole.ContainsKey(hwnd))
                {
                    _logger.LogWarning("Window HWND {Hwnd} is already registered with role '{Role}'", 
                        hwnd, _hwndToRole[hwnd]);
                    return false;
                }

                _hwndToRole[hwnd] = role;
                _messagesByHwnd[hwnd] = new List<RoleBasedCursorMessage>();
                _commandsByHwnd[hwnd] = new List<OutboundCommand>();
                
                _logger.LogInformation("Registered window HWND {Hwnd} with role '{Role}'", hwnd, role);
                return true;
            }
        }

        /// <summary>
        /// Unregister a Cursor window
        /// </summary>
        public bool UnregisterByHwnd(long hwnd, string role)
        {
            if (hwnd == 0 || string.IsNullOrEmpty(role))
            {
                _logger.LogWarning("Unregistration failed: hwnd and role are required");
                return false;
            }

            lock (_lock)
            {
                if (!_hwndToRole.TryGetValue(hwnd, out var registeredRole) || registeredRole != role)
                {
                    _logger.LogWarning("Window HWND {Hwnd} is not registered with role '{Role}'", hwnd, role);
                    return false;
                }

                _hwndToRole.Remove(hwnd);
                _messagesByHwnd.Remove(hwnd);
                _commandsByHwnd.Remove(hwnd);
                
                _logger.LogInformation("Unregistered window HWND {Hwnd} with role '{Role}'", hwnd, role);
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
                return _hwndToRole.Select(kvp => new RegisteredWindow(
                    kvp.Key,
                    kvp.Value,
                    _messagesByHwnd.GetValueOrDefault(kvp.Key, new List<RoleBasedCursorMessage>()).Count,
                    _commandsByHwnd.GetValueOrDefault(kvp.Key, new List<OutboundCommand>()).Count
                )).ToList();
            }
        }

        /// <summary>
        /// Get HWND for a registered role
        /// </summary>
        public long? GetHwndByRole(string role)
        {
            if (string.IsNullOrEmpty(role))
            {
                return null;
            }

            lock (_lock)
            {
                var kvp = _hwndToRole.FirstOrDefault(x => x.Value.Equals(role, StringComparison.OrdinalIgnoreCase));
                return kvp.Key != 0 ? kvp.Key : null;
            }
        }


        /// <summary>
        /// Get messages for a specific window and role
        /// </summary>
        public List<RoleBasedCursorMessage> GetMessagesByHwnd(long hwnd, string role)
        {
            if (hwnd == 0 || string.IsNullOrEmpty(role))
            {
                _logger.LogWarning("GetMessages failed: hwnd and role are required");
                return new List<RoleBasedCursorMessage>();
            }

            lock (_lock)
            {
                if (!_hwndToRole.TryGetValue(hwnd, out var registeredRole) || registeredRole != role)
                {
                    _logger.LogWarning("Window HWND {Hwnd} is not registered with role '{Role}'", hwnd, role);
                    return new List<RoleBasedCursorMessage>();
                }

                if (!_messagesByHwnd.TryGetValue(hwnd, out var messages))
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
        public (int number, long? targetHwnd, string? targetRole, bool enqueued) AddMessageByRole(
            long hwnd, string role, string? command, string response)
        {
            if (hwnd == 0 || string.IsNullOrEmpty(role) || string.IsNullOrEmpty(response))
            {
                _logger.LogWarning("AddMessage failed: hwnd, role, and response are required");
                return (0, null, null, false);
            }

            lock (_lock)
            {
                if (!_hwndToRole.TryGetValue(hwnd, out var registeredRole) || registeredRole != role)
                {
                    _logger.LogWarning("Window HWND {Hwnd} is not registered with role '{Role}'", hwnd, role);
                    return (0, null, null, false);
                }

                var messageNumber = _nextMessageNumber++;
                var message = new RoleBasedCursorMessage(DateTime.UtcNow, messageNumber, hwnd, role, command ?? string.Empty, response);
                
                if (!_messagesByHwnd.TryGetValue(hwnd, out var messages))
                {
                    messages = new List<RoleBasedCursorMessage>();
                    _messagesByHwnd[hwnd] = messages;
                }
                messages.Add(message);

                // Find target window (different from source)
                var targetWindow = _hwndToRole.FirstOrDefault(kvp => kvp.Key != hwnd);
                if (targetWindow.Key == 0)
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
        private async Task<bool> SendCommandToTargetCursorAsync(long targetHwnd, string targetRole, string command)
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return false;
            }
            
            try
            {
                _logger.LogInformation("Sending command to target window HWND {TargetHwnd} (role: {TargetRole}): {Command}", 
                    targetHwnd, targetRole, command);

                var success = await ActivateTargetCursorWindowByHwnd(targetHwnd);
                if (!success)
                {
                    _logger.LogWarning("Failed to activate target window HWND {TargetHwnd}", targetHwnd);
                    return false;
                }

                // Add command to target window's queue
                lock (_lock)
                {
                    if (_commandsByHwnd.TryGetValue(targetHwnd, out var commands))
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

                _logger.LogInformation("Command sent successfully to window HWND {TargetHwnd}", targetHwnd);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send command to target window HWND {TargetHwnd}", targetHwnd);
                return false;
            }
        }

        /// <summary>
        /// Activate target Cursor window by HWND (public method for use by other services)
        /// Returns true if successful, false otherwise
        /// Protected by semaphore to ensure only one window activation/typing operation at a time
        /// </summary>
        public async Task<bool> ActivateTargetCursorWindowByHwnd(long hwnd)
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return false;
            }
            
            if (hwnd == 0)
            {
                _logger.LogWarning("Invalid HWND: 0");
                return false;
            }

            await _typingSemaphore.WaitAsync();
            try
            {
                return await ActivateTargetCursorWindowByHwndInternal(hwnd);
            }
            finally
            {
                _typingSemaphore.Release();
            }
        }

        /// <summary>
        /// Internal method to activate target Cursor window by HWND (without semaphore protection)
        /// </summary>
        private async Task<bool> ActivateTargetCursorWindowByHwndInternal(long hwnd)
        {
            try
            {
                IntPtr targetHwnd = new IntPtr(hwnd);
                
                // Verify the window still exists
                if (!IsWindowVisible(targetHwnd))
                {
                    _logger.LogWarning("Window HWND {Hwnd} is not visible", hwnd);
                    return false;
                }

                // Activate the target window
                _logger.LogInformation("Attempting to activate window HWND {Hwnd}", hwnd);
                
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
                    _logger.LogInformation("Successfully activated window HWND {Hwnd}", hwnd);
                    return true;
                }
                else
                {
                    _logger.LogWarning("Window activation failed. Expected HWND: {Expected}, Got: {Actual}", 
                        hwnd, verifiedForeground.ToInt64());
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to activate target window HWND {Hwnd}", hwnd);
                return false;
            }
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
        /// Activate Cursor window and type command text
        /// Uses role-based targeting to find the target window
        /// Protected by semaphore to ensure only one typing/window activation operation at a time
        /// </summary>
        public async Task<bool> TypeCommandToCursorAsync(long hwnd, string role, string command)
        {
            if (!IsWindows)
            {
                _logger.LogWarning("Windows-specific feature not available on this platform");
                return false;
            }
            
            await _typingSemaphore.WaitAsync();
            try
            {
                _logger.LogInformation("Typing command to window HWND {Hwnd} (role: {Role}): {Command}", 
                    hwnd, role, command);

                // Find target window by role
                var registeredWindows = GetAllRegistered();
                long targetHwnd = 0;
                
                if (!string.IsNullOrEmpty(role))
                {
                    var roleWindow = registeredWindows.FirstOrDefault(w => w.Role.Equals(role, StringComparison.OrdinalIgnoreCase));
                    if (roleWindow != null)
                    {
                        _logger.LogInformation("Role '{Role}' is registered with window HWND {Hwnd}", role, roleWindow.Hwnd);
                        targetHwnd = roleWindow.Hwnd;
                    }
                    else
                    {
                        _logger.LogWarning("Role '{Role}' is not registered with any window. Using provided HWND: {Hwnd}", role, hwnd);
                        targetHwnd = hwnd;
                    }
                }
                else
                {
                    _logger.LogInformation("No role specified, using provided HWND: {Hwnd}", hwnd);
                    targetHwnd = hwnd;
                }
                
                if (targetHwnd == 0)
                {
                    _logger.LogWarning("No target window found for typing command");
                    return false;
                }

                // Activate window using internal method (we already have semaphore)
                var activationSuccess = await ActivateTargetCursorWindowByHwndInternal(targetHwnd);
                if (!activationSuccess)
                {
                    _logger.LogWarning("Failed to activate target window HWND {Hwnd}", targetHwnd);
                    return false;
                }

                // Activate chat using Ctrl+Shift+Y before typing
                _logger.LogInformation("Activating chat with Ctrl+Shift+Y before typing command...");
                await ActivateChatInput();
                await Task.Delay(500);
                
                // Wait for window to be ready
                await Task.Delay(500);
                
                // Type the command text
                TypeText(command);
                await Task.Delay(100);
                
                // Send command (Enter)
                PressEnter();
                
                // Remove topmost flag if it was set, so window can be clicked away
                // Use HWND_NOTOPMOST (-2) to remove topmost status
                IntPtr windowHandle = new IntPtr(targetHwnd);
                SetWindowPos(windowHandle, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004); // SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE
                await Task.Delay(100);

                _logger.LogInformation("Command typed and sent successfully to window HWND {Hwnd}", targetHwnd);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to type command to window HWND {Hwnd}", hwnd);
                return false;
            }
            finally
            {
                _typingSemaphore.Release();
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