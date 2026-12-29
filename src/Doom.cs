// Plays shareware Doom on a Hantek DSO2000 (needs the console mod). Doom is copied to the scope's temporary memory only; restarting the scope removes it.
// The scope's own program is closed (not changed) while the game runs, because it holds the buttons (so does the dbus-daemon it starts, which inherits them). Restarting the scope at the end brings it back.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.IO.Compression; using System.IO.Ports; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Windows.Forms; using Microsoft.Win32;

class Link : IDisposable {
    public const int W = 800, H = 480, N = W * H * 2; static readonly byte[] Mark = Encoding.ASCII.GetBytes("<!FRAME-END!>\n"); SerialPort p; readonly object wr = new object();
    static string Find() { var live = new HashSet<string>(SerialPort.GetPortNames(), StringComparer.OrdinalIgnoreCase); using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_049F&PID_505E&MI_00")) { if (k != null) foreach (var s in k.GetSubKeyNames()) using (var q = k.OpenSubKey(s + @"\Device Parameters")) { var n = q == null ? null : q.GetValue("PortName") as string; if (n != null && live.Contains(n)) return n; } } throw new IOException("Scope not found. Is it on, with the rear USB cable in?"); }
    string Until(string re, int ms) { var b = new StringBuilder(); var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { b.Append(p.ReadExisting()); if (Regex.IsMatch(b.ToString(), re, RegexOptions.Multiline)) return b.ToString(); Thread.Sleep(5); } return null; }
    void Send(string s) { lock (wr) p.Write(s); }
    int n; public string Run(string cmd, int ms = 15000) { n++; Send("echo S\"\"T" + n + "; " + cmd + "; echo E\"\"N" + n + "\n"); var r = Until("^EN" + n + "\\s", ms); if (r == null) throw new IOException("The scope did not answer: " + cmd.Substring(0, Math.Min(40, cmd.Length))); int a = r.LastIndexOf("ST" + n + "\r"), z = r.LastIndexOf("EN" + n); return a < 0 ? r : r.Substring(a, z - a).Substring(("ST" + n).Length).Trim(); }
    public Link() {
        p = new SerialPort(Find(), 115200) { DtrEnable = true, ReadBufferSize = 1 << 20, WriteBufferSize = 1 << 17, ReadTimeout = 3000, WriteTimeout = 15000, Encoding = Encoding.GetEncoding(28591) };
        try { p.Open(); } catch (UnauthorizedAccessException) { throw new IOException("Please close the live view first."); }
        string r = null; for (int i = 0; i < 6 && r == null; i++) { Send(i == 2 ? new string('\n', 65600) : "\n"); /* the third try also ends a copy that was cut off */ r = Until(@"(login: |[#$] )$", 3000); } if (r == null) throw new IOException("The scope did not answer"); Thread.Sleep(150); r += p.ReadExisting();
        if (Regex.IsMatch(r, "login: $")) { Send("root\n"); if (Until(@"[#$] $", 8000) == null) throw new IOException("Login did not work"); } Run("stty -echo");
    }
    static string Md5(byte[] b) { using (var m = MD5.Create()) return BitConverter.ToString(m.ComputeHash(b)).Replace("-", "").ToLower(); }
    public void Put(string file, string dest, Action<double> progress) {
        var raw = File.ReadAllBytes(file); var want = Md5(raw); if (Run("md5sum < " + dest + " 2>/dev/null").Contains(want)) { progress(1); return; }
        byte[] z; using (var m = new MemoryStream()) { using (var g = new GZipStream(m, CompressionLevel.Optimal)) g.Write(raw, 0, raw.Length); z = m.ToArray(); }
        Run("rm -f " + dest + "; : > " + dest + ".gz"); const int C = 65536;
        for (int at = 0; at < z.Length; at += C) {
            var part = new byte[Math.Min(C, z.Length - at)]; Buffer.BlockCopy(z, at, part, 0, part.Length); bool ok = false;
            for (int t = 0; t < 4 && !ok; t++) {
                Send("stty raw -echo; echo; echo G\"\"O; head -c " + part.Length + " > " + dest + ".p; stty sane -echo; echo D\"\"ONE\n"); if (Until("^GO", 5000) == null) throw new IOException("The scope is not ready to receive"); Thread.Sleep(20);
                lock (wr) p.Write(part, 0, part.Length); if (Until("^DONE", 8000) == null) { lock (wr) p.Write(new byte[C], 0, C); Until("^DONE", 5000); Send("\n"); Until("[#$] $", 2000); continue; }
                ok = Run("md5sum < " + dest + ".p").Contains(Md5(part));
            }
            if (!ok) throw new IOException("Copying to the scope failed"); Run("cat " + dest + ".p >> " + dest + ".gz"); progress((double)(at + part.Length) / z.Length);
        }
        Run("rm -f " + dest + ".p; gunzip -c " + dest + ".gz > " + dest + "; rm -f " + dest + ".gz", 40000); if (!Run("md5sum < " + dest).Contains(want)) throw new IOException("The copy on the scope is not right");
    }
    public string Start() {
        Run("kill -9 $(pidof phoenix dbus-daemon) 2>/dev/null; sleep 1; dd if=/dev/zero of=/dev/fb0 bs=65536 2>/dev/null"); Run("cd /tmp/doom; chmod +x fbdoom; (setsid ./fbdoom -iwad doom.wad -nosound -scaling 2 </dev/null >/tmp/doom/log 2>&1 &); sleep 4");
        Run("mkdir -p k; Z='\\000\\000\\000\\000'; i=1; while [ $i -le 52 ]; do o=$(printf %03o $i); printf \"$Z$Z\\001\\000\\\\$o\\000$Z$Z$Z$Z$Z\" > k/r$i; printf \"$Z$Z\\001\\000\\\\$o\\000\\001\\000\\000\\000$Z$Z$Z$Z\" > k/p$i; i=$((i+1)); done"); // key messages made in advance, because the shell splits one that contains a new line
        var kc = Run("hexdump -v -e '32/1 \"%02x\" \"\\n\"' k/r10 k/p52"); if (!kc.Contains("000000000000000001000a0000000000" + new string('0', 32)) || !kc.Contains("0000000000000000010034000100000000")) throw new IOException("The key messages are not right: " + kc);
        var s = Run("pidof fbdoom || echo NONE"); if (s.Contains("NONE")) { var l = Run("tail -5 /tmp/doom/log"); throw new IOException("Doom did not start: " + l); } return s;
    }
    // From here the cable carries pictures one way and keys the other. Stops by itself 15 s after the PC goes quiet.
    public void Play() {
        Send("stty raw -echo; echo RE\"\"ADY; touch /tmp/doom/view; (while [ -f /tmp/doom/view ]; do dd if=/dev/fb0 bs=65536 2>/dev/null; echo '<!FRAME-'\"END!>\"; sleep 0.15; done) & while read -r -t 15 l; do case \"$l\" in q) break;; h) ;; *) cat /tmp/doom/k/$l > /dev/input/event0;; esac; done; rm -f /tmp/doom/view; wait; stty sane -echo; echo; echo ST\"\"OPPED\n"); if (Until("READY\n", 5000) == null) throw new IOException("The scope did not start sending");
    }
    readonly byte[] acc = new byte[4 * N]; int have;
    public byte[] Frame() {
        while (true) {
            int i = Find(acc, have); if (i >= 0) { byte[] f = null; if (i >= N) { f = new byte[N]; Buffer.BlockCopy(acc, i - N, f, 0, N); } int rest = have - i - Mark.Length; Buffer.BlockCopy(acc, i + Mark.Length, acc, 0, rest); have = rest; seen = 0; if (f != null) return f; continue; }
            if (have > 3 * N) { have = 0; seen = 0; } have += p.Read(acc, have, Math.Min(acc.Length - have, 65536));
        }
    }
    int seen; int Find(byte[] b, int len) { for (int i = Math.Max(0, seen); i + Mark.Length <= len; i++) { if (b[i] != Mark[0]) continue; int k = 1; while (k < Mark.Length && b[i + k] == Mark[k]) k++; if (k == Mark.Length) return i; } seen = Math.Max(0, len - Mark.Length); return -1; }
    // 1 = pressed, 0 = released. Doom's own log prints these two words the wrong way round. Code 25 makes this Doom quit, so it is not used.
    public void Key(int code, bool down) { Send((down ? "p" : "r") + code + "\n"); }
    public void Alive() { Send("h\n"); }
    public bool StopPlay() { Send("q\n"); return Until("STOPPED", 8000) != null; }
    public void Restart() { try { Send("sync; reboot\n"); Thread.Sleep(500); } catch { } }
    public void Dispose() { try { p.Close(); } catch { } }
    public static void Swap(byte[] f) { for (int i = 0; i < f.Length; i += 2) { int v = f[i] | f[i + 1] << 8; v = (v & 0x07E0) | (v >> 11) | ((v & 31) << 11); f[i] = (byte)v; f[i + 1] = (byte)(v >> 8); } }
    public static void Into(Bitmap b, byte[] f) { Swap(f); var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format16bppRgb565); Marshal.Copy(f, 0, d.Scan0, N); b.UnlockBits(d); }
}
class Game : Form {
    static readonly Dictionary<Keys, int> Map = new Dictionary<Keys, int> { { Keys.Up, 18 }, { Keys.W, 18 }, { Keys.Down, 24 }, { Keys.S, 24 }, { Keys.Left, 15 }, { Keys.Right, 16 }, { Keys.A, 14 }, { Keys.D, 11 }, { Keys.ControlKey, 9 }, { Keys.F, 9 }, { Keys.Space, 17 }, { Keys.E, 17 }, { Keys.Enter, 10 }, { Keys.Escape, 21 }, { Keys.Tab, 28 }, { Keys.P, 26 }, { Keys.ShiftKey, 42 }, { Keys.Y, 33 }, { Keys.N, 29 }, { Keys.D1, 2 }, { Keys.D2, 3 }, { Keys.D3, 4 }, { Keys.D4, 5 }, { Keys.D5, 6 }, { Keys.D6, 7 }, { Keys.D7, 1 } };
    readonly Bitmap bmp = new Bitmap(Link.W, Link.H, PixelFormat.Format16bppRgb565); readonly HashSet<Keys> held = new HashSet<Keys>(); Link link; volatile bool playing, stop, have; readonly Label msg = new Label { Dock = DockStyle.Bottom, Height = 46, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(32, 32, 36), TextAlign = ContentAlignment.MiddleCenter }; Thread th; static string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "doom");
    const string Help = "Arrows or WASD move   Ctrl or F fire   Space or E use/open   Shift run   1-7 weapons   Tab map   Enter select   Esc menu\nClose this window to finish. The scope then restarts and goes back to normal.";
    Game() { Text = "Doom on the scope"; ClientSize = new Size(Link.W, Link.H + msg.Height); BackColor = Color.Black; DoubleBuffered = true; StartPosition = FormStartPosition.CenterScreen; KeyPreview = true; Controls.Add(msg); msg.Text = "Connecting..."; Shown += (s, e) => { th = new Thread(Work) { IsBackground = true }; th.Start(); }; Deactivate += (s, e) => { foreach (var k in new List<Keys>(held)) Do(k, false); }; FormClosing += (s, e) => { stop = true; if (th != null) th.Join(25000); }; }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if ((k & Keys.KeyCode) == Keys.F4) return base.ProcessCmdKey(ref m, k); if (m.Msg == 0x100 || m.Msg == 0x104) Do(k & Keys.KeyCode, true); return true; }
    protected override void OnKeyUp(KeyEventArgs e) { Do(e.KeyCode, false); }
    void Do(Keys k, bool down) { int c; if (!playing || !Map.TryGetValue(k, out c)) return; if (down ? !held.Add(k) : !held.Remove(k)) return; try { link.Key(c, down); } catch (Exception) { } }
    protected override void OnPaint(PaintEventArgs e) { if (!have) return; int w = ClientSize.Width, h = ClientSize.Height - msg.Height; float z = Math.Min((float)w / Link.W, (float)h / Link.H); e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor; e.Graphics.PixelOffsetMode = PixelOffsetMode.Half; lock (bmp) e.Graphics.DrawImage(bmp, (w - Link.W * z) / 2, (h - Link.H * z) / 2, Link.W * z, Link.H * z); }
    void Ui(Action a) { try { if (!stop) BeginInvoke(a); } catch (InvalidOperationException) { } }
    void Work() {
        bool started = false; try { link = new Link(); link.Run("mkdir -p /tmp/doom"); foreach (var f in new[] { "fbdoom", "doom.wad" }) link.Put(Path.Combine(Dir, f), "/tmp/doom/" + f, q => { if (stop) throw new OperationCanceledException(); Ui(() => msg.Text = "Copying " + f + " to the scope's temporary memory: " + (int)(q * 100) + "%"); });
            Ui(() => msg.Text = "Starting Doom..."); started = true; link.Start(); link.Play(); playing = true; Ui(() => msg.Text = Help); var t = Stopwatch.StartNew(); while (!stop) { var f = link.Frame(); lock (bmp) Link.Into(bmp, f); have = true; Ui(Invalidate); if (t.ElapsedMilliseconds > 4000) { link.Alive(); t.Restart(); } }
        } catch (Exception e) { Ui(() => msg.Text = e.Message); }
        finally { bool was = playing; playing = false; if (link != null) { try { if (was) link.StopPlay(); if (started) link.Restart(); else link.Run("rm -rf /tmp/doom"); } catch { } link.Dispose(); } }
    }
    [STAThread] static int Main(string[] a) { if (a.Length == 2 && a[0] == "/auto") return Auto(a[1]); Application.EnableVisualStyles(); Application.Run(new Game()); return 0; }
    // test: copies, starts, plays a few keys, saves pictures, restarts the scope
    static int Auto(string d) {
        Directory.CreateDirectory(d); var o = new StringBuilder(); Link l = null; bool started = false, play = false; int rc = 1; var t = Stopwatch.StartNew(); Action<string> log = s => { o.AppendLine(t.Elapsed.TotalSeconds.ToString("0.0") + " " + s); File.WriteAllText(Path.Combine(d, "log.txt"), o.ToString()); };
        try { l = new Link(); l.Run("mkdir -p /tmp/doom"); foreach (var f in new[] { "fbdoom", "doom.wad" }) { l.Put(Path.Combine(Dir, f), "/tmp/doom/" + f, q => { }); log("copied " + f); } log(l.Run("free | head -2")); started = true; log("doom id " + l.Start()); log(l.Run("tail -12 /tmp/doom/log")); log(l.Run("top -b -n 1 | head -8")); log("scope program: " + l.Run("pidof phoenix || echo closed")); l.Play(); play = true; int shot = 0, frames = 0;
            Action<double> run = s => { var e = t.Elapsed.TotalSeconds + s; byte[] f = null; while (t.Elapsed.TotalSeconds < e) { f = l.Frame(); frames++; } using (var b = new Bitmap(Link.W, Link.H, PixelFormat.Format16bppRgb565)) { Link.Into(b, f); b.Save(Path.Combine(d, "shot" + (shot++) + ".png"), ImageFormat.Png); } l.Alive(); }; Action<int, double> hold = (c, s) => { l.Key(c, true); run(s); l.Key(c, false); }; Action<int> tap = c => { l.Key(c, true); Thread.Sleep(120); l.Key(c, false); };
            run(0.3); double b0 = t.Elapsed.TotalSeconds; int f0 = frames; tap(21); run(0.8); tap(10); run(0.8); tap(10); run(0.8); tap(10); run(2.5); hold(18, 1.5); run(0.3); hold(16, 1); hold(9, 0.5); log("pictures per second " + ((frames - f0) / (t.Elapsed.TotalSeconds - b0)).ToString("0.0")); rc = 0;
        } catch (Exception e) { log("ERROR " + e); }
        finally { if (l != null) { try { if (play) log("stopped " + l.StopPlay()); if (started) { log(l.Run("pidof fbdoom || echo doom not running")); l.Restart(); log("restart sent"); } } catch (Exception e) { log("end: " + e.Message); rc = 1; } l.Dispose(); } } return rc;
    }
}
