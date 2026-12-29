/* Puts a picture behind the trace on a Hantek DSO2000, and makes a white CH2 trace really white. Loaded next to the scope's program with LD_PRELOAD; changes no Hantek file.
 *
 * libanolis keeps a finished plot background (black with the grid) and copies it into the plot before every redraw.
 * This stands in front of that copy. Black dots of the background are replaced by the picture, so grid and traces stay on top.
 * That is only done again after the scope has rebuilt the background, so it costs almost nothing per redraw.
 * Picture: PLOTBG_FILE, 800x480, 16 bits per dot with red and blue exchanged, no header. A missing or wrong file means a normal black background. */
#define _GNU_SOURCE
#include <dlfcn.h>
#include <fcntl.h>
#include <stdlib.h>
#include <unistd.h>
#define W 800
#define H 480
#define PLOTBG_FILE "/dso/app/plotbg/plotbg.565"
#define INT(p, o) (*(int *)((char *)(p) + (o)))
#define PTR(p, o) (*(unsigned short **)((char *)(p) + (o)))
enum { P_WIDTH = 0x9c, P_HEIGHT = 0xa0, P_BACKGROUND = 0xb0 };   /* libanolis of software 3.0.1 (250509) */

static unsigned short pic[W * H];
static int state;   /* 0 = not looked yet, 1 = picture loaded, -1 = none */

/* the programs that phoenix starts do not need this library */
__attribute__((constructor)) static void start(void) { unsetenv("LD_PRELOAD"); }

static void load(void) {
    const char *e = getenv("PLOTBG_FILE"); int f = open(e ? e : PLOTBG_FILE, O_RDONLY), n = 0, k; state = -1; if (f < 0) return;
    while (n < (int)sizeof pic && (k = read(f, (char *)pic + n, sizeof pic - n)) > 0) n += k;
    if (n == (int)sizeof pic && read(f, &k, 1) == 0) state = 1;
    close(f);
    for (k = 0; k < W * H; k++) if (!pic[k]) pic[k] = 0x0020;   /* the darkest green, so a filled dot is never plain black */
}

int anolis_wave_plot_backgroud(void *plot) {
    static int (*real)(void *);
    if (!real) real = (int (*)(void *))dlsym(RTLD_NEXT, "anolis_wave_plot_backgroud");
    if (!state) load();
    if (plot && state > 0) {
        int w = INT(plot, P_WIDTH), h = INT(plot, P_HEIGHT), x, y; unsigned short *bg = PTR(plot, P_BACKGROUND);
        if (bg && w > 0 && h > 0 && w <= W && h <= H) {
            int fresh = 0;
            for (y = 3; y < h && !fresh; y += 37) for (x = 5; x < w; x += 61) if (!bg[y * w + x]) { fresh = 1; break; }
            if (fresh) for (y = 0; y < h; y++) { unsigned short *b = bg + y * w, *s = pic + (y + (H - h) / 2) * W + (W - w) / 2; for (x = 0; x < w; x++) if (!b[x]) b[x] = s[x]; }
        }
    }
    return real ? real(plot) : -1;
}

/* Traces: libanolis keeps only the hue of a trace colour and sets the lightness from the intensity (50%), so a white trace comes out mid-grey.
 * If CH2's colour has come out as exactly that grey, it is made twice as light, which is white. Coloured traces are left alone. */
enum { P_INTENSITY = 0xbc, P_TRACE_COLOURS = 0x69a3d, CH2 = 1 };

void anolis_wave_plot_set_chn_wave_color(void *plot, int chn, unsigned colour) {
    static void (*real)(void *, int, unsigned);
    if (!real) real = (void (*)(void *, int, unsigned))dlsym(RTLD_NEXT, "anolis_wave_plot_set_chn_wave_color");
    if (!real) return;
    real(plot, chn, colour);
    if (plot && chn == CH2) {
        unsigned char *c = (unsigned char *)plot + P_TRACE_COLOURS + 4 * chn; int grey = INT(plot, P_INTENSITY) * 255 / 100;
        if (grey < 1 || grey > 255 || c[0] != c[1] || c[1] != c[2] || c[0] > grey + 1 || c[0] < grey - 1) return;   /* a real colour, or another software version */
        c[0] = c[1] = c[2] = grey > 127 ? 255 : 2 * grey + 1;
    }
}
