# Ideas not done yet

"Checked" means the way in was confirmed on a real scope, but the mod itself was not made.

## Looks

- **Your own start-up screen. Checked.** The splash is a plain 800x480 picture at `0x200000` in flash, apart from the bootloader code. The scope already has `flash_erase` and `nandwrite`, and Linux reports that partition as writable. `splash/` makes the file. ![](images/splash_idea.png)
- **A start-up animation.** After the splash there are several seconds before the scope program starts. A small script could draw to `/dev/fb0` in that gap. Likely.
- **A picture behind the trace.** The program copies a ready-made background picture into the plot before each redraw (`anolis_wave_plot_backgroud` in libanolis), so it should be possible to swap it. Needs a code change in the program or library. Possible, harder.
- **New words in the menus.** The text is in `res_str.bin`. Its format has not been worked out.
- **More themes.** Only nine colour bytes and the icon files matter; see `theme/`.

## Fun

- **Pictures drawn by the trace.** A custom shape can be a skyline or a frog outline.
- **Playing sound clips** through GEN OUT: 4096 points repeated, so short loops only.
- **Video or a second monitor.** Anything written to `/dev/fb0` shows up. The USB link carries about 2.5 full pictures a second uncompressed, so video would need to be compressed or stored on the scope.
- **Screen saver or clock** when the scope has been idle.
- **Other small games.** Lua is already installed on the scope.
- **Doom on the scope's own buttons.** They use the same input device, but nobody has tried them in the game here.

## Useful

- **Frequency response plots.** Step the generator, measure CH1 and CH2, draw the curve on the PC. All the commands needed are known.
- **Automatic logging** of measurements over hours.
- **Protocol decoding on the PC** from saved waveforms.
- **Hidden menus.** The program contains menus for a multimeter, network, recorder and CAN/LIN decoding from other models. Many need hardware this scope does not have.
