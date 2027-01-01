using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Mascot
{
    /// 大きなデータを1つ取ってくる(声のデータなど)。TTS の JSON の get に、場所、大きさ、sha256 を書く。
    /// 24MBずつ3本で取り、取れた所を書き残すので、切れても、アプリを閉じても、続きから取れる。
    /// 全部取れたら、sha256 が合うことを確かめてから使う
    public class Fetch
    {
        public string url = "", sha256 = ""; public long size;
        [JsonIgnore] public string To;
        /// うまくいかなかったわけ(ふきだしに出す言葉)
        [JsonIgnore] public string Error { get; private set; }
        [JsonIgnore] public bool Checking { get; private set; }
        const int Block = 24 << 20;
        const long Spare = 1L << 30;
        static readonly HttpClient web = Web();
        /// HttpClientHandler の MaxConnectionsPerServer は、Windows版の部品では「未実装」で止まる。同時につなぐ数は ServicePointManager で決める
        static HttpClient Web()
        {
            try { ServicePointManager.DefaultConnectionLimit = Math.Max(6, ServicePointManager.DefaultConnectionLimit); } catch (Exception e) { UnityEngine.Debug.Log("[mascot] ダウンロード 同時の数 " + e.GetType().Name); }
            return new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = Timeout.InfiniteTimeSpan };
        }
        Task task; CancellationTokenSource stop; byte[] got; readonly object gate = new object();
        string Part => To + "." + sha256.Substring(0, 8) + ".part";
        string Marks => Part + ".done";
        /// 取っている子がいる印。中身はその子のプロセス番号で、数秒おきに触る
        string Who => Part + ".who";
        int Blocks => (int)((size + Block - 1) / Block);
        long Length(int i) => Math.Min(Block, size - (long)i * Block);

        [JsonIgnore] public bool Have => File.Exists(To);
        /// 自分が取っているか
        [JsonIgnore] public bool Mine => task != null && !task.IsCompleted;
        /// だれかが取っているか
        [JsonIgnore] public bool Busy => Mine || Taken;
        bool Taken
        {
            get
            {
                try
                {
                    if (!File.Exists(Who) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(Who)).TotalSeconds > 20) return false;
                    using (var q = System.Diagnostics.Process.GetProcessById(int.Parse(File.ReadAllText(Who)))) return !q.HasExited;
                }
                // その番号のものは、もういない
                catch (ArgumentException) { return false; }
                catch (Exception) { return true; }
            }
        }
        [JsonIgnore] public string Size => $"{size / 1e9:0.0}GB";
        /// Windows では、読んでいる間に書けないと止まるので、書く側も読む側も、たがいを通す
        byte[] Marked() { using (var f = new FileStream(Marks, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var m = new MemoryStream()) { f.CopyTo(m); return m.ToArray(); } }
        [JsonIgnore] public int Percent { get { try { if (Mine && got is byte[] g) return g.Count(b => b == 1) * 100 / Blocks; return File.Exists(Part) && File.Exists(Marks) ? Marked().Count(b => b == 1) * 100 / Blocks : 0; } catch (IOException) { return 0; } } }

        long came;
        /// 画面に出す進みぐあい。区切り(24MB)の途中でも動くように、自分が取っているときは届いた分をそのまま数える
        [JsonIgnore] public string Far => Mine && !Checking ? $"{Interlocked.Read(ref came) / 1e6:0}MB / {size / 1e6:0}MB" : Percent + "%";

        public void Start()
        {
            if (Busy) return;
            Error = null; var s = stop = new CancellationTokenSource();
            task = Task.Run(() =>
            {
                try { Run(s.Token); }
                catch (OperationCanceledException) { }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning("[mascot] ダウンロード " + e.GetBaseException());
                    Error = e is Trouble ? e.Message : "ダウンロードの途中で止まっちゃった。もう一度選ぶと、続きからダウンロードするよ。";
                }
                finally { Checking = false; try { File.Delete(Who); } catch (IOException) { } }
            });
        }
        public void Stop() => stop?.Cancel();
        /// アプリを閉じるとき。取れた所までは残る
        public void Leave() { if (!Mine) return; Stop(); try { File.Delete(Who); } catch (IOException) { } }
        class Trouble : Exception { public Trouble(string s) : base(s) { } }

        void Run(CancellationToken off)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(To)); using (var me = System.Diagnostics.Process.GetCurrentProcess()) File.WriteAllText(Who, me.Id.ToString());
            got = File.Exists(Part) && File.Exists(Marks) ? Marked() : null;
            if (got == null || got.Length != Blocks) got = new byte[Blocks];
            var left = Enumerable.Range(0, Blocks).Where(i => got[i] != 1).Sum(Length);
            Interlocked.Exchange(ref came, size - left); var free = Free(); UnityEngine.Debug.Log($"[mascot] ダウンロード 残り{left / 1e9:0.00}GB 空き{free / 1e9:0.0}GB");
            if (free >= 0 && free < left + Spare) throw new Trouble($"空きが足りないみたい。あと{(left + Spare - free) / 1e9 + 0.05:0.0}GB空けてから、もう一度選んでね。");
            using (var f = new FileStream(Part, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite)) if (f.Length != size) f.SetLength(size);
            using (var both = CancellationTokenSource.CreateLinkedTokenSource(off))
            using (new Timer(_ => { try { File.SetLastWriteTimeUtc(Who, DateTime.UtcNow); } catch (Exception) { } }, null, 5000, 5000))
            {
                var next = -1;
                void Line()
                {
                    try
                    {
                        for (int i; (i = Interlocked.Increment(ref next)) < Blocks;)
                        {
                            if (got[i] == 1) continue;
                            Bring(i, both.Token);
                            lock (gate) { got[i] = 1; using (var m = new FileStream(Marks, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) m.Write(got, 0, got.Length); }
                        }
                    }
                    catch (Exception) { both.Cancel(); throw; }
                }
                var lines = Enumerable.Range(0, 3).Select(_ => Task.Factory.StartNew(Line, TaskCreationOptions.LongRunning)).ToArray();
                try { Task.WaitAll(lines); }
                catch (AggregateException e)
                {
                    off.ThrowIfCancellationRequested();
                    throw e.Flatten().InnerExceptions.FirstOrDefault(x => !(x is OperationCanceledException)) ?? e;
                }
                Checking = true; string sum;
                using (var sha = SHA256.Create()) using (var f = new FileStream(Part, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)) 
                {
                    var b = new byte[1 << 20]; int n;
                    while ((n = f.Read(b, 0, b.Length)) > 0) { off.ThrowIfCancellationRequested(); sha.TransformBlock(b, 0, n, null, 0); }
                    sha.TransformFinalBlock(b, 0, 0); sum = BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
                }
                File.Delete(Marks);
                if (sum != sha256) { File.Delete(Part); throw new Trouble("ダウンロードしたデータがこわれていたから、捨てたよ。もう一度選んでね。"); }
                File.Move(Part, To); UnityEngine.Debug.Log("[mascot] ダウンロードできた");
            }
        }
        /// 1つの区切りを取る。切れたら、少し待ってその続きから。8回続けて1文字も来なければあきらめる
        void Bring(int i, CancellationToken off)
        {
            long at = 0, start = (long)i * Block, len = Length(i); var b = new byte[1 << 16];
            using (var f = new FileStream(Part, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            {
                f.Position = start;
                for (var miss = 0; at < len;)
                {
                    off.ThrowIfCancellationRequested(); var was = at; HttpResponseMessage r = null;
                    using (var quiet = CancellationTokenSource.CreateLinkedTokenSource(off))
                    try
                    {
                        quiet.CancelAfter(20000);
                        var ask = new HttpRequestMessage(HttpMethod.Get, url); ask.Headers.Range = new RangeHeaderValue(start + at, start + len - 1);
                        r = web.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, quiet.Token).GetAwaiter().GetResult();
                        if (r.StatusCode == HttpStatusCode.NotFound || r.StatusCode == HttpStatusCode.Gone) throw new Trouble("配っている所に、データが見つからなかったよ。");
                        if (r.StatusCode != HttpStatusCode.PartialContent || r.Content.Headers.ContentRange?.From != start + at) throw new IOException("返事が違う " + (int)r.StatusCode);
                        // 黙ったまま20秒たったら、つなぎ直す
                        using (quiet.Token.Register(r.Dispose))
                        using (var s = r.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                            while (at < len)
                            {
                                var n = s.ReadAsync(b, 0, (int)Math.Min(b.Length, len - at), quiet.Token).GetAwaiter().GetResult();
                                if (n <= 0) break;
                                f.Write(b, 0, n); at += n; Interlocked.Add(ref came, n); quiet.CancelAfter(20000);
                            }
                    }
                    catch (Trouble) { throw; }
                    // 書けない(空きがなくなったなど)のは、つなぎ直しても直らない
                    catch (Exception e) when (f.Position != start + at) { throw new IOException("書けない", e); }
                    catch (Exception e) { off.ThrowIfCancellationRequested(); UnityEngine.Debug.Log($"[mascot] ダウンロード つなぎ直す {i} {e.GetType().Name} {e.Message}"); }
                    finally { r?.Dispose(); }
                    if (at >= len) break;
                    miss = at > was ? 0 : miss + 1; if (miss >= 8) throw new Trouble("ネットにつながらないみたい。もう一度選ぶと、続きからダウンロードするよ。");
                    off.WaitHandle.WaitOne(Math.Min(8000, 500 << miss));
                }
                f.Flush(true);
            }
        }
        /// 置き場所の空き。分からなければ -1
        long Free()
        {
            try
            {
                var full = Path.GetFullPath(To);
                return DriveInfo.GetDrives().Where(d => full.StartsWith(d.RootDirectory.FullName)).OrderByDescending(d => d.RootDirectory.FullName.Length).First().AvailableFreeSpace;
            }
            catch (Exception e) { UnityEngine.Debug.Log("[mascot] 空きが分からない " + e.Message); return -1; }
        }
    }
}
