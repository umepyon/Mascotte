#if UNITY_STANDALONE_OSX
using System;
using System.IO;
using System.Runtime.InteropServices;
using Kirurobo;
using UnityEngine;

namespace Mascot
{
    /// スリープから戻ったあとなどに、絵だけが止まったままになるのを見つける(Mac)。
    /// Unity は、画面の書きかえに合わせて動く別の係(CVDisplayLink)が絵を出している。その係が止まると、声や文字は使えるのに体が固まって見え、右クリックのメニューも出ない。
    /// 自分の窓の絵を少し間をあけて見比べ、ずっと同じなら止まったと考える(立っているだけでも、息やまばたきで必ず変わる)
    public class Awake
    {
        [StructLayout(LayoutKind.Sequential)] struct CGRect { public double x, y, w, h; }
        const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        [DllImport(CG)] static extern uint CGMainDisplayID();
        [DllImport(CG)] static extern uint CGDisplayIsAsleep(uint display);
        [DllImport(CG)] static extern IntPtr CGSessionCopyCurrentDictionary();
        [DllImport(CG)] static extern IntPtr CGWindowListCopyWindowInfo(uint option, uint relativeTo);
        [DllImport(CG)] static extern byte CGRectMakeWithDictionaryRepresentation(IntPtr dict, out CGRect rect);
        [DllImport(CG)] static extern IntPtr CGWindowListCreateImage(CGRect bounds, uint option, uint window, uint image);
        [DllImport(CG)] static extern IntPtr CGImageGetDataProvider(IntPtr image);
        [DllImport(CG)] static extern IntPtr CGDataProviderCopyData(IntPtr provider);
        [DllImport(CF)] static extern long CFArrayGetCount(IntPtr a);
        [DllImport(CF)] static extern IntPtr CFArrayGetValueAtIndex(IntPtr a, long i);
        [DllImport(CF)] static extern IntPtr CFDictionaryGetValue(IntPtr d, IntPtr key);
        [DllImport(CF)] static extern byte CFNumberGetValue(IntPtr n, long type, out long v);
        [DllImport(CF)] static extern byte CFBooleanGetValue(IntPtr b);
        [DllImport(CF)] static extern long CFDataGetLength(IntPtr d);
        [DllImport(CF)] static extern IntPtr CFDataGetBytePtr(IntPtr d);
        [DllImport(CF)] static extern IntPtr CFStringCreateWithCString(IntPtr alloc, string s, uint encoding);
        [DllImport(CF)] static extern void CFRelease(IntPtr p);
        static IntPtr Key(string s) => CFStringCreateWithCString(IntPtr.Zero, s, 0x08000100);
        static readonly IntPtr number = Key("kCGWindowNumber"), pid = Key("kCGWindowOwnerPID"), bounds = Key("kCGWindowBounds"), locked = Key("CGSSessionScreenIsLocked");
        static readonly long me = System.Diagnostics.Process.GetCurrentProcess().Id;

        const float Every = 15, Gap = 0.6f; const int Same = 6;     // ふだん調べる間かく、見比べる間かく、止まったと決めるまでに続けて同じだった回数
        float lookAt, checkAt = 20; bool dark; int same; ulong last; bool blind;
        DateTime wall = DateTime.UtcNow;

