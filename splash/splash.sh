#!/bin/sh
# Start-up picture of a Hantek DSO2000. Runs ON the scope.   splash.sh check | write FILE | restore
# FILE is 768000 bytes from make_splash.py, or that file gzipped. The first picture found is kept in $T and "restore" writes it back.
# Only 0x200000-0x2C0000 of the first flash area is written. The start-up program at the beginning of that area is compared before and after.
PATH=/bin:/sbin:/usr/bin:/usr/sbin; export PATH
T=${T:-/dso/app/splash}; M=${M:-/dev/mtd0}; X=/tmp/splash.$$; SIZE=768000
die(){ echo "STOP: $*"; rm -rf $X; exit 1; }
sum(){ md5sum | cut -d' ' -f1; }
pic(){ dd if=$M bs=2048 skip=1024 count=375 2>/dev/null; }
tail_(){ dd if=$M bs=2048 skip=1399 count=9 2>/dev/null | tr -d '\377' | wc -c; }
rest(){ { dd if=$M bs=131072 count=16 2>/dev/null; dd if=$M bs=131072 skip=22 2>/dev/null; } | sum; }
put(){ flash_erase -q $M 0x200000 6 && nandwrite -q -s 0x200000 $M $1; }
fresh(){ sync; echo 3 > /proc/sys/vm/drop_caches; }
if [ -z "$TESTING" ]; then
  grep -q '^mtd0: 00300000 00020000 "boot"' /proc/mtd || die "unexpected flash layout"
  [ "$(cat /sys/class/mtd/mtd0/bad_blocks)" = 0 ] || die "this area has bad blocks"
fi
case "$1" in
check) echo "picture: $(pic | sum)  first picture kept: $([ -f $T/first.gz ] && gunzip -c $T/first.gz | sum || echo no)"; exit 0;;
write) F=$2;;
restore) F=$T/first.gz;;
*) echo "splash.sh check | write FILE | restore"; exit 1;;
esac
[ -f "$F" ] || die "no file $F"; mkdir -p $X $T || die mkdir
gunzip -c "$F" > $X/new 2>/dev/null || cp "$F" $X/new; [ "$(wc -c < $X/new)" -eq $SIZE ] || die "the picture has to be $SIZE bytes"
[ "$(tail_)" -eq 0 ] || die "there is other data behind the picture"
pic > $X/old; [ "$(wc -c < $X/old)" -eq $SIZE ] && [ "$(pic | sum)" = "$(sum < $X/old)" ] || die "could not read the present picture"
if [ ! -f $T/first.gz ]; then gzip -c $X/old > $T/first.new && [ "$(gunzip -c $T/first.new | sum)" = "$(sum < $X/old)" ] && mv $T/first.new $T/first.gz && sync || die "could not keep the first picture"; fi
A=$(rest); NEW=$(sum < $X/new); OLD=$(sum < $X/old)
put $X/new; fresh
if [ "$(pic | sum)" = $NEW ] && [ "$(tail_)" -eq 0 ]; then echo "PICTURE VERIFIED"; R=0; else echo "FAILED, writing the earlier picture back"; R=1; put $X/old; fresh; [ "$(pic | sum)" = $OLD ] && echo "EARLIER PICTURE RESTORED" || echo "NOT RESTORED. Do not switch the scope off; run: splash.sh restore"; fi
[ "$(rest)" = $A ] && echo "REST OF THE AREA UNCHANGED" || { echo "WARNING: THE REST OF THE AREA CHANGED"; R=1; }
rm -rf $X; exit $R
