using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HalfWidthGuard;

internal static class Program
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x100;
    private const int WM_KEYUP = 0x101;
    private const int WM_SYSKEYDOWN = 0x104;
    private const int WM_SYSKEYUP = 0x105;

    private delegate nint HookProc(int code, nint wParam, nint lParam);

    // 必須保留參考，否則 delegate 被 GC 回收後掛鉤會失效
    private static readonly HookProc Proc = OnKey;
    private static bool _enabled = true;
    private static bool _swallowedDown;

    [STAThread]
    private static void Main()
    {
        SelfCheck();

        using var mutex = new Mutex(true, "HalfWidthGuard.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            return;
        }

        ApplicationConfiguration.Initialize();

        nint hook = SetWindowsHookEx(WH_KEYBOARD_LL, Proc, GetModuleHandle(null), 0);
        if (hook == 0)
        {
            MessageBox.Show($"無法安裝鍵盤掛鉤（錯誤碼 {Marshal.GetLastWin32Error()}）。", "半形守護",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var menu = new ContextMenuStrip();
        var toggle = new ToolStripMenuItem("開啟防護") { Checked = true, CheckOnClick = true };
        menu.Items.Add(toggle);
        menu.Items.Add("快捷鍵說明", null, (_, _) => MessageBox.Show(
            "開啟防護時：\n" +
            "・Shift + Space（全形／半形切換）會被攔截，所有程式都收不到。\n" +
            "・搭配 Ctrl、Alt 或 Win 的組合鍵不受影響。\n\n" +
            "需要使用 Shift + Space 時，請先取消勾選「開啟防護」。",
            "快捷鍵說明", MessageBoxButtons.OK, MessageBoxIcon.Information));
        menu.Items.Add("結束", null, (_, _) => Application.Exit());

        using var tray = new NotifyIcon
        {
            Icon = SystemIcons.Shield,
            Text = "半形守護",
            ContextMenuStrip = menu,
            Visible = true,
        };
        toggle.CheckedChanged += (_, _) =>
        {
            _enabled = toggle.Checked;
            tray.Text = _enabled ? "半形守護" : "半形守護（已暫停）";
        };

        Application.Run();
        UnhookWindowsHookEx(hook);
    }

    // 只攔單純的 Shift+Space，保留 Ctrl／Alt／Win 組合鍵
    private static bool ShouldBlock(Keys key, bool shift, bool ctrl, bool alt, bool win)
    {
        return key == Keys.Space && shift && !ctrl && !alt && !win;
    }

    private static nint OnKey(int code, nint wParam, nint lParam)
    {
        // KBDLLHOOKSTRUCT 的第一個欄位是 vkCode
        if (code >= 0 && (Keys)Marshal.ReadInt32(lParam) == Keys.Space)
        {
            int message = (int)wParam;
            // 已攔截的按鍵尚未放開時，連發的按下也一併攔截（即使 Shift 已先放開）
            if (message is WM_KEYDOWN or WM_SYSKEYDOWN
                && (_swallowedDown
                    || _enabled
                    && ShouldBlock(Keys.Space, IsDown(Keys.ShiftKey), IsDown(Keys.ControlKey), IsDown(Keys.Menu),
                        IsDown(Keys.LWin) || IsDown(Keys.RWin))))
            {
                _swallowedDown = true;
                return 1;
            }

            // 按下已被攔截時，放開也一併攔截（即使 Shift 已先放開）
            if (message is WM_KEYUP or WM_SYSKEYUP && _swallowedDown)
            {
                _swallowedDown = false;
                return 1;
            }
        }

        return CallNextHookEx(0, code, wParam, lParam);
    }

    private static bool IsDown(Keys key)
    {
        return GetAsyncKeyState((int)key) < 0;
    }

    [Conditional("DEBUG")]
    private static void SelfCheck()
    {
        Debug.Assert(ShouldBlock(Keys.Space, true, false, false, false));
        Debug.Assert(!ShouldBlock(Keys.Space, false, false, false, false));
        Debug.Assert(!ShouldBlock(Keys.Space, true, true, false, false));
        Debug.Assert(!ShouldBlock(Keys.Space, true, false, true, false));
        Debug.Assert(!ShouldBlock(Keys.Space, true, false, false, true));
        Debug.Assert(!ShouldBlock(Keys.A, true, false, false, false));
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, HookProc proc, nint module, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? moduleName);
}
