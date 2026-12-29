# Hantek DSO2000 mods

Programs, scripts and notes from opening up a **Hantek DSO2C10** oscilloscope: remote control from a PC, custom generator shapes, a red theme, and Doom.

![Doom running on the scope](docs/images/doom.png)

Everything here was worked out and tested on **one scope**: hardware PCB value `003.002.001`, software `3.0.1 (250509.00)`. Other versions may differ. You can brick your scope with some of this. Make a full flash backup first.

## What works

| | |
|---|---|
| **Scope live view** | Live picture of the screen on the PC, clickable controls, named presets, saving waveforms to CSV |
| **Custom generator shapes** | Draw a shape with the mouse (or load a CSV) and play it from GEN OUT |
| **Play Doom** | Shareware Doom on the scope, played from the PC keyboard. Runs from temporary memory; a restart removes it |
| **Stealth red theme** | Red trace, icons and highlights, with a way back to the original |
| **USB login** | A root shell over the rear USB cable, which the live view and Doom need |
| **Splash maker** | Turns a picture into the scope's start-up screen format. *Writing it to the scope has not been tried yet* |

![Stealth red theme](docs/images/stealth_red.png)

| Drawing a shape | What came back into CH1 |
|---|---|
| ![](docs/images/shapes_page.png) | ![](docs/images/custom_shapes_measured.png) |

## What is where

- `programs/` Windows programs, ready to run
- `src/` their C# source. The `build*.ps1` scripts use the compiler that comes with Windows
- `console_mod/` adds the USB login, using the scope's own Linux started from RAM
- `theme/` builds and installs the red theme from your own scope's files
- `splash/` start-up screen maker and an example
- [`docs/FINDINGS.md`](docs/FINDINGS.md) everything learned: flash layout, remote commands, file formats, traps
- [`docs/IDEAS.md`](docs/IDEAS.md) what could be done next, and how sure each one is

## Using the programs

1. Install the USB login (see `docs/FINDINGS.md`). Without it, the live picture and Doom cannot work.
2. Connect the **rear** USB port. Windows gives you a serial port plus a device called `DSO2D15` (or `DSO2C10`).
3. Give that second device the WinUSB driver, for example with Zadig. The controls, presets, waveforms and generator pages need it.
4. Run `programs/Scope live view.exe`. Only one program can use the scope at a time.

Check what is wired to GEN OUT before switching the generator on.

## Not included

No Hantek firmware, flash dumps, icons or other Hantek files, no Doom game files, and no community packages. The scripts work from files you take from your own scope, or say what you need to find.

**The USB login has no password.** Anyone with the cable can change anything on the scope.

Not connected to Hantek or id Software. No warranty.
