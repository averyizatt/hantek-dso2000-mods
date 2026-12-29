# Findings

Worked out on one DSO2C10, software `3.0.1 (250509.00)`, December 2026. Things marked *not tested* are exactly that.

## Hardware

- Allwinner F1C100s/F1C200s type chip (ARM926), 55 MB of usable RAM, about 28 MB free.
- Linux `5.2.0-licheepi-nano`, BusyBox 1.26.2, U-Boot 2018.01.
- 128 MB SPI NAND flash, 128 KB erase blocks.
- 800x480 screen, 16-bit colour, at `/dev/fb0`. **Red and blue are exchanged** compared with normal RGB565.
- The scope itself is one program, `/dso/app/phoenix`. Nothing restarts it if it is stopped.
- Rear USB is `049F:505E`.

## Flash layout

From `/proc/mtd`:

| Partition | Start | Size | Name |
|---|---|---|---|
| mtd0 | `0x0000000` | `0x0300000` | boot |
| mtd1 | `0x0300000` | `0x0A00000` | cache |
| mtd2 | `0x0D00000` | `0x0200000` | dtb |
| mtd3 | `0x0F00000` | `0x0600000` | kernel |
| mtd4 | `0x1500000` | `0x4F00000` | rootfs (UBIFS) |
| mtd5 | `0x6400000` | `0x1C00000` | data |

Linux reports all six as writable. Inside mtd0, the bootloader fills `0x0` to `0x40000` and the splash starts at `0x200000`.

### Start-up screen

768000 bytes at `0x200000`: 800x480, two bytes per dot, no header. It takes six erase blocks, `0x200000` to `0x2C0000`, with nothing else in them. U-Boot has "read logo" code that prints `SPI-NAND: read logo: ERROR` if it fails.

- The live flash was read from the running scope and matched the backup.
- **Writing a new one works from the running scope** with its own `flash_erase` and `nandwrite`. Done twice here. The whole partition was compared afterwards: only the picture had changed, and the scope started normally.
- The panel shows red and blue exchanged and Linux does not correct that, so the splash is written exchanged too.
- `splash/splash.sh` does the write, keeps the first picture and can put it back.
- `/dso/app/root/logo.disp` looks like a splash file by its name, but it only stores the language setting.

### Picture behind the trace

`libanolis` keeps a finished background (black plus the grid) and copies it into the plot before every redraw, in `anolis_wave_plot_backgroud`. phoenix calls that function through the normal dynamic linker, so a small library loaded with `LD_PRELOAD` can stand in front of it.

- Offsets in the plot structure: width `0x9c`, height `0xa0`, finished background `0xb0`. Dots are 16-bit with red and blue exchanged.
- `background/plotbg.c` replaces the black dots of that background with the picture, only after the scope has rebuilt it. Grid and traces stay on top.
- Processor use was 82 to 83% with and without it. Checked with one channel, two channels and XY.
- The library has to be soft-float ARMv5 and use nothing newer than glibc 2.4 symbols from the scope's own C library (2.23).

## Recovery mode (FEL)

Hold the hidden button behind the vent slot with something that is not metal, switch on, and release after about 2 seconds. The screen stays dark and USB shows `1F3A:EFE8`. This is in the chip itself, so it works even with broken flash. Use it to read a full backup before anything else. Restoring a backup this way was *not tested*.

## Unlocking 150 MHz and the generator

Two values decide the model. Read and write down the originals first:

```
PRIVate:SET:MODEl?     DSO2C10
PRIVate:SET:PCB?       003.002.001.000.000.000.000.000
PRIVate:SET:SERIal?
```

These were sent, two seconds apart, and read back to check:

```
PRIVate:SET:MODEl1 DSO2D15
PRIVate:SET:PCB "003.002.001.000.000.000.000.001"
```

It now reports itself as a DSO2D15 and the generator works. The serial number did not change, and the new values survive restarts. `unlock/set_model.py` does the same with checks and an undo.

