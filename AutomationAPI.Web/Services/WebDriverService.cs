using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using Newtonsoft.Json;
using AutomationAPI.Shared.Models;
using System.Net.Http;

namespace AutomationAPI.Services
{
    public class WebDriverService : IDisposable
    {
        private IWebDriver? _driver;
        private readonly ILogger<WebDriverService> _logger;
        private List<NetworkRequest> _networkRequests = new List<NetworkRequest>();
        private List<ConsoleError> _consoleErrors = new List<ConsoleError>();
        private List<ConsoleLog> _consoleLogs = new List<ConsoleLog>();

        // Windows API declarations for auto-paste functionality
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        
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
        static extern void SetCursorPos(int x, int y);
        
        [DllImport("user32.dll")]
        static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
        
        [DllImport("user32.dll")]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        
        [DllImport("user32.dll")]
        static extern short VkKeyScan(char ch);


        private readonly CursorMessagingService _cursorMessagingService;

        public WebDriverService(ILogger<WebDriverService> logger, CursorMessagingService cursorMessagingService)
        {
            _logger = logger;
            _cursorMessagingService = cursorMessagingService;
        }

        private void InitializeConsoleLogCapture()
        {
            try
            {
                var driver = GetDriver();
                IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
                
                // Inject console log capture script
                js.ExecuteScript(@"
                    // Store original console methods
                    window.originalConsole = {
                        log: console.log,
                        error: console.error,
                        warn: console.warn,
                        info: console.info,
                        debug: console.debug
                    };
                    
                    // Initialize stored logs array
                    window.storedConsoleLogs = window.storedConsoleLogs || [];
                    
                    // Override console methods to capture logs
                    console.log = function(...args) {
                        window.originalConsole.log.apply(console, args);
                        window.storedConsoleLogs.push({
                            message: args.join(' '),
                            level: 'log',
                            source: 'console',
                            lineNumber: 0,
                            timestamp: Date.now()
                        });
                    };
                    
                    console.error = function(...args) {
                        window.originalConsole.error.apply(console, args);
                        window.storedConsoleLogs.push({
                            message: args.join(' '),
                            level: 'error',
                            source: 'console',
                            lineNumber: 0,
                            timestamp: Date.now()
                        });
                    };
                    
                    console.warn = function(...args) {
                        window.originalConsole.warn.apply(console, args);
                        window.storedConsoleLogs.push({
                            message: args.join(' '),
                            level: 'warn',
                            source: 'console',
                            lineNumber: 0,
                            timestamp: Date.now()
                        });
                    };
                    
                    console.info = function(...args) {
                        window.originalConsole.info.apply(console, args);
                        window.storedConsoleLogs.push({
                            message: args.join(' '),
                            level: 'info',
                            source: 'console',
                            lineNumber: 0,
                            timestamp: Date.now()
                        });
                    };
                    
                    console.debug = function(...args) {
                        window.originalConsole.debug.apply(console, args);
                        window.storedConsoleLogs.push({
                            message: args.join(' '),
                            level: 'debug',
                            source: 'console',
                            lineNumber: 0,
                            timestamp: Date.now()
                        });
                    };
                    
                    // Capture unhandled errors
                    window.addEventListener('error', function(e) {
                        window.storedConsoleLogs.push({
                            message: e.message + ' at ' + e.filename + ':' + e.lineno,
                            level: 'error',
                            source: 'unhandled',
                            lineNumber: e.lineno,
                            timestamp: Date.now()
                        });
                    });
                    
                    // Capture unhandled promise rejections
                    window.addEventListener('unhandledrejection', function(e) {
                        window.storedConsoleLogs.push({
                            message: 'Unhandled Promise Rejection: ' + e.reason,
                            level: 'error',
                            source: 'promise',
                            lineNumber: 0,
                            timestamp: Date.now()
                        });
                    });
                ");
                
                _logger.LogDebug("Console log capture initialized");
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Failed to initialize console log capture: {ex.Message}");
            }
        }

        public IWebDriver GetDriver(bool headless = true)
        {
            if (_driver == null)
            {
                var options = new ChromeOptions();
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--window-size=1920,1080");
                options.AddArgument("--remote-allow-origins=*");
                options.AddArgument("--disable-software-rasterizer");
                // Reduce background traffic that triggers deprecated GCM/FCM registration attempts
                options.AddArgument("--disable-background-networking");
                options.AddArgument("--metrics-recording-only");
                options.AddArgument("--no-first-run");
                options.AddArgument("--disable-default-apps");
                // Disable push/notifications-related features to avoid GCM/FCM registration
                options.AddArgument("--disable-features=PushMessaging,NotificationTriggers,BackgroundFetch");
                // Also disable background sync and notifications UI surface
                options.AddArgument("--disable-features=BackgroundSync,Notifications");
                options.AddArgument("--disable-notifications");
                // Preferences to block notifications/geolocation prompts
                options.AddUserProfilePreference("profile.default_content_setting_values.notifications", 2);
                options.AddUserProfilePreference("profile.default_content_setting_values.geolocation", 2);
                // Exclude noisy logging switches
                options.AddExcludedArgument("enable-logging");
                options.AddExcludedArgument("v");
                options.AddExcludedArgument("vmodule");
                
                // Keep logs available but avoid excessive Chrome verbosity
                options.SetLoggingPreference(LogType.Performance, OpenQA.Selenium.LogLevel.Off);
                options.SetLoggingPreference(LogType.Browser, OpenQA.Selenium.LogLevel.Severe);
                options.SetLoggingPreference(LogType.Driver, OpenQA.Selenium.LogLevel.Severe);
                
                // Always prefer a clean temporary Chrome profile to avoid renderer crashes due to corrupt profiles
                try
                {
                    var tempProfile = Path.Combine(Path.GetTempPath(), "selenium-profile");
                    Directory.CreateDirectory(tempProfile);
                    options.AddArgument($"--user-data-dir={tempProfile}");
                    options.AddArgument("--disable-extensions");
                }
                catch { /* non-fatal */ }

                if (headless)
                {
                    options.AddArgument("--headless=new");
                    options.AddArgument("--disable-gpu");
                    options.AddArgument("--no-sandbox");
                    options.AddArgument("--disable-dev-shm-usage");
                    options.AddArgument("--disable-plugins");
                    options.AddArgument("--disable-images");
                    options.AddArgument("--disable-web-security");
                    options.AddArgument("--disable-features=VizDisplayCompositor");
                    options.AddArgument("--disable-background-timer-throttling");
                    options.AddArgument("--disable-backgrounding-occluded-windows");
                    options.AddArgument("--disable-renderer-backgrounding");
                }
                else
                {
                    options.AddArgument("--start-maximized");
                }

                // If Chrome is installed in a non-standard location, set BinaryLocation explicitly
                try
                {
                    var detectedChrome = FindChromeExecutable();
                    if (!string.IsNullOrWhiteSpace(detectedChrome))
                    {
                        options.BinaryLocation = detectedChrome;
                        _logger.LogDebug("Using Chrome binary at: {ChromePath}", detectedChrome);
                    }
                }
                catch { /* non-fatal, Selenium Manager may still resolve */ }

                // Add critical arguments to prevent DevToolsActivePort issues
                options.AddArgument("--remote-debugging-port=0");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--disable-software-rasterizer");
                options.AddArgument("--disable-background-networking");
                options.AddArgument("--disable-default-apps");
                options.AddArgument("--disable-extensions");
                options.AddArgument("--disable-sync");
                options.AddArgument("--metrics-recording-only");
                options.AddArgument("--no-first-run");
                options.AddArgument("--safebrowsing-disable-auto-update");
                options.AddArgument("--disable-client-side-phishing-detection");
                options.AddArgument("--disable-component-update");
                options.AddArgument("--disable-domain-reliability");
                options.AddArgument("--disable-features=TranslateUI");
                options.AddArgument("--disable-ipc-flooding-protection");
                options.AddArgument("--disable-renderer-backgrounding");
                options.AddArgument("--disable-backgrounding-occluded-windows");
                options.AddArgument("--disable-background-timer-throttling");
                options.AddArgument("--disable-features=VizDisplayCompositor");
                options.AddArgument("--disable-hang-monitor");
                options.AddArgument("--disable-prompt-on-repost");
                options.AddArgument("--disable-component-extensions-with-background-pages");
                options.AddArgument("--disable-translate");
                options.AddArgument("--disable-logging");
                options.AddArgument("--disable-gpu-logging");
                options.AddArgument("--silent");
                options.AddArgument("--log-level=3");
                options.AddArgument("--disable-blink-features=AutomationControlled");
                options.AddArgument("--disable-dev-tools");
                options.AddArgument("--disable-web-security");
                options.AddArgument("--disable-plugins");
                options.AddExcludedArgument("enable-automation");
                options.AddExcludedArgument("enable-blink-features");
                
                // Set user agent to avoid detection
                options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.7390.109 Safari/537.36");

                // Create a quieter ChromeDriver service to suppress startup diagnostics
                // Point service to the correct ChromeDriver location
                var chromeDriverPath = Path.Combine(AppContext.BaseDirectory, "chromedriver-win64");
                var service = ChromeDriverService.CreateDefaultService(chromeDriverPath);
                service.SuppressInitialDiagnosticInformation = true;
                service.EnableVerboseLogging = false;
                service.HideCommandPromptWindow = true;
                
                // Add better error handling for ChromeDriver creation with multiple fallback attempts
                var chromePath = FindChromeExecutable();
                if (string.IsNullOrEmpty(chromePath))
                {
                    throw new InvalidOperationException("Chrome browser not found. Please install Google Chrome or ensure it's in the system PATH.");
                }
                options.BinaryLocation = chromePath;

                // Try multiple Chrome configurations
                var configurations = new[]
                {
                    new { Name = "Standard", Options = options },
                    new { Name = "Minimal", Options = CreateMinimalChromeOptions() },
                    new { Name = "Legacy", Options = CreateLegacyChromeOptions() }
                };

                Exception? lastException = null;
                foreach (var config in configurations)
                {
                    try
                    {
                        _logger.LogDebug("Trying Chrome configuration: {ConfigName}", config.Name);
                        _driver = new ChromeDriver(service, config.Options);
                        _logger.LogInformation("ChromeDriver created successfully with {ConfigName} configuration", config.Name);
                        break;
                    }
                    catch (InvalidOperationException ex) when (
                        ex.Message.Contains("session not created", StringComparison.OrdinalIgnoreCase) ||
                        ex.Message.Contains("Unable to obtain chrome", StringComparison.OrdinalIgnoreCase) ||
                        ex.Message.Contains("DevToolsActivePort", StringComparison.OrdinalIgnoreCase) ||
                        ex.Message.Contains("Chrome failed to start", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("ChromeDriver creation failed with {ConfigName} configuration: {Error}", config.Name, ex.Message);
                        lastException = ex;
                        continue;
                    }
                }

                if (_driver == null)
                {
                    var errorMessage = lastException?.Message ?? "Unknown error";
                    throw new InvalidOperationException($"ChromeDriver creation failed with all configurations. Last error: {errorMessage}", lastException);
                }
                
                // Initialize console log capture immediately after driver creation
                InitializeConsoleLogCapture();
                _driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(10);
                _driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(30);
                _driver.Manage().Timeouts().AsynchronousJavaScript = TimeSpan.FromSeconds(30);
                
                // Clear previous logs
                _networkRequests.Clear();
                _consoleErrors.Clear();
                
                _logger.LogDebug("Chrome WebDriver initialized (Headless: {Headless})", headless);
            }
            return _driver;
        }

        public async Task NavigateToUrlAsync(string url)
        {
            _logger.LogDebug("Navigating to: {Url}", url);

            // Clear previous logs
            _networkRequests.Clear();
            _consoleErrors.Clear();
            _consoleLogs.Clear();

            // Try navigate with timeout handling and automatic recovery
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    var driver = GetDriver();
                    
                    // Use a timeout for navigation
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
                    {
                        var navigationTask = Task.Run(() => driver.Navigate().GoToUrl(url), cts.Token);
                        await navigationTask;
                    }
                    
                    await Task.Delay(2000); // Wait for page to load
                    await CollectLogsAsync();
                    return;
                }
                catch (WebDriverException wde) when (
                    wde.Message.Contains("invalid session id", StringComparison.OrdinalIgnoreCase) ||
                    wde.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                    wde.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("WebDriver session issue detected (attempt {Attempt}): {Error}", attempt + 1, wde.Message);
                    try
                    {
                        _driver?.Quit();
                    }
                    catch { /* ignore */ }
                    _driver = null; // force re-create
                    await Task.Delay(1000 * (attempt + 1)); // Progressive delay
                    continue;
                }
                catch (OperationCanceledException)
                {
                    _logger.LogWarning("Navigation timeout (attempt {Attempt})", attempt + 1);
                    try
                    {
                        _driver?.Quit();
                    }
                    catch { /* ignore */ }
                    _driver = null; // force re-create
                    await Task.Delay(1000 * (attempt + 1)); // Progressive delay
                    continue;
                }
            }

            // If we got here, rethrow a generic exception
            throw new WebDriverException("Failed to navigate after WebDriver session recovery attempts.");
        }

