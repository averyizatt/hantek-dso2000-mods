// Guided window: asks for each front-panel button and records the code the scope reports.
// On the scope it only listens to /dev/input/event0. Nothing is sent to the buttons and nothing is stored there.
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.IO.Ports; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Windows.Forms; using Microsoft.Win32;
class Learn : Form {
    static readonly string[] Items = {
        "HELP button","CH1 MENU button","CH2 MENU button","MATH MENU button","HORIZ MENU button","TRIG MENU button","FORCE TRIG button","MEASURE button","ACQUIRE button","UTILITY button","CURSOR button","DISPLAY button","SAVE/RECALL button","DECODE button","WAVE GEN button","BURST / GEN TRIG button","RUN/STOP button","SINGLE SEQ button","SAVE TO USB button",
        "Soft key beside the screen, 1 (top)","Soft key beside the screen, 2","Soft key beside the screen, 3","Soft key beside the screen, 4","Soft key beside the screen, 5","Soft key beside the screen, 6 or MENU ON/OFF",
        "V0 (multifunction) knob: one click LEFT","V0 (multifunction) knob: one click RIGHT","V0 (multifunction) knob: PRESS in",
        "CH1 VOLTS/DIV knob: one click LEFT","CH1 VOLTS/DIV knob: one click RIGHT","CH1 VOLTS/DIV knob: PRESS in","CH1 POSITION knob: one click LEFT","CH1 POSITION knob: one click RIGHT","CH1 POSITION knob: PRESS in",
        "CH2 VOLTS/DIV knob: one click LEFT","CH2 VOLTS/DIV knob: one click RIGHT","CH2 VOLTS/DIV knob: PRESS in","CH2 POSITION knob: one click LEFT","CH2 POSITION knob: one click RIGHT","CH2 POSITION knob: PRESS in",
        "SEC/DIV knob: one click LEFT","SEC/DIV knob: one click RIGHT","SEC/DIV knob: PRESS in","Horizontal POSITION knob: one click LEFT","Horizontal POSITION knob: one click RIGHT","Horizontal POSITION knob: PRESS in",
        "TRIGGER LEVEL knob: one click LEFT","TRIGGER LEVEL knob: one click RIGHT","TRIGGER LEVEL knob: PRESS in","AUTO SET button" };
    readonly string[] got = new string[Items.Length]; int at = 0; DateTime last = DateTime.MinValue; volatile bool stop; Thread th; readonly StringBuilder raw = new StringBuilder();
    readonly Label big = new Label { Dock = DockStyle.Top, Height = 120, Font = new Font("Segoe UI", 20, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White };
    readonly Label msg = new Label { Dock = DockStyle.Top, Height = 60, Font = new Font("Segoe UI", 11), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gainsboro };
    readonly ListBox list = new ListBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10), BackColor = Color.FromArgb(28, 28, 32), ForeColor = Color.Gainsboro, BorderStyle = BorderStyle.None, TabStop = false };
    static readonly string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "button_codes"); static string Src = "/dev/input/event0"; static int Auto = 0;
    Learn() {
        Text = "Learn the scope's buttons"; ClientSize = new Size(640, 560); StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(40, 40, 46);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(8) };
        Action<string, Action> add = (t, a) => { var b = new Button { Text = t, Width = 195, Height = 34, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10), TabStop = false }; b.Click += (s, e) => a(); bar.Controls.Add(b); };
        add("Go back one", () => { if (at > 0) { at--; got[at] = null; Show("Press it again."); } }); add("My scope doesn't have this", () => { if (at < Items.Length) { got[at] = "none"; at++; Show("Skipped."); } }); add("Save and finish", () => { Save(); Close(); });
        Controls.Add(list); Controls.Add(msg); Controls.Add(big); Controls.Add(bar); Show("Connecting to the scope...");
        Shown += (s, e) => { th = new Thread(Work) { IsBackground = true }; th.Start(); }; FormClosing += (s, e) => { Save(); stop = true; if (th != null) th.Join(4000); };
    }
    void Show(string m) {
        big.Text = at < Items.Length ? "Press:  " + Items[at] : "All done. Click \"Save and finish\"."; msg.Text = m + "\n" + Math.Min(at + 1, Items.Length) + " of " + Items.Length; list.BeginUpdate(); list.Items.Clear();
        for (int i = 0; i < Items.Length; i++) list.Items.Add((got[i] == null ? "      " : got[i] == "none" ? " -    " : " OK  ") + Items[i]); list.EndUpdate(); if (at < Items.Length) { list.SelectedIndex = at; list.TopIndex = Math.Max(0, at - 5); }
    }
    void Event(int type, int code, int val) {
        raw.AppendLine(DateTime.Now.ToString("HH:mm:ss.fff") + " type " + type + " code " + code + " value " + val + "  asked: " + (at < Items.Length ? Items[at] : "-"));
        if ((type != 1 && type != 2) || (type == 1 && val != 1) || at >= Items.Length) return;
        var now = DateTime.Now; bool soon = (now - last).TotalMilliseconds < 350 && Auto == 0; last = now; if (soon) return;   // extra clicks of the same turn
        string c = type + "," + code + (type == 2 ? "," + Math.Sign(val) : ""); int was = Array.IndexOf(got, c); if (was >= 0) { Show("That was \"" + Items[was] + "\", already recorded. Try again, or click the middle button."); return; }
        got[at] = c; at++; Show("Got it."); Save();
    }
    void Save() { try { Directory.CreateDirectory(Dir); var o = new StringBuilder(); for (int i = 0; i < Items.Length; i++) if (got[i] != null) o.AppendLine(got[i] + "\t" + Items[i]); File.WriteAllText(Path.Combine(Dir, "codes.txt"), o.ToString()); File.WriteAllText(Path.Combine(Dir, "raw_log.txt"), raw.ToString()); } catch (Exception e) { msg.Text = "Could not save the codes: " + e.Message; } }
    static string Port() { var live = new HashSet<string>(SerialPort.GetPortNames(), StringComparer.OrdinalIgnoreCase); using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_049F&PID_505E&MI_00")) { if (k == null) return null; foreach (var s in k.GetSubKeyNames()) using (var q = k.OpenSubKey(s + @"\Device Parameters")) { var n = q == null ? null : q.GetValue("PortName") as string; if (n != null && live.Contains(n)) return n; } } return null; }
    static string WaitFor(SerialPort p, string re, int ms) { var b = new StringBuilder(); var e = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < e) { b.Append(p.ReadExisting()); if (Regex.IsMatch(b.ToString(), re)) return b.ToString(); Thread.Sleep(15); } return null; }
    void Ui(Action a) { try { if (!stop && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
    void Work() {
        while (!stop) {
            SerialPort p = null;
            try {
                var n = Port(); if (n == null) throw new IOException("Scope not found. Is it on, with the rear USB cable connected?");
                p = new SerialPort(n, 115200) { DtrEnable = true, Encoding = Encoding.GetEncoding(28591), WriteTimeout = 3000 }; p.Open(); p.DiscardInBuffer(); string r = null; for (int i = 0; i < 4 && r == null; i++) { p.Write("\n"); r = WaitFor(p, @"(login: |[#$] )$", 3000); }
                if (r == null) throw new IOException("The scope did not answer"); Thread.Sleep(150); r += p.ReadExisting(); if (Regex.IsMatch(r, "login: $")) { p.Write("root\n"); if (WaitFor(p, @"[#$] $", 8000) == null) throw new IOException("Login did not work"); }
                // the listener ends when this window says so, or after 20 s without a sign of life from it
                p.Write("stty raw -echo; cat " + Src + " & K=$!; echo RE\"\"ADY; while read -t 20 c; do [ \"$c\" = k ] || break; done; kill $K 2>/dev/null; stty sane; exit\n"); if (WaitFor(p, "READY\n$", 5000) == null && Auto == 0) throw new IOException("The scope did not start listening");
                Ui(() => Show("Connected. Press what it says on the scope itself.")); var buf = new List<byte>(); var t = DateTime.MinValue;
                while (!stop) {
                    if ((DateTime.Now - t).TotalSeconds > 5) { p.Write("k\n"); t = DateTime.Now; }
                    int k = p.BytesToRead; if (k == 0) { Thread.Sleep(10); continue; } var x = new byte[k]; k = p.Read(x, 0, k); for (int i = 0; i < k; i++) buf.Add(x[i]);
                    while (buf.Count >= 16) { var e = buf.GetRange(0, 16).ToArray(); buf.RemoveRange(0, 16); int ty = BitConverter.ToUInt16(e, 8), co = BitConverter.ToUInt16(e, 10), v = BitConverter.ToInt32(e, 12); Ui(() => Event(ty, co, v)); }
                }
            } catch (UnauthorizedAccessException) { Ui(() => Show("The live view is open. Please close it first.")); } catch (Exception e) { var m = e.Message; Ui(() => Show(m)); }
            finally { if (p != null) { try { p.Write("q\n"); Thread.Sleep(250); } catch { } try { p.Close(); } catch { } } }
            for (int i = 0; i < 30 && !stop; i++) Thread.Sleep(50);
        }
    }
    [STAThread] static void Main(string[] a) { if (a.Length == 2) { Src = a[0]; Auto = int.Parse(a[1]); } Application.EnableVisualStyles(); var f = new Learn(); if (Auto > 0) { var t = new System.Windows.Forms.Timer { Interval = Auto * 1000 }; t.Tick += (s, e) => f.Close(); t.Start(); } Application.Run(f); }
}
