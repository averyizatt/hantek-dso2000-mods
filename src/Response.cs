// Frequency response: plays a sine at many frequencies, records it before and after a circuit and compares size and timing.
// Size and phase come from fitting a sine of the known frequency to every sample, so noise and other frequencies mostly cancel out.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.IO; using System.Linq; using System.Text; using System.Threading;

class SweepPlan {
    public double From = 20, To = 20000, Volts = 1; public int Points = 31, Out = 1; public bool OneProbe, Ac;   // Out: 0 = CH1, 1 = CH2. OneProbe compares with the generator's setting instead of the other channel.
    public double[] Freqs() { if (!(From >= 10 && To <= 25e6 && To > From) || Points < 2 || Points > 200) throw new IOException("Choose frequencies from 10 Hz to 25 MHz, lowest first, and 2 to 200 points."); return Enumerable.Range(0, Points).Select(i => double.Parse((From * Math.Pow(To / From, (double)i / (Points - 1))).ToString("0.####e+0", Remote.Inv), Remote.Inv)).ToArray(); }
}
class Response {
    public class Dot { public double F, In, Out, Db, Phase; public bool Weak; }
    public readonly List<Dot> Dots = new List<Dot>(); public SweepPlan Plan; public DateTime When = DateTime.Now;

    // Least squares fit of a*cos + b*sin + c. Returns { peak volts, phase in degrees, rest (rms) }.
    public static double[] Fit(double[] v, double rate, double f) {
        double w = 2 * Math.PI * f / rate; var m = new double[3, 4];
        for (int i = 0; i < v.Length; i++) { double[] x = { Math.Cos(w * i), Math.Sin(w * i), 1, v[i] }; for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) m[r, c] += x[r] * x[c]; }
        for (int p = 0; p < 3; p++) for (int r = 0; r < 3; r++) if (r != p) { double k = m[r, p] / m[p, p]; for (int c = p; c < 4; c++) m[r, c] -= k * m[p, c]; }
        double a = m[0, 3] / m[0, 0], b = m[1, 3] / m[1, 1], d = m[2, 3] / m[2, 2], s = 0; for (int i = 0; i < v.Length; i++) { double e = v[i] - a * Math.Cos(w * i) - b * Math.Sin(w * i) - d; s += e * e; }
        return new[] { Math.Sqrt(a * a + b * b), Math.Atan2(-b, a) * 180 / Math.PI, Math.Sqrt(s / v.Length) };
    }
    public static double Up125(double v) { double e = Math.Pow(10, Math.Floor(Math.Log10(v) + 1e-9)); foreach (var k in new[] { 1.0, 2, 5 }) if (k * e >= v * 0.9999) return k * e; return 10 * e; }
    static void Pause(double sec, Func<bool> stop) { for (var t = System.Diagnostics.Stopwatch.StartNew(); t.Elapsed.TotalSeconds < sec && !stop(); ) Thread.Sleep(20); }

    // Switches the output on only while measuring, always switches it off again and puts the other settings back. Returns null when cancelled.
    public static Response Run(Remote r, SweepPlan p, Func<double, bool> progress) {
        var freqs = p.Freqs(); int other = 1 - p.Out; if (p.Volts < 0.002 || p.Volts > 20) throw new IOException("The height has to be 0.002 to 20 V.");
        if (r.Get("DDS:SWITch") != "OFF") throw new IOException("The generator output is already on. Switch it off first, then start the sweep."); if (r.Get("DDS:BURSt:SWITch") == "ON") throw new IOException("Burst mode is on. Switch it off on the Generator page first.");
        var before = Preset.Read(r); bool run = r.Running, stopped = false; Exception fault = null; var o = new Response { Plan = p }; Func<bool> stop = () => stopped;
        try {
            var use = p.OneProbe ? new[] { p.Out } : new[] { other, p.Out }; double[] scale = new double[2], probe = new double[2]; Func<int, string> ch = c => "CHANnel" + (c + 1) + ":";
            for (int c = 0; c < 2; c++) r.Set(ch(c) + "DISPlay", use.Contains(c) ? "ON" : "OFF");
            foreach (var c in use) { r.Set(ch(c) + "COUPling", p.Ac ? "AC" : "DC"); r.Set(ch(c) + "BWLimit", "OFF"); r.Set(ch(c) + "INVert", "OFF"); r.Set(ch(c) + "OFFSet", "0"); probe[c] = r.Num(ch(c) + "PROBe"); scale[c] = Math.Max(0.002 * probe[c], Math.Min(10 * probe[c], Up125(p.Volts / 5))); r.Set(ch(c) + "SCALe", Remote.F(scale[c])); }
            foreach (var x in ("ACQuire:TYPE NORMal|ACQuire:POINts 4000|TIMebase:MODE MAIN|TIMebase:POSition 0|TRIGger:MODE EDGE|TRIGger:SWEep AUTO|TRIGger:EDGe:SLOPe RISIng|TRIGger:EDGe:LEVel 0|TRIGger:EDGe:SOURce CHANnel" + (use[0] + 1) + "|DDS:TYPE SINE|DDS:OFFSet 0|DDS:AMP " + Remote.F(p.Volts) + "|DDS:FREQ " + Remote.F(freqs[0])).Split('|')) { var k = x.Split(' '); r.Set(k[0], k[1]); }
            if (Math.Abs(r.Num("DDS:AMP") / p.Volts - 1) > 0.02) throw new IOException("The scope did not accept that height."); r.Running = true; r.Set("DDS:SWITch", "ON");
            for (int i = 0; i < freqs.Length && !stopped; i++) {
                double f = freqs[i], tb = Math.Max(2e-9, Up125(6 / (16 * f))); r.Set("DDS:FREQ", Remote.F(f)); r.Set("TIMebase:SCALe", Remote.F(tb)); double real = r.Num("DDS:FREQ"); if (Math.Abs(real / f - 1) > 0.01) throw new IOException("The scope did not accept " + f + " Hz."); f = real;
                Wave w = null; for (int t = 0; ; t++) {
                    Pause(16 * tb * 2.2 + 0.3, stop); w = Wave.Read(r, q => true); bool change = false;
                    foreach (var c in use) { int top = w.Raw[c].Max(x => Math.Abs((int)x - w.Off[c])); double lo = 0.002 * probe[c], hi = 10 * probe[c], want = scale[c]; if (top > 98) want = Up125(scale[c] * (top > 118 ? 3 : 1.5)); else if (top < 36) want = Up125(Math.Max(top, 1) / 25.0 * scale[c] / 3.7); want = Math.Max(lo, Math.Min(hi, want)); if (Math.Abs(want / scale[c] - 1) > 0.01) { scale[c] = want; r.Set(ch(c) + "SCALe", Remote.F(want)); change = true; } }
                    stopped = !progress((i + Math.Min(t + 1, 4) / 5.0) / freqs.Length); if (!change || t >= 6 || stopped) break;
                }
                if (stopped) break; if (w.Rate < 2.5 * f) throw new IOException("The scope samples too slowly for " + f + " Hz."); Func<int, double[]> vv = c => Fit(Enumerable.Range(0, w.N).Select(k => w.V(c, k)).ToArray(), w.Rate, f);
                foreach (var c in use) if (w.Raw[c].Max(x => Math.Abs((int)x - w.Off[c])) > 122) throw new IOException("CH" + (c + 1) + " is too large for the screen at " + f.ToString("0.#", Remote.Inv) + " Hz. Use a smaller height, or AC coupling if there is a DC voltage on it.");
                var b = vv(p.Out); var a = p.OneProbe ? new[] { p.Volts / 2, double.NaN, 0.0 } : vv(other); if (a[0] < 0.002 * probe[p.OneProbe ? p.Out : other] / 5) throw new IOException("No signal on CH" + (other + 1) + ". Connect it to the generator output.");
                var d = new Dot { F = f, In = a[0], Out = b[0], Db = 20 * Math.Log10(Math.Max(b[0], 1e-9) / a[0]), Phase = b[1] - a[1], Weak = b[0] < b[2] * 0.5 || b[0] < scale[p.Out] / 25 }; if (!double.IsNaN(d.Phase)) { double near = o.Dots.Count > 0 && !o.Dots[o.Dots.Count - 1].Weak ? o.Dots[o.Dots.Count - 1].Phase : 0; d.Phase -= 360 * Math.Round((d.Phase - near) / 360); } o.Dots.Add(d);
            }
        } catch (Exception e) { fault = e; }
        bool off = false; for (int i = 0; i < 3 && !off; i++) try { r.Set("DDS:SWITch", "OFF"); off = r.Get("DDS:SWITch") == "OFF"; } catch (Exception e) { fault = fault ?? e; }
        if (!off) throw new IOException("THE GENERATOR OUTPUT MAY STILL BE ON. Switch it off on the scope." + (fault == null ? "" : " " + fault.Message));
        bool g; var miss = Preset.Apply(r, before, out g); r.Running = run; if (fault != null) throw fault; if (miss.Count > 0) throw new IOException("Measured, but not every setting could be put back: " + string.Join("; ", miss)); return stopped ? null : o;
    }
    // Frequencies where the response passes 3 dB below its highest point
    public List<double> Corners() { var o = new List<double>(); if (Dots.Count < 2) return o; double k = Dots.Max(d => d.Db) - 3; for (int i = 1; i < Dots.Count; i++) { double a = Dots[i - 1].Db - k, b = Dots[i].Db - k; if (a * b < 0) o.Add(Dots[i - 1].F * Math.Pow(Dots[i].F / Dots[i - 1].F, a / (a - b))); } return o; }
    public void Csv(string f) {
        using (var o = new StreamWriter(f, false, new UTF8Encoding(false))) { o.WriteLine("# Frequency response, " + When.ToString("yyyy-MM-dd HH:mm:ss") + ", generator " + Plan.Volts.ToString(Remote.Inv) + " V peak to peak, " + What()); o.WriteLine("frequency_Hz,input_Vpp,output_Vpp,gain_dB,phase_deg,too_weak"); foreach (var d in Dots) o.WriteLine(string.Join(",", new[] { d.F, 2 * d.In, 2 * d.Out, d.Db }.Select(x => x.ToString("0.#####", Remote.Inv))) + "," + (double.IsNaN(d.Phase) ? "" : d.Phase.ToString("0.##", Remote.Inv)) + "," + (d.Weak ? "yes" : "")); }
    }
    string What() { return Plan.OneProbe ? "CH" + (Plan.Out + 1) + " compared with the generator setting" : "CH" + (Plan.Out + 1) + " compared with CH" + (2 - Plan.Out); }
    public static string Hz(double f) { return f >= 999500 ? (f / 1e6).ToString("0.###", Remote.Inv) + " MHz" : f >= 999.5 ? (f / 1e3).ToString("0.##", Remote.Inv) + " kHz" : f.ToString("0.#", Remote.Inv) + " Hz"; }
    public Bitmap Plot() {
        bool ph = !Plan.OneProbe; int W = 1400, H = ph ? 900 : 620, L = 90, R = 40, T = 90, gap = 50, B = 60, h1 = ph ? (H - T - B - gap) * 3 / 5 : H - T - B; var bmp = new Bitmap(W, H); double x0 = Math.Log10(Dots[0].F), x1 = Math.Log10(Dots[Dots.Count - 1].F); Func<double, float> X = f => (float)(L + (Math.Log10(f) - x0) / (x1 - x0) * (W - L - R));
        using (var g = Graphics.FromImage(bmp)) using (var f = new Font("Segoe UI", 11)) using (var big = new Font("Segoe UI", 15, FontStyle.Bold)) using (var grid = new Pen(Color.FromArgb(228, 228, 231))) using (var ink = new SolidBrush(Color.FromArgb(40, 40, 45))) using (var mid = new StringFormat { Alignment = StringAlignment.Center }) using (var rt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center }) {
            g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; var c3 = Corners(); g.DrawString("Frequency response", big, ink, L - 4, 12); g.DrawString(What() + (c3.Count > 0 ? ".  3 dB below the highest point at " + string.Join(", ", c3.Take(4).Select(Hz)) : ""), f, ink, L - 2, 44);
            Action<int, int, Func<Dot, double>, Color, string, double[], double> pane = (top, h, val, col, title, steps, least) => {
                var ok = Dots.Where(d => !d.Weak).Select(val).DefaultIfEmpty(0); double lo = ok.Min(), hi = ok.Max(), m = (lo + hi) / 2; if (hi - lo < least) { lo = m - least / 2; hi = m + least / 2; } double s = steps.FirstOrDefault(z => (hi - lo) / z <= 8); if (s == 0) s = steps[steps.Length - 1]; lo = Math.Floor(lo / s) * s; hi = Math.Ceiling(hi / s) * s; Func<double, float> Y = v => (float)(top + h - (v - lo) / (hi - lo) * h);
                for (double v = lo; v <= hi + s / 100; v += s) { g.DrawLine(grid, L, Y(v), W - R, Y(v)); g.DrawString(v.ToString("0.##", Remote.Inv), f, ink, L - 8, Y(v), rt); } g.DrawString(title, f, ink, L, top - 23);
                for (double e = Math.Floor(x0); e <= x1; e++) for (int k = 1; k < 10; k++) { double q = k * Math.Pow(10, e); if (q < Dots[0].F * 0.999 || q > Dots[Dots.Count - 1].F * 1.001) continue; g.DrawLine(grid, X(q), top, X(q), top + h); if (k == 1 || (x1 - x0 < 3.5 && (k == 2 || k == 5))) g.DrawString(Hz(q), f, ink, X(q), top + h + 4, mid); }
                g.SetClip(new Rectangle(L, top - 4, W - L - R + 5, h + 8)); using (var p = new Pen(col, 2.2f)) using (var br = new SolidBrush(col)) { p.LineJoin = LineJoin.Round; for (int i = 1; i < Dots.Count; i++) if (!Dots[i].Weak && !Dots[i - 1].Weak) g.DrawLine(p, X(Dots[i - 1].F), Y(val(Dots[i - 1])), X(Dots[i].F), Y(val(Dots[i]))); foreach (var d in Dots) if (!d.Weak) g.FillEllipse(br, X(d.F) - 3.5f, Y(val(d)) - 3.5f, 7, 7); } g.ResetClip();
            };
            pane(T, h1, d => d.Db, Color.FromArgb(215, 45, 45), "Gain (dB)", new[] { 0.5, 1, 2, 5, 10, 20, 50 }, 4); if (ph) pane(T + h1 + gap, H - T - B - gap - h1, d => d.Phase, Color.FromArgb(50, 125, 215), "Phase (degrees)", new double[] { 5, 15, 30, 45, 90, 180, 360 }, 30);
            if (Dots.Any(d => d.Weak)) g.DrawString(Dots.Count(d => d.Weak) + " points left out: signal too weak", f, ink, W - R - 270, 44);
        }
        return bmp;
    }
}
