#!/bin/bash
# Stage B: load the helper into the scope's RAM. Writes nothing to the scope's storage.
cd "$(dirname "$0")/trial" || exit 1
v=$(./sunxi-fel.exe version 2>&1); echo "$v"
case "$v" in *1663*) ;; *) echo "STOP: scope not found in recovery mode (or not the expected chip)"; exit 2;; esac
[ "$1" = check ] && exit 0
./sunxi-fel.exe writel 0x01c13040 0x29860 || exit 3
sleep 3
./sunxi-fel.exe -p uboot u-boot-sunxi-with-spl.bin write 0x80008000 scope-zImage write 0x80C00000 scope.dtb write 0x80D00000 helper.uboot || exit 4
echo "LOADED"
