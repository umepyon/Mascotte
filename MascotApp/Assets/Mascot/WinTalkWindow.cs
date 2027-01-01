#if UNITY_STANDALONE_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Mascot
{
    /// 話しかける入力欄と、返事のふきだし(Windows版)。日本語入力をきちんと使えるように、Windowsの部品で作る。
    /// 窓は専用の流れ(スレッド)で動かすので、体の動きと互いに待たせない。
    /// 声は、Windows 11 についている音声入力(Win+H)に、この欄へ書いてもらう
    public class WinTalkWindow : ITalkWindow
    {
        delegate IntPtr Proc(IntPtr w, uint m, IntPtr a, IntPtr b);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WNDCLASSEX { public int size; public uint style; public IntPtr proc; public int clsExtra, wndExtra; public IntPtr instance, icon, cursor, back; public string menu, name; public IntPtr small; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr w; public uint m; public IntPtr a, b; public uint time; public Win.POINT at; }
        [StructLayout(LayoutKind.Sequential)] struct PAINT { public IntPtr dc; public int erase; public Win.RECT r; public int restore, update; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rest; }
        const string U = "user32", G = "gdi32";
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string n);
        [DllImport(U, CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassExW(ref WNDCLASSEX c);
        [DllImport(U, CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowExW(int ex, string cls, string text, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport(U)] static extern IntPtr DefWindowProcW(IntPtr w, uint m, IntPtr a, IntPtr b);
        [DllImport(U)] static extern IntPtr CallWindowProcW(IntPtr f, IntPtr w, uint m, IntPtr a, IntPtr b);
        [DllImport(U, EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr w, int i, IntPtr v);
        [DllImport(U)] static extern int GetMessageW(out MSG m, IntPtr w, uint a, uint b);
        [DllImport(U)] static extern bool TranslateMessage(ref MSG m);
        [DllImport(U)] static extern IntPtr DispatchMessageW(ref MSG m);
        [DllImport(U)] static extern bool PostMessageW(IntPtr w, uint m, IntPtr a, IntPtr b);
        [DllImport(U)] static extern IntPtr SendMessageW(IntPtr w, uint m, IntPtr a, IntPtr b);
        [DllImport(U)] static extern bool ShowWindow(IntPtr w, int how);
        [DllImport(U)] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport(U)] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport(U)] static extern IntPtr GetForegroundWindow();
        [DllImport(U)] static extern IntPtr SetFocus(IntPtr w);
        [DllImport(U)] static extern bool InvalidateRect(IntPtr w, IntPtr r, bool erase);
        [DllImport(U)] static extern IntPtr BeginPaint(IntPtr w, out PAINT p);
        [DllImport(U)] static extern bool EndPaint(IntPtr w, ref PAINT p);
        [DllImport(U)] static extern IntPtr GetDC(IntPtr w);
        [DllImport(U)] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport(U)] static extern bool GetWindowRect(IntPtr w, out Win.RECT r);
        [DllImport(U)] static extern bool GetClientRect(IntPtr w, out Win.RECT r);
        [DllImport(U)] static extern int SetWindowRgn(IntPtr w, IntPtr rgn, bool redraw);
        [DllImport(U)] static extern bool SetLayeredWindowAttributes(IntPtr w, uint key, byte alpha, uint flags);
        [DllImport(U)] static extern IntPtr LoadCursorW(IntPtr inst, IntPtr name);
        [DllImport(U)] static extern short GetKeyState(int k);
        [DllImport(U)] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        [DllImport(U)] static extern UIntPtr SetTimer(IntPtr w, UIntPtr id, uint ms, IntPtr f);
        [DllImport(U)] static extern bool KillTimer(IntPtr w, UIntPtr id);
        [DllImport(U)] static extern int GetWindowTextLengthW(IntPtr w);
        [DllImport(U, CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr w, StringBuilder s, int max);
        [DllImport(U, CharSet = CharSet.Unicode)] static extern bool SetWindowTextW(IntPtr w, string s);
        [DllImport(U, CharSet = CharSet.Unicode)] static extern int DrawTextW(IntPtr dc, string s, int n, ref Win.RECT r, uint how);
        [DllImport(U)] static extern int FillRect(IntPtr dc, ref Win.RECT r, IntPtr brush);
        [DllImport(G, CharSet = CharSet.Unicode)] static extern IntPtr CreateFontW(int h, int w, int esc, int ori, int weight, uint italic, uint under, uint strike, uint charset, uint outp, uint clip, uint quality, uint pitch, string face);
        [DllImport(G)] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport(G)] static extern bool DeleteDC(IntPtr dc);
        [DllImport(G)] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport(G)] static extern bool DeleteObject(IntPtr o);
        [DllImport(G)] static extern IntPtr CreateSolidBrush(uint c);
        [DllImport(G)] static extern IntPtr CreatePen(int style, int w, uint c);
        [DllImport(G)] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport(G)] static extern bool RoundRect(IntPtr dc, int l, int t, int r, int b, int w, int h);
        [DllImport(G)] static extern uint SetTextColor(IntPtr dc, uint c);
        [DllImport(G)] static extern uint SetBkColor(IntPtr dc, uint c);
        [DllImport(G)] static extern int SetBkMode(IntPtr dc, int m);

        // 色は 0xBBGGRR
        const uint Ink = 0x2B262E, Paper = 0xF7FCFF, Line = 0x544D59, Pale = 0xA8A3A6;
        const uint Wrap = 0x10 | 0x800 | 0x2000, Middle = 0x1 | 0x4 | 0x20 | 0x800;       // 折り返す(日本語は字の間でも)／真ん中に1行
        const int Side = 208;     // 1行のとき、右のボタンのために空ける幅
        const uint DoOpen = 0x8001, DoShut = 0x8002, DoSay = 0x8003, DoType = 0x8004;
        static int D(double v) => (int)Math.Round(v * Win.Scale);

        static WinTalkWindow self; static readonly Proc onAsk = OnAsk, onSay = OnSay, onField = OnField;
        static IntPtr ask, say, field, oldField, font, bold, paper; static bool composing;
        readonly object gate = new object(); readonly Queue<string> sent = new Queue<string>();
        string hint = "", words = "", typed; Vector2 box; volatile bool open; Vector2 askAt, sayAt; bool moved; float placedTall;
        // 試すとき(MASCOT_DEBUG)は、使っている人のキーボードを横取りしない
        static readonly bool quiet = Environment.GetEnvironmentVariable("MASCOT_DEBUG") != null && Environment.GetEnvironmentVariable("MASCOT_KEYS") == null;

        public WinTalkWindow()
        {
            // Windows 10 の Win+H は日本語に対応していない
            var build = System.Text.RegularExpressions.Regex.Match(SystemInfo.operatingSystem, @"\(\d+\.\d+\.(\d+)"); canHear = !build.Success || int.Parse(build.Groups[1].Value) >= 22000;
            self = this; var ready = new ManualResetEventSlim();
            var t = new Thread(() => { try { Make(); } catch (Exception e) { UnityEngine.Debug.LogException(e); } finally { ready.Set(); } while (GetMessageW(out var m, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessageW(ref m); } }) { IsBackground = true, Name = "talk" };
            t.SetApartmentState(ApartmentState.STA); t.Start(); ready.Wait(5000);
            UnityEngine.Debug.Log($"[mascot] 入力欄 {ask != IntPtr.Zero && field != IntPtr.Zero} ふきだし {say != IntPtr.Zero}");
        }
        static IntPtr Class(string name, Proc p, int cursor)
        {
            var inst = GetModuleHandleW(null);
            var c = new WNDCLASSEX { size = Marshal.SizeOf(typeof(WNDCLASSEX)), proc = Marshal.GetFunctionPointerForDelegate(p), instance = inst, cursor = LoadCursorW(IntPtr.Zero, new IntPtr(cursor)), name = name };
            if (RegisterClassExW(ref c) == 0) UnityEngine.Debug.LogWarning("[mascot] 窓の種類を作れない " + Marshal.GetLastWin32Error()); return inst;
        }
        static void Make()
        {
            font = CreateFontW(-D(20), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Yu Gothic UI"); bold = CreateFontW(-D(17), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Yu Gothic UI"); paper = CreateSolidBrush(Paper);
            int w = D(Talk.AskSize.x), h = D(Talk.AskSize.y), top = 0x8 | 0x80, popup = unchecked((int)0x80000000);
            var inst = Class("NuruboMascotAsk", onAsk, 32512);
            ask = CreateWindowExW(top, "NuruboMascotAsk", "", popup | 0x02000000, 0, 0, w, h, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            Round(ask, w, h, 16);
            field = CreateWindowExW(0, "EDIT", "", 0x40000000 | 0x10000000 | 0x4 | 0x40, D(18), (h - D(30)) / 2, w - D(18) - D(Side), D(30), ask, IntPtr.Zero, inst, IntPtr.Zero);
            SendMessageW(field, 0x30, font, new IntPtr(1)); askTall = Talk.AskSize.y; oldField = SetWindowLongPtr(field, -4, Marshal.GetFunctionPointerForDelegate(onField));
            Class("NuruboMascotSay", onSay, 32512);
            // クリックは下の窓へ通し、キーボードも取らない
            say = CreateWindowExW(top | 0x08000000 | 0x80000 | 0x20, "NuruboMascotSay", "", popup, 0, 0, 100, 50, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            SetLayeredWindowAttributes(say, 0, 255, 2);
        }
        static void Round(IntPtr w, int cx, int cy, int r) => SetWindowRgn(w, CreateRoundRectRgn(0, 0, cx + 1, cy + 1, D(r * 2), D(r * 2)), true);
        static void Card(IntPtr dc, int l, int t, int r, int b, int radius, uint line, int thick)
        {
            var pen = CreatePen(0, thick, line); var p = SelectObject(dc, pen); var q = SelectObject(dc, paper);
            RoundRect(dc, l, t, r, b, D(radius * 2), D(radius * 2)); SelectObject(dc, p); SelectObject(dc, q); DeleteObject(pen);
        }
        static Win.RECT MicAt() => new Win.RECT { left = D(Talk.AskSize.x - 192), right = D(Talk.AskSize.x - 122), top = D(askTall - 46), bottom = D(askTall - 10) };
        static Win.RECT SendAt() => new Win.RECT { left = D(Talk.AskSize.x - 118), right = D(Talk.AskSize.x - 54), top = D(askTall - 46), bottom = D(askTall - 10) };
        static Win.RECT ShutAt() => new Win.RECT { left = D(Talk.AskSize.x - 46), right = D(Talk.AskSize.x - 10), top = D(askTall - 46), bottom = D(askTall - 10) };
        static bool In(Win.RECT r, int x, int y) => x >= r.left && x < r.right && y >= r.top && y < r.bottom;
        static void Knob(IntPtr dc, Win.RECT r, string s) { Card(dc, r.left, r.top, r.right, r.bottom, 5, 0xC8C4C8, 1); DrawTextW(dc, s, -1, ref r, Middle); }

        static string TextOf(IntPtr w) { var n = GetWindowTextLengthW(w); var s = new StringBuilder(n + 1); GetWindowTextW(w, s, n + 1); return s.ToString(); }
        static void Submit() { if (ear == Ear.On) { StopEar(); return; } var s = TextOf(field).Trim(); if (s == "") return; lock (self.gate) self.sent.Enqueue(s); SetWindowTextW(field, ""); Fit(); }
        static volatile float askTall; static bool tall;
        const int MostLines = 12;
        /// 書いた分だけ、欄を上へ広げる。1行に入る間は今までの形で、入らなくなったら、ボタンを下の段にして幅いっぱいに書く。
        /// 12行を超えたら、欄の中でスクロールする
        static void Fit()
        {
            var s = TextOf(field); int w = D(Talk.AskSize.x), one = w - D(18) - D(Side), wide = w - D(36), h = D(Talk.AskSize.y);
            var dc = CreateCompatibleDC(IntPtr.Zero); var old = SelectObject(dc, font);
            var row = new Win.RECT { right = 9999 }; DrawTextW(dc, "あ", -1, ref row, 0x20 | 0x400 | 0x800);
            var r = new Win.RECT { right = 9999 }; if (s != "") DrawTextW(dc, s, -1, ref r, 0x20 | 0x400 | 0x800); SelectObject(dc, old); DeleteDC(dc);
            var many = r.right > one - D(12) || s.IndexOf('\n') >= 0;
            if (many) { SetWindowPos(field, IntPtr.Zero, D(18), D(14), wide, D(30), 0x4 | 0x10); var lines = Math.Min(MostLines, Math.Max(2, (int)SendMessageW(field, 0xBA, IntPtr.Zero, IntPtr.Zero))); var high = lines * row.bottom + D(4); SetWindowPos(field, IntPtr.Zero, D(18), D(14), wide, high, 0x4 | 0x10); h = D(14) + high + D(8) + D(46); }
            else if (tall) SetWindowPos(field, IntPtr.Zero, D(18), (h - D(30)) / 2, one, D(30), 0x4 | 0x10);
            tall = many; if (h == D(askTall)) { if (many) SendMessageW(field, 0xB7, IntPtr.Zero, IntPtr.Zero); return; }
            GetWindowRect(ask, out var at); askTall = many ? h / Win.Scale : Talk.AskSize.y; h = D(askTall);
            SetWindowPos(ask, IntPtr.Zero, at.left, at.bottom - h, w, h, 0x4 | 0x10); Round(ask, w, h, 16); InvalidateRect(ask, IntPtr.Zero, true); InvalidateRect(field, IntPtr.Zero, true);
            SendMessageW(field, 0xB7, IntPtr.Zero, IntPtr.Zero);       // 書いている所が見えるようにする
        }

        // --- 声で話しかける。聞き取りとマイクは Windows の音声入力(Win+H)がする。こちらは、始める、黙ったら止めて送る、だけ ---
        enum Ear { Off, On, Ending }
        static volatile Ear ear; static int earAt, heardAt, awayAt; static bool canHear = true, heard; static string note;
        static int Since(int t) => unchecked(Environment.TickCount - t);
        static void WinH() { if (quiet) return; keybd_event(0x5B, 0, 1, UIntPtr.Zero); keybd_event(0x48, 0, 0, UIntPtr.Zero); keybd_event(0x48, 0, 2, UIntPtr.Zero); keybd_event(0x5B, 0, 3, UIntPtr.Zero); }
        static void SetEar(Ear e, string n) { ear = e; note = n; InvalidateRect(ask, IntPtr.Zero, true); InvalidateRect(field, IntPtr.Zero, true); }
        static void StartEar()
        {
            if (!canHear) { SetEar(Ear.Off, "声の入力は Windows 11 から"); return; }
            if (!quiet) { SetForegroundWindow(ask); SetFocus(field); }
            earAt = heardAt = awayAt = Environment.TickCount; heard = false; WinH(); SetEar(Ear.On, "聞いているよ。話してね"); SetTimer(ask, new UIntPtr(1), 200, IntPtr.Zero);
        }
        /// 聞くのをやめて、最後の文字が入るのを少し待ってから送る
        static void StopEar()
        {
            // もう一度 Win+H で止まる。長く黙ったあとは、もう自分で止まっているかもしれない(押すと、また始まってしまう)
            if (Since(heardAt) < 6000 && GetForegroundWindow() == ask) WinH();
            earAt = Environment.TickCount; SetEar(Ear.Ending, "ちょっと待ってね…");
        }
        static void DropEar(string why = null) { if (ear == Ear.Off) return; KillTimer(ask, new UIntPtr(1)); SetEar(Ear.Off, why); }
        static void Heard() { if (ear == Ear.On) { heard = true; heardAt = Environment.TickCount; } }
        static void EarTick()
        {
            if (ear == Ear.Ending) { if (Since(earAt) > 700 && (!composing || Since(earAt) > 2500)) { DropEar(TextOf(field).Trim() == "" ? "聞き取れなかったよ" : null); Submit(); } return; }
            if (ear != Ear.On) { KillTimer(ask, new UIntPtr(1)); return; }
            if (quiet || GetForegroundWindow() == ask) awayAt = Environment.TickCount; else if (Since(awayAt) > 1500) { DropEar(); return; }     // ほかの窓へ移った。勝手に送らない
            if (heard && !composing && Since(heardAt) > 2500 && TextOf(field).Trim() != "") StopEar(); else if (!heard && Since(earAt) > 12000) DropEar("聞き取れなかったよ");
        }
        static void Shut() { if (ear == Ear.On && Since(heardAt) < 6000 && GetForegroundWindow() == ask) WinH(); DropEar(); note = null; self.open = false; ShowWindow(ask, 0); }

        [AOT.MonoPInvokeCallback(typeof(Proc))]
        static IntPtr OnAsk(IntPtr w, uint m, IntPtr a, IntPtr b)
        {
            try
            {
                switch (m)
                {
                    case DoOpen: ShowWindow(w, quiet ? 4 : 5); if (!quiet) { SetForegroundWindow(w); SetFocus(field); } InvalidateRect(field, IntPtr.Zero, true); return IntPtr.Zero;
                    case 0x113: EarTick(); return IntPtr.Zero;
                    case DoShut: Shut(); return IntPtr.Zero;
                    case DoType: string t; lock (self.gate) t = self.typed; SetWindowTextW(field, t ?? ""); Fit(); Submit(); return IntPtr.Zero;
                    case 0x111: if (b == field && (a.ToInt64() >> 16 & 0xFFFF) == 0x300) { Heard(); Fit(); } return IntPtr.Zero;     // 書いた文が変わった
                    case 0x10: Shut(); return IntPtr.Zero;                                              // 閉じる
                    case 0x06: if ((a.ToInt64() & 0xFFFF) != 0) SetFocus(field); return IntPtr.Zero;    // 前に来たら、欄にキーボードをつなぐ
                    case 0x202: var x = (short)(b.ToInt64() & 0xFFFF); var y = (short)(b.ToInt64() >> 16 & 0xFFFF); if (In(MicAt(), x, y)) { if (ear == Ear.On) StopEar(); else if (ear == Ear.Off) StartEar(); } else if (In(SendAt(), x, y)) { Submit(); SetFocus(field); } else if (In(ShutAt(), x, y)) Shut(); return IntPtr.Zero;
                    case 0x133: SetTextColor(a, Ink); SetBkColor(a, Paper); return paper;               // 欄の色
                    case 0x14: return new IntPtr(1);
                    case 0x0F:
                        var dc = BeginPaint(w, out var p); GetClientRect(w, out var r); FillRect(dc, ref r, paper); Card(dc, 1, 1, r.right - 1, r.bottom - 1, 16, Line, Math.Max(1, D(2)));
                        SetBkMode(dc, 1); SetTextColor(dc, Ink); var old = SelectObject(dc, bold); Knob(dc, MicAt(), ear == Ear.On ? "止める" : ear == Ear.Ending ? "…" : "話す"); Knob(dc, SendAt(), "送る"); Knob(dc, ShutAt(), "×"); SelectObject(dc, old); EndPaint(w, ref p); return IntPtr.Zero;
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            return DefWindowProcW(w, m, a, b);
        }
        [AOT.MonoPInvokeCallback(typeof(Proc))]
        static IntPtr OnField(IntPtr w, uint m, IntPtr a, IntPtr b)
        {
            try
            {
                // 手で直し始めたら、勝手に送らない。音声入力が送ってくる文字(0xE7)と、始めるときに押した Win+H は、手ではない
                if (m == 0x100 && a.ToInt64() is var k && k != 13 && k != 27 && k != 0xE7 && k != 0x5B && k != 0x5C && !(k >= 0x10 && k <= 0x12) && !(k == 0x48 && Since(earAt) < 1000)) { if (ear == Ear.On) DropEar(); else note = null; }
                // 変換中の Enter と Esc は、日本語入力が受け取るので、ここには来ない
                if (m == 0x100 && a.ToInt64() == 13) { Submit(); return IntPtr.Zero; }
                if (m == 0x100 && a.ToInt64() == 27) { Shut(); return IntPtr.Zero; }
                if (m == 0x100 && a.ToInt64() == 'A' && GetKeyState(17) < 0) { SendMessageW(w, 0xB1, IntPtr.Zero, new IntPtr(-1)); return IntPtr.Zero; }
                if (m == 0x102 && (a.ToInt64() == 13 || a.ToInt64() == 27 || a.ToInt64() == 1)) return IntPtr.Zero;      // 知らせの音を鳴らさない
                if (m == 0x10F) Heard();
                if (m == 0x10D) { composing = true; InvalidateRect(w, IntPtr.Zero, true); } else if (m == 0x10E) { composing = false; InvalidateRect(w, IntPtr.Zero, true); }
                var had = m == 0x102 || m == 0x100 || m == 0x0C ? GetWindowTextLengthW(w) : -1;
                var result = CallWindowProcW(oldField, w, m, a, b);
                // 空のときの薄い字を消す、出す
                if (had >= 0 && had == 0 != (GetWindowTextLengthW(w) == 0)) InvalidateRect(w, IntPtr.Zero, true);
                if (m == 0x0F && !composing && GetWindowTextLengthW(w) == 0)
                {
                    string h; lock (self.gate) h = note ?? self.hint; var dc = GetDC(w); GetClientRect(w, out var r); var old = SelectObject(dc, font); SetBkMode(dc, 1); SetTextColor(dc, Pale); r.left += D(2);
                    DrawTextW(dc, h, -1, ref r, 0x20 | 0x800); SelectObject(dc, old); ReleaseDC(w, dc);
                }
                return result;
            }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            return CallWindowProcW(oldField, w, m, a, b);
        }
        [AOT.MonoPInvokeCallback(typeof(Proc))]
        static IntPtr OnSay(IntPtr w, uint m, IntPtr a, IntPtr b)
        {
            try
            {
                string s; Vector2 z; Vector2 at; lock (self.gate) { s = self.words; z = self.box; at = self.sayAt; }
                int cx = D(z.x), cy = D(z.y);
                switch (m)
                {
                    case DoSay:
                        if (s == "") { ShowWindow(w, 0); return IntPtr.Zero; }
                        SetWindowPos(w, IntPtr.Zero, 0, 0, cx, cy, 0x2 | 0x4 | 0x10); Round(w, cx, cy, 18); InvalidateRect(w, IntPtr.Zero, true); ShowWindow(w, 4); return IntPtr.Zero;
                    case 0x84: return new IntPtr(-1);
                    case 0x14: return new IntPtr(1);
                    case 0x0F:
                        var dc = BeginPaint(w, out var p); GetClientRect(w, out var r); FillRect(dc, ref r, paper); Card(dc, 1, 1, r.right - 1, r.bottom - 1, 18, Line, Math.Max(1, D(2)));
                        SetBkMode(dc, 1); SetTextColor(dc, Ink); var old = SelectObject(dc, font); r = new Win.RECT { left = D(20), top = D(13), right = cx - D(18), bottom = cy - D(10) };
                        DrawTextW(dc, s, -1, ref r, Wrap); SelectObject(dc, old); EndPaint(w, ref p); return IntPtr.Zero;
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            return DefWindowProcW(w, m, a, b);
        }

        public void Open(string h) { lock (gate) hint = h; open = true; PostMessageW(ask, DoOpen, IntPtr.Zero, IntPtr.Zero); }
        public void Close() { open = false; PostMessageW(ask, DoShut, IntPtr.Zero, IntPtr.Zero); }
        public bool IsOpen => open;
        public float AskHeight => askTall;
        public bool HasKeyboard => open && GetForegroundWindow() == ask;
        public bool Hearing => ear != Ear.Off;
        public string Take() { lock (gate) return sent.Count > 0 ? sent.Dequeue() : null; }
        /// 大きさは、出す前にここで測る
        public Vector2 Say(string text)
        {
            text ??= ""; var z = Vector2.zero;
            if (text != "")
            {
                var dc = CreateCompatibleDC(IntPtr.Zero); var old = SelectObject(dc, font); var r = new Win.RECT { right = D(440), bottom = D(640) };
                DrawTextW(dc, text, -1, ref r, Wrap | 0x400); SelectObject(dc, old); DeleteDC(dc);
                z = new Vector2((r.right + D(2)) / Win.Scale + 40, r.bottom / Win.Scale + 26);
            }
            lock (gate) { words = text; box = z; }
            PostMessageW(say, DoSay, IntPtr.Zero, IntPtr.Zero); return z;
        }
        /// 左下が原点のポイントで受け取る
        public void Place(Vector2 a, Vector2 s)
        {
            Vector2 z; lock (gate) z = box; const uint how = 0x1 | 0x10 | 0x4000;      // 大きさはそのまま、前に出さない、相手を待たない
            if (!moved || a != askAt || askTall != placedTall) SetWindowPos(ask, new IntPtr(-1), D(a.x), Win.Top - D(a.y) - D(askTall), 0, 0, how);
            if (z != Vector2.zero) SetWindowPos(say, new IntPtr(-1), D(s.x), Win.Top - D(s.y + z.y), 0, 0, how);
            moved = true; askAt = a; placedTall = askTall; lock (gate) sayAt = s;
        }
        public void Type(string text) { lock (gate) typed = text; PostMessageW(ask, DoType, IntPtr.Zero, IntPtr.Zero); }
        public void Debug(string what) { }
        public void Names(IEnumerable<string> names) { }
    }
}
#endif
