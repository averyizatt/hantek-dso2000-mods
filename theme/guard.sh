#!/bin/sh
# Theme safety net: the first start with a new theme is a trial. If it was never
# confirmed, the next start puts the original program and icons back.
PATH=/bin:/sbin:/usr/bin:/usr/sbin; export PATH
T=$ROOT/dso/app/theme
if [ -f $T/trial ]; then
  if [ -f $T/booted ]; then sh $T/theme.sh undo > $T/last_undo.log 2>&1
  else : > $T/booted; sync; fi
fi
