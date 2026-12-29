// Remote commands to a Hantek DSO2000 over the same rear USB cable (needs the WinUSB driver on "DSO2D15").
// Every message also contains *IDN?, because the scope locks its front panel for any message without it.
// Presets and waveforms are files on the PC. Only custom generator shapes are stored on the scope (/data/wave/1.arb to 4.arb).
using System; using System.Collections.Generic; using System.ComponentModel; using System.Drawing; using System.Drawing.Drawing2D; using System.Globalization; using System.IO; using System.Linq;
using System.Runtime.InteropServices; using System.Text; using System.Threading; using Microsoft.Win32; using Microsoft.Win32.SafeHandles;

// The scope sends answers full of zeros when pictures and remote answers cross on its USB, so only one of them may use the cable at a time.
static class Cable {
    static readonly object Gate = new object(); static int wanting;
    public static T Remote<T>(Func<T> f) { Interlocked.Increment(ref wanting); try { lock (Gate) return f(); } finally { Interlocked.Decrement(ref wanting); } }
    public static T Picture<T>(Func<T> f) { for (int i = 0; i < 100 && Thread.VolatileRead(ref wanting) > 0; i++) Thread.Sleep(5); lock (Gate) return f(); }
}
class DamagedException : IOException { public DamagedException(string m) : base(m) { } }

