#if UNITY_STANDALONE_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Kirurobo;
using UnityEngine;

namespace Mascot
{
    /// Windowsの部品のうち、いくつかの所で使うもの
    static class Win
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
        [DllImport("user32")] static extern int GetSystemMetrics(int i);
        [DllImport("user32")] static extern uint GetDpiForSystem();
        /// 主画面の高さ(ドット)。上下の向きを直すのに使う
        public static int Top => GetSystemMetrics(1);
        /// 1ポイントが何ドットか。画面の「拡大縮小」が150%なら1.5。Macと同じ大きさの感覚で扱うために使う
        public static readonly float Scale = Dpi();
        static float Dpi() { try { return Mathf.Max(1, GetDpiForSystem() / 96f); } catch (EntryPointNotFoundException) { return 1; } }
        [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr p, uint code);
        /// 片づけが済んだあとに呼んで、すぐに終わる。入力欄の流れや、AIの返事を待つ流れは Windows の部品の中で止まっているので、
        /// ふつうに終わろうとすると、それが戻るのを待ったまま固まる(試し版3で起きた)
        public static void End() { UnityEngine.Debug.Log("[mascot] 終わる"); TerminateProcess(GetCurrentProcess(), 0); }
        /// 左上が原点のドットから、左下が原点のポイントへ
        public static Rect ToPoints(RECT r) => new Rect(r.left / Scale, (Top - r.bottom) / Scale, (r.right - r.left) / Scale, (r.bottom - r.top) / Scale);
    }

    /// Windows版。ほかのウィンドウは位置と大きさ、エクスプローラーのものかどうかだけを見る(題名や中身は読まない)
    public class WinDesktop : IDesktop
    {
        delegate bool EachWindow(IntPtr w, IntPtr p);
        delegate bool EachMonitor(IntPtr m, IntPtr dc, IntPtr r, IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int size; public Win.RECT monitor, work; public uint flags; }
        [DllImport("user32")] static extern bool EnumWindows(EachWindow f, IntPtr p);
        [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EachMonitor f, IntPtr p);
        [DllImport("user32")] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out Win.RECT r);
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("user32", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr w, int i);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr w, StringBuilder s, int max);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr w, int what, out Win.RECT r, int size);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr w, int what, out int v, int size);

        // Windowsから呼び返される関数。片付けられないように、持っておく
        static readonly EachWindow onWindow = OnWindow; static readonly EachMonitor onMonitor = OnMonitor;
        static List<Ledge> ledges; static List<(Rect all, Rect work, bool main)> monitors; static readonly StringBuilder kind = new StringBuilder(64);
        static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        readonly UniWindowController win;
        public WinDesktop(UniWindowController w) { win = w; Debug.Log($"[mascot] Windows 拡大 {Win.Scale}"); }

        [AOT.MonoPInvokeCallback(typeof(EachMonitor))]
        static bool OnMonitor(IntPtr m, IntPtr dc, IntPtr r, IntPtr p)
        {
            var i = new MONITORINFO { size = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (GetMonitorInfoW(m, ref i)) monitors.Add((Win.ToPoints(i.monitor), Win.ToPoints(i.work), (i.flags & 1) != 0));
            return true;
        }
        /// 主画面を先頭にする
        static List<(Rect all, Rect work, bool main)> Monitors()
        {
            monitors = new List<(Rect, Rect, bool)>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, onMonitor, IntPtr.Zero);
            var i = monitors.FindIndex(m => m.main); if (i > 0) { var m = monitors[i]; monitors.RemoveAt(i); monitors.Insert(0, m); }
            return monitors;
        }
        public List<Rect> Areas() => Monitors().ConvertAll(m => m.work);
        public List<Rect> Screens() => Monitors().ConvertAll(m => m.all);

        [AOT.MonoPInvokeCallback(typeof(EachWindow))]
        static bool OnWindow(IntPtr w, IntPtr p) { if (Read(w, out var l)) ledges.Add(l); return true; }
        static bool Read(IntPtr w, out Ledge l)
        {
            l = default; if (!IsWindowVisible(w) || IsIconic(w)) return false;
            // 常に手前に出るもの(ほかのマスコットなど)、道具の窓、すり抜ける窓には座らない
            if ((GetWindowLong(w, -20) & (0x8 | 0x80 | 0x20)) != 0) return false;
            GetWindowThreadProcessId(w, out var pid); if (pid == me) return false;
            if (DwmGetWindowAttribute(w, 14, out int hidden, 4) == 0 && hidden != 0) return false;       // 別の仮想デスクトップなど、見えていない窓
            kind.Clear(); GetClassNameW(w, kind, kind.Capacity); var k = kind.ToString();
            if (k == "Progman" || k == "WorkerW" || k == "Shell_TrayWnd") return false;
            // 9 は、影を除いた見た目の範囲
            if (DwmGetWindowAttribute(w, 9, out Win.RECT r, 16) != 0 && !GetWindowRect(w, out r)) return false;
            var f = Win.ToPoints(r); if (f.width < 60 || f.height < 40) return false;
            l.id = (uint)w.ToInt64(); l.finder = k == "CabinetWClass"; l.frame = f; return true;
        }
        /// EnumWindows は、手前から順に渡してくれる
        public List<Ledge> Windows() { ledges = new List<Ledge>(); EnumWindows(onWindow, IntPtr.Zero); return ledges; }
        public bool Find(uint id, out Rect f) { var ok = Read(new IntPtr((int)id), out var l); f = l.frame; return ok; }

        public Vector2 Cursor => UniWindowController.GetCursorPosition() / Win.Scale;
        [DllImport("user32")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32")] static extern int GetSystemMetrics(int i);
        /// 押されているか、前に見てから今までの間に押されたか。ごく短いクリックも拾う。左右を入れ替える設定(23)にも合わせる
        static bool Pressed(int button) => GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 3 - button : button) != 0 || Input.GetMouseButtonDown(button - 1);
        public bool LeftButton => Pressed(1);
        public bool RightButton => Pressed(2);
        public float Scroll => Input.mouseScrollDelta.y * 28;      // ホイール1目盛りで約5%
        public bool OverBody => !win.isClickThrough && new Rect(win.windowPosition, win.windowSize).Contains(UniWindowController.GetCursorPosition());

        Rect last;
        public void Place(Rect p)
        {
            if (win.windowSize.x < 1) return;
            if (!win.isTopmost) win.isTopmost = true;
            var r = new Rect(Mathf.Round(p.x * Win.Scale), Mathf.Round(p.y * Win.Scale), Mathf.Round(p.width * Win.Scale), Mathf.Round(p.height * Win.Scale));
            if (r == last && win.windowPosition == r.position) return;
            last = r;
            if ((win.windowSize - r.size).sqrMagnitude > 1) win.windowSize = r.size;
            win.windowPosition = r.position;
        }
    }
}
#endif
