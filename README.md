<h1 align="center">Hantek DSO2000 mods</h1>

<p align="center">Control the scope from a PC, put your own pictures on it, plot frequency response, and play Doom.<br>
For the Hantek DSO2C10 and its DSO2000 relatives.</p>

<p align="center"><img src="docs/images/background.png" width="640" alt="Oscilloscope screen with a red trace, a red theme and a custom name behind the grid"></p>

<table>
<tr>
<td width="50%"><img src="docs/images/doom.png" alt="Doom on the scope"><br><b>Doom</b>, played from the PC keyboard</td>
<td width="50%"><img src="docs/images/splash.png" alt="Custom start-up screen"><br><b>Your own start-up screen</b></td>
</tr>
<tr>
<td><img src="docs/images/shapes_page.png" alt="Drawing a waveform with the mouse"><br><b>Draw a waveform</b> and play it from the generator</td>
<td><img src="docs/images/response_example.png" alt="Gain and phase plot"><br><b>Frequency response plots</b> (this one is a simulated 1 kHz filter)</td>
</tr>
</table>

> [!WARNING]
> Everything here was tested on **one scope**: a DSO2C10, PCB `003.002.001`, software `3.0.1 (250509.00)`. Other versions may differ, and a mistake can stop your scope from starting. Read a full flash backup first.

## What you get

| Mod | What it does | Changes the scope? |
|---|---|---|
| **Scope live view** | Live screen on the PC, clickable controls, named presets, waveforms saved as CSV and PNG | No |
| **Frequency response** | Sweeps the generator through a circuit and plots gain and phase | No |
| **Custom shapes** | Draw a waveform or load a CSV, then play it from GEN OUT | Stores it in one of the scope's four Arb slots |
| **Doom** | Runs from temporary memory, gone after a restart | No |
| **Picture behind the trace** | Any picture under the grid. No measurable extra processor load | Yes, with undo |
| **Start-up screen** | Replaces the Hantek logo | Yes, with restore |
| **Stealth red theme** | Red trace, icons and highlights | Yes, with undo |
| **USB login** | A root shell over the rear USB cable. The live screen, Doom and the pictures need it | Yes, with undo |

## Getting started

**1. Back up the flash.** See [recovery mode](docs/FINDINGS.md#recovery-mode-fel).

**2. Add the USB login.** The scripts are in [`console_mod/`](console_mod). This is the hardest step: it starts a small Linux from the scope's memory in recovery mode, built from your own scope's files.

**3. Connect the rear USB port.** Windows shows a serial port and a device called `DSO2C10` or `DSO2D15`. Give that second device the WinUSB driver, for example with [Zadig](https://zadig.akeo.ie). The controls, presets, waveforms and generator need it.

**4. Run `programs/Scope live view.exe`.** Use one program at a time; they share the cable.

<details>
<summary><b>Put a picture behind the trace</b></summary>

Dark pictures work best. You need Python with Pillow. Replace `COM8` with your port.

```powershell
python background/make_background.py picture.png plotbg.565
```

Log in over the serial port as `root`, run `mkdir -p /dso/app/plotbg`, log out, then send the files:

```powershell
foreach ($f in 'plotbg.565','background\plotbg.so','background\start.sh','background\plotbg.sh') { theme\send_file.ps1 -Port COM8 -File $f -Dest "/dso/app/plotbg/$(Split-Path $f -Leaf)" }
```

On the scope:

```sh
sh /dso/app/plotbg/plotbg.sh install   # then restart and look
sh /dso/app/plotbg/plotbg.sh confirm   # keep it. Without this, the picture is left out from the second start on
sh /dso/app/plotbg/plotbg.sh undo      # back to normal
```

</details>

<details>
<summary><b>Change the start-up screen</b></summary>

```powershell
python splash/wordmark.py "your name" splash.png     # or use your own 800x480 picture
python splash/make_splash.py splash.png splash.bin
```

Send `splash.bin` to `/tmp/splash.bin` and `splash/splash.sh` to `/dso/app/splash/splash.sh` the same way as above. On the scope:

```sh
sh /dso/app/splash/splash.sh write /tmp/splash.bin
sh /dso/app/splash/splash.sh restore                 # Hantek's picture again
```

**Do not switch the scope off while it writes.** It takes a few seconds. The script reads everything back, and puts the old picture back if something does not match.

</details>

<details>
<summary><b>Measure a frequency response</b></summary>

Connect GEN OUT to the circuit's input and to CH1, and the circuit's output to CH2. Open the **Response** page, choose the range and press **Start sweep**. A point takes about 3 seconds. You get a PNG and a CSV.

With only one probe, choose "CH1 only". Two probes are better: their errors mostly cancel, and you also get phase.

</details>

<details>
<summary><b>Play Doom</b></summary>

The game files are not included. [`programs/doom/README.txt`](programs/doom/README.txt) says which two you need and how to check them.

</details>

## What is where

| Folder | Contents |
|---|---|
| [`programs/`](programs) | Windows programs, ready to run |
| [`src/`](src) | Their C# source. `build*.ps1` uses the compiler that comes with Windows |
| [`background/`](background) | Picture behind the trace: C source, compiled library, install script |
| [`splash/`](splash) | Start-up screen: picture converter, name maker, write script |
| [`theme/`](theme) | Builds the red theme from your own scope's files |
| [`console_mod/`](console_mod) | USB login |
| [**`docs/FINDINGS.md`**](docs/FINDINGS.md) | **Everything learned:** flash layout, remote commands, file formats, unlocking, traps |
| [`docs/IDEAS.md`](docs/IDEAS.md) | What could be done next |

## Safety

- **Check what is wired to GEN OUT** before you switch the generator on or start a sweep.
- **The USB login has no password.** Anyone with the cable can change anything on the scope.
- Never write to parts of the flash that these scripts do not touch. The start-up program and the calibration are in there too.

## Not included

No Hantek firmware, flash dumps, icons or other Hantek files, no Doom files and no community packages. The scripts work from files you take from your own scope.

Not connected to Hantek or id Software. No warranty.