class Remote : IDisposable {
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr sec, uint c, uint f, IntPtr t);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_Initialize(SafeFileHandle h, out IntPtr w);
    [DllImport("winusb.dll")] static extern bool WinUsb_Free(IntPtr w);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_QueryPipe(IntPtr w, byte alt, byte i, out Pipe p);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_ReadPipe(IntPtr w, byte id, byte[] b, int n, out int got, IntPtr o);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_WritePipe(IntPtr w, byte id, byte[] b, int n, out int got, IntPtr o);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_SetPipePolicy(IntPtr w, byte id, int type, int len, ref int v);
    [DllImport("winusb.dll")] static extern bool WinUsb_ResetPipe(IntPtr w, byte id);
    [StructLayout(LayoutKind.Sequential)] struct Pipe { public int Type; public byte Id; public ushort Max; public byte Interval; }
    const string Dev = @"SYSTEM\CurrentControlSet\Enum\USB\VID_049F&PID_505E&MI_02";
    SafeFileHandle h; IntPtr w; byte pin, pout, tag; readonly byte[] buf = new byte[65536];
    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public string Id; public static readonly List<string> Odd = new List<string>();

    static IEnumerable<string> Paths() {
        using (var k = Registry.LocalMachine.OpenSubKey(Dev)) {
            if (k == null) yield break;
            foreach (var s in k.GetSubKeyNames()) using (var q = k.OpenSubKey(s + @"\Device Parameters")) {
                if (q == null) continue; var g = q.GetValue("DeviceInterfaceGUIDs") as string[] ?? new string[0]; var one = q.GetValue("DeviceInterfaceGUID") as string;
                foreach (var x in one == null ? g : g.Concat(new[] { one })) yield return @"\\?\usb#vid_049f&pid_505e&mi_02#" + s.ToLowerInvariant() + "#" + x;
                yield return @"\\?\usb#vid_049f&pid_505e&mi_02#" + s.ToLowerInvariant() + "#{f72fe0d4-cbcb-407d-8814-9ed673d0dd6b}"; // Windows' own "ADB Device"
            }
        }
    }
    public Remote() {
        int err = 2; foreach (var p in Paths()) { h = CreateFile(p, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); if (!h.IsInvalid) break; err = Marshal.GetLastWin32Error(); h.Dispose(); h = null; if (err == 5 || err == 32) break; }
        if (h == null) throw new IOException(err == 5 || err == 32 ? "Another program is using the scope's remote connection." : "The scope's remote connection was not found. Is the scope on, with the rear cable in and the DSO2D15 driver chosen?");
        try {
            if (!WinUsb_Initialize(h, out w)) throw new IOException("Another program may be using the scope's remote connection (" + new Win32Exception(Marshal.GetLastWin32Error()).Message + ").");
            Pipe q; for (byte i = 0; i < 8 && WinUsb_QueryPipe(w, 0, i, out q); i++) if (q.Type == 2) { if ((q.Id & 128) != 0) pin = q.Id; else pout = q.Id; }
            if (pin == 0 || pout == 0) throw new IOException("Unexpected USB connection");
            int wait = 3000; tag = (byte)(Environment.TickCount % 250); WinUsb_SetPipePolicy(w, pin, 3, 4, ref wait); WinUsb_SetPipePolicy(w, pout, 3, 4, ref wait);
            Clear(); Do("*IDN?", true);
        } catch { Dispose(); throw; }
    }
    public void Dispose() { if (w != IntPtr.Zero) { WinUsb_Free(w); w = IntPtr.Zero; } if (h != null) { h.Dispose(); h = null; } }
    void Out(byte kind, int n, byte attr, byte[] body) {
        tag = (byte)(tag % 255 + 1); int len = 12 + (body == null ? 0 : body.Length); var b = new byte[(len + 3) / 4 * 4]; b[0] = kind; b[1] = tag; b[2] = (byte)~tag; BitConverter.GetBytes(n).CopyTo(b, 4); b[8] = attr; if (body != null) body.CopyTo(b, 12);
        int k; if (!WinUsb_WritePipe(w, pout, b, b.Length, out k, IntPtr.Zero)) throw Lost();
    }
    Exception Lost() { int e = Marshal.GetLastWin32Error(); return e == 121 ? (Exception)new TimeoutException("The scope did not answer in time.") : new IOException("The remote connection was lost."); }
    byte[] One() {
        Out(2, 60000, 0, null); int k, old = 0;
        do { if (!WinUsb_ReadPipe(w, pin, buf, buf.Length, out k, IntPtr.Zero)) { var e = Lost(); WinUsb_ResetPipe(w, pin); throw e; } } while (k >= 12 && buf[0] == 2 && buf[1] != tag && ++old < 8); // skips answers to an earlier, abandoned request
        if (k < 12 || buf[0] != 2) Odd.Add("length " + k + " sent tag " + tag + " bytes " + BitConverter.ToString(buf, 0, Math.Min(k, 24))); if (k < 12 || buf[0] != 2) throw new DamagedException("Unexpected answer from the scope"); int n = BitConverter.ToInt32(buf, 4); if (n < 0 || n > k - 12) throw new DamagedException("The answer was cut short"); var r = new byte[n]; Buffer.BlockCopy(buf, 12, r, 0, n); return r;
    }
    bool IsId(byte[] r) { if (r.Length < 20 || r.Length > 120) return false; var s = Encoding.ASCII.GetString(r); return Id != null ? s == Id : s.Count(c => c == ',') == 3; }
    // Sends one command or question. Returns after the scope has dealt with it.
    byte[] Do(string m, bool first = false) {
        var a = Many(first ? m : m + ";*IDN?", first); return a.Count == 0 ? null : a[a.Count - 1];
    }
    public int Retries;
    // Only commands that give the same result when sent twice are sent again after a damaged answer.
    List<byte[]> Many(string m, bool first = false) {
        bool again = !m.StartsWith("AUToset") && !m.StartsWith("TRIGger:FORCe") && !m.StartsWith("PRIVate:WAV");
        for (int t = 0; ; t++) try { return Cable.Remote(() => Ask(m, first)); } catch (Exception e) { if (!(e is DamagedException) && !(e is TimeoutException)) throw; Retries++; Cable.Remote(() => { Clear(); return 0; }); if (!again || t >= 3) throw; }
    }
    // throws away anything still on its way
    void Clear() { int ms = 250; WinUsb_SetPipePolicy(w, pin, 3, 4, ref ms); try { for (int i = 0; i < 12; i++) One(); } catch (TimeoutException) { } catch (DamagedException) { try { One(); One(); } catch (TimeoutException) { } catch (DamagedException) { } } finally { ms = 3000; WinUsb_SetPipePolicy(w, pin, 3, 4, ref ms); } }
    List<byte[]> Ask(string m, bool first) {
        return Ask(Encoding.ASCII.GetBytes(m + "\n"), first);
    }
    List<byte[]> Ask(byte[] b, bool first) {
        Out(1, b.Length, 1, b); var a = new List<byte[]>();
        for (int i = 0; i < 24; i++) { var r = One(); if (IsId(r)) { if (first) Id = Encoding.ASCII.GetString(r); return a; } if (!(r.Length == 1 && r[0] == ';')) a.Add(r); }
        throw new DamagedException("The scope's answers are out of step");
    }
    // several questions in one message, which is much quicker; answers come back in the same order
    public Dictionary<string, string> GetMany(IEnumerable<string> qs) {
        var o = new Dictionary<string, string>(); var all = qs.ToList();
        for (int at = 0; at < all.Count; at += 8) {
            var part = all.Skip(at).Take(8).ToList(); var a = Many(string.Join(";:", part.Select(q => q + "?")) + ";*IDN?").Select(r => Encoding.ASCII.GetString(r).Trim('\0', ' ', '\n')).ToList();
            if (a.Count != part.Count) { foreach (var q in part) o[q] = Get(q); continue; } for (int i = 0; i < part.Count; i++) o[part[i]] = a[i];
        }
        return o;
    }
    public void Set(string cmd, string val) { Do(cmd + " " + val); }
    public string Get(string q) { var r = Do(q + "?"); if (r == null || r.Length == 0 || r[0] == 0) throw new IOException("No answer to " + q); return Encoding.ASCII.GetString(r).Trim('\0', ' ', '\n'); }
    public double Num(string q) { return double.Parse(Get(q), NumberStyles.Float, Inv); }
    public static string F(double v) { return v.ToString("0.######e+00", Inv); }
    static bool half;
    // Stores a shape in Arb slot 1 to 4 and selects it. The scope puts it in the slot that is selected, so that is checked first.
    // It collects 8192 bytes before it uses them. If one part goes wrong, how much it has is unknown, so nothing more is sent until it is restarted.
    public void Shape(int slot, ushort[] y) {
        if (half) throw new IOException("An earlier shape did not arrive completely. Restart the scope and this program before sending another."); if (slot < 1 || slot > 4 || y.Length != 4096) throw new ArgumentException("shape");
        Set("DDS:TYPE", "ARB" + slot); if (!Get("DDS:TYPE").Equals("ARB" + slot, StringComparison.OrdinalIgnoreCase)) throw new IOException("The scope did not select Arb " + slot);
        var raw = new byte[8192]; Buffer.BlockCopy(y, 0, raw, 0, 8192); half = true;
        for (int at = 0; at < 8192; at += 1024) { var h1 = Encoding.ASCII.GetBytes("DDS:ARB:DAC16:BIN #41024"); var end = Encoding.ASCII.GetBytes(";*IDN?\n"); var m = new byte[h1.Length + 1024 + end.Length]; h1.CopyTo(m, 0); Buffer.BlockCopy(raw, at, m, h1.Length, 1024); end.CopyTo(m, h1.Length + 1024); Cable.Remote(() => Ask(m, false)); }
        half = false;
    }
    public byte[] Block() { return Do("PRIVate:WAVeform:DATA:ALL?"); }
    public bool Running { get { return Get("RUNning") == "ON"; } set { Set("RUNning", value ? "ON" : "OFF"); } }

    // next value in the 1-2-5 series
    public static double Step125(double v, int dir) {
        double e = Math.Floor(Math.Log10(v) + 1e-9), m = v / Math.Pow(10, e); int i = m < 1.5 ? 0 : m < 3.5 ? 1 : m < 7.5 ? 2 : 3; i += dir; double[] s = { 1, 2, 5 };
        while (i > 2) { i -= 3; e++; } while (i < 0) { i += 3; e--; } return s[i] * Math.Pow(10, e);
    }
}

