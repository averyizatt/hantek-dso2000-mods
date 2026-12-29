// Live view of a Hantek DSO2000 display over the rear USB cable (needs the console mod).
// On the scope it only reads /dev/fb0. Nothing is stored there, not even temporarily.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using System.IO; using System.IO.Compression; using System.IO.Ports; using System.Runtime.InteropServices; using System.Text; using System.Text.RegularExpressions;
using System.Threading; using System.Windows.Forms; using Microsoft.Win32;

class Scope : IDisposable {
    public const int W = 800, H = 480, N = W * H * 2;
    static readonly byte[] Mark = Encoding.ASCII.GetBytes("<!FRAME-END!>\n");
    SerialPort p; readonly byte[] tmp = new byte[65536]; public int LastSize; public string Send = "dd if=/dev/fb0 bs=65536 2>/dev/null";

    public static string FindPort() {
        var live = new HashSet<string>(SerialPort.GetPortNames(), StringComparer.OrdinalIgnoreCase);
        using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_049F&PID_505E&MI_00")) {
            if (k == null) return null;
            foreach (var s in k.GetSubKeyNames()) using (var q = k.OpenSubKey(s + @"\Device Parameters")) {
                var n = q == null ? null : q.GetValue("PortName") as string;
                if (n != null && live.Contains(n)) return n;
            }
        }
        return null;
    }
    string WaitFor(string re, int ms) {
        var b = new StringBuilder(); var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { b.Append(p.ReadExisting()); var s = b.ToString(); if (Regex.IsMatch(s, re)) return s; Thread.Sleep(15); }
        return null;
    }
    public void Open(string port) {
        p = new SerialPort(port, 115200) { DtrEnable = true, ReadBufferSize = 1 << 20, ReadTimeout = 1500, WriteTimeout = 3000, Encoding = Encoding.GetEncoding(28591) };
        p.Open(); p.DiscardInBuffer();
        const string prompt = @"(login: |[#$] )$"; string r = null;
        // an empty line also ends a loop left over from an interrupted session
        for (int i = 0; i < 4 && r == null; i++) { p.Write("\n"); r = WaitFor(prompt, 3000); }
        if (r == null) throw new IOException("The scope did not answer");
        Thread.Sleep(150); r += p.ReadExisting();
        if (Regex.IsMatch(r, @"login: $")) { p.Write("root\n"); if (WaitFor(@"[#$] $", 8000) == null) throw new IOException("Login did not work"); }
        // the loop ends by itself 10 s after the last request, so nothing keeps running on the scope
        p.Write("stty raw -echo; echo RE\"\"ADY; while read -t 10 c; do [ \"$c\" = f ] || break; " + Send + "; echo '<!FRAME-'\"END!>\"; done; stty sane; exit\n");
        if (WaitFor("READY\n$", 5000) == null) throw new IOException("The scope did not start sending");
    }
    // returns null for a damaged picture
    public byte[] Frame() {
        p.Write("f\n"); var m = new MemoryStream(65536);
        while (true) {
            int k; try { k = p.Read(tmp, 0, tmp.Length); } catch (TimeoutException) { p.DiscardInBuffer(); LastSize = 0; return null; }
            m.Write(tmp, 0, k);
            if (m.Length > 4 * N) throw new IOException("Unexpected data");
            if (m.Length < Mark.Length) continue;
            var b = m.GetBuffer(); int L = (int)m.Length; bool ok = true;
            for (int i = 0; i < Mark.Length && ok; i++) ok = b[L - Mark.Length + i] == Mark[i];
            if (ok) break;
        }
        LastSize = (int)m.Length - Mark.Length;
        var z = m.GetBuffer();
        if (LastSize > 2 && z[0] == 0x1f && z[1] == 0x8b && LastSize != N) return Unpack(z, LastSize);
        if (LastSize != N) return null; // bytes went missing
        var raw = new byte[N]; Buffer.BlockCopy(z, 0, raw, 0, N); return raw;
    }
    static readonly uint[] Crc = MakeCrc();
    static uint[] MakeCrc() { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int j = 0; j < 8; j++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; t[i] = c; } return t; }
    public static byte[] Unpack(byte[] z, int len) {
        if (len < 20) return null;
        try {
            var o = new byte[N + 1]; int n = 0, k;
            using (var g = new GZipStream(new MemoryStream(z, 0, len), CompressionMode.Decompress)) while (n < o.Length && (k = g.Read(o, n, o.Length - n)) > 0) n += k;
            if (n != N) return null;
            uint c = 0xFFFFFFFF; for (int i = 0; i < N; i++) c = Crc[(c ^ o[i]) & 255] ^ (c >> 8);
            return (c ^ 0xFFFFFFFF) == BitConverter.ToUInt32(z, len - 8) ? o : null;
        } catch (InvalidDataException) { return null; }
    }
    public void Dispose() {
        if (p == null) return;
        try { if (p.IsOpen) { p.Write("q\n"); Thread.Sleep(200); } } catch { }
        try { p.Close(); } catch { }
        p = null;
    }
}

