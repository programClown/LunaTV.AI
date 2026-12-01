using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;

namespace LunaTV.AI.Interop;

/// <summary>
/// Arc 的标题栏整条在 Win32 层是拖动区（<c>HTCAPTION</c>），放在里面的普通控件收不到指针事件。
/// 这里子类化窗口过程：鼠标落在指定的可交互矩形里时把命中结果改回 <c>HTCLIENT</c>，
/// 消息就会回到 Avalonia 走正常输入流程；其余区域保持系统的拖动 / 双击行为。
/// </summary>
internal static class ClientHitTest
{
    private const uint WmNcHitTest = 0x0084;
    private const int HtClient = 1;
    private const int SubclassId = 0x4c554e;

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfn, IntPtr id, IntPtr data);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref Point32 point);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    private static SubclassProc? _proc;            // 保住委托，别被 GC 回收
    private static TopLevel? _top;
    private static Func<Rect?>? _hotZone;

    /// <param name="hotZone">返回窗口内（逻辑像素）需要交给 Avalonia 的矩形，null 表示没有。</param>
    public static void Attach(TopLevel top, Func<Rect?> hotZone)
    {
        var handle = top.TryGetPlatformHandle();
        if (handle is null || handle.Handle == IntPtr.Zero) return;

        _top = top;
        _hotZone = hotZone;
        _proc ??= OnMessage;
        SetWindowSubclass(handle.Handle, _proc, SubclassId, IntPtr.Zero);
    }

    private static IntPtr OnMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data)
    {
        if (msg == WmNcHitTest && _top is not null)
        {
            if (_hotZone?.Invoke() is { } zone && Contains(hwnd, lParam, zone))
                return HtClient;
        }

        return DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    private static bool Contains(IntPtr hwnd, IntPtr lParam, Rect zone)
    {
        var raw = lParam.ToInt64();
        var screen = new Point32
        {
            X = (short)(raw & 0xFFFF),
            Y = (short)((raw >> 16) & 0xFFFF)
        };

        var origin = new Point32 { X = 0, Y = 0 };
        if (!ClientToScreen(hwnd, ref origin)) return false;

        var scale = _top!.RenderScaling;
        if (scale <= 0) scale = 1;

        return zone.Contains(new Point((screen.X - origin.X) / scale, (screen.Y - origin.Y) / scale));
    }
}
