#if UNITY_STANDALONE_OSX
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Kirurobo;
using UnityEngine;

namespace Mascot
{
    /// Mac版。ほかのウィンドウは位置と大きさ、ファインダーのものかどうかだけを見る(名前や中身は読まない)
    public class MacDesktop : IDesktop
    {
        [StructLayout(LayoutKind.Sequential)] struct CGRect { public double x, y, w, h; }

        const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        const string ObjC = "/usr/lib/libobjc.A.dylib";
        [DllImport(CG)] static extern IntPtr CGWindowListCopyWindowInfo(uint option, uint relativeTo);
        [DllImport(CG)] static extern byte CGRectMakeWithDictionaryRepresentation(IntPtr dict, out CGRect rect);
        [DllImport(CF)] static extern long CFArrayGetCount(IntPtr a);
        [DllImport(CF)] static extern IntPtr CFArrayGetValueAtIndex(IntPtr a, long i);
        [DllImport(CF)] static extern IntPtr CFDictionaryGetValue(IntPtr d, IntPtr key);
        [DllImport(CF)] static extern byte CFNumberGetValue(IntPtr n, long type, out double v);
        [DllImport(CF)] static extern IntPtr CFStringCreateWithCString(IntPtr alloc, string s, uint encoding);
        [DllImport(CF)] static extern void CFRelease(IntPtr p);
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr o, IntPtr sel);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr SendAt(IntPtr o, IntPtr sel, ulong i);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern CGRect SendRect(IntPtr o, IntPtr sel);      // Appleシリコン用

        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr SendObj(IntPtr o, IntPtr sel, IntPtr a);
        /// ファインダーのプロセス番号。再起動すると変わるので、ときどき見直す
        int finderPid; float finderAt = -99;
        int FinderPid()
        {
            if (Time.realtimeSinceStartup - finderAt < 20) return finderPid;
            finderAt = Time.realtimeSinceStartup;
            var a = SendObj(objc_getClass("NSRunningApplication"), sel_registerName("runningApplicationsWithBundleIdentifier:"), finderId);
            finderPid = a != IntPtr.Zero && Send(a, count).ToInt64() > 0 ? (int)Send(SendAt(a, objectAt, 0), sel_registerName("processIdentifier")).ToInt64() : 0;
            return finderPid;
        }
        readonly IntPtr finderId = Key("com.apple.finder");
        static IntPtr Key(string s) => CFStringCreateWithCString(IntPtr.Zero, s, 0x08000100);
        readonly IntPtr number = Key("kCGWindowNumber"), layer = Key("kCGWindowLayer"), pid = Key("kCGWindowOwnerPID"),
            alpha = Key("kCGWindowAlpha"), bounds = Key("kCGWindowBounds");
        readonly IntPtr nsScreen = objc_getClass("NSScreen"), screens = sel_registerName("screens"), count = sel_registerName("count"),
            objectAt = sel_registerName("objectAtIndex:"), frame = sel_registerName("frame"), visible = sel_registerName("visibleFrame");
        readonly int me = System.Diagnostics.Process.GetCurrentProcess().Id;
        readonly UniWindowController win;

        public MacDesktop(UniWindowController w) { win = w; }

        static double Num(IntPtr d, IntPtr key, double none)
        {
            var n = CFDictionaryGetValue(d, key);
            return n != IntPtr.Zero && CFNumberGetValue(n, 13, out var v) != 0 ? v : none;
        }
        double top;             // 主画面の高さ。上下の向きを直すのに使う

        public List<Rect> Areas() => Each(visible);
        public List<Rect> Screens() => Each(frame);
        List<Rect> Each(IntPtr what)
        {
            var list = new List<Rect>();
            var all = Send(nsScreen, screens);
            var n = (ulong)Send(all, count).ToInt64();
            for (ulong i = 0; i < n; i++)
            {
                var s = SendAt(all, objectAt, i);
                if (i == 0) top = SendRect(s, frame).h;
                var r = SendRect(s, what);
                list.Add(new Rect((float)r.x, (float)r.y, (float)r.w, (float)r.h));
            }
            return list;
        }

        bool Read(IntPtr d, out Ledge l)
        {
            l = default;
            if (Num(d, layer, -1) != 0 || (int)Num(d, pid, 0) == me || Num(d, alpha, 1) < 0.1) return false;
            var b = CFDictionaryGetValue(d, bounds);
            if (b == IntPtr.Zero || CGRectMakeWithDictionaryRepresentation(b, out var r) == 0 || r.w < 60 || r.h < 40) return false;
            l.id = (uint)Num(d, number, 0);
            l.finder = (int)Num(d, pid, 0) == FinderPid();
            l.frame = new Rect((float)r.x, (float)(top - r.y - r.h), (float)r.w, (float)r.h);
            return true;
        }

        public List<Ledge> Windows()
        {
            if (top == 0) Areas();
            var list = new List<Ledge>();
            var a = CGWindowListCopyWindowInfo(1 | 16, 0);          // 画面に出ているもの、デスクトップの部品は除く
            if (a == IntPtr.Zero) return list;
            var n = CFArrayGetCount(a);
            for (long i = 0; i < n; i++) if (Read(CFArrayGetValueAtIndex(a, i), out var l)) list.Add(l);
            CFRelease(a);
            return list;
        }

        public bool Find(uint id, out Rect f)
        {
            foreach (var l in Windows()) if (l.id == id) { f = l.frame; return true; }
            f = default; return false;
        }

        public Vector2 Cursor => UniWindowController.GetCursorPosition();
        // 前に見てから今までの間に押して離した、ごく短いクリックも拾う
        public bool LeftButton => Input.GetMouseButtonDown(0) || (UniWindowController.GetMouseButtons() & UniWindowController.MouseButton.Left) != 0;
        public bool RightButton => Input.GetMouseButtonDown(1) || (UniWindowController.GetMouseButtons() & UniWindowController.MouseButton.Right) != 0;
        readonly IntPtr nsApp = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication")), currentEvent = sel_registerName("currentEvent"),
            type = sel_registerName("type"), momentum = sel_registerName("momentumPhase");
        public float Scroll
        {
            get
            {
                var y = Input.mouseScrollDelta.y;
                if (y == 0) return 0;
                // 指を離したあとの惰性では動かさない。22 はスクロールの合図
                var e = Send(nsApp, currentEvent);
                if (e != IntPtr.Zero && Send(e, type).ToInt64() == 22 && Send(e, momentum) != IntPtr.Zero) return 0;
                return y * 10;
            }
        }
        public bool OverBody => !win.isClickThrough && new Rect(win.windowPosition, win.windowSize).Contains(Cursor);

        Rect last;
        public void Place(Rect r)
        {
            // 常に手前に出す設定は、ウィンドウができてからでないと効かない
            if (win.windowSize.x < 1) return;
            if (!win.isTopmost) win.isTopmost = true;
            if (!win.isFreePositioningEnabled) win.isFreePositioningEnabled = true;
            if (r == last && win.windowPosition == r.position) return;
            last = r;
            if ((win.windowSize - r.size).sqrMagnitude > 1) win.windowSize = r.size;
            win.windowPosition = r.position;
        }
    }
}
#endif
