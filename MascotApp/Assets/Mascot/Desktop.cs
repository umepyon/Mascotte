using System.Collections.Generic;
using UnityEngine;

namespace Mascot
{
    /// ほかのアプリのウィンドウ。座標はどれも、主画面の左下が原点で上が正
    public struct Ledge
    {
        public uint id;
        public Rect frame;
        public bool finder;         // ファインダーの窓か
    }

    /// OSごとに違うところ。Windows版は、これをもう一つ作れば足りる
    public interface IDesktop
    {
        /// メニューバーやDockを除いた、使える範囲(画面ごと)
        List<Rect> Areas();
        /// 画面そのものの範囲。並びは Areas と同じ
        List<Rect> Screens();
        /// 手前から順のウィンドウ
        List<Ledge> Windows();
        /// そのウィンドウが見えていれば、今の位置
        bool Find(uint id, out Rect frame);
        Vector2 Cursor { get; }
        bool LeftButton { get; }
        bool RightButton { get; }
        /// 前に見たときから、上下にどれだけスライドしたか(ポイント。上が正)
        float Scroll { get; }
        /// カーソルがキャラクターやメニューの上にあるか
        bool OverBody { get; }
        void Place(Rect window);
    }

    /// 画面に出さずに動きを確かめるための、作り物のデスクトップ
    public class FakeDesktop : IDesktop
    {
        public Rect area = new Rect(0, 60, 1440, 840);
        public List<Ledge> ledges = new List<Ledge>();
        public Vector2 cursor;
        public bool left, right;
        public Rect window;
        public List<Rect> Areas() => new List<Rect> { area };
        public List<Rect> Screens() => new List<Rect> { area };
        public List<Ledge> Windows() => ledges;
        public bool Find(uint id, out Rect frame)
        {
            foreach (var l in ledges) if (l.id == id) { frame = l.frame; return true; }
            frame = default; return false;
        }
        public Vector2 Cursor => cursor;
        public bool LeftButton => left;
        public bool RightButton => right;
        public float scroll;
        public float Scroll => scroll;
        public bool OverBody => true;
        public void Place(Rect w) => window = w;
    }
}