- The last digit of the board number switches the generator on. A model name with `2D` in it is said to do so too.
- The model name looks like a label only. Nothing was found in the software that uses it to set the bandwidth, and the signal chip loads the same program for every model. The real bandwidth was *not tested*.
- `DSO2C15`, with the board number left alone, was *not tested*.
- The method is from the EEVblog forum's DSO2000 master thread.

**Do not send** `PRIVate:FACTORY:RESET`, `PRIVate:CLEAr:EE` or `PRIVate:WRITE:EEPROM`. They look like they could erase the calibration.

## USB login (console mod)

The community mod adds two kernel modules (`u_serial.ko`, `usb_f_acm.ko`), a script and one line in `/etc/inittab`. The front USB port on this scope does not work, so it was installed another way:

1. Take the kernel and device tree from your own backup (`payload.py`).
2. Pack them with a tiny helper system (`pack.py`).
3. Load it all into RAM in recovery mode (`load_helper.sh`). This writes nothing to flash.
4. On the helper's serial port: `sh /helper/console_mod check 4`, then `install 4`. `undo 4` takes it out again.

It was first tested in an emulator on a copy of the flash (`kbuild.sh`, `emu.sh`, `testrun`). The scripts are the ones used, with local paths removed. They expect a particular work folder, so read them before running. You need your own backup, the mod's files, a BusyBox root file system and `sunxi-fel`.

Afterwards the rear USB offers a serial port. Log in as `root`, 115200 baud, no password.

Sending the whole screen in one go over serial lost about 3% of the bytes. The screenshot script sends small checked pieces instead.

## Remote commands (SCPI)

USBTMC on interface 2. On Windows it needs the WinUSB driver. Interface 2 only exists with the USB login installed. A stock scope is a single device without interface numbers, and the Windows programs here do not look for that.

- **The front panel locks** on any message that does not contain `*IDN?`, until the cable is pulled or the scope restarts. Add it to everything: `CHANnel1:SCALe 0.5;*IDN?`
- Do not use `SYSTem:LOCKed OFF` to undo that. It unlocks, but leaves the message stuck on screen.
- Join several questions with `;:`, for example `CHANnel1:SCALe?;:TIMebase:SCALe?;*IDN?`
- `RUN` and `STOP` do nothing. Use `RUNning ON` and `RUNning OFF`.
- Single shot: `TRIGger:SWEep SINGle`, then `RUNning ON`.
- Screen data on the serial port and SCPI answers at the same time can damage each other: answers arrive full of zeros. Take turns.
- **`DDS:BURSt:SWITch` also turns the generator output on.** The type, frequency, amplitude, offset and duty commands do not.
- Settings changed by SCPI are not saved. The scope saves its state (`/data/setup/last.pho`) after a button press (seen with Run/Stop), and that is what it starts with next time, generator output included.

### Waveform data

`PRIVate:WAVeform:DATA:ALL?` returns the recording in blocks. Stop the scope first, and repeat until all of it has arrived. Each block has a 128-byte header:

| Bytes | Meaning |
|---|---|
| 11-19 | total samples, text |
| 20-28 | position of this block, text |
| 39, 41 | CH1 and CH2 offset, 16-bit, 25 per division |
| 47, 54 | CH1 and CH2 volts per division, 7 characters each |
| 75-78 | channel on or off |
| 79-87 | samples per second, text |

Then signed 8-bit samples. With both channels on, the first half of each block is CH1 and the second half CH2.
`volts = (sample - offset) / 25 * volts_per_division`. The probe setting is already included.

### Custom generator shapes

- One shape is 4096 points, 16-bit little-endian, from 0 (lowest) to 4095 (highest).
- Select the slot **first**: `DDS:TYPE ARB1` to `ARB4`. The upload goes to whatever type is selected, and with a standard shape selected the program marks a byte outside the slots.
- Then send 8192 bytes with `DDS:ARB:DAC16:BIN #41024<1024 bytes>`, eight times.
- The scope collects bytes until it has 8192. If an upload breaks off, restart the scope before sending another, or it will run past its buffer.
- It saves the shape as `/data/wave/1.arb` to `4.arb`: `arb\0`, the 32-bit number `0x1100`, then the points. Shapes survive a restart.