class View : Form {
    readonly Bitmap bmp = new Bitmap(Scope.W, Scope.H, PixelFormat.Format16bppRgb565); readonly object gate = new object();
    readonly Label status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.Gainsboro, AutoEllipsis = true };
    readonly Button save = Btn("Save picture (S)"), pause = Btn("Pause (Space)"), full = Btn("Full screen (F11)"), slow = Btn("Gentle: off (G)"), show = Btn("Hide controls (C)");
    ControlPanel panel;
    readonly Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.FromArgb(32, 32, 36) }; readonly Canvas canvas = new Canvas { Dock = DockStyle.Fill, BackColor = Color.Black };
    volatile bool gentle, stop, paused, have, connected; Thread th; string note = ""; DateTime noteUntil;
    class Canvas : Control { public Canvas() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); } }
    static Button Btn(string t) { var b = new Button { Text = t, Dock = DockStyle.Right, Width = 118, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, TabStop = false }; b.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 76); return b; }
    public View() {
        Text = "Scope live view"; KeyPreview = true; BackColor = Color.Black; ClientSize = new Size(Scope.W, Scope.H + bar.Height); MinimumSize = new Size(640, 420); StartPosition = FormStartPosition.CenterScreen;
        bar.Padding = new Padding(8, 3, 4, 3); bar.Controls.Add(status); bar.Controls.Add(save); bar.Controls.Add(slow); bar.Controls.Add(pause); bar.Controls.Add(full); bar.Controls.Add(show); panel = new ControlPanel(Note); ClientSize = new Size(Scope.W + panel.Width, Scope.H + bar.Height); Controls.Add(canvas); Controls.Add(panel); Controls.Add(bar); show.Click += (s, e) => TogglePanel();
        canvas.Paint += PaintScreen; save.Click += (s, e) => SavePic(); pause.Click += (s, e) => TogglePause(); slow.Click += (s, e) => ToggleGentle(); full.Click += (s, e) => ToggleFull(); canvas.DoubleClick += (s, e) => ToggleFull();
        KeyDown += (s, e) => { if (Typing()) return; if (e.KeyCode == Keys.S) SavePic(); else if (e.KeyCode == Keys.Space) TogglePause(); else if (e.KeyCode == Keys.G) ToggleGentle(); else if (e.KeyCode == Keys.C && !e.Control) TogglePanel(); else if (e.KeyCode == Keys.F11 || (e.KeyCode == Keys.Escape && FormBorderStyle == FormBorderStyle.None)) ToggleFull(); else return; e.Handled = e.SuppressKeyPress = true; };
        Shown += (s, e) => { th = new Thread(Work) { IsBackground = true }; th.Start(); };
        FormClosing += (s, e) => { stop = true; panel.Finish(); if (th != null) th.Join(5000); };
    }
    void PaintScreen(object s, PaintEventArgs e) {
        var g = e.Graphics; var c = canvas.ClientSize; float k = Math.Min((float)c.Width / Scope.W, (float)c.Height / Scope.H); int w = (int)(Scope.W * k), h = (int)(Scope.H * k);
        bool whole = Math.Abs(k - Math.Round(k)) < 0.001; g.InterpolationMode = whole ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
        if (have) lock (gate) g.DrawImage(bmp, new Rectangle((c.Width - w) / 2, (c.Height - h) / 2, w, h));
        if (!connected) { if (have) using (var b = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillRectangle(b, canvas.ClientRectangle); TextRenderer.DrawText(g, "Waiting for the scope...\nCheck that it is on and the rear USB cable is connected.", Font, canvas.ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
    }
    void Ui(Action a) { try { if (!stop && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
    void Say(string s) { Ui(() => status.Text = DateTime.Now < noteUntil ? note : s); }
    void Note(string s) { note = s; noteUntil = DateTime.Now.AddSeconds(5); status.Text = s; }
    bool Typing() { Control c = this; while (c is ContainerControl && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl; return c is TextBoxBase || c is UpDownBase || c is ComboBox || c is ListBox; }
    void TogglePanel() { bool v = !panel.Visible; panel.Visible = v; show.Text = v ? "Hide controls (C)" : "Show controls (C)"; if (WindowState == FormWindowState.Normal) Width += v ? panel.Width : -panel.Width; }
    void Work() {
        while (!stop) {
            try {
                var port = Scope.FindPort(); if (port == null) { Say("Scope not found"); Pausing(1000); continue; }
                using (var sc = new Scope()) {
                    Say("Connecting on " + port + "..."); sc.Open(port); connected = true; var times = new Queue<double>(); var sw = Stopwatch.StartNew(); int bad = 0, badRow = 0;
                    while (!stop) {
                        if (paused) { Say("Paused"); Pausing(3000, true); if (stop) break; }
                        double began = sw.Elapsed.TotalSeconds; var f = Cable.Picture(() => sc.Frame()); if (f == null) { bad++; if (++badRow > 5) throw new IOException("Pictures keep arriving damaged"); continue; } badRow = 0;
                        if (paused) continue; // only keeps the connection open
                        Swap(f);
                        lock (gate) { var d = bmp.LockBits(new Rectangle(0, 0, Scope.W, Scope.H), ImageLockMode.WriteOnly, bmp.PixelFormat); Marshal.Copy(f, 0, d.Scan0, f.Length); bmp.UnlockBits(d); }
                        have = true; Ui(canvas.Invalidate); double now = sw.Elapsed.TotalSeconds; times.Enqueue(now); while (times.Count > 10) times.Dequeue();
                        double fps = times.Count > 1 ? (times.Count - 1) / (now - times.Peek()) : 0; Say(string.Format("Live on {0}   {1:0.0} pictures/s{2}", port, fps, bad > 0 ? "   " + bad + " skipped" : ""));
                        while (gentle && !stop && !paused && sw.Elapsed.TotalSeconds - began < 1.0) Thread.Sleep(20);
                    }
                }
            } catch (UnauthorizedAccessException) { Lost("The scope's port is in use by another program"); }
            catch (Exception e) { Lost("Connection lost: " + e.Message); }
        }
    }
    // the scope's panel is wired with red and blue exchanged, so its picture memory is too
    static void Swap(byte[] f) { for (int i = 0; i < f.Length; i += 2) { int v = f[i] | f[i + 1] << 8; v = (v & 0x07E0) | (v >> 11) | ((v & 31) << 11); f[i] = (byte)v; f[i + 1] = (byte)(v >> 8); } }
    void Lost(string s) { connected = false; Ui(canvas.Invalidate); Say(s); Pausing(1500); }
    void Pausing(int ms, bool whilePaused = false) { for (int i = 0; i < ms && !stop && (!whilePaused || paused); i += 50) Thread.Sleep(50); }
    void TogglePause() { paused = !paused; pause.Text = paused ? "Resume (Space)" : "Pause (Space)"; }
    // one picture a second leaves the scope's processor mostly to its own software
    void ToggleGentle() { gentle = !gentle; slow.Text = gentle ? "Gentle: on (G)" : "Gentle: off (G)"; }
    void ToggleFull() { bool f = FormBorderStyle != FormBorderStyle.None; bar.Visible = !f; panel.Visible = !f && show.Text.StartsWith("Hide"); if (f) { WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; } else { FormBorderStyle = FormBorderStyle.Sizable; WindowState = FormWindowState.Normal; } }
    void SavePic() {
        if (!have) return; var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "screenshots"); 
        try { Directory.CreateDirectory(dir); var f = Path.Combine(dir, "scope_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff") + ".png"); lock (gate) bmp.Save(f, ImageFormat.Png); note = "Saved " + Path.GetFileName(f); } catch (Exception e) { note = "Could not save: " + e.Message; }
        noteUntil = DateTime.Now.AddSeconds(3); status.Text = note;
    }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] a) {
        if (a.Length == 3 && a[0] == "/stress") return RemoteTest.Stress(a[1], int.Parse(a[2]));
        if (a.Length == 2 && a[0] == "/gentest") return RemoteTest.Gen(a[1]);
        if (a.Length == 2 && (a[0] == "/shapetest" || a[0] == "/shapecheck")) return RemoteTest.Shape(a[1], a[0] == "/shapetest");
        if (a.Length == 2 && a[0] == "/remotetest") return RemoteTest.Run(a[1]);
        if (a.Length == 2 && a[0] == "/sweeptest") return RemoteTest.Sweep(a[1]);
        if (a.Length == 4 && a[0] == "/test") return Test(int.Parse(a[1]), a[2], a[3]);
        SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new View()); return 0;
    }
    static int Test(int secs, string log, string send) {
        var o = new StringBuilder(); int good = 0, bad = 0; var ms = new List<double>(); long bytes = 0;
        try { using (var s = new Scope { Send = send }) { var c = Stopwatch.StartNew(); s.Open(Scope.FindPort()); o.AppendLine("connect ms " + c.ElapsedMilliseconds); var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < secs) { double b = t.Elapsed.TotalMilliseconds; if (s.Frame() == null) bad++; else good++; ms.Add(t.Elapsed.TotalMilliseconds - b); bytes += s.LastSize; } ms.Sort();
            o.AppendLine(string.Format("good {0} damaged {1} fps {2:0.00} ms/frame median {3:0} max {4:0} avg KB {5:0.0} last {6}", good, bad, good / t.Elapsed.TotalSeconds, ms[ms.Count / 2], ms[ms.Count - 1], bytes / 1024.0 / ms.Count, s.LastSize)); } }
        catch (Exception e) { o.AppendLine("ERROR " + e.Message); }
        File.WriteAllText(log, o.ToString()); return bad;
    }
}
