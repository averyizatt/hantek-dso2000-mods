# Ideas not done yet

None of these has been made. The start-up screen, the picture behind the trace and frequency response plots were on this list and now work.

## Looks

- **A start-up animation.** After the splash there are several seconds before the scope program starts. A small script could draw to `/dev/fb0` in that gap. Likely.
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

- **Different backgrounds by mode,** or a new one at every start.
- **Automatic logging** of measurements over hours.
- **Protocol decoding on the PC** from saved waveforms.
- **Hidden menus.** The program contains menus for a multimeter, network, recorder and CAN/LIN decoding from other models. Many need hardware this scope does not have.
