#!/bin/sh
# usage: SCOPELIBS=folder ./build.sh    folder = libc.so.6 and libdl.so.2 copied from /lib on the scope
# needs a soft-float ARM compiler, for example Debian's gcc-arm-linux-gnueabi (CC= to choose another)
L=${SCOPELIBS:?set SCOPELIBS}
${CC:-arm-linux-gnueabi-gcc} -shared -nostdlib -fPIC -O2 -Wall -march=armv5te -marm -mfloat-abi=soft -fno-stack-protector -Wl,--hash-style=both -Wl,-rpath-link,"$L" -o "${1:-plotbg.so}" plotbg.c "$L/libdl.so.2" "$L/libc.so.6" -lgcc