        public async Task ExecuteJavaScriptAsync(string script)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Executing JavaScript: {Script}", script);
                IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
                var result = js.ExecuteScript(script);
                _logger.LogDebug("JavaScript executed successfully. Result: {Result}", result);
                await Task.Delay(500); // Wait after execution
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error executing JavaScript: {ex.Message}");
                throw;
            }
        }

        public async Task<object?> ExecuteJavaScriptAndReturnAsync(string script)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Executing JavaScript and returning result: {Script}", script);
                IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
                var result = js.ExecuteScript(script);
                _logger.LogDebug("JavaScript executed successfully. Result: {Result}", result);
                await Task.Delay(500); // Wait after execution
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error executing JavaScript: {ex.Message}");
                throw;
            }
        }

        public async Task ClickElementAsync(string selector)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Clicking element: {Selector}", selector);
                var element = driver.FindElement(By.CssSelector(selector));
                element.Click();
                await Task.Delay(500);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error clicking element {selector}: {ex.Message}");
                throw;
            }
        }

        public async Task ClickByCoordinatesAsync(int x, int y)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Clicking at coordinates: ({X}, {Y})", x, y);
                IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
                js.ExecuteScript($"document.elementFromPoint({x}, {y}).click();");
                await Task.Delay(500);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error clicking at coordinates ({x}, {y}): {ex.Message}");
                throw;
            }
        }

        public async Task FillFormFieldAsync(string selector, string value)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Filling field {Selector} with value: {Value}", selector, value);
                var element = driver.FindElement(By.CssSelector(selector));
                
                // Focus the element first
                element.Click();
                await Task.Delay(200);
                
                IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
                
                // Gentle clear - only clear the current field, not other fields
                js.ExecuteScript("arguments[0].value = '';", element);
                await Task.Delay(100);
                
                // Set value using JavaScript only (no SendKeys to avoid duplication)
                js.ExecuteScript($"arguments[0].value = '{value}';", element);
                await Task.Delay(200);
                
                // Trigger React events to ensure state update
                js.ExecuteScript(@"
                    var element = arguments[0];
                    var events = ['input', 'change', 'blur', 'keyup', 'focus'];
                    events.forEach(function(eventType) {
                        var event = new Event(eventType, { bubbles: true, cancelable: true });
                        element.dispatchEvent(event);
                    });
                ", element);
                
                // Verify the value was set correctly
                var currentValue = js.ExecuteScript("return arguments[0].value;", element);
                _logger.LogDebug("Field {Selector} current value after filling: {CurrentValue}", selector, currentValue);
                
                await Task.Delay(500);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error filling field {selector}: {ex.Message}");
                throw;
            }
        }

        public async Task SubmitFormAsync(string formSelector = "form")
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Submitting form: {FormSelector}", formSelector);
                var form = driver.FindElement(By.CssSelector(formSelector));
                form.Submit();
                await Task.Delay(1000);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error submitting form {formSelector}: {ex.Message}");
                throw;
            }
        }

        // New: Proper file upload via SendKeys to input[type=file]
        public async Task UploadFileAsync(string selector, string filePath)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Uploading file to {Selector}: {FilePath}", selector, filePath);
                var element = driver.FindElement(By.CssSelector(selector));
                if (!string.Equals(element.TagName, "input", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(element.GetDomProperty("type"), "file", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception($"Element {selector} is not input[type=file]");
                }
                element.SendKeys(filePath);
                await Task.Delay(300);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error uploading file to {selector}: {ex.Message}");
                throw;
            }
        }

        public async Task<byte[]> TakeScreenshotAsync(bool fullPage = false)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Taking screenshot");
                
                Screenshot screenshot;
                if (fullPage)
                {
                    // Take full page screenshot using JavaScript
                    await ExecuteJavaScriptAsync("document.body.style.overflow = 'hidden';");
                    await Task.Delay(500);
                    screenshot = ((ITakesScreenshot)driver).GetScreenshot();
                }
                else
                {
                    screenshot = ((ITakesScreenshot)driver).GetScreenshot();
                }

                return screenshot.AsByteArray;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error taking screenshot: {ex.Message}");
                throw;
            }
        }

        public async Task<byte[]> TakeCroppedScreenshotAsync(int x, int y, int width, int height, bool fullPage = false, bool addGrid = false)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Taking cropped screenshot at ({X},{Y}) size {Width}x{Height}", x, y, width, height);
                
                Screenshot screenshot;
                if (fullPage)
                {
                    // Take full page screenshot using JavaScript
                    await ExecuteJavaScriptAsync("document.body.style.overflow = 'hidden';");
                    await Task.Delay(500);
                    screenshot = ((ITakesScreenshot)driver).GetScreenshot();
                }
                else
                {
                    screenshot = ((ITakesScreenshot)driver).GetScreenshot();
                }

                using (var originalImage = new Bitmap(new MemoryStream(screenshot.AsByteArray)))
                {
                    _logger.LogDebug("Original image size: {Width}x{Height}", originalImage.Width, originalImage.Height);
                    _logger.LogDebug("Requested crop: x={X}, y={Y}, width={Width}, height={Height}", x, y, width, height);
                    
                    // Ensure crop coordinates are within image bounds
                    int originalX = x;
                    int originalY = y;
                    int originalWidth = width;
                    int originalHeight = height;
                    
                    // Debug: Check if coordinates are valid before adjustment
                    if (x < 0 || y < 0 || width <= 0 || height <= 0)
                    {
                        _logger.LogWarning($"Invalid initial coordinates: x={x}, y={y}, width={width}, height={height}");
                    }
                    
                    x = Math.Max(0, Math.Min(x, originalImage.Width - 1));
                    y = Math.Max(0, Math.Min(y, originalImage.Height - 1));
                    width = Math.Min(width, originalImage.Width - x);
                    height = Math.Min(height, originalImage.Height - y);
                    
                    _logger.LogDebug("Adjusted crop: x={X}, y={Y}, width={Width}, height={Height}", x, y, width, height);
                    
                    // Ensure we have valid dimensions
                    if (width <= 0 || height <= 0)
                    {
                        _logger.LogWarning("Invalid crop dimensions, using full image");
                        width = originalImage.Width;
                        height = originalImage.Height;
                        x = 0;
                        y = 0;
                    }
                    
                    // Final validation
                    if (x + width > originalImage.Width || y + height > originalImage.Height)
                    {
                        _logger.LogError($"Crop rectangle exceeds image bounds: x={x}, y={y}, width={width}, height={height}, image={originalImage.Width}x{originalImage.Height}");
                        width = Math.Min(width, originalImage.Width - x);
                        height = Math.Min(height, originalImage.Height - y);
                        _logger.LogDebug("Corrected crop: x={X}, y={Y}, width={Width}, height={Height}", x, y, width, height);
                    }

                    // Step 1: Add grid to full screenshot if requested
                    Bitmap imageWithGrid = originalImage;
                    if (addGrid)
                    {
                        imageWithGrid = AddGridToFullScreenshot(originalImage);
                    }

                    // Step 2: Crop the area with grid
                    using (var croppedImage = new Bitmap(width, height))
                    using (var graphics = Graphics.FromImage(croppedImage))
                    {
                        // Set high quality rendering
                        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        
                        // Draw the cropped portion
                        graphics.DrawImage(imageWithGrid, 
                            new Rectangle(0, 0, width, height), 
                            new Rectangle(x, y, width, height), 
                            GraphicsUnit.Pixel);
                        
                        using (var memoryStream = new MemoryStream())
                        {
                            croppedImage.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
                            _logger.LogDebug("Cropped image saved, size: {Width}x{Height}", width, height);
                            return memoryStream.ToArray();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error taking cropped screenshot: {ex.Message}");
                throw;
            }
        }

        public async Task CopyScreenshotToClipboardAsync(bool fullPage = false)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogDebug("Taking screenshot and copying to clipboard");
                
                Screenshot screenshot;
                if (fullPage)
                {
                    // Take full page screenshot using JavaScript
                    await ExecuteJavaScriptAsync("document.body.style.overflow = 'hidden';");
                    await Task.Delay(500);
                    screenshot = ((ITakesScreenshot)driver).GetScreenshot();
                }
                else
                {
                    screenshot = ((ITakesScreenshot)driver).GetScreenshot();
                }

                // Convert to Bitmap and copy to clipboard using a new STA thread
                byte[] screenshotBytes = screenshot.AsByteArray;
                using (MemoryStream ms = new MemoryStream(screenshotBytes))
                {
                    using (Bitmap bitmap = new Bitmap(ms))
                    {
                        // Create a new STA thread for clipboard operations
                        var clipboardTask = Task.Run(() =>
                        {
                            var staThread = new Thread(() =>
                            {
                                try
                                {
                                    Clipboard.SetImage(bitmap);
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError($"Clipboard error in STA thread: {ex.Message}");
                                }
                            });
                            staThread.SetApartmentState(ApartmentState.STA);
                            staThread.Start();
                            staThread.Join();
                        });
                        
                        await clipboardTask;
                        _logger.LogInformation("Screenshot copied to clipboard successfully");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error copying screenshot to clipboard: {ex.Message}");
                throw;
            }
        }

        public async Task CopyCroppedScreenshotToClipboardAsync(int x, int y, int width, int height, bool fullPage = false, bool addGrid = false)
        {
            try
            {
                _logger.LogInformation($"Taking cropped screenshot and copying to clipboard...");
                
                byte[] croppedScreenshotBytes = await TakeCroppedScreenshotAsync(x, y, width, height, fullPage, addGrid);
                
                using (MemoryStream ms = new MemoryStream(croppedScreenshotBytes))
                {
                    using (Bitmap bitmap = new Bitmap(ms))
                    {
                        // Create a new STA thread for clipboard operations
                        var clipboardTask = Task.Run(() =>
                        {
                            var staThread = new Thread(() =>
                            {
                                System.Windows.Forms.Clipboard.SetImage(bitmap);
                            });
                            staThread.SetApartmentState(ApartmentState.STA);
                            staThread.Start();
                            staThread.Join();
                        });
                        
                        await clipboardTask;
                        _logger.LogInformation("Cropped screenshot copied to clipboard successfully");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error copying cropped screenshot to clipboard: {ex.Message}");
                throw;
            }
        }

        private Bitmap AddGridToFullScreenshot(Bitmap bitmap)
        {
            // Create a copy of the original bitmap
            using (var gridBitmap = new Bitmap(bitmap))
            using (Graphics g = Graphics.FromImage(gridBitmap))
            {
                // Set high quality rendering for precise measurements
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                
                using (Pen majorGridPen = new Pen(Color.Red, 2))      // Major grid lines (every 100px)
                using (Pen minorGridPen = new Pen(Color.LightCoral, 1)) // Minor grid lines (every 50px)
                {
                    // Draw minor grid lines every 50 pixels for precise measurements
                    for (int x = 0; x < bitmap.Width; x += 50)
                    {
                        var pen = (x % 100 == 0) ? majorGridPen : minorGridPen;
                        g.DrawLine(pen, x, 0, x, bitmap.Height);
                        
                        // Add X coordinate labels every 100 pixels (major lines)
                        if (x % 100 == 0)
                        {
                            using (Font font = new Font("Arial", 10, FontStyle.Bold))
                            using (Brush brush = new SolidBrush(Color.Blue))
                            {
                                g.DrawString(x.ToString(), font, brush, x + 3, 3);
                            }
                        }
                        // Add minor coordinate labels every 50 pixels for precision
                        else if (x % 50 == 0)
                        {
                            using (Font font = new Font("Arial", 8, FontStyle.Regular))
                            using (Brush brush = new SolidBrush(Color.DarkBlue))
                            {
                                g.DrawString(x.ToString(), font, brush, x + 2, 2);
                            }
                        }
                    }
                    
                    // Draw minor grid lines every 50 pixels for precise measurements
                    for (int y = 0; y < bitmap.Height; y += 50)
                    {
                        var pen = (y % 100 == 0) ? majorGridPen : minorGridPen;
                        g.DrawLine(pen, 0, y, bitmap.Width, y);
                        
                        // Add Y coordinate labels every 100 pixels (major lines)
                        if (y % 100 == 0)
                        {
                            using (Font font = new Font("Arial", 10, FontStyle.Bold))
                            using (Brush brush = new SolidBrush(Color.Blue))
                            {
                                g.DrawString(y.ToString(), font, brush, 3, y + 3);
                            }
                        }
                        // Add minor coordinate labels every 50 pixels for precision
                        else if (y % 50 == 0)
                        {
                            using (Font font = new Font("Arial", 8, FontStyle.Regular))
                            using (Brush brush = new SolidBrush(Color.DarkBlue))
                            {
                                g.DrawString(y.ToString(), font, brush, 2, y + 2);
                            }
                        }
                    }
                }
                
                // Return a copy of the bitmap with grid
                return new Bitmap(gridBitmap);
            }
        }

        private Bitmap AddMeasuringGrid(Bitmap bitmap, int cropX, int cropY)
        {
            // Extend the image to show grid coordinates outside the crop area
            int extension = 200; // Extra pixels on each side to show coordinates
            int newWidth = bitmap.Width + (extension * 2);
            int newHeight = bitmap.Height + (extension * 2);
            
            using (Bitmap extendedBitmap = new Bitmap(newWidth, newHeight))
            using (Graphics extendedG = Graphics.FromImage(extendedBitmap))
            {
                // Fill background with white
                extendedG.FillRectangle(Brushes.White, 0, 0, newWidth, newHeight);
                
                // Draw the original bitmap in the center
                extendedG.DrawImage(bitmap, extension, extension);
                
                // Draw a red border around the original crop area
                using (Pen borderPen = new Pen(Color.Red, 3))
                {
                    extendedG.DrawRectangle(borderPen, extension, extension, bitmap.Width, bitmap.Height);
                }
                
                // Set high quality rendering for precise measurements
                extendedG.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                extendedG.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                extendedG.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                
                using (Pen majorGridPen = new Pen(Color.Red, 2))      // Major grid lines (every 100px)
                using (Pen minorGridPen = new Pen(Color.LightCoral, 1)) // Minor grid lines (every 50px)
                {
                    // Draw vertical lines every 50 pixels across the entire extended area for precise measurements
                    for (int x = 0; x < newWidth; x += 50)
                    {
                        var pen = (x % 100 == 0) ? majorGridPen : minorGridPen;
                        extendedG.DrawLine(pen, x, 0, x, newHeight);
                        
                        // Add X coordinate labels every 100 pixels (major lines)
                        if (x % 100 == 0)
                        {
                            using (Font font = new Font("Arial", 10, FontStyle.Bold))
                            using (Brush brush = new SolidBrush(Color.Blue))
                            {
                                // Show coordinates relative to the full screenshot (cropX + relative position)
                                int fullScreenshotX = cropX + (x - extension);
                                string coordText = fullScreenshotX.ToString();
                                Console.WriteLine($"X: x={x}, cropX={cropX}, extension={extension}, fullScreenshotX={fullScreenshotX}");
                                extendedG.DrawString(coordText, font, brush, x + 3, 3);
                            }
                        }
                        // Add minor coordinate labels every 50 pixels for precision
                        else if (x % 50 == 0)
                        {
                            using (Font font = new Font("Arial", 8, FontStyle.Regular))
                            using (Brush brush = new SolidBrush(Color.DarkBlue))
                            {
                                int fullScreenshotX = cropX + (x - extension);
                                string coordText = fullScreenshotX.ToString();
                                extendedG.DrawString(coordText, font, brush, x + 2, 2);
                            }
                        }
                    }
                    
                    // Draw horizontal lines every 50 pixels across the entire extended area for precise measurements
                    for (int y = 0; y < newHeight; y += 50)
                    {
                        var pen = (y % 100 == 0) ? majorGridPen : minorGridPen;
                        extendedG.DrawLine(pen, 0, y, newWidth, y);
                        
                        // Add Y coordinate labels every 100 pixels (major lines)
                        if (y % 100 == 0)
                        {
                            using (Font font = new Font("Arial", 10, FontStyle.Bold))
                            using (Brush brush = new SolidBrush(Color.Blue))
                            {
                                // Show coordinates relative to the full screenshot (cropY + relative position)
                                int fullScreenshotY = cropY + (y - extension);
                                string coordText = fullScreenshotY.ToString();
                                Console.WriteLine($"Y: y={y}, cropY={cropY}, extension={extension}, fullScreenshotY={fullScreenshotY}");
                                extendedG.DrawString(coordText, font, brush, 3, y + 3);
                            }
                        }
                        // Add minor coordinate labels every 50 pixels for precision
                        else if (y % 50 == 0)
                        {
                            using (Font font = new Font("Arial", 8, FontStyle.Regular))
                            using (Brush brush = new SolidBrush(Color.DarkBlue))
                            {
                                int fullScreenshotY = cropY + (y - extension);
                                string coordText = fullScreenshotY.ToString();
                                extendedG.DrawString(coordText, font, brush, 2, y + 2);
                            }
                        }
                    }
                }
                
                // Return the extended bitmap
                return extendedBitmap;
            }
        }

        public async Task<string> GetPageTitleAsync()
        {
            var driver = GetDriver();
            return await Task.FromResult(driver.Title);
        }

        public async Task<string> GetPageUrlAsync()
        {
            var driver = GetDriver();
            return await Task.FromResult(driver.Url);
        }

        public async Task WaitForElementAsync(string selector, int timeoutSeconds = 10)
        {
            var driver = GetDriver();
            try
            {
                _logger.LogInformation($"Waiting for element: {selector}");
                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(timeoutSeconds));
                wait.Until(d => d.FindElement(By.CssSelector(selector)).Displayed);
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error waiting for element {selector}: {ex.Message}");
                throw;
            }
        }

        public async Task CopyScreenshotAndAutoPasteAsync(bool fullPage = false, string? prompt = null, string? role = null)
        {
            try
            {
                // First copy screenshot to clipboard
                await CopyScreenshotToClipboardAsync(fullPage);
                
                // Wait a moment for clipboard operation to complete
                await Task.Delay(500);
                
                // Try to activate Cursor window and auto-paste using role-based targeting
                await TryActivateAndPasteAsync(prompt, role);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in copy and auto-paste: {ex.Message}");
                throw;
            }
        }

        public async Task<bool> TryActivateAndPasteAsync(string? prompt = null, string? role = null)
        {
            try
            {
                // Use role-based targeting if role is specified, otherwise fall back to first registered window
                bool activationSuccess = false;
                
                if (!string.IsNullOrEmpty(role))
                {
                    _logger.LogInformation("Attempting to activate Cursor window with role: {Role}", role);
                    activationSuccess = await ActivateCursorWindowByRoleAsync(role);
                }
                else
                {
                    _logger.LogInformation("No role specified, attempting to activate first available Cursor window...");
                    activationSuccess = await ActivateFirstAvailableCursorWindowAsync();
                }
                
                if (activationSuccess)
                {
                    _logger.LogInformation("Window activation successful");
                    // Wait a moment for window to activate
                    await Task.Delay(500);
                }
                else
                {
                    _logger.LogInformation("Window activation failed - proceeding with click anyway");
                    // Still wait a bit for any partial activation
                    await Task.Delay(200);
                }
                
                // Skip Ctrl+I activation - just paste directly
                // Ctrl+I was closing the chat instead of opening it
                _logger.LogInformation("Skipping Ctrl+I activation, pasting directly...");
                
                // Wait for window to be ready
                await Task.Delay(200);
                
                // Now paste
                _logger.LogInformation("Attempting to paste...");
                await PasteInChatAsync(prompt);
                
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in TryActivateAndPaste: {ex.Message}");
                return false;
            }
        }

        private Task<bool> ActivateCursorWindowAsync()
        {
            // First try by process names (more reliable than title matching)
            string[] processNames = { "Cursor", "Code" }; // Cursor app and VS Code
            foreach (string name in processNames)
            {
                try
                {
                    var processes = System.Diagnostics.Process.GetProcessesByName(name);
                    foreach (var p in processes)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            // Restore if minimized and bring to foreground
                            ShowWindow(p.MainWindowHandle, 3); // SW_SHOWMAXIMIZED
                            if (SetForegroundWindow(p.MainWindowHandle))
                            {
                                _logger.LogInformation($"Window activated by process: {name}");
                                return Task.FromResult(true);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Error activating by process {name}: {ex.Message}");
                }
            }

            // Fallback: enumerate top-level windows and match by title keywords (contains)
            string[] titleKeywords = { "Cursor", "Visual Studio Code" };
            IntPtr found = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (!string.IsNullOrEmpty(title) && titleKeywords.Any(k => title.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    found = hWnd;
                    return false; // stop enumeration
                }
                return true;
            }, IntPtr.Zero);

            if (found != IntPtr.Zero)
            {
                ShowWindow(found, 3); // SW_SHOWMAXIMIZED
                if (SetForegroundWindow(found))
                {
                    _logger.LogInformation("Window activated by title match");
                    return Task.FromResult(true);
                }
            }

            return Task.FromResult(false);
        }

        private async Task<bool> ActivateCursorWindowByRoleAsync(string role)
        {
            try
            {
                // Get all registered windows from CursorMessagingService
                var registeredWindows = _cursorMessagingService.GetAllRegistered();
                
                // Find window with the specified role
                var targetWindow = registeredWindows.FirstOrDefault(w => w.Role.Equals(role, StringComparison.OrdinalIgnoreCase));
                
                if (targetWindow == null)
                {
                    _logger.LogWarning("No registered window found with role: {Role}", role);
                    return false;
                }

                _logger.LogInformation("Found target window: {WindowTitle} with role: {Role}", targetWindow.WindowTitle, targetWindow.Role);
                
                // Activate the specific window by title
                return await ActivateWindowByTitleAsync(targetWindow.WindowTitle);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating Cursor window by role: {Role}", role);
                return false;
            }
        }

        private async Task<bool> ActivateFirstAvailableCursorWindowAsync()
        {
            try
            {
                // Get all registered windows from CursorMessagingService
                var registeredWindows = _cursorMessagingService.GetAllRegistered();
                
                if (registeredWindows.Count == 0)
                {
                    _logger.LogWarning("No registered Cursor windows found, falling back to process-based activation");
                    return await ActivateCursorWindowAsync();
                }

                // Use the first available registered window
                var targetWindow = registeredWindows.First();
                _logger.LogInformation("Using first available window: {WindowTitle} with role: {Role}", targetWindow.WindowTitle, targetWindow.Role);
                
                // Activate the specific window by title
                return await ActivateWindowByTitleAsync(targetWindow.WindowTitle);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating first available Cursor window, falling back to process-based activation");
                return await ActivateCursorWindowAsync();
            }
        }

        private async Task<bool> ActivateWindowByTitleAsync(string windowTitle)
        {
            try
            {
                IntPtr targetHwnd = IntPtr.Zero;
                
                // Enumerate windows to find exact title match
                EnumWindows((hWnd, lParam) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;

                    var length = GetWindowTextLength(hWnd);
                    if (length == 0) return true;

                    var title = new StringBuilder(length + 1);
                    GetWindowText(hWnd, title, title.Capacity);
                    var titleStr = title.ToString();

                    if (titleStr.Equals(windowTitle, StringComparison.OrdinalIgnoreCase))
                    {
                        targetHwnd = hWnd;
                        return false; // Stop enumeration
                    }

                    return true;
                }, IntPtr.Zero);

                if (targetHwnd == IntPtr.Zero)
                {
                    _logger.LogWarning("Target window '{WindowTitle}' not found", windowTitle);
                    return false;
                }

                // Activate the target window with multiple retries
                _logger.LogInformation("Attempting to activate window '{WindowTitle}' (HWND: {Hwnd})", windowTitle, targetHwnd);
                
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
                    _logger.LogWarning("Failed to activate window '{WindowTitle}' after 5 attempts", windowTitle);
                    return false;
                }
                
                await Task.Delay(200); // Wait for window to be ready
                _logger.LogInformation("Successfully activated window: {WindowTitle}", windowTitle);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating window by title: {WindowTitle}", windowTitle);
                return false;
            }
        }

        private Task ActivateChatAreaAsync()
        {
            _logger.LogInformation("Activating Cursor chat using Ctrl+I keyboard shortcut...");
            
            // Use Ctrl+I keyboard shortcut to open/activate Cursor chat
            // This is more reliable than mouse clicking and works regardless of window size/position
            
            // Press Ctrl+I to open Cursor chat
            keybd_event(0x11, 0, 0, UIntPtr.Zero); // Ctrl key down
            Thread.Sleep(50);
            keybd_event(0x49, 0, 0, UIntPtr.Zero); // I key down
            Thread.Sleep(50);
            keybd_event(0x49, 0, 2, UIntPtr.Zero); // I key up
            keybd_event(0x11, 0, 2, UIntPtr.Zero); // Ctrl key up
            
            Thread.Sleep(500); // Wait for chat to open/activate
            
            _logger.LogInformation("Ctrl+I shortcut executed successfully");
            
            return Task.CompletedTask;
        }
        
        private Task TypeTextAsync(string text)
        {
            try
            {
                _logger.LogInformation($"Typing text: {text}");
                
                foreach (char c in text)
                {
                    // Handle special characters
                    if (c == ' ')
                    {
                        keybd_event(0x20, 0, 0, UIntPtr.Zero); // Space down
                        keybd_event(0x20, 0, 2, UIntPtr.Zero); // Space up
                    }
                    else if (c == '?')
                    {
                        // Question mark - Shift + /
                        keybd_event(0x10, 0, 0, UIntPtr.Zero); // Shift down
                        Thread.Sleep(100);
                        keybd_event(0xBF, 0, 0, UIntPtr.Zero); // / down (correct VK code)
                        keybd_event(0xBF, 0, 2, UIntPtr.Zero); // / up
                        Thread.Sleep(100);
                        keybd_event(0x10, 0, 2, UIntPtr.Zero); // Shift up
                    }
                    else if (c == '!')
                    {
                        // Exclamation mark - Shift + 1
                        keybd_event(0x10, 0, 0, UIntPtr.Zero); // Shift down
                        Thread.Sleep(50);
                        keybd_event(0x31, 0, 0, UIntPtr.Zero); // 1 down
                        keybd_event(0x31, 0, 2, UIntPtr.Zero); // 1 up
                        Thread.Sleep(50);
                        keybd_event(0x10, 0, 2, UIntPtr.Zero); // Shift up
                    }
                    else if (c == '.')
                    {
                        // Period
                        keybd_event(0xBE, 0, 0, UIntPtr.Zero); // . down
                        keybd_event(0xBE, 0, 2, UIntPtr.Zero); // . up
                    }
                    else if (c == ',')
                    {
                        // Comma
                        keybd_event(0xBC, 0, 0, UIntPtr.Zero); // , down
                        keybd_event(0xBC, 0, 2, UIntPtr.Zero); // , up
                    }
                    else if (char.IsUpper(c))
                    {
                        // Uppercase letter - need Shift
                        keybd_event(0x10, 0, 0, UIntPtr.Zero); // Shift down
                        Thread.Sleep(50);
                        keybd_event((byte)(char.ToLower(c) - 'a' + 0x41), 0, 0, UIntPtr.Zero); // Letter down
                        keybd_event((byte)(char.ToLower(c) - 'a' + 0x41), 0, 2, UIntPtr.Zero); // Letter up
                        Thread.Sleep(50);
                        keybd_event(0x10, 0, 2, UIntPtr.Zero); // Shift up
                    }
                    else if (char.IsLower(c))
                    {
                        // Lowercase letter
                        keybd_event((byte)(c - 'a' + 0x41), 0, 0, UIntPtr.Zero); // Letter down
                        keybd_event((byte)(c - 'a' + 0x41), 0, 2, UIntPtr.Zero); // Letter up
                    }
                    else if (char.IsDigit(c))
                    {
                        // Number
                        keybd_event((byte)(c - '0' + 0x30), 0, 0, UIntPtr.Zero); // Number down
                        keybd_event((byte)(c - '0' + 0x30), 0, 2, UIntPtr.Zero); // Number up
                    }
                    
                    Thread.Sleep(50); // Small delay between characters
                }
                
                _logger.LogInformation("Text typing completed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in TypeTextAsync: {Message}", ex.Message);
            }
            
            return Task.CompletedTask;
        }

        private async Task PasteInChatAsync(string? prompt = null)
        {
            try
            {
                _logger.LogInformation("Starting auto-paste process...");
                
                // Wait for focus to be established
                Thread.Sleep(500);
                
                // Paste the screenshot (Ctrl+V)
                _logger.LogInformation("Pasting screenshot...");
                keybd_event(0x11, 0, 0, UIntPtr.Zero); // Ctrl down
                keybd_event(0x56, 0, 0, UIntPtr.Zero); // V down
                keybd_event(0x56, 0, 2, UIntPtr.Zero); // V up
                keybd_event(0x11, 0, 2, UIntPtr.Zero); // Ctrl up
                
                // Wait for paste to complete
                Thread.Sleep(500);
                
                // Type prompt after the image (fallback to default)
                _logger.LogInformation("Typing message after screenshot...");
                var message = string.IsNullOrWhiteSpace(prompt) ? "Is it correct?" : prompt;
                await TypeTextAsync(message);
                
                // Wait for typing to complete
                Thread.Sleep(500);
                
                // Send message (Enter)
                _logger.LogInformation("Sending message with screenshot and text...");
                keybd_event(0x0D, 0, 0, UIntPtr.Zero); // Enter down
                keybd_event(0x0D, 0, 2, UIntPtr.Zero); // Enter up
                
                _logger.LogInformation("Screenshot and message sent to chat!");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in PasteInChatAsync: {Message}", ex.Message);
            }
        }

        public async Task CollectLogsAsync()
        {
            try
            {
                var driver = GetDriver();
                var logs = driver.Manage().Logs;
                
                // Clear previous logs
                _networkRequests.Clear();
                _consoleErrors.Clear();
                _consoleLogs.Clear();
                
                // Enhanced network request collection using multiple methods
                await CollectNetworkRequestsAsync();
                
                // Enhanced console log collection
                await CollectConsoleLogsAsync();
                
                _logger.LogInformation($"Collected {_networkRequests.Count} network requests, {_consoleLogs.Count} console logs, and {_consoleErrors.Count} console errors");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error collecting logs: {ex.Message}");
            }
        }

        private async Task CollectNetworkRequestsAsync()
        {
            try
            {
                var driver = GetDriver();
                var logs = driver.Manage().Logs;
                
                // Method 1: Chrome Performance Logs
                var performanceLogs = logs.GetLog(LogType.Performance);
                _logger.LogInformation($"Processing {performanceLogs.Count} performance logs...");
                
                foreach (var log in performanceLogs)
                {
                    try
                    {
                        var logData = JsonConvert.DeserializeObject<Dictionary<string, object>>(log.Message);
                        if (logData != null && logData.ContainsKey("message"))
                        {
                            var message = JsonConvert.DeserializeObject<Dictionary<string, object>>(logData["message"].ToString()!);
                            if (message != null && message.ContainsKey("method"))
                            {
                                var method = message["method"].ToString();
                                
                                // Capture both request and response
                                if (method == "Network.requestWillBeSent" || method == "Network.responseReceived")
                                {
                                    var paramsData = JsonConvert.DeserializeObject<Dictionary<string, object>>(message["params"].ToString()!);
                                    if (paramsData != null)
                                    {
                                        var request = new NetworkRequest
                                        {
                                            Timestamp = log.Timestamp.Ticks
                                        };
                                        
                                        if (method == "Network.requestWillBeSent" && paramsData.ContainsKey("request"))
                                        {
                                            var requestData = JsonConvert.DeserializeObject<Dictionary<string, object>>(paramsData["request"].ToString()!);
                                            if (requestData != null)
                                            {
                                                request.Url = requestData.GetValueOrDefault("url", "").ToString() ?? "";
                                                request.Method = requestData.GetValueOrDefault("method", "").ToString() ?? "";
                                                
                                                // Get headers
                                                if (requestData.ContainsKey("headers"))
                                                {
                                                    var headers = JsonConvert.DeserializeObject<Dictionary<string, object>>(requestData["headers"].ToString()!);
                                                    if (headers != null)
                                                    {
                                                        request.Headers = headers.ToDictionary(kvp => kvp.Key, kvp => kvp.Value?.ToString() ?? "");
                                                    }
                                                }
                                            }
                                        }
                                        else if (method == "Network.responseReceived" && paramsData.ContainsKey("response"))
                                        {
                                            var responseData = JsonConvert.DeserializeObject<Dictionary<string, object>>(paramsData["response"].ToString()!);
                                            if (responseData != null)
                                            {
                                                request.Url = responseData.GetValueOrDefault("url", "").ToString() ?? "";
                                                request.Method = responseData.GetValueOrDefault("method", "").ToString() ?? "";
                                                request.StatusCode = Convert.ToInt32(responseData.GetValueOrDefault("status", 0));
                                                
                                                // Get response headers
                                                if (responseData.ContainsKey("headers"))
                                                {
                                                    var headers = JsonConvert.DeserializeObject<Dictionary<string, object>>(responseData["headers"].ToString()!);
                                                    if (headers != null)
                                                    {
                                                        request.Headers = headers.ToDictionary(kvp => kvp.Key, kvp => kvp.Value?.ToString() ?? "");
                                                    }
                                                }
                                            }
                                        }
                                        
                                        // Only add if we have meaningful data
                                        if (!string.IsNullOrEmpty(request.Url))
                                        {
                                            _networkRequests.Add(request);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Error parsing performance log: {ex.Message}");
                    }
                }
                
                // Method 2: JavaScript-based network monitoring
                try
                {
                    var networkData = await ExecuteJavaScriptAndReturnAsync(@"
                        var networkEntries = [];
                        if (window.performance && window.performance.getEntriesByType) {
                            var entries = window.performance.getEntriesByType('resource');
                            for (var i = 0; i < entries.length; i++) {
                                var entry = entries[i];
                                networkEntries.push({
                                    url: entry.name,
                                    method: 'GET', // Performance API doesn't provide method
                                    statusCode: entry.responseStatus || 0,
                                    timestamp: entry.startTime,
                                    duration: entry.duration,
                                    size: entry.transferSize || 0
                                });
                            }
                        }
                        return JSON.stringify(networkEntries);
                    ");
                    
                    if (networkData != null && networkData.ToString() != "null" && networkData.ToString() != "[]")
                    {
                        var networkJson = networkData.ToString();
                        if (!string.IsNullOrEmpty(networkJson) && networkJson != "null" && networkJson != "[]")
                        {
                            var jsNetworkRequests = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(networkJson);
                            if (jsNetworkRequests != null)
                            {
                                foreach (var jsRequest in jsNetworkRequests)
                                {
                                    var url = jsRequest.GetValueOrDefault("url", "").ToString() ?? "";
                                    var method = jsRequest.GetValueOrDefault("method", "GET").ToString() ?? "GET";
                                    var statusCode = Convert.ToInt32(jsRequest.GetValueOrDefault("statusCode", 0));
                                    
                                    // Only add if not already captured and has meaningful data
                                    if (!string.IsNullOrEmpty(url) && !_networkRequests.Any(r => r.Url == url))
                                    {
                                        var request = new NetworkRequest
                                        {
                                            Url = url,
                                            Method = method,
                                            StatusCode = statusCode,
                                            Timestamp = DateTime.Now.Ticks,
                                            Headers = new Dictionary<string, string>()
                                        };
                                        _networkRequests.Add(request);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Error collecting JavaScript network data: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error collecting network requests: {ex.Message}");
            }
        }

        private async Task CollectConsoleLogsAsync()
        {
            try
            {
                var driver = GetDriver();
                var logs = driver.Manage().Logs;
                
                // Method 1: Chrome Browser Logs
                var browserLogs = logs.GetLog(LogType.Browser);
                _logger.LogInformation($"Processing {browserLogs.Count} browser logs...");
                
                foreach (var log in browserLogs)
                {
                    try
                    {
                        // Parse Chrome browser log format
                        var message = log.Message;
                        var level = "info";
                        var source = "Browser";
                        var lineNumber = 0;
                        
                        // Extract log level from Chrome log format
                        if (message.Contains("ERROR"))
                        {
                            level = "error";
                        }
                        else if (message.Contains("WARNING") || message.Contains("WARN"))
                        {
                            level = "warn";
                        }
                        else if (message.Contains("INFO"))
                        {
                            level = "info";
                        }
                        else if (message.Contains("DEBUG"))
                        {
                            level = "debug";
                        }
                        
                        // Try to extract line number and source from Chrome log format
                        var match = System.Text.RegularExpressions.Regex.Match(message, @"at ([^:]+):(\d+):(\d+)");
                        if (match.Success)
                        {
                            source = match.Groups[1].Value;
                            lineNumber = int.Parse(match.Groups[2].Value);
                        }

                        // Add to console logs
                        var consoleLog = new ConsoleLog
                        {
                            Message = message,
                            Level = level,
                            Source = source,
                            LineNumber = lineNumber,
                            Timestamp = log.Timestamp.Ticks
                        };
                        _consoleLogs.Add(consoleLog);

                        // Also add to console errors if it's an error
                        if (level == "error")
                        {
                            var error = new ConsoleError
                            {
                                Message = message,
                                Source = source,
                                LineNumber = lineNumber,
                                Timestamp = log.Timestamp.Ticks
                            };
                            _consoleErrors.Add(error);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Error processing browser log: {ex.Message}");
                    }
                }
                
                // Method 2: JavaScript-based console log capture
                try
                {
                    var consoleLogs = await ExecuteJavaScriptAndReturnAsync(@"
                        var logs = [];
                        if (window.storedConsoleLogs && Array.isArray(window.storedConsoleLogs)) {
                            logs = window.storedConsoleLogs.slice(); // Create a copy
                            window.storedConsoleLogs = []; // Clear the stored logs
                        }
                        return JSON.stringify(logs);
                    ");
                    
                    if (consoleLogs != null && consoleLogs.ToString() != "null" && consoleLogs.ToString() != "[]")
                    {
                        var logsJson = consoleLogs.ToString();
                        if (!string.IsNullOrEmpty(logsJson) && logsJson != "null" && logsJson != "[]")
                        {
                            var jsLogs = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(logsJson);
                            if (jsLogs != null)
                            {
                                foreach (var jsLog in jsLogs)
                                {
                                    var message = jsLog.GetValueOrDefault("message", "").ToString() ?? "";
                                    var level = jsLog.GetValueOrDefault("level", "info").ToString() ?? "info";
                                    var source = jsLog.GetValueOrDefault("source", "JavaScript").ToString() ?? "JavaScript";
                                    var lineNumber = Convert.ToInt32(jsLog.GetValueOrDefault("lineNumber", 0));
                                    var timestamp = Convert.ToInt64(jsLog.GetValueOrDefault("timestamp", DateTime.Now.Ticks));
                                    
                                    // Add to console logs
                                    var consoleLog = new ConsoleLog
                                    {
                                        Message = message,
                                        Level = level,
                                        Source = source,
                                        LineNumber = lineNumber,
                                        Timestamp = timestamp
                                    };
                                    _consoleLogs.Add(consoleLog);

                                    // Also add to console errors if it's an error
                                    if (level == "error")
                                    {
                                        var error = new ConsoleError
                                        {
                                            Message = message,
                                            Source = source,
                                            LineNumber = lineNumber,
                                            Timestamp = timestamp
                                        };
                                        _consoleErrors.Add(error);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Error collecting JavaScript console logs: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error collecting console logs: {ex.Message}");
            }
        }

        public List<NetworkRequest> GetNetworkRequests()
        {
            return _networkRequests;
        }

        public List<ConsoleError> GetConsoleErrors()
        {
            return _consoleErrors;
        }

        public List<ConsoleLog> GetConsoleLogs()
        {
            return _consoleLogs;
        }

        public async Task<string> GetRenderedHtmlAsync(int waitMilliseconds = 0)
        {
            if (waitMilliseconds > 0)
            {
                await Task.Delay(waitMilliseconds);
            }
            var driver = GetDriver();
            IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
            var html = js.ExecuteScript("return document.documentElement.outerHTML;");
            return html?.ToString() ?? string.Empty;
        }

        public async Task<(byte[] Bytes, string? ContentType, string? FileName)> DownloadResourceBytesAsync(string url, string? baseUrl = null, int timeoutSeconds = 30)
        {
            // Resolve relative URLs against current page URL or provided baseUrl
            string resolvedUrl = url;
            try
            {
                var uri = new Uri(url, UriKind.RelativeOrAbsolute);
                if (!uri.IsAbsoluteUri)
                {
                    string? origin = baseUrl;
                    if (string.IsNullOrWhiteSpace(origin))
                    {
                        try { origin = GetDriver().Url; } catch { origin = null; }
                    }
                    if (!string.IsNullOrWhiteSpace(origin))
                    {
                        resolvedUrl = new Uri(new Uri(origin), uri).ToString();
                    }
                }
            }
            catch { resolvedUrl = url; }

            using (var http = new HttpClient())
            {
                http.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                using var resp = await http.GetAsync(resolvedUrl);
                resp.EnsureSuccessStatusCode();
                var bytes = await resp.Content.ReadAsByteArrayAsync();
                var contentType = resp.Content.Headers.ContentType?.ToString();
                string? fileName = null;
                if (resp.Content.Headers.ContentDisposition != null)
                {
                    fileName = resp.Content.Headers.ContentDisposition.FileNameStar ?? resp.Content.Headers.ContentDisposition.FileName;
                }
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    try { fileName = Path.GetFileName(new Uri(resolvedUrl).AbsolutePath); } catch { }
                }
                return (bytes, contentType, fileName);
            }
        }

        /// <summary>
        /// Close all browser sessions (cleanup on shutdown)
        /// </summary>
        /// <returns>Number of sessions closed</returns>
        public int CloseAllSessions()
        {
            try
            {
                if (_driver != null)
                {
                    _driver.Quit();
                    _driver.Dispose();
                    _driver = null;
                    _logger.LogInformation("Browser session closed successfully");
                    return 1;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error closing browser session");
            }
            
            return 0;
        }

        private ChromeOptions CreateMinimalChromeOptions()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-dev-shm-usage");
            options.AddArgument("--disable-gpu");
            options.AddArgument("--remote-debugging-port=0");
            options.AddArgument("--disable-extensions");
            options.AddArgument("--disable-plugins");
            options.AddArgument("--disable-images");
            options.AddArgument("--disable-javascript");
            options.AddArgument("--disable-web-security");
            options.AddArgument("--window-size=1920,1080");
            options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.7390.109 Safari/537.36");
            return options;
        }

        private ChromeOptions CreateLegacyChromeOptions()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless");
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-dev-shm-usage");
            options.AddArgument("--disable-gpu");
            options.AddArgument("--disable-extensions");
            options.AddArgument("--disable-plugins");
            options.AddArgument("--disable-images");
            options.AddArgument("--disable-web-security");
            options.AddArgument("--window-size=1920,1080");
            options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.7390.109 Safari/537.36");
            return options;
        }

        private static string? FindChromeExecutable()
        {
            var possiblePaths = new[]
            {
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
                @"C:\Users\" + Environment.UserName + @"\AppData\Local\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files\Google\Chrome Beta\Application\chrome.exe",
                @"C:\Program Files\Google\Chrome Dev\Application\chrome.exe"
            };

            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    return path;
                }
            }

            return null;
        }

        public void Dispose()
        {
            try
            {
                _driver?.Quit();
                _driver?.Dispose();
                _logger.LogInformation("WebDriver disposed");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error during WebDriver disposal: {ex.Message}");
            }
        }
    }
}
