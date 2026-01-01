using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Automation;

namespace BrowserTabsHelper;

/// <summary>
/// 浏览器标签页辅助工具 - 使用 Windows UI Automation
/// </summary>
class Program
{
    // 支持的 Chromium 浏览器进程名
    private static readonly HashSet<string> ChromiumProcessNames = new(
        new[] { "msedge", "chrome", "brave", "vivaldi", "opera", "chromium" },
        StringComparer.OrdinalIgnoreCase);

    // 支持的 Firefox 浏览器进程名
    private static readonly HashSet<string> FirefoxProcessNames = new(
        new[] { "firefox" },
        StringComparer.OrdinalIgnoreCase);

    // 缓存的标签页列表（用于 activate/close 操作）
    private static List<BrowserTab>? _cachedTabs;

    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        var command = args[0].ToLower();

        try
        {
            switch (command)
            {
                case "list":
                    return ListTabs();
                case "debug":
                    return DebugInfo();
                case "activate":
                    if (args.Length < 2 || !int.TryParse(args[1], out var activateIndex))
                    {
                        Console.Error.WriteLine("Error: 需要提供标签页索引");
                        return 1;
                    }
                    return ActivateTab(activateIndex);
                case "close":
                    if (args.Length < 2 || !int.TryParse(args[1], out var closeIndex))
                    {
                        Console.Error.WriteLine("Error: 需要提供标签页索引");
                        return 1;
                    }
                    return CloseTab(closeIndex);
                default:
                    PrintUsage();
                    return 1;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    static void PrintUsage()
    {
        Console.WriteLine("用法:");
        Console.WriteLine("  browser-tabs-helper list              列出所有标签页 (JSON)");
        Console.WriteLine("  browser-tabs-helper activate <index>  激活指定索引的标签页");
        Console.WriteLine("  browser-tabs-helper close <index>     关闭指定索引的标签页");
    }

    static int ListTabs()
    {
        var tabs = GetAllTabs();
        _cachedTabs = tabs;
        
        var tabList = tabs.Select((tab, index) => new TabInfo
        {
            Index = index,
            Title = tab.Title,
            Browser = tab.BrowserName,
            IsMinimized = tab.IsMinimized
        }).ToList();

        var json = JsonSerializer.Serialize(tabList, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });

        Console.WriteLine(json);
        return 0;
    }

    static int DebugInfo()
    {
        Console.WriteLine("=== 调试信息 ===");
        
        // 列出所有浏览器进程
        Console.WriteLine("\n[1] 查找浏览器进程...");
        var processes = Process.GetProcesses();
        var browserProcesses = processes.Where(p => 
            ChromiumProcessNames.Contains(p.ProcessName) || 
            FirefoxProcessNames.Contains(p.ProcessName)).ToList();
        
        Console.WriteLine($"找到 {browserProcesses.Count} 个浏览器进程:");
        foreach (var p in browserProcesses)
        {
            Console.WriteLine($"  - {p.ProcessName} (PID: {p.Id})");
        }
        
        // 列出所有浏览器窗口
        Console.WriteLine("\n[2] 查找浏览器窗口...");
        var browserWindows = GetAllBrowserWindows();
        Console.WriteLine($"找到 {browserWindows.Count} 个浏览器窗口");
        
        // 尝试获取标签页
        Console.WriteLine("\n[3] 尝试获取标签页...");
        foreach (var window in browserWindows)
        {
            try
            {
                var process = Process.GetProcessById(window.processId);
                var mainWindow = AutomationElement.FromHandle(window.hwnd);
                Console.WriteLine($"  窗口: {process.ProcessName} (HWND: {window.hwnd})");
                
                // 查找所有子元素的 ClassName
                var allElements = mainWindow.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                var classNames = new HashSet<string>();
                foreach (AutomationElement elem in allElements)
                {
                    try
                    {
                        var cn = elem.Current.ClassName;
                        if (!string.IsNullOrEmpty(cn))
                            classNames.Add(cn);
                    }
                    catch { }
                }
                Console.WriteLine($"    发现的 ClassName: {string.Join(", ", classNames.Take(20))}");
                
                // 查找 Tab/EdgeTab
                var tabCondition = new OrCondition(
                    new PropertyCondition(AutomationElement.ClassNameProperty, "EdgeTab"),
                    new PropertyCondition(AutomationElement.ClassNameProperty, "Tab")
                );
                var tabs = mainWindow.FindAll(TreeScope.Descendants, tabCondition);
                Console.WriteLine($"    找到 Tab/EdgeTab 元素: {tabs.Count} 个");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  错误: {ex.Message}");
            }
        }
        
        return 0;
    }

    static int ActivateTab(int index)
    {
        var tabs = _cachedTabs ?? GetAllTabs();
        
        if (index < 0 || index >= tabs.Count)
        {
            Console.Error.WriteLine($"Error: 索引 {index} 超出范围 (0-{tabs.Count - 1})");
            return 1;
        }

        var tab = tabs[index];
        ActivateBrowserTab(tab);
        Console.WriteLine("ok");
        return 0;
    }

    static int CloseTab(int index)
    {
        var tabs = _cachedTabs ?? GetAllTabs();
        
        if (index < 0 || index >= tabs.Count)
        {
            Console.Error.WriteLine($"Error: 索引 {index} 超出范围 (0-{tabs.Count - 1})");
            return 1;
        }

        var tab = tabs[index];
        CloseBrowserTab(tab);
        Console.WriteLine("ok");
        return 0;
    }

    #region UI Automation 实现

    /// <summary>
    /// 获取所有浏览器标签页
    /// </summary>
    static List<BrowserTab> GetAllTabs()
    {
        var allTabs = new List<BrowserTab>();

        try
        {
            var browserWindows = GetAllBrowserWindows();

            foreach (var window in browserWindows)
            {
                try
                {
                    var process = Process.GetProcessById(window.processId);
                    var mainWindow = AutomationElement.FromHandle(window.hwnd);
                    if (mainWindow is null) continue;

                    List<BrowserTab> tabs;
                    if (ChromiumProcessNames.Contains(process.ProcessName))
                    {
                        tabs = GetChromiumTabsFromWindow(mainWindow, process, window.hwnd);
                    }
                    else if (FirefoxProcessNames.Contains(process.ProcessName))
                    {
                        tabs = GetFirefoxTabsFromWindow(mainWindow, process);
                    }
                    else
                    {
                        continue;
                    }

                    allTabs.AddRange(tabs);
                }
                catch (Exception)
                {
                    // 进程可能已退出或窗口句柄无效，继续处理下一个
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error getting tabs: {ex}");
        }

        return allTabs;
    }

    /// <summary>
    /// 获取 Chromium 浏览器的标签页
    /// </summary>
    static List<BrowserTab> GetChromiumTabsFromWindow(AutomationElement mainWindow, Process process, IntPtr hwnd)
    {
        var tabs = new List<BrowserTab>();
        try
        {
            // Chrome/Edge 标签页的 ClassName
            var tabCondition = new OrCondition(
                new PropertyCondition(AutomationElement.ClassNameProperty, "EdgeTab"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "Tab")
            );

            var tabElements = mainWindow.FindAll(TreeScope.Descendants, tabCondition);
            int index = 0;

            foreach (AutomationElement tabElement in tabElements)
            {
                var tab = CreateTabFromElement(tabElement, process, index++, hwnd);
                if (tab != null)
                {
                    tabs.Add(tab);
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error getting Chromium tabs: {ex.Message}");
        }

        return tabs;
    }

    /// <summary>
    /// 获取 Firefox 浏览器的标签页
    /// </summary>
    static List<BrowserTab> GetFirefoxTabsFromWindow(AutomationElement mainWindow, Process process)
    {
        var tabs = new List<BrowserTab>();
        try
        {
            var tabElement = mainWindow.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab));

            if (tabElement == null) return tabs;

            var tabItems = tabElement.FindAll(TreeScope.Children,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));

            int index = 0;
            foreach (AutomationElement tabItem in tabItems)
            {
                var tab = CreateTabFromElement(tabItem, process, index++, IntPtr.Zero);
                if (tab != null)
                {
                    tabs.Add(tab);
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error getting Firefox tabs: {ex.Message}");
        }

        return tabs;
    }

    /// <summary>
    /// 从 AutomationElement 创建标签页对象
    /// </summary>
    static BrowserTab? CreateTabFromElement(AutomationElement tabElement, Process process, int index, IntPtr hwnd)
    {
        try
        {
            var name = tabElement.GetCurrentPropertyValue(AutomationElement.NameProperty) as string;
            if (string.IsNullOrEmpty(name) || name == "New Tab" || name.Contains("about:blank"))
                return null;

            return new BrowserTab
            {
                Title = name,
                BrowserName = process.ProcessName,
                IsMinimized = hwnd != IntPtr.Zero && IsWindowMinimized(hwnd),
                AutomationElement = tabElement,
                Hwnd = hwnd
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 获取所有浏览器窗口
    /// </summary>
    static List<(IntPtr hwnd, int processId)> GetAllBrowserWindows()
    {
        var browserWindows = new ConcurrentBag<(IntPtr, int)>();
        var windowHandles = new List<(IntPtr hwnd, uint pid)>();

        NativeMethods.EnumWindows((hwnd, lParam) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            windowHandles.Add((hwnd, pid));
            return true;
        }, IntPtr.Zero);

        Parallel.ForEach(windowHandles, window =>
        {
            try
            {
                var process = Process.GetProcessById((int)window.pid);
                if (ChromiumProcessNames.Contains(process.ProcessName) || 
                    FirefoxProcessNames.Contains(process.ProcessName))
                {
                    int length = NativeMethods.GetWindowTextLength(window.hwnd);
                    if (length > 0)
                    {
                        browserWindows.Add((window.hwnd, (int)window.pid));
                    }
                }
            }
            catch (ArgumentException)
            {
                // 进程可能已退出
            }
        });

        return browserWindows.ToList();
    }

    /// <summary>
    /// 激活标签页
    /// </summary>
    static void ActivateBrowserTab(BrowserTab tab)
    {
        try
        {
            // 恢复最小化窗口
            if (tab.Hwnd != IntPtr.Zero && IsWindowMinimized(tab.Hwnd))
            {
                NativeMethods.ShowWindow(tab.Hwnd, NativeMethods.SW_RESTORE);
            }

            // 激活标签页
            if (tab.AutomationElement.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pattern))
            {
                ((SelectionItemPattern)pattern).Select();
            }
            else if (tab.AutomationElement.TryGetCurrentPattern(InvokePattern.Pattern, out var invokePattern))
            {
                ((InvokePattern)invokePattern).Invoke();
            }

            // 将窗口置于前台
            if (tab.Hwnd != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(tab.Hwnd);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error activating tab: {ex.Message}");
        }
    }

    /// <summary>
    /// 关闭标签页
    /// </summary>
    static void CloseBrowserTab(BrowserTab tab)
    {
        try
        {
            // 先激活标签页
            if (tab.AutomationElement.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pattern))
            {
                ((SelectionItemPattern)pattern).Select();
            }

            // 使用 Ctrl+W 关闭标签页
            System.Threading.Thread.Sleep(100);
            System.Windows.Forms.SendKeys.SendWait("^w");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error closing tab: {ex.Message}");
        }
    }

    /// <summary>
    /// 检查窗口是否最小化
    /// </summary>
    static bool IsWindowMinimized(IntPtr hwnd)
    {
        var placement = new NativeMethods.WINDOWPLACEMENT();
        placement.length = Marshal.SizeOf(typeof(NativeMethods.WINDOWPLACEMENT));
        if (NativeMethods.GetWindowPlacement(hwnd, ref placement))
            return placement.showCmd == NativeMethods.SW_SHOWMINIMIZED;
        return false;
    }

    #endregion
}

/// <summary>
/// 标签页数据
/// </summary>
class BrowserTab
{
    public string Title { get; init; } = "";
    public string BrowserName { get; init; } = "";
    public bool IsMinimized { get; init; }
    public AutomationElement AutomationElement { get; init; } = null!;
    public IntPtr Hwnd { get; init; }
}

/// <summary>
/// JSON 输出用的标签页信息
/// </summary>
record TabInfo
{
    public int Index { get; init; }
    public string Title { get; init; } = "";
    public string Browser { get; init; } = "";
    public bool IsMinimized { get; init; }
}

/// <summary>
/// Windows API 调用
/// </summary>
static class NativeMethods
{
    public const int SW_SHOWMINIMIZED = 2;
    public const int SW_RESTORE = 9;

    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPLACEMENT
    {
        public int length;
        public int flags;
        public int showCmd;
        public System.Drawing.Point ptMinPosition;
        public System.Drawing.Point ptMaxPosition;
        public System.Drawing.Rectangle rcNormalPosition;
    }
}
