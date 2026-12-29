#!/bin/sh
# Theme safety net: the first start with a new theme is a trial. If it was never
# confirmed, the next start puts the original program and icons back.
PATH=/bin:/sbin:/usr/bin:/usr/sbin; export PATH
T=$ROOT/dso/app/theme
# A restart runs the start-up scripts once more while shutting down, so only starts soon after power-on count.
if [ -f $T/trial ] && [ "$(cut -d. -f1 ${UPTIME:-/proc/uptime})" -lt 30 ]; then
  if [ -f $T/booted ]; then sh $T/theme.sh undo > $T/last_undo.log 2>&1
  else : > $T/booted; sync; fi
fi
