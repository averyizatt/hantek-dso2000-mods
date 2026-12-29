// Custom generator shapes: 4096 points from -1 (lowest) to +1 (highest), drawn with the mouse, picked from a list or read from a file.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Globalization; using System.IO; using System.Linq; using System.Windows.Forms;

static class Shapes {
    public const int N = 4096;
    static double G(double x, double c, double w, double a) { return a * Math.Exp(-Math.Pow((x - c) / w, 2)); }
    public static readonly string[] Names = { "Heartbeat", "Stairs", "Ringing", "Bumps", "Double pulse", "Two tones", "Sine", "Flat" };
    public static double[] Make(string n) {
        Func<double, double> f; double p2 = 2 * Math.PI;
        switch (n) {
            case "Heartbeat": f = x => G(x, .2, .03, .15) - G(x, .36, .008, .15) + G(x, .39, .01, 1) - G(x, .42, .01, .3) + G(x, .62, .05, .3); break;
            case "Stairs": f = x => Math.Floor(x * 8); break;
            case "Ringing": f = x => x < .1 ? 0 : Math.Exp(-(x - .1) * 6) * Math.Sin(p2 * 12 * (x - .1)); break;
            case "Bumps": f = x => Math.Abs(Math.Sin(p2 * x)); break;
            case "Double pulse": f = x => (x > .2 && x < .3) || (x > .4 && x < .6) ? 1 : 0; break;
            case "Two tones": f = x => Math.Sin(p2 * 3 * x) + .6 * Math.Sin(p2 * 10 * x); break;
            case "Sine": f = x => Math.Sin(p2 * x); break;
            default: return new double[N];
        }
        return Fit(Enumerable.Range(0, N).Select(i => f((double)i / N)).ToArray());
    }
    // stretches a shape to the full height; a flat one becomes the middle line
    public static double[] Fit(double[] y) { double lo = y.Min(), hi = y.Max(); return y.Select(v => hi - lo < 1e-12 ? 0 : (v - lo) / (hi - lo) * 2 - 1).ToArray(); }
    public static ushort[] Codes(double[] y) { if (y.Length != N) throw new InvalidDataException("A shape needs " + N + " points"); return y.Select(v => (ushort)Math.Round((Math.Max(-1, Math.Min(1, v)) + 1) / 2 * 4095)).ToArray(); }
    // The last number on every line, so "voltage" and "time,voltage" both work. Lines without a number at the end are skipped.
    public static double[] Load(string file) {
        var v = new List<double>(); foreach (var l in File.ReadLines(file)) { if (l.StartsWith("#")) continue; double d; var c = l.Split(new[] { ',', ';', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries); if (c.Length > 0 && double.TryParse(c[c.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) && !double.IsInfinity(d)) v.Add(d); if (v.Count > 5000000) break; }
        if (v.Count < 2) throw new InvalidDataException("No list of numbers was found in that file");
        return Fit(Enumerable.Range(0, N).Select(i => { double p = (double)i * (v.Count - 1) / (N - 1); int a = Math.Min((int)p, v.Count - 2); return v[a] + (v[a + 1] - v[a]) * (p - a); }).ToArray());
    }
}
class ShapeBox : Control {
    public double[] Y = Shapes.Make("Heartbeat"); Point last; bool down;
    public ShapeBox() { DoubleBuffered = true; BackColor = Color.FromArgb(18, 18, 20); Cursor = Cursors.Cross; }
    double V(int y) { return Math.Max(-1, Math.Min(1, 1 - 2.0 * (y - 4) / Math.Max(1, Height - 9))); }
    int I(int x) { return Math.Max(0, Math.Min(Shapes.N - 1, (int)((long)x * Shapes.N / Math.Max(1, Width - 1)))); }
    // fills in every point between two mouse positions
    public void Line(Point a, Point b) { int i = I(a.X), j = I(b.X); double p = V(a.Y), q = V(b.Y); if (i > j) { int t = i; i = j; j = t; double u = p; p = q; q = u; } for (int k = i; k <= j; k++) Y[k] = j == i ? V(b.Y) : p + (q - p) * (k - i) / (j - i); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; down = true; last = e.Location; Line(last, new Point(last.X + 1, last.Y)); }
    protected override void OnMouseMove(MouseEventArgs e) { if (!down) return; Line(last, e.Location); last = e.Location; }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; }
    public void Smooth() { const int R = 40; var o = new double[Shapes.N]; for (int i = 0; i < o.Length; i++) { double s = 0; for (int k = -R; k <= R; k++) s += Y[(i + k + Shapes.N) % Shapes.N]; o[i] = s / (2 * R + 1); } Y = o; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; using (var p = new Pen(Color.FromArgb(52, 52, 56))) { for (int i = 0; i <= 8; i++) { int x = i * (Width - 1) / 8; g.DrawLine(p, x, 0, x, Height); } for (int i = 0; i <= 4; i++) { int y = 4 + i * (Height - 9) / 4; g.DrawLine(p, 0, y, Width, y); } }
        var pt = new PointF[Shapes.N / 4]; for (int i = 0; i < pt.Length; i++) pt[i] = new PointF((float)i * 4 / Shapes.N * (Width - 1), (float)(4 + (1 - Y[i * 4]) / 2 * (Height - 9))); g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = new Pen(Color.FromArgb(240, 70, 70), 1.8f)) g.DrawLines(p, pt);
    }
}
