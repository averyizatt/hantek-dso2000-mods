#!/bin/sh
# Stealth red theme: theme.sh check|install|addbin|confirm|undo   (ROOT= is for tests only)
PATH=/bin:/sbin:/usr/bin:/usr/sbin; export PATH
A=$ROOT/dso/app; T=$A/theme; R=$A/res/drawable; G=$ROOT/etc/init.d/S29theme_guard.sh
die(){ echo "STOP: $*"; exit 1; }
. $T/info || die "package info missing"
[ -f $T/info2 ] && . $T/info2
B=$A/res_drawable.bin
sha(){ sha256sum "$1" 2>/dev/null | cut -d' ' -f1; }
swap(){ cp -p "$1" "$2.new" && [ "$(sha "$2.new")" = "$3" ] && sync && mv "$2.new" "$2"; }
case "$1" in
check)
  echo "program: $(case "$(sha $A/phoenix)" in $OLD) echo original;; $NEW) echo red;; *) echo UNKNOWN;; esac)"
  echo "icons red: $(cd $R; sha256sum -c $T/icons.new.sha 2>/dev/null | grep -c ': OK')  original: $(cd $R; sha256sum -c $T/icons.old.sha 2>/dev/null | grep -c ': OK')  of $(wc -l < $T/icons.new.sha)"
  echo "packed pictures: $(case "$(sha $B)" in "$BOLD") echo original;; "$BNEW") echo red;; *) echo UNKNOWN;; esac)"
  echo "guard: $([ -f $G ] && echo yes || echo no)  trial: $([ -f $T/trial ] && echo yes || echo no)";;
install)
  [ "$(sha $A/phoenix)" = "$OLD" ] || die "program is not the expected original"
  (cd $R && sha256sum -c $T/icons.old.sha >/dev/null 2>&1) || die "icons are not the expected originals"
  (cd $T/icons && sha256sum -c $T/icons.new.sha >/dev/null 2>&1) || die "package icons damaged"
  F=$(df -k $A | tail -n 1 | awk '{print $(NF-2)}'); [ "$F" -gt 8000 ] || die "not enough space ($F KB)"
  rm -rf $T/orig $T/trial $T/booted; mkdir -p $T/orig/icons || die mkdir
  cp -p $A/phoenix $T/orig/phoenix || die "backup"
  while read s f; do cp -p $R/$f $T/orig/icons/$f || die "backup $f"; done < $T/icons.old.sha
  sync
  [ "$(sha $T/orig/phoenix)" = "$OLD" ] && (cd $T/orig/icons && sha256sum -c $T/icons.old.sha >/dev/null 2>&1) || die "backup did not verify; nothing changed"
  cp -p $T/orig/phoenix $T/phoenix.red || die "copy"
  for p in "$P1" "$P2" "$P3"; do set -- $p; printf "$2" | dd of=$T/phoenix.red bs=1 seek=$1 count=3 conv=notrunc 2>/dev/null; done
  [ "$(sha $T/phoenix.red)" = "$NEW" ] || die "patched program is wrong; nothing changed"
  cp $T/guard.sh $G.new && chmod 755 $G.new && sync && mv $G.new $G || die "guard"
  : > $T/trial; sync
  while read s f; do swap $T/icons/$f $R/$f $s || { sh $0 undo; die "icon $f; undone"; }; done < $T/icons.new.sha
  swap $T/phoenix.red $A/phoenix $NEW || { sh $0 undo; die "program; undone"; }
  rm -f $T/phoenix.red; sync; echo "INSTALLED";;
addbin)   # red pictures inside res_drawable.bin; $2 = gzipped new file
  [ "$(sha $A/phoenix)" = "$NEW" ] || die "red theme is not installed"
  [ "$(sha $B)" = "$BOLD" ] || die "picture file is not the expected original"
  F=$(df -k $A | tail -n 1 | awk '{print $(NF-2)}'); [ "$F" -gt 9000 ] || die "not enough space ($F KB)"
  cp -p $B $T/orig/res_drawable.bin && sync && [ "$(sha $T/orig/res_drawable.bin)" = "$BOLD" ] || die "backup did not verify; nothing changed"
  gunzip -c "$2" > $T/bin.red; chmod 755 $T/bin.red; [ "$(sha $T/bin.red)" = "$BNEW" ] || { rm -f $T/bin.red; die "new picture file damaged; nothing changed"; }
  cp $T/guard.sh $G.new && chmod 755 $G.new && sync && mv $G.new $G || die "guard"
  rm -f $T/booted; : > $T/trial; sync
  swap $T/bin.red $B $BNEW || { rm -f $B.new $T/trial $G; die "swap failed; picture file unchanged"; }
  rm -f $T/bin.red; sync; echo "INSTALLED";;
confirm) rm -f $T/trial $T/booted $G; sync; echo "CONFIRMED";;
undo)
  [ "$(sha $T/orig/phoenix)" = "$OLD" ] || die "no good backup"
  E=0; swap $T/orig/phoenix $A/phoenix $OLD || E=1
  while read s f; do swap $T/orig/icons/$f $R/$f $s || E=1; done < $T/icons.old.sha
  [ ! -f $T/orig/res_drawable.bin ] || swap $T/orig/res_drawable.bin $B $BOLD || E=1
  rm -f $B.new $T/bin.red $A/phoenix.new $R/*.ico.new; sync
  [ $E = 0 ] || die "some files not restored"
  rm -f $T/trial $T/booted $G; sync; echo "RESTORED";;
*) echo "theme.sh check|install|addbin|confirm|undo";;
esac
