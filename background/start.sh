#!/bin/sh
# Starts the scope's program with the picture behind the trace. Started by /dso/app/app.
# The first start is a trial: if it was not confirmed, the next start leaves the picture out.
P=/dso/app/plotbg; L=$P/plotbg.so; use=1; cd /dso/app
# A restart runs the start-up scripts once more while shutting down, so only starts soon after power-on count.
if [ -f $P/trial ] && [ "$(cut -d. -f1 /proc/uptime)" -lt 30 ]; then if [ -f $P/booted ]; then use=0; else : > $P/booted; sync; fi; fi
if [ $use = 1 ] && [ -f $L ] && [ -f $P/plotbg.565 ]; then export PLOTBG_FILE=$P/plotbg.565 LD_PRELOAD=$L; fi
exec ./phoenix