static class Preset {
    static readonly string[] Main = ("CHANnel1:PROBe CHANnel2:PROBe CHANnel1:COUPling CHANnel2:COUPling CHANnel1:BWLimit CHANnel2:BWLimit CHANnel1:INVert CHANnel2:INVert CHANnel1:SCALe CHANnel2:SCALe CHANnel1:OFFSet CHANnel2:OFFSet CHANnel1:DISPlay CHANnel2:DISPlay " +
        "ACQuire:TYPE ACQuire:COUNt ACQuire:POINts TIMebase:MODE TIMebase:SCALe TIMebase:POSition TRIGger:MODE TRIGger:COUPling TRIGger:HOLDoff TRIGger:SWEep TRIGger:EDGe:SOURce TRIGger:EDGe:SLOPe TRIGger:EDGe:LEVel DISPlay:TYPE DISPlay:GBRightness DISPlay:WBRightness").Split(' ');
    static readonly string[] Gen = "DDS:TYPE DDS:FREQ DDS:AMP DDS:OFFSet DDS:DUTY".Split(' ');
    public static List<string> Read(Remote r) { return r.GetMany(Main.Concat(Gen)).Select(k => k.Key + "\t" + k.Value).ToList(); }
    // Returns what could not be set. The generator is only set up while its output is off, and its output is never switched.
    public static List<string> Apply(Remote r, IEnumerable<string> lines, out bool skippedGen) {
        var want = lines.Select(x => x.Split('\t')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]); skippedGen = r.Get("DDS:SWITch") != "OFF";
        var keys = Main.Concat(skippedGen ? new string[0] : Gen).Where(want.ContainsKey).ToList(); if (keys.Count == 0) throw new InvalidDataException("This preset file has no settings in it.");
        var now = r.GetMany(keys); var left = keys; for (int i = 0; i < 3 && left.Count > 0; i++) { foreach (var k in left) if (i > 0 || now[k] != want[k]) r.Set(k, want[k]); now = r.GetMany(keys); left = keys.Where(k => now[k] != want[k]).ToList(); }
        return left.Select(k => k + ": wanted " + want[k] + ", got " + now[k]).ToList();
    }
}

