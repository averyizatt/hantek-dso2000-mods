#!/bin/sh
# Picture behind the trace. Runs ON the scope, from /dso/app/plotbg.   plotbg.sh check | install | picture FILE | confirm | undo
# Needs plotbg.so, plotbg.565, start.sh and this file in that folder. Changes one line of /dso/app/app and keeps the original as app.orig.
PATH=/bin:/sbin:/usr/bin:/usr/sbin; export PATH
A=$ROOT/dso/app; P=$A/plotbg; LINE='./$APP_REL_NAME&'; NEWLINE='if [ -f /dso/app/plotbg/start.sh ]; then sh /dso/app/plotbg/start.sh & else ./$APP_REL_NAME& fi'
die(){ echo "STOP: $*"; exit 1; }
size(){ [ "$(wc -c < "$1")" -eq 768000 ]; }
case "$1" in
check) echo "start file: $(grep -q plotbg/start.sh $A/app && echo changed || echo original)  trial: $([ -f $P/trial ] && echo yes || echo no)  running: $(grep -q plotbg.so /proc/$(pidof phoenix)/maps 2>/dev/null && echo yes || echo no)";;
install)
  for f in plotbg.so plotbg.565 start.sh; do [ -s $P/$f ] || die "$f is missing"; done; size $P/plotbg.565 || die "plotbg.565 has to be 768000 bytes"
  rm -f $P/booted; : > $P/trial
  if ! grep -q plotbg/start.sh $A/app; then
    [ "$(grep -cxF "$LINE" $A/app)" = 1 ] || { rm -f $P/trial; die "the start file is not the expected one"; }
    cp -p $A/app $P/app.orig && cp -p $A/app $P/app.new || die copy
    while IFS= read -r l; do [ "$l" = "$LINE" ] && l=$NEWLINE; printf '%s\n' "$l"; done < $P/app.orig > $P/app.new
    sh -n $P/app.new && [ "$(grep -cxF "$NEWLINE" $P/app.new)" = 1 ] && [ "$(grep -vxF "$NEWLINE" $P/app.new | md5sum)" = "$(grep -vxF "$LINE" $P/app.orig | md5sum)" ] && [ -x $P/app.new ] || { rm -f $P/trial $P/app.new; die "changed start file is wrong; nothing changed"; }
    sync; mv $P/app.new $A/app
  fi; sync; echo "INSTALLED. Restart, look, then: plotbg.sh confirm";;
picture) size "$2" || die "the picture has to be 768000 bytes"; cp "$2" $P/plotbg.new && cmp "$2" $P/plotbg.new && sync && mv $P/plotbg.new $P/plotbg.565; sync; echo "PICTURE CHANGED, used from the next start";;
confirm) rm -f $P/trial $P/booted; sync; echo "CONFIRMED";;
undo) [ -f $P/app.orig ] || die "nothing to undo"; cp -p $P/app.orig $A/app.new && cmp $P/app.orig $A/app.new && sync && mv $A/app.new $A/app || die "not undone"; rm -f $P/app.orig $P/trial $P/booted; sync; echo "UNDONE from the next start";;
*) echo "plotbg.sh check | install | picture FILE | confirm | undo";;
esac
