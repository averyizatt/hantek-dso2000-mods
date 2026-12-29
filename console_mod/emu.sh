cd ~/hantek_lab; W=${W:?set W to the work folder}; BACKUP=${BACKUP:?set BACKUP to your own flash dump}; export LD_LIBRARY_PATH=$PWD/tools/usr/lib/x86_64-linux-gnu
[ -f linux-5.2/arch/arm/boot/zImage ] || { echo "kernel not ready"; exit 1; }
cp "$BACKUP" sd.img
timeout 150 tools/usr/bin/qemu-system-arm -L tools/usr/share/qemu -L tools/usr/lib/ipxe/qemu -M versatilepb -m 256 -nic none -display none -monitor none -serial stdio -no-reboot \
 -kernel linux-5.2/arch/arm/boot/zImage -dtb linux-5.2/arch/arm/boot/dts/versatile-pb.dtb -initrd $W/helper/test.cpio.gz -drive file=sd.img,if=none,id=a,format=raw,readonly=on -device virtio-blk-pci,drive=a -drive file=sd.img,if=none,id=b,format=raw,readonly=on -device lsi53c895a -device scsi-hd,drive=b \
 -append "console=ttyAMA0 loglevel=5 nandsim.first_id_byte=0xec nandsim.second_id_byte=0xa1 nandsim.third_id_byte=0x00 nandsim.fourth_id_byte=0x15 nandsim.parts=168,632 init=/preinit" < /dev/null > emu.log 2>&1
echo "emulator exit $?"; grep -avE 'unexpected data' emu.log | grep -aE 'T: |HELPER|STOP|DONE|^[-+][0-9a-f]|inittab:|present|absent|panic|Oops|nand|lines' | head -90; echo "log lines $(wc -l < emu.log)"
