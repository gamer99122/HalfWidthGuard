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
    private const uint WM_IME_CONTROL = 0x283;
    private const int IMC_GETCONVERSIONMODE = 1;
    private const int IMC_SETCONVERSIONMODE = 2;
    private const int IME_CMODE_NATIVE = 1;
    private const int IME_CMODE_FULLSHAPE = 8;
    private const int LANG_JAPANESE = 0x11;
    private const uint SMTO_ABORTIFHUNG = 2;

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

        // Windows 在掛鉤處理逾時時會無聲移除它，所以定時重裝（先裝新的再卸舊的，中間不留空窗）
        using var refresh = new System.Windows.Forms.Timer { Interval = 60_000 };
        refresh.Tick += (_, _) =>
        {
            nint fresh = SetWindowsHookEx(WH_KEYBOARD_LL, Proc, GetModuleHandle(null), 0);
            if (fresh == 0)
            {
                return;
            }

            UnhookWindowsHookEx(hook);
            hook = fresh;
        };
        refresh.Start();

        // 不論全形是怎麼來的（點 IME 圖示、系統管理員視窗等），都定時把前景視窗的輸入法切回半形
        using var restore = new System.Windows.Forms.Timer { Interval = 500 };
        restore.Tick += (_, _) =>
        {
            if (_enabled)
            {
                ForceHalfWidth();
            }
        };
        restore.Start();

        using var menu = new ContextMenuStrip();
        var toggle = new ToolStripMenuItem("開啟防護") { Checked = true, CheckOnClick = true };
        // 版本格式為「1.1.0+完整 commit hash」，只顯示前 7 碼
        string version = Application.ProductVersion;
        int plus = version.IndexOf('+');
        if (plus >= 0 && version.Length > plus + 8)
        {
            version = version[..(plus + 8)];
        }

        menu.Items.Add(new ToolStripMenuItem($"半形守護 v{version}") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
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

    // 只攔單純的 Shift+Space（呼叫端已確認是 Space），保留 Ctrl／Alt／Win 組合鍵
    private static bool ShouldBlock(bool shift, bool ctrl, bool alt, bool win)
    {
        return shift && !ctrl && !alt && !win;
    }

    private static nint OnKey(int code, nint wParam, nint lParam)
    {
        // KBDLLHOOKSTRUCT 的第一個欄位是 vkCode
        if (code >= 0 && (Keys)Marshal.ReadInt32(lParam) == Keys.Space)
        {
            int message = (int)wParam;
            if (Decide(message is WM_KEYDOWN or WM_SYSKEYDOWN, _enabled, IsDown(Keys.ShiftKey),
                    IsDown(Keys.ControlKey), IsDown(Keys.Menu), IsDown(Keys.LWin) || IsDown(Keys.RWin),
                    ref _swallowedDown))
            {
                return 1;
            }
        }

        return CallNextHookEx(0, code, wParam, lParam);
    }

    // Space 事件要不要攔截；swallowed 記錄這次按壓的按下是否已被攔截
    private static bool Decide(bool down, bool enabled, bool shift, bool ctrl, bool alt, bool win, ref bool swallowed)
    {
        if (down)
        {
            // 已攔截的按鍵尚未放開時，連發的按下也一併攔截（即使 Shift 已先放開）
            if (!swallowed && !(enabled && ShouldBlock(shift, ctrl, alt, win)))
            {
                return false;
            }

            swallowed = true;
            return true;
        }

        // 按下已被攔截時，放開也一併攔截（即使 Shift 已先放開）
        if (!swallowed)
        {
            return false;
        }

        swallowed = false;
        return true;
    }

    private static void ForceHalfWidth()
    {
        nint foreground = GetForegroundWindow();
        nint ime = ImmGetDefaultIMEWnd(foreground);
        if (ime == 0)
        {
            return;
        }

        // 逾時（100ms）或對方無回應就放棄，避免卡住 UI 執行緒
        if (SendMessageTimeout(ime, WM_IME_CONTROL, IMC_GETCONVERSIONMODE, 0, SMTO_ABORTIFHUNG, 100, out nint mode) == 0)
        {
            return;
        }

        uint thread = GetWindowThreadProcessId(foreground, out _);
        if (!ShouldForce((int)GetKeyboardLayout(thread) & 0xFFFF, (int)mode))
        {
            return;
        }

        SendMessageTimeout(ime, WM_IME_CONTROL, IMC_SETCONVERSIONMODE, (int)mode & ~IME_CMODE_FULLSHAPE,
            SMTO_ABORTIFHUNG, 100, out _);
    }

    // 日文的ひらがな／カタカナ本身就是「Native + 全形」，清掉全形會讓它切不過去；只處理全角英数與其他語言的全形
    private static bool ShouldForce(int langId, int mode)
    {
        if ((mode & IME_CMODE_FULLSHAPE) == 0)
        {
            return false;
        }

        bool japanese = (langId & 0x3FF) == LANG_JAPANESE;
        return !(japanese && (mode & IME_CMODE_NATIVE) != 0);
    }

    private static bool IsDown(Keys key)
    {
        return GetAsyncKeyState((int)key) < 0;
    }

    [Conditional("DEBUG")]
    private static void SelfCheck()
    {
        Debug.Assert(ShouldBlock(true, false, false, false));
        Debug.Assert(!ShouldBlock(false, false, false, false));
        Debug.Assert(!ShouldBlock(true, true, false, false));
        Debug.Assert(!ShouldBlock(true, false, true, false));
        Debug.Assert(!ShouldBlock(true, false, false, true));

        // Shift+Space 按下 → Shift 先放開 → 空白鍵連發 → 放開：全部攔截；之後正常空白鍵放行
        bool s = false;
        Debug.Assert(Decide(true, true, true, false, false, false, ref s));
        Debug.Assert(Decide(true, true, false, false, false, false, ref s));
        Debug.Assert(Decide(false, true, false, false, false, false, ref s));
        Debug.Assert(!Decide(true, true, false, false, false, false, ref s));
        Debug.Assert(!Decide(false, true, false, false, false, false, ref s));

        // 暫停防護：Shift+Space 與其放開都放行
        s = false;
        Debug.Assert(!Decide(true, false, true, false, false, false, ref s));
        Debug.Assert(!Decide(false, false, true, false, false, false, ref s));

        // 攔截中途暫停：放開仍要攔截，避免留下沒配對的按下
        s = false;
        Debug.Assert(Decide(true, true, true, false, false, false, ref s));
        Debug.Assert(Decide(false, false, false, false, false, false, ref s));

        // 日文（0x0411）ひらがな = Native+全形：放行；全角英数：切回；中文（0x0404）全形：切回；已是半形：不動
        Debug.Assert(!ShouldForce(0x0411, IME_CMODE_NATIVE | IME_CMODE_FULLSHAPE));
        Debug.Assert(ShouldForce(0x0411, IME_CMODE_FULLSHAPE));
        Debug.Assert(ShouldForce(0x0404, IME_CMODE_NATIVE | IME_CMODE_FULLSHAPE));
        Debug.Assert(!ShouldForce(0x0404, IME_CMODE_NATIVE));
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, HookProc proc, nint module, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint threadId);

    [DllImport("imm32.dll")]
    private static extern nint ImmGetDefaultIMEWnd(nint window);

    [DllImport("user32.dll")]
    private static extern nint SendMessageTimeout(nint window, uint msg, nint wParam, nint lParam, uint flags,
        uint timeout, out nint result);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? moduleName);
}