class Wave {
    public double Rate, Pos; public int N; public bool[] On = new bool[2]; public double[] Scale = new double[2]; public int[] Off = new int[2]; public sbyte[][] Raw = new sbyte[2][]; public DateTime When;
    public double V(int c, int i) { return (Raw[c][i] - Off[c]) / 25.0 * Scale[c]; }
    public double T(int i) { return (i - N / 2) / Rate + Pos; }
    // Holds the scope still while reading, so every block is from the same recording, then lets it run again.
    public static Wave Read(Remote r, Func<double, bool> progress) {
        bool run = r.Running; if (run) { r.Running = false; Thread.Sleep(150); }
        try { for (int t = 0; ; t++) try { return Once(r, progress); } catch (Exception e) { if (t >= 3 || !(e is DamagedException || e is TimeoutException)) throw; } } finally { if (run) r.Running = true; }
    }
    static Wave Once(Remote r, Func<double, bool> progress) {
        {
            var w = new Wave { When = DateTime.Now, Pos = r.Num("TIMebase:POSition") }; int total = 0, have = 0, ch = 0, idle = 0;
            while (have == 0 || have < total) {
                var b = r.Block(); if (b == null || b.Length < 128) throw new IOException("There is no waveform to save yet. The scope may still be waiting for a trigger."); if (b[0] != (byte)35) throw new DamagedException("Unexpected waveform data"); var s = Encoding.ASCII.GetString(b, 0, 128);
                int tot = int.Parse(s.Substring(11, 9)), at = int.Parse(s.Substring(20, 9)), n = b.Length - 128;
                if (have == 0) {
                    if (at != 0) { if (++idle > tot / 1000 + 5) throw new DamagedException("The waveform did not start over"); continue; } // left over from an interrupted read
                    if (n <= 0) throw new IOException("There is no waveform to save yet.");
                    for (int c = 0; c < 2; c++) { w.Off[c] = BitConverter.ToInt16(b, 39 + 2 * c); w.Scale[c] = double.Parse(s.Substring(47 + 7 * c, 7), NumberStyles.Float, Remote.Inv); w.On[c] = s[75 + c] == '1'; if (w.On[c]) ch++; }
                    if (ch == 0) throw new IOException("Both channels are switched off."); w.Rate = double.Parse(s.Substring(79, 9), NumberStyles.Float, Remote.Inv); total = tot; w.N = total / ch; for (int c = 0; c < 2; c++) if (w.On[c]) w.Raw[c] = new sbyte[w.N];
                }
                if (tot != total || at != have || n <= 0 || n % ch != 0 || have + n > total) throw new DamagedException("The waveform arrived in the wrong order. Please try again.");
                int part = n / ch, p = 128; for (int c = 0; c < 2; c++) if (w.On[c]) { Buffer.BlockCopy(b, p, w.Raw[c], have / ch, part); p += part; }
                have += n; if (!progress((double)have / total)) return null;
            }
            return w;
        }
    }
    public void Csv(string f) {
        using (var o = new StreamWriter(f, false, new UTF8Encoding(false), 1 << 16)) {
            o.WriteLine("# Hantek DSO2000 waveform, " + When.ToString("yyyy-MM-dd HH:mm:ss")); o.WriteLine("# samples per second: " + Rate.ToString("0.###e+0", Remote.Inv) + ", samples: " + N);
            for (int c = 0; c < 2; c++) if (On[c]) o.WriteLine("# CH" + (c + 1) + ": " + Scale[c].ToString("0.######", Remote.Inv) + " V/div, one step is " + (Scale[c] / 25).ToString("0.########", Remote.Inv) + " V");
            o.WriteLine("time_s" + (On[0] ? ",ch1_V" : "") + (On[1] ? ",ch2_V" : ""));
            for (int i = 0; i < N; i++) { o.Write(T(i).ToString("0.#########e+0", Remote.Inv)); for (int c = 0; c < 2; c++) if (On[c]) { o.Write(','); o.Write(V(c, i).ToString("0.######e+0", Remote.Inv)); } o.WriteLine(); }
        }
    }
    static string Eng(double v, string u) { if (v == 0) return "0 " + u; string[] p = { "p", "n", "µ", "m", "", "k", "M", "G" }; int k = Math.Max(-4, Math.Min(3, (int)Math.Floor(Math.Log10(Math.Abs(v)) / 3 + 1e-9))); return (v / Math.Pow(1000, k)).ToString("0.###", Remote.Inv) + " " + p[k + 4] + u; }
    static double Nice(double span, int n) { double r = span / n, v = Math.Pow(10, Math.Floor(Math.Log10(r))); foreach (var m in new[] { 1.0, 2, 5, 10 }) if (v * m >= r * 0.999) return v * m; return v * 10; }
    public Bitmap Plot() {
        const int W = 1400, H = 760, L = 100, R = 40, T0 = 70, B = 70; var bmp = new Bitmap(W, H); Color[] col = { Color.FromArgb(230, 60, 60), Color.FromArgb(70, 150, 235) }; double lo = double.MaxValue, hi = double.MinValue;
        for (int c = 0; c < 2; c++) if (On[c]) { int a = 127, z = -128; foreach (var x in Raw[c]) { if (x < a) a = x; if (x > z) z = x; } lo = Math.Min(lo, (a - Off[c]) / 25.0 * Scale[c]); hi = Math.Max(hi, (z - Off[c]) / 25.0 * Scale[c]); }
        double pad = Math.Max((hi - lo) * 0.08, On[0] ? Scale[0] / 10 : Scale[1] / 10); lo -= pad; hi += pad; double t0 = T(0), t1 = T(N - 1); Func<double, float> X = t => (float)(L + (t - t0) / (t1 - t0) * (W - L - R)), Y = v => (float)(H - B - (v - lo) / (hi - lo) * (H - B - T0));
        using (var g = Graphics.FromImage(bmp)) using (var f = new Font("Segoe UI", 11)) using (var big = new Font("Segoe UI", 15, FontStyle.Bold)) using (var grid = new Pen(Color.FromArgb(225, 225, 228))) using (var ink = new SolidBrush(Color.FromArgb(40, 40, 45))) {
            g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.DrawString("Scope waveform  " + When.ToString("yyyy-MM-dd HH:mm:ss"), big, ink, L - 4, 18); g.DrawString(Eng(Rate, "Sa/s") + ", " + N + " samples", f, ink, W - R - 330, 24);
            using (var mid = new StringFormat { Alignment = StringAlignment.Center }) using (var rt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center }) {
                double s = Nice(t1 - t0, 10); for (double i = Math.Ceiling(t0 / s); i * s <= t1; i++) { g.DrawLine(grid, X(i * s), T0, X(i * s), H - B); g.DrawString(Eng(i * s, "s"), f, ink, X(i * s), H - B + 6, mid); }
                s = Nice(hi - lo, 8); for (double i = Math.Ceiling(lo / s); i * s <= hi; i++) { g.DrawLine(grid, L, Y(i * s), W - R, Y(i * s)); g.DrawString(Eng(i * s, "V"), f, ink, L - 6, Y(i * s), rt); }
                g.DrawString("Time from trigger", f, ink, (L + W - R) / 2f, H - 32, mid);
            }
            float lx = L + 10; for (int c = 0; c < 2; c++) if (On[c]) using (var p = new Pen(col[c], 1.6f)) {
                p.LineJoin = LineJoin.Round; int cols = W - L - R; if (N <= cols * 2) { var pt = new PointF[N]; for (int i = 0; i < N; i++) pt[i] = new PointF(X(T(i)), Y(V(c, i))); g.DrawLines(p, pt); }
                else { var pt = new PointF[cols * 2]; for (int x = 0; x < cols; x++) { int a = (int)((long)x * N / cols), z = (int)((long)(x + 1) * N / cols), mn = a, mx = a; for (int i = a; i < z; i++) { if (Raw[c][i] < Raw[c][mn]) mn = i; if (Raw[c][i] > Raw[c][mx]) mx = i; } int one = Math.Min(mn, mx), two = Math.Max(mn, mx); pt[2 * x] = new PointF(L + x, Y(V(c, one))); pt[2 * x + 1] = new PointF(L + x + 0.5f, Y(V(c, two))); } g.DrawLines(p, pt); }
                g.DrawLine(p, lx, T0 - 10, lx + 26, T0 - 10); g.DrawString("CH" + (c + 1), f, ink, lx + 30, T0 - 21); lx += 90;
            }
        }
        return bmp;
    }
}