        /// 画面が消えているか、ロックされているあいだは、絵が止まっていてもおかしくない
        static bool Dark()
        {
            if (CGDisplayIsAsleep(CGMainDisplayID()) != 0) return true;
            var d = CGSessionCopyCurrentDictionary(); if (d == IntPtr.Zero) return true;
            var l = CFDictionaryGetValue(d, locked); var yes = l != IntPtr.Zero && CFBooleanGetValue(l) != 0; CFRelease(d); return yes;
        }
        static long Num(IntPtr d, IntPtr key) { var n = CFDictionaryGetValue(d, key); return n != IntPtr.Zero && CFNumberGetValue(n, 4, out var v) != 0 ? v : 0; }
        /// 体の窓の番号。ふきだしや入力欄の窓と間違えないように、大きさで見分ける
        static uint Body(UniWindowController win)
        {
            uint found = 0; var a = CGWindowListCopyWindowInfo(0, 0); if (a == IntPtr.Zero) return 0;
            for (long i = 0, n = CFArrayGetCount(a); i < n && found == 0; i++)
            {
                var d = CFArrayGetValueAtIndex(a, i); if (Num(d, pid) != me) continue;
                var b = CFDictionaryGetValue(d, bounds); if (b == IntPtr.Zero || CGRectMakeWithDictionaryRepresentation(b, out var r) == 0) continue;
                if (Math.Abs(r.w - win.windowSize.x) < 2 && Math.Abs(r.h - win.windowSize.y) < 2) found = (uint)Num(d, number);
            }
            CFRelease(a); return found;
        }
        /// 自分の窓の絵を1つの数にしたもの。見られなければ 0。自分の窓だけなので、画面収録の許可はいらない
        static ulong Picture(UniWindowController win)
        {
            var id = Body(win); if (id == 0) return 0;
            var image = CGWindowListCreateImage(new CGRect { x = double.PositiveInfinity, y = double.PositiveInfinity }, 8, id, 1 | 16); if (image == IntPtr.Zero) return 0;
            var data = CGDataProviderCopyData(CGImageGetDataProvider(image)); CFRelease(image); if (data == IntPtr.Zero) return 0;
            ulong h = 14695981039346656037; var any = 0UL; var p = new long[CFDataGetLength(data) / 8]; Marshal.Copy(CFDataGetBytePtr(data), p, 0, p.Length); CFRelease(data);
            foreach (var v in p) { h = (h ^ (ulong)v) * 1099511628211; any |= (ulong)v; }
            return any == 0 ? 0 : h | 1;
        }
        /// 毎フレーム呼ぶ。絵が止まっていたら true
        public bool Stuck(UniWindowController win)
        {
            var now = Time.realtimeSinceStartup; if (now < lookAt) return false;
            lookAt = now + (same > 0 ? Gap : 1);
            var slept = (DateTime.UtcNow - wall).TotalSeconds > 15; wall = DateTime.UtcNow;
            var was = dark; dark = Dark();
            if (dark) { same = 0; last = 0; if (!was) Debug.Log("[mascot] 画面が消えた"); return false; }
            if (was || slept) { Debug.Log($"[mascot] 画面が戻った {DateTime.Now:M/d HH:mm:ss}"); same = 0; last = 0; checkAt = now + 3; woke = true; }
            if (now < checkAt) return false;
            var h = Picture(win);
            if (h == 0) { if (!blind) { blind = true; Debug.LogWarning("[mascot] 自分の絵を見られない"); } same = 0; last = 0; checkAt = now + Every; return false; }
            if (last == 0 || h == last) { last = h; same++; lookAt = now + Gap; return same > Same; }
            if (woke) { woke = false; Debug.Log("[mascot] 絵は動いている"); }
            same = 0; last = 0; checkAt = now + Every; return false;
        }
        bool woke;

        /// 本体ごと固まったときの見張り。画面がついているのに 20 秒動かなければ、次の自分を呼ぶ
        volatile int beat; Vector2 at;
        public void Beat(Vector2 feet) { at = feet; beat++; }
        public void Watch()
        {
            Crew.Ready();
            new System.Threading.Thread(() =>
            {
                for (int seen = 0, still = 0; ; System.Threading.Thread.Sleep(1000))
                {
                    if (seen != beat || Dark()) { seen = beat; still = 0; continue; }
                    if (++still < 20) continue;
                    Debug.LogWarning($"[mascot] 本体が固まったので、出直す {DateTime.Now:M/d HH:mm:ss}"); Crew.Rescue(at); return;
                }
            }) { IsBackground = true }.Start();
        }
    }
}
#endif
