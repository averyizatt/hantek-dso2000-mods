set -e; cd ~/hantek_lab; T=$PWD/tools; export PATH=$T/usr/bin:$PATH LD_LIBRARY_PATH=$T/usr/lib/x86_64-linux-gnu BISON_PKGDATADIR=$T/usr/share/bison M4=$(command -v m4 || echo $T/usr/bin/m4)
[ -d linux-5.2 ] || tar -xJf linux-5.2.tar.xz; cd linux-5.2
ln -sf $T/usr/bin/arm-linux-gnueabi-gcc-9 $T/usr/bin/arm-linux-gnueabi-gcc
grep -rlE '\.section.*#(alloc|execinstr|write)' arch/arm --include=*.S | xargs -r sed -i -E '/\.section/{s/, *#alloc, *#execinstr/, "ax"/;s/, *#alloc, *#write/, "aw"/;s/, *#alloc/, "a"/}'
MK="make ARCH=arm CROSS_COMPILE=arm-linux-gnueabi- HOSTCFLAGS=-fcommon HOSTCC=gcc"
$MK versatile_defconfig >/dev/null
cat >> .config <<'C'
CONFIG_LOCALVERSION="-licheepi-nano"
# CONFIG_LOCALVERSION_AUTO is not set
CONFIG_AEABI=y
CONFIG_BLK_DEV_INITRD=y
CONFIG_RD_GZIP=y
CONFIG_DEVTMPFS=y
CONFIG_TMPFS=y
CONFIG_MODULES=y
CONFIG_MODULE_UNLOAD=y
# CONFIG_MODVERSIONS is not set
# CONFIG_PREEMPT is not set
CONFIG_PREEMPT_NONE=y
CONFIG_CONFIGFS_FS=y
CONFIG_USB_SUPPORT=y
CONFIG_USB=y
CONFIG_USB_ACM=y
CONFIG_USB_GADGET=y
CONFIG_USB_LIBCOMPOSITE=y
CONFIG_USB_DUMMY_HCD=y
CONFIG_USB_CONFIGFS=y
CONFIG_USB_CONFIGFS_MASS_STORAGE=y
CONFIG_MTD=y
CONFIG_MTD_NAND_NANDSIM=y
CONFIG_MTD_RAW_NAND=y
CONFIG_MTD_UBI=y
CONFIG_MTD_UBI_FASTMAP=y
CONFIG_UBIFS_FS=y
CONFIG_KALLSYMS=y
CONFIG_MMC=y
CONFIG_MMC_BLOCK=y
CONFIG_MMC_ARMMMCI=y
CONFIG_PCI=y
CONFIG_PCI_HOST_GENERIC=y
CONFIG_PCI_VERSATILE=y
CONFIG_VIRTIO_MENU=y
CONFIG_VIRTIO_PCI=y
CONFIG_VIRTIO_BLK=y
CONFIG_SCSI=y
CONFIG_BLK_DEV_SD=y
CONFIG_SCSI_LOWLEVEL=y
CONFIG_SCSI_SYM53C8XX_2=y
# CONFIG_ARM_MODULE_PLTS is not set
C
$MK olddefconfig >/dev/null; grep -E 'NANDSIM|UBIFS_FS=|FASTMAP|DUMMY_HCD|CONFIGFS_ACM|LIBCOMPOSITE|ARM_PATCH_PHYS|PCI_VERSATILE|VIRTIO_BLK|VIRTIO_PCI=|SYM53C8XX_2=|BLK_DEV_SD=|PREEMPT=|LOCALVERSION=|USB_ACM=' .config
nice -n 10 $MK -j6 zImage dtbs > ../kbuild.log 2>&1 || { tail -25 ../kbuild.log; exit 1; }
ls -l arch/arm/boot/zImage arch/arm/boot/dts/versatile-pb.dtb; cat include/generated/utsrelease.h
