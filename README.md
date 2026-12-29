<h1 align="center">Hantek DSO2000 mods</h1>

<p align="center">See and control the scope from your PC, plot frequency response, put your own pictures on it, and play Doom.</p>

<p align="center"><img src="docs/images/live_view.png" width="820" alt="The Scope live view program: the scope's screen on the left, clickable controls on the right"></p>

<p align="center">
<a href="#what-it-can-do">What it can do</a> ·
<a href="#will-it-work-on-my-scope">Will it work on mine?</a> ·
<a href="#turn-a-dso2c10-into-a-dso2c15-or-dso2d15">Unlock</a> ·
<a href="#set-it-up">Set it up</a> ·
<a href="#how-to">How to</a> ·
<a href="#if-something-goes-wrong">Problems</a> ·
<a href="docs/FINDINGS.md">Technical notes</a>
</p>

## What it can do

**From the PC, with Scope live view**

- Watch the scope's screen live and save pictures of it
- Click the main controls: run, volts, time, trigger, auto set
- Save and load named presets
- Save every recorded sample as a CSV file and a picture
- Draw a waveform with the mouse and play it from the generator
- Sweep a circuit and plot its gain and phase

**On the scope itself**

- [Turn a DSO2C10 into a DSO2C15 or DSO2D15](#turn-a-dso2c10-into-a-dso2c15-or-dso2d15), with the hidden generator switched on
- Your own picture behind the grid
- Your own start-up screen
- A red theme for the trace, icons and highlights
- Doom, played from the PC keyboard

<table>
<tr>
<td width="50%"><img src="docs/images/response_example.png" alt="Gain and phase plot"><br><b>Frequency response</b> (a simulated 1 kHz filter)</td>
<td width="50%"><img src="docs/images/shapes_page.png" alt="Drawing a waveform with the mouse"><br><b>Drawing a waveform</b></td>
</tr>
<tr>
<td><img src="docs/images/splash.png" alt="Custom start-up screen"><br><b>Custom start-up screen</b></td>
<td><img src="docs/images/doom.png" alt="Doom on the scope"><br><b>Doom</b></td>
</tr>
</table>

## Will it work on my scope?

Everything was made and tested on **one scope**:

| | |
|---|---|
| Model | DSO2C10, unlocked to report itself as a DSO2D15 |
| Board | `003.002.001` |
| Software | `3.0.1 (250509.00)` |
| PC | Windows 11 |

Other DSO2000 models and software versions may differ, and nobody has tried them with this. The generator features need a scope whose generator works.

> [!WARNING]
> A mistake while changing the scope can stop it from starting. **Make a full flash backup before you change anything.** You do this at your own risk.

## Turn a DSO2C10 into a DSO2C15 or DSO2D15

This is the quick one. It works on an unmodified scope over the rear USB cable, takes a few minutes and can be undone.

| The scope then reports | What changes | Tested here? |
|---|---|---|
| **DSO2C15** | The model name only | No, but it uses the same command |
| **DSO2D15** | The model name, and the generator is switched on | **Yes.** The generator works and the change survives restarts |

**What to expect**

- **Bandwidth:** the 150 MHz models are sold as faster, but nothing was found in the scope's software that links the model name to bandwidth. The scope is probably as fast as it always was. It has not been measured.
- **Generator:** it only works if its parts are on your board, and some DSO2C10 scopes are reported not to have them. If the menu appears but no signal comes out, software cannot fix that.

**Steps**

1. Make a [full backup](docs/FINDINGS.md#recovery-mode-fel) first if you can. It is the only way back if the scope's memory gets damaged.
2. Connect the scope's **rear** USB port to the PC. Give the device called `DSO2C10` the **WinUSB** driver, for example with [Zadig](https://zadig.akeo.ie).
3. Install [Python](https://www.python.org), then open PowerShell in the project folder:

   ```powershell
   python -m pip install pyusb libusb-package
   python unlock\set_model.py show
   ```

   `show` only reads. Check that it finds your scope.
4. Choose one:

   ```powershell
   python unlock\set_model.py DSO2D15
   ```

   ```powershell
   python unlock\set_model.py DSO2C15
   ```

   It keeps your original values in `unlock\original_values.json`, makes the change and reads it back. It should end with `OK`.
5. Unplug the USB cable and look at the model on the scope's system information page.

**To go back,** run `python unlock\set_model.py restore`.

The method comes from the [DSO2000 thread on the EEVblog forum](https://www.eevblog.com/forum/testgear/hantek-dso2x1x-models-master-thread/). The commands are in the [technical notes](docs/FINDINGS.md#unlocking-150-mhz-and-the-generator) if you want to send them yourself.

## Set it up

You do this once. **Everything below needs step 2**, including the Windows programs: they use the USB connection that it adds. Only the model change above works without it.

### 1. Back up the scope

Put the scope in [recovery mode](docs/FINDINGS.md#recovery-mode-fel) and copy its whole flash to your PC. Keep the copy private, because it contains your serial number.

### 2. Add the USB login

This makes the scope show up on your PC as a serial port you can log in to.

It is the hardest step, and there is no one-click installer. You need Linux or WSL and some experience with it. Follow [USB login](docs/FINDINGS.md#usb-login-console-mod) in the technical notes; the scripts are in [`console_mod/`](console_mod).

### 3. Connect it to the PC

1. Connect the scope's **rear** USB port to the PC.
2. Open Device Manager. You should see a **USB Serial Device** with a COM number, such as `COM8`. Write that number down.
3. There is a second device called `DSO2C10` or `DSO2D15`. Give it the **WinUSB** driver, for example with [Zadig](https://zadig.akeo.ie). Do not change the serial device's driver.

### 4. Start the program

[Download this project](https://github.com/averyizatt/hantek-dso2000-mods/archive/refs/heads/main.zip), unzip it, and run **`programs\Scope live view.exe`**. The scope's screen should appear within a few seconds.

Windows may warn you because the programs are not signed. You can build them yourself instead: run `src\build.ps1`, which uses the compiler that comes with Windows.

## How to

Click a heading to open it.

<details>
<summary><b>Measure a frequency response</b></summary>
<br>

1. Connect **GEN OUT** to your circuit's input, and put the **CH1** probe there too.
2. Put the **CH2** probe on the circuit's output.
3. Set each probe's ratio (1x or 10x) on the **Controls** page.
4. On the **Response** page, choose the range and press **Start sweep**.

Each point takes about 3 seconds. You get a PNG and a CSV file in `programs\waveforms`.

Adjust your probes first, or their error shows up in the plot. With only one probe, choose "CH1 only"; you then get gain but no phase.

*Tested with a simulated filter and with the generator connected straight to the scope, but not on a real circuit yet.*

</details>

<details>
<summary><b>Play your own waveform</b></summary>
<br>

1. On the **Shapes** page, draw with the mouse, pick a ready-made shape or open a CSV file.
2. Choose a slot, Arb 1 to 4, and press **Send to scope**. This replaces what was in that slot.
3. On the **Generator** page, choose the same slot, set the frequency and height, and press **Send to scope**.
4. Check what is connected to GEN OUT, then press **Switch ON**.

</details>

<details>
<summary><b>Log in to the scope and send files to it</b></summary>
<br>

The next three sections need this.

**To log in,** use a serial terminal such as [PuTTY](https://www.chiark.greenend.org.uk/~sgtatham/putty/): connection type Serial, your COM number, speed `115200`. The user is `root` and there is no password. Type `reboot` to restart the scope.

**To send a file,** open PowerShell in the project folder:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
theme\send_file.ps1 -Port COM8 -File picture.bin -Dest /tmp/picture.bin
```

It ends with `COPIED AND VERIFIED` when the copy is good. Close Scope live view and PuTTY first, because only one program can use the port at a time.

The picture scripts need [Python](https://www.python.org) with Pillow: `python -m pip install pillow`

</details>

<details>
<summary><b>Put a picture behind the trace</b></summary>
<br>

**On the scope,** make the folder:

```sh
mkdir -p /dso/app/plotbg
```

**On the PC,** convert your picture and send the files. Dark, simple pictures work best.

```powershell
python background\make_background.py picture.png plotbg.565
foreach ($f in 'plotbg.565','background\plotbg.so','background\start.sh','background\plotbg.sh') {
  theme\send_file.ps1 -Port COM8 -File $f -Dest "/dso/app/plotbg/$(Split-Path $f -Leaf)"
}
```

**On the scope,** install it and restart:

```sh
sh /dso/app/plotbg/plotbg.sh install
reboot
```

If it looks right, keep it. Until you do, it is a trial and disappears at the second start.

```sh
sh /dso/app/plotbg/plotbg.sh confirm
```

To remove it, run `sh /dso/app/plotbg/plotbg.sh undo` and restart.

It adds no measurable load. If you use the red theme, it also makes the CH2 trace properly white instead of grey.

</details>

<details>
<summary><b>Change the start-up screen</b></summary>
<br>

**On the scope,** make the folder:

```sh
mkdir -p /dso/app/splash
```

**On the PC,** make a picture from your name, or use your own 800x480 picture as `splash.png`:

```powershell
python splash\wordmark.py "your name" splash.png
python splash\make_splash.py splash.png splash.bin
theme\send_file.ps1 -Port COM8 -File splash.bin -Dest /tmp/splash.bin
theme\send_file.ps1 -Port COM8 -File splash\splash.sh -Dest /dso/app/splash/splash.sh
```

**On the scope,** write it. **Do not switch the scope off while this runs.** It takes a few seconds.

```sh
sh /dso/app/splash/splash.sh write /tmp/splash.bin
```

Wait for `PICTURE VERIFIED` and `REST OF THE AREA UNCHANGED`. If the check fails, the script puts the old picture back.

To get Hantek's picture back, run `sh /dso/app/splash/splash.sh restore`.

</details>

<details>
<summary><b>Install the red theme</b></summary>
<br>

The theme is built from your own scope's files, so it is not ready to download. [Theme](docs/FINDINGS.md#theme) in the technical notes has the steps. It starts as a trial too, and can be undone.

</details>

<details>
<summary><b>Play Doom</b></summary>
<br>

1. Get the two game files listed in [`programs/doom/README.txt`](programs/doom/README.txt). They are not included here.
2. Put them in `programs\doom`, close Scope live view, and run **`programs\Play Doom.exe`**.

The scope stops measuring while you play. The game only runs from temporary memory, so a restart removes it.

</details>

## If something goes wrong

| Problem | Try this |
|---|---|
| "Waiting for the scope" or "Scope not found" | Check that the scope is on, the **rear** USB port is used, and the USB login is installed |
| "The scope's port is in use" | Close PuTTY and any other scope program |
| The picture works but the buttons do not | The `DSO2C10` or `DSO2D15` device needs the WinUSB driver (setup step 3) |
| The COM number changed | This can happen after a restart. Look it up again in Device Manager |
| The scope's own buttons stopped working | Another program locked them over USB. Pull the USB cable or restart the scope |
| The scope no longer starts | [Recovery mode](docs/FINDINGS.md#recovery-mode-fel) works even with broken flash, but restoring a backup that way has not been tested |

## Safety

- **Check what is connected to GEN OUT** before you switch the generator on or start a sweep.
- **Never clip a probe or its ground lead onto mains.** The ground clips are connected to earth, so this can cause a dangerous short circuit.
- **The USB login has no password.** Anyone with the cable can change anything on the scope.
- **Do not write to other parts of the flash.** The start-up program is in there too.

## What is in each folder

| Folder | Contents |
|---|---|
| [`unlock/`](unlock) | Changes the model the scope reports, and can restore it |
| [`programs/`](programs) | The Windows programs, ready to run |
| [`src/`](src) | Their C# source code |
| [`background/`](background) | Picture behind the trace |
| [`splash/`](splash) | Start-up screen |
| [`theme/`](theme) | Red theme, and the tool that sends files to the scope |
| [`console_mod/`](console_mod) | USB login |
| [`docs/FINDINGS.md`](docs/FINDINGS.md) | Technical notes: flash layout, remote commands, file formats, traps |
| [`docs/IDEAS.md`](docs/IDEAS.md) | Ideas that nobody has made yet |

## Not included

There is no Hantek firmware, no flash backup and no Doom game file here. The scripts work with files from your own scope.

## Licence

[MIT](LICENSE): use it, change it and share it, as long as you keep the copyright notice. It covers the files in this project, not Hantek's software or Doom.

This project is not connected to Hantek or id Software, and comes with no warranty.
