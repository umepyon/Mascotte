using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Mascot
{
    /// 話しかける入力欄と、返事のふきだし。OSごとに違うので、Windows版はこれをもう一つ作る
    public interface ITalkWindow
    {
        void Open(string hint);
        void Close();
        bool IsOpen { get; }
        /// 入力欄の高さ。書いた分だけ高くなる
        float AskHeight { get; }
        bool HasKeyboard { get; }
        /// マイクで聞いているか
        bool Hearing { get; }
        string Take();
        /// 空なら消す。返すのは、ふきだしの大きさ
        Vector2 Say(string text);
        void Place(Vector2 ask, Vector2 say);
        void Type(string text);
        void Debug(string what);
        /// 声で聞き取りやすくする名前
        void Names(IEnumerable<string> names);
    }
#if UNITY_STANDALONE_OSX
    public class MacTalkWindow : ITalkWindow
    {
        const string Lib = "MascotTalk";
        [DllImport(Lib)] static extern void MascotAskOpen(byte[] hint, double w, double h);
        [DllImport(Lib)] static extern int MascotAskIsOpen();
        [DllImport(Lib)] static extern double MascotAskHeight();
        [DllImport(Lib)] static extern void MascotAskClose();
        [DllImport(Lib)] static extern int MascotAskTake(byte[] to, int max);
        [DllImport(Lib)] static extern void MascotAskType(byte[] s);
        [DllImport(Lib)] static extern void MascotAskDebug(byte[] s);
        [DllImport(Lib)] static extern int MascotEarOn();
        [DllImport(Lib)] static extern void MascotEarNames(byte[] s);
        [DllImport(Lib)] static extern void MascotSay(byte[] s, out double w, out double h);
        [DllImport(Lib)] static extern void MascotTalkPlace(double ax, double ay, double sx, double sy);
        static byte[] C(string s) => Encoding.UTF8.GetBytes(s + "\0");
        readonly byte[] buffer = new byte[16384];
        public void Open(string hint) => MascotAskOpen(C(hint), Talk.AskSize.x, Talk.AskSize.y);
        public void Close() => MascotAskClose();
        public bool IsOpen => MascotAskIsOpen() > 0;
        public float AskHeight => (float)MascotAskHeight();
        public bool HasKeyboard => MascotAskIsOpen() == 2;
        public bool Hearing => MascotEarOn() == 1;
        public string Take() { var n = MascotAskTake(buffer, buffer.Length); return n > 0 ? Encoding.UTF8.GetString(buffer, 0, n) : null; }
        public Vector2 Say(string text) { MascotSay(C(text), out var w, out var h); return new Vector2((float)w, (float)h); }
        public void Place(Vector2 a, Vector2 s) => MascotTalkPlace(a.x, a.y, s.x, s.y);
        public void Type(string text) => MascotAskType(C(text));
        public void Debug(string what) => MascotAskDebug(C(what));
        public void Names(IEnumerable<string> names) => MascotEarNames(C(string.Join("\n", names)));
    }
#endif
    /// 画面に出さずに試すとき用
    public class NoTalkWindow : ITalkWindow
    {
        string typed; bool open;
        public void Open(string hint) => open = true;
        public void Close() => open = false;
        public bool IsOpen => open;
        public float AskHeight => Talk.AskSize.y;
        public bool HasKeyboard => false;
        public bool Hearing => false;
        public string Take() { var t = typed; typed = null; return t; }
        public Vector2 Say(string text) => new Vector2(200, 50);
        public void Place(Vector2 a, Vector2 s) { }
        public void Type(string text) => typed = text;
        public void Debug(string what) { }
        public void Names(IEnumerable<string> names) { }
    }
}