Checked by playing two shapes into CH1: both matched by more than 99%. Sharp edges overshot by about 0.4 V on 2 V. The scope's own square wave did the same, so it comes from the generator or probe, most likely the probe adjustment.

## Buttons

`/dev/input/event0`, codes 1 to 52, normal 16-byte events, 1 = pressed. Code 21 is Run/Stop. Writing events to that file works like pressing the button, but only one program can receive them: phoenix takes the device for itself. So does the `dbus-daemon` it starts, which inherits it. Both must be closed before anything else can read the buttons.

## Theme

- Trace colours are a table in `phoenix` at `0xBB1F4`. Nine bytes make the red theme.
- `libanolis` keeps only the hue of a trace colour and sets the lightness from the intensity, normally 50%. White therefore comes out mid-grey (`7f7f7f`), whatever the table says. `background/plotbg.c` corrects this for CH2 in `anolis_wave_plot_set_chn_wave_color`; the colours in use are at `0x69A3D` + 4 x channel in the plot structure.
- Icons are `/dso/app/res/drawable/*.ico`. They are not real .ico files: width and height as 32-bit numbers, then RGBA dots.
- The same pictures are packed again inside `/dso/app/res_drawable.bin`, and some are only used from there. Change both.
- `build_theme.py` makes the package from your own files. Unpack `stealth_red.tar.gz` in `/dso/app`, then on the scope: `sh /dso/app/theme/theme.sh install`, restart, `confirm`. Then `addbin <res_red.bin.gz>` for the packed pictures, restart, `confirm`.
- The first start is a trial. Unless you run `theme.sh confirm`, the start after that puts the originals back. `theme.sh undo` works any time.

## Doom

- Close phoenix and dbus-daemon first, or no key reaches the game.
- The program copies the game to `/tmp`, starts it with `-nosound -scaling 2`, and sends key presses to `event0`.
- This fbDOOM build has its own key map (up 18, down 24, left 15, right 16, fire 9, use 17, enter 10, menu 21). Code 25 quits the game.
- Its debug log prints "pressed" and "released" the wrong way round.
- About 18 MB of RAM stays free. The PC sees 2 to 3 pictures a second; the scope's own screen should be faster, but its speed was not measured.

## Frequency response

- Every frequency gets a recording of 6 to 15 full waves. A sine of the known frequency is fitted to all samples, which gives size and phase and ignores most noise.
- Simulated filter with noise and 8-bit steps: worst error 0.015 dB and 0.08 degrees.
- Generator straight into CH1 through a 10x probe: -1.0 to +1.4 dB from 20 Hz to 1 MHz. It rises by about 2.4 dB between 60 Hz and 10 kHz, which looked like a probe whose trimmer needed adjusting. The probe has been adjusted since and its square wave is now flat to about 1%; the sweep was not repeated.
- CH2 with nothing connected: below -75 dB.
- *Not tested* on a real filter or amplifier yet.

## Traps

- **A restart runs the start-up scripts twice.** On the way down, `rcK` calls every script in `/etc/init.d` once more, and `S31local.sh` ignores the word `stop` and starts the scope program again. Anything that counts starts has to check `/proc/uptime`.
- When phoenix is closed and started again, Windows may give the scope another COM number.
- There is no `diff` on the scope.
- BusyBox here has no `base64` or `timeout`, and its `dd` has no `count_bytes`. `head -c`, `gunzip`, `uudecode` and `usleep` work.
- UBI formats blank flash when you attach it. Check for the `UBI#` mark first, and never attach the `data` partition.
- The front USB port logged `VBUS_ERROR in a_wait_vrise`: its 5 V did not come up. No stick or card was ever detected on this scope.
