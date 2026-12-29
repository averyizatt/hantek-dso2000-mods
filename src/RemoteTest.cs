// "Scope live view.exe" /remotetest <folder>: checks presets and waveform saving against the real scope, then puts every setting back.
using System; using System.Collections.Generic; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Text;
static class RemoteTest {
    // Repeats questions and waveform reads while pictures are fetched as fast as possible, like the live view does. The scope is stopped meanwhile so every waveform must be identical.
    public static int Stress(string file, int secs) {
        var o = new StringBuilder(); int n = 0, bad = 0, wrong = 0, frames = 0, broken = 0, waves = 0, diff = 0, zero = 0; bool end = false; var t = System.Diagnostics.Stopwatch.StartNew(); List<string> first = null; Wave w0 = null;
        var th = new System.Threading.Thread(() => { try { using (var s = new Scope()) { s.Open(Scope.FindPort()); while (!end) if (Cable.Picture(() => s.Frame()) == null) broken++; else frames++; } } catch (Exception e) { lock (o) o.AppendLine("picture: " + e.Message); broken++; } }); th.Start(); System.Threading.Thread.Sleep(2500);
        try { using (var r = new Remote()) { bool run = r.Running; r.Running = false; System.Threading.Thread.Sleep(300);
            try { while (t.Elapsed.TotalSeconds < secs) try { var x = Preset.Read(r); if (first == null) first = x; else if (!x.SequenceEqual(first)) wrong++; n++; for (int k = 0; k < 4; k++) { var w = Wave.Read(r, q => true); waves++; for (int c = 0; c < 2; c++) if (w.On[c]) { for (int i = 16, z = 0; i < w.N; i++) { z = w.Raw[c][i] == 0 ? z + 1 : 0; if (z == 32) zero++; } if (w0 != null && !w.Raw[c].SequenceEqual(w0.Raw[c])) diff++; } if (w0 == null) w0 = w; } } catch (Exception e) { bad++; lock (o) o.AppendLine(t.Elapsed.TotalSeconds.ToString("0.0") + " s: " + e.Message); } } finally { r.Running = run; }
            o.Insert(0, "setting rounds " + n + ", wrong values " + wrong + ", waveforms " + waves + ", different " + diff + ", runs of zeros " + zero + ", errors shown " + bad + ", retries " + r.Retries + ", pictures " + frames + ", damaged pictures " + broken + "\r\n"); } } catch (Exception e) { bad++; o.AppendLine("ERROR " + e.Message); }
        end = true; th.Join(5000); foreach (var q in Remote.Odd.Take(8)) o.AppendLine("odd: " + q); File.WriteAllText(file, o.ToString()); return bad + wrong + diff;
    }
    // Generator wired to CH1 only: 1 kHz, 2 V peak to peak sine through a 10x probe. Burst mode must be off. Always switches the output off and puts the settings back.
    public static int Gen(string dir) {
        var o = new StringBuilder(); int bad = 0; bool g; Directory.CreateDirectory(dir);
        try { using (var r = new Remote()) { var before = Preset.Read(r); bool run = r.Running; o.AppendLine("output before: " + r.Get("DDS:SWITch"));
            try {
                foreach (var x in "CHANnel1:PROBe 10|CHANnel1:DISPlay ON|CHANnel2:DISPlay OFF|CHANnel1:COUPling DC|CHANnel1:SCALe 0.5|CHANnel1:OFFSet 0|TIMebase:SCALe 5.0e-04|TIMebase:POSition 0|ACQuire:POINts 4000|TRIGger:MODE EDGE|TRIGger:EDGe:SOURce CHANnel1|TRIGger:EDGe:SLOPe RISIng|TRIGger:EDGe:LEVel 0|TRIGger:SWEep AUTO|DDS:TYPE SINE|DDS:FREQ 1000|DDS:AMP 2|DDS:OFFSet 0".Split('|')) { var k = x.Split(' '); r.Set(k[0], k[1]); }
                o.AppendLine("generator set to: " + string.Join(", ", r.GetMany(new[] { "DDS:TYPE", "DDS:FREQ", "DDS:AMP", "DDS:OFFSet" }).Values)); r.Running = true; r.Set("DDS:SWITch", "ON"); o.AppendLine("output during: " + r.Get("DDS:SWITch"));
                foreach (var p in new[] { "0", "2.5e-04", "-2.5e-04" }) { r.Set("TIMebase:POSition", p); System.Threading.Thread.Sleep(1200); o.AppendLine("trigger " + r.Get("TRIGger:STATus") + ", position " + r.Get("TIMebase:POSition")); var w = Wave.Read(r, q => true); var f = Path.Combine(dir, "sine_pos_" + p); w.Csv(f + ".csv"); using (var b = w.Plot()) b.Save(f + ".png", ImageFormat.Png); }
            } catch (Exception e) { bad++; o.AppendLine("ERROR " + e.Message); }
            finally { for (int i = 0; i < 3; i++) try { r.Set("DDS:SWITch", "OFF"); if (r.Get("DDS:SWITch") == "OFF") break; } catch (Exception e) { o.AppendLine("switching off: " + e.Message); } o.AppendLine("output after: " + r.Get("DDS:SWITch")); var m = Preset.Apply(r, before, out g); r.Running = run; bool same = m.Count == 0 && Preset.Read(r).SequenceEqual(before); if (!same) bad++; o.AppendLine("settings put back: " + same + " " + string.Join("; ", m)); }
        } } catch (Exception e) { bad++; o.AppendLine("ERROR " + e.Message); }
        File.WriteAllText(Path.Combine(dir, "gen.txt"), o.ToString()); return bad;
    }
    // Generator wired to CH1 only. Plays two shapes at 1 kHz, 2 V peak to peak through a 10x probe and compares what comes back. With send = false it uses what the scope already has. Always switches the output off and puts the settings back.
    public static int Shape(string dir, bool send) {
        var o = new StringBuilder(); int bad = 0; bool g; Directory.CreateDirectory(dir);
        try { using (var r = new Remote()) { var before = Preset.Read(r); bool run = r.Running; o.AppendLine("output before: " + r.Get("DDS:SWITch")); if (r.Get("DDS:SWITch") != "OFF") throw new IOException("The output is on already; nothing was changed.");
            try {
                foreach (var x in "CHANnel1:PROBe 10|CHANnel1:DISPlay ON|CHANnel2:DISPlay OFF|CHANnel1:COUPling DC|CHANnel1:SCALe 0.5|CHANnel1:OFFSet 0|TIMebase:SCALe 2.0e-04|TIMebase:POSition 0|ACQuire:POINts 4000|TRIGger:MODE EDGE|TRIGger:EDGe:SOURce CHANnel1|TRIGger:EDGe:SLOPe RISIng|TRIGger:EDGe:LEVel 0.3|TRIGger:SWEep AUTO|DDS:FREQ 1000|DDS:AMP 2|DDS:OFFSet 0".Split('|')) { var k = x.Split(' '); r.Set(k[0], k[1]); }
                r.Running = true; var names = new[] { "Heartbeat", "Stairs" };
                for (int s = 1; s <= 2; s++) {
                    var y = Shapes.Make(names[s - 1]); var t = System.Diagnostics.Stopwatch.StartNew(); if (send) r.Shape(s, Shapes.Codes(y)); else r.Set("DDS:TYPE", "ARB" + s); o.AppendLine(names[s - 1] + (send ? " sent in " + t.Elapsed.TotalSeconds.ToString("0.0") + " s" : " already stored") + ", output " + r.Get("DDS:SWITch"));
                    r.Set("DDS:SWITch", "ON"); System.Threading.Thread.Sleep(1200); var w = Wave.Read(r, q => true); r.Set("DDS:SWITch", "OFF"); var f = Path.Combine(dir, names[s - 1]); w.Csv(f + ".csv"); using (var b = w.Plot()) b.Save(f + ".png", ImageFormat.Png);
                    double best = -2; int at = 0; var v = Enumerable.Range(0, w.N).Select(i => w.V(0, i)).ToArray(); double mv = v.Average(), sv = Math.Sqrt(v.Average(x => (x - mv) * (x - mv))); for (int sh = 0; sh < 4096; sh += 4) { double sx = 0, sxx = 0, sxy = 0; for (int i = 0; i < w.N; i++) { double ph = w.T(i) * 1000 + sh / 4096.0; double x = y[(int)((ph - Math.Floor(ph)) * 4096) & 4095]; sx += x; sxx += x * x; sxy += x * v[i]; } double n = w.N, c = (sxy / n - sx / n * mv) / Math.Sqrt(sxx / n - sx / n * sx / n) / Math.Max(sv, 1e-9); if (c > best) { best = c; at = sh; } }
                    bool ok = best > 0.98 && v.Max() - v.Min() > 1.7 && v.Max() - v.Min() < 2.8; /* 2 V plus the spike a probe adds at steep edges; the scope's own square wave shows the same spike */ if (!ok) bad++; o.AppendLine((ok ? "PASS " : "FAIL ") + names[s - 1] + ": match " + best.ToString("0.0000") + " (1 is perfect), height " + (v.Max() - v.Min()).ToString("0.00") + " V, samples " + w.N);
                }
            } catch (Exception e) { bad++; o.AppendLine("ERROR " + e.Message); }
            finally { for (int i = 0; i < 3; i++) try { r.Set("DDS:SWITch", "OFF"); if (r.Get("DDS:SWITch") == "OFF") break; } catch (Exception e) { o.AppendLine("switching off: " + e.Message); } o.AppendLine("output after: " + r.Get("DDS:SWITch")); var m = Preset.Apply(r, before, out g); r.Running = run; bool same = m.Count == 0 && Preset.Read(r).SequenceEqual(before); if (!same) bad++; o.AppendLine("settings put back: " + same + " " + string.Join("; ", m)); }
        } } catch (Exception e) { bad++; o.AppendLine("ERROR " + e.Message); }
        File.WriteAllText(Path.Combine(dir, "shape.txt"), o.ToString()); return bad;
    }
    // The fit against made-up signals first; then real sweeps with the generator wired to CH1 only through a 10x probe and nothing on CH2.
    public static int Sweep(string dir) {
        var o = new StringBuilder(); int bad = 0; Action<string, bool, string> ck = (n, ok, d) => { if (!ok) bad++; o.AppendLine((ok ? "PASS " : "FAIL ") + n + "  " + d); }; Directory.CreateDirectory(dir);
        var rnd = new Random(1); double worst = 0, worstP = 0; foreach (var x in new[] { 0.1, 0.5, 1, 3, 10 }) { int n = 4000; double rate = n / 7.3, fc = 1; double g = 1 / Math.Sqrt(1 + x * x), ph = -Math.Atan(x); Func<double, double, double[]> sig = (a, p) => Enumerable.Range(0, n).Select(i => Math.Round((a * Math.Cos(2 * Math.PI * fc * i / rate + p) + 0.02 * (rnd.NextDouble() - 0.5)) / (a / 80)) * (a / 80) + 0.3).ToArray(); var u = Response.Fit(sig(1, 0.7), rate, fc); var v = Response.Fit(sig(g, 0.7 + ph), rate, fc); worst = Math.Max(worst, Math.Abs(20 * Math.Log10(v[0] / u[0] / g))); worstP = Math.Max(worstP, Math.Abs(v[1] - u[1] - ph * 180 / Math.PI)); }
        ck("fit finds a simulated RC filter", worst < 0.05 && worstP < 0.5, "worst error " + worst.ToString("0.000") + " dB, " + worstP.ToString("0.00") + " degrees");
        var rc = new Response { Plan = new SweepPlan() }; foreach (var f in rc.Plan.Freqs()) rc.Dots.Add(new Response.Dot { F = f, In = 1, Out = 1, Db = -10 * Math.Log10(1 + f * f / 1e6), Phase = -Math.Atan(f / 1000) * 180 / Math.PI }); using (var b = rc.Plot()) b.Save(Path.Combine(dir, "example_rc.png"), ImageFormat.Png); ck("3 dB point of a 1 kHz filter", rc.Corners().Count == 1 && Math.Abs(rc.Corners()[0] - 1000) < 15, string.Join(",", rc.Corners()));
        try { using (var r = new Remote()) {
            var before = Preset.Read(r); bool run = r.Running, g; try {
                r.Set("CHANnel1:PROBe", "10"); r.Set("CHANnel2:PROBe", "10"); var mid = Preset.Read(r); var t = System.Diagnostics.Stopwatch.StartNew();
                var a = Response.Run(r, new SweepPlan { From = 20, To = 1e6, Points = 11, Volts = 2, Out = 0, OneProbe = true }, q => true); a.Csv(Path.Combine(dir, "direct.csv")); using (var b = a.Plot()) b.Save(Path.Combine(dir, "direct.png"), ImageFormat.Png);
                ck("generator straight into CH1 is flat", a.Dots.All(d => Math.Abs(d.Db) < 1.5 && !d.Weak), a.Dots.Min(d => d.Db).ToString("0.00") + " to " + a.Dots.Max(d => d.Db).ToString("0.00") + " dB, " + (t.Elapsed.TotalSeconds / a.Dots.Count).ToString("0.0") + " s a point");
                ck("output off, settings back", r.Get("DDS:SWITch") == "OFF" && Preset.Read(r).SequenceEqual(mid), "");
                var c = Response.Run(r, new SweepPlan { From = 1000, To = 10000, Points = 3, Volts = 2 }, q => true); c.Csv(Path.Combine(dir, "ch2_open.csv")); ck("nothing on CH2 reads as very small", c.Dots.All(d => d.Db < -35), string.Join(", ", c.Dots.Select(d => d.Db.ToString("0") + (d.Weak ? " weak" : ""))));
                int k = 0; var n = Response.Run(r, new SweepPlan { From = 1000, To = 10000, Points = 3, Volts = 2 }, q => ++k < 2); ck("cancel switches off and puts back", n == null && r.Get("DDS:SWITch") == "OFF" && Preset.Read(r).SequenceEqual(mid), "");
            } finally { if (r.Get("DDS:SWITch") == "ON") r.Set("DDS:SWITch", "OFF"); var m = Preset.Apply(r, before, out g); r.Running = run; ck("everything put back", m.Count == 0 && Preset.Read(r).SequenceEqual(before) && r.Get("DDS:SWITch") == "OFF", string.Join("; ", m)); }
        } } catch (Exception e) { bad++; o.AppendLine("ERROR " + e); }
        File.WriteAllText(Path.Combine(dir, "sweep.txt"), o.ToString()); return bad;
    }
    public static int Run(string dir) {
        var o = new StringBuilder(); int bad = 0; Action<string, bool, string> ck = (n, ok, d) => { if (!ok) bad++; o.AppendLine((ok ? "PASS " : "FAIL ") + n + "  " + d); }; Directory.CreateDirectory(dir);
        try { using (var r = new Remote()) {
            o.AppendLine(r.Id); var before = Preset.Read(r); bool run = r.Running; File.WriteAllLines(Path.Combine(dir, "before.txt"), before); bool g;
            try {
                r.Set("CHANnel1:PROBe", "10"); r.Set("CHANnel2:DISPlay", "ON"); r.Set("CHANnel1:SCALe", "2"); r.Set("CHANnel1:OFFSet", "3"); r.Set("CHANnel2:SCALe", "0.5"); r.Set("CHANnel2:OFFSet", "-1"); r.Set("CHANnel2:COUPling", "AC"); r.Set("TIMebase:SCALe", "2.0e-04"); r.Set("TRIGger:EDGe:SOURce", "CHANnel2"); r.Set("TRIGger:EDGe:SLOPe", "FALLing"); r.Set("TRIGger:EDGe:LEVel", "0.3"); r.Set("DDS:FREQ", "5000"); r.Set("ACQuire:POINts", "40000");
                var a = Preset.Read(r); var many = r.GetMany(a.Select(x => x.Split('\t')[0])); ck("batched reads match single reads", many.All(x => r.Get(x.Key) == x.Value), many.Count + " settings"); var tl = System.Diagnostics.Stopwatch.StartNew(); ck("test settings differ", a.Except(before).Count() > 9, a.Except(before).Count() + " changed");
                var miss = Preset.Apply(r, before, out g); o.AppendLine("INFO preset load took " + tl.Elapsed.TotalSeconds.ToString("0.0") + " s"); ck("preset 1 loads", miss.Count == 0 && Preset.Read(r).SequenceEqual(before), string.Join("; ", miss)); miss = Preset.Apply(r, a, out g); ck("preset 2 loads", miss.Count == 0 && Preset.Read(r).SequenceEqual(a), string.Join("; ", miss));
                System.Threading.Thread.Sleep(1000); var t = System.Diagnostics.Stopwatch.StartNew(); var w = Wave.Read(r, q => true); double sec = t.Elapsed.TotalSeconds; ck("two channels, 40K", w.N == 40000 && w.On[0] && w.On[1], w.N + " samples in " + sec.ToString("0.0") + " s, rate " + w.Rate);
                double m0 = w.Raw[0].Average(x => (double)x), m1 = w.Raw[1].Average(x => (double)x); ck("channels not mixed up", Math.Abs(m0 - 37.5) < 4 && Math.Abs(m1 + 50) < 4, "raw means " + m0.ToString("0.0") + " (offset 37.5), " + m1.ToString("0.0") + " (offset -50)"); ck("volts near zero, nothing connected", Math.Abs((m0 - w.Off[0]) / 25 * w.Scale[0]) < 0.3 && Math.Abs((m1 - w.Off[1]) / 25 * w.Scale[1]) < 0.05, ""); ck("scope runs again", r.Running, "");
                var f = Path.Combine(dir, "two"); w.Csv(f + ".csv"); using (var b = w.Plot()) b.Save(f + ".png", ImageFormat.Png); ck("CSV rows", File.ReadLines(f + ".csv").Count(x => x[0] != '#') == 40001, "");
                int n = 0; var c = Wave.Read(r, q => ++n < 5); ck("cancel", c == null && r.Running, ""); w = Wave.Read(r, q => true); ck("read after cancel", w.N == 40000, "");
                double[] seq = { 2e-9, 5e-9, 1e-8, 2e-8, 5e-8, 1e-7 }; bool okS = true; for (int i = 0; i < 5; i++) okS &= Math.Abs(Remote.Step125(seq[i], 1) / seq[i + 1] - 1) < 1e-6 && Math.Abs(Remote.Step125(seq[i + 1], -1) / seq[i] - 1) < 1e-6; ck("1-2-5 steps", okS, "");
                r.Set("TIMebase:SCALe", Remote.F(Remote.Step125(r.Num("TIMebase:SCALe"), 1))); ck("time step on scope", Math.Abs(r.Num("TIMebase:SCALe") - 5e-4) < 1e-9, r.Get("TIMebase:SCALe"));
                r.Running = false; ck("stop", !r.Running, ""); r.Set("TRIGger:SWEep", "SINGle"); r.Running = true; r.Set("TRIGger:FORCe", "1"); System.Threading.Thread.Sleep(700); o.AppendLine("INFO after single+force: running " + r.Running); 
                r.Set("TRIGger:SWEep", "AUTO"); r.Running = true; r.Set("AUToset", "1"); System.Threading.Thread.Sleep(4000); var z = Preset.Read(r); o.AppendLine("INFO auto set changed: " + string.Join(" | ", z.Except(a)).Replace('\t', ' '));
                ck("generator output untouched", r.Get("DDS:SWITch") == "OFF", "");
            } finally { var miss = Preset.Apply(r, before, out g); r.Running = run; ck("everything put back", miss.Count == 0 && Preset.Read(r).SequenceEqual(before) && r.Running == run, string.Join("; ", miss)); }
        } } catch (Exception e) { bad++; o.AppendLine("ERROR " + e); }
        File.WriteAllText(Path.Combine(dir, "result.txt"), o.ToString()); return bad;
    }
}
