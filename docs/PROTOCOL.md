# Timeless65 protocol notes

Everything here was worked out by capturing the official app's USB traffic and by testing against a real keyboard. Nothing comes from vendor documentation. If your keyboard behaves differently (another firmware version, for example), please open an issue with the output of `--probe` and `--knob-probe`.

The keyboard exposes two HID interfaces that matter:

| Interface | Usage page | Used for |
|---|---|---|
| MI_03 | `0xFF1C` | Screen animations and clock (vendor protocol) |
| MI_01 | `0xFF60` | Knob, lighting and Fn layer (standard VIA raw HID) |

USB IDs: VID `0x320F`, PID `0x5055` (USB cable) and `0x5088` (2.4 GHz dongle).

## Screen and clock (MI_03)

- 64-byte output reports with report ID 4, 8-byte input reports.
- Packet layout: `04 | sumLo sumHi | cmd | len | off0 off1 off2 | data…`. The sum is a 16-bit sum of bytes 3–63. The keyboard echoes the first 8 bytes of every packet. For reads, bytes 4–7 of the echo carry the data.
- Commands:

| Cmd | Meaning |
|---|---|
| `01` | Begin |
| `02` | End |
| `05` | Read config (4 bytes per read, 0x36 bytes in total) |
| `06` | Write config |
| `23` | Erase screen memory (takes about 12–22 s to answer) |
| `21` | Screen data (56 bytes per packet) |

- Upload sequence: `01`, read config, `02`, `01`, `06` config, `02`, `23`, `21`…, `02`.
- Pixels are RGB565 big-endian, row-major, 240 × 480. Each frame sits in a 0x40000-byte slot. Screen 1's frames come first, then Screen 2's (at least 1 frame).
- Config bytes:

| Byte | Meaning |
|---|---|
| `0x21` | Screen to show (1 or 2) |
| `0x22` | Screen 1 frame count |
| `0x23–0x29` | Clock in BCD: sec, min, hour, weekday (Sun = 0), day, month, year |
| `0x2B–0x2C` | Frame time in ms (little-endian, at least 100) |
| `0x2E` | Screen 2 frame count |

All other config bytes are written back unchanged.

## VIA interface (MI_01)

32-byte reports. The firmware reports VIA protocol 11 with 4 layers.

### Knob

- **Press:** matrix key **(row 1, col 15)**, factory value Mute (`0x00A8`). The VIA JSON that ships with the keyboard says (0,15), which is wrong. It is read and written with the keymap-buffer commands `0x12` and `0x13`, because this firmware gives an invalid answer to `0x04`.
- **Turn:** encoder 0, read with `0x14` and written with `0x15` (clockwise flag 1 = turning right). The firmware stores these at keys (7,14) and (7,15).
- The knob uses legacy QMK keycodes.
- The app reads every change back to confirm it. The Knob page edits layer 0 ("Normal") and layer 1 ("While holding Fn").

### "Switch windows" (knob → Alt+Tab)

With this preset the knob sends F23 (left) and F24 (right). While the app runs (window open or in the tray), a low-level keyboard hook (`Switcher` in `Tray.cs`) catches those two keys so they never reach other programs, and drives the real Alt+Tab switcher:

1. On the first click it holds Alt.
2. Each click presses Tab, or Shift+Tab for left.
3. It releases Alt 650 ms after the knob stops (setting `switchReleaseMs`).

### Lighting (custom values, channel 3)

| Command | Format |
|---|---|
| Read | `0x08 ch id` |
| Write | `0x07 ch id data…` |
| Save to keyboard memory | `0x09 ch` |

| Value id | Meaning |
|---|---|
| 1 | Brightness 0–9 |
| 2 | Effect 0–18 (0 = off) |
| 3 | Speed 0–4 (reads `0xFF` on this firmware until it is first set) |
| 4 | Colour as 2 bytes: hue **0–44** and saturation 0–255 (0 = white) |

**Colour quirk.** The VIA JSON declares a standard VIA colour (0–255 QMK hue), but this firmware uses 0–44. The built-in Fn + ] (Hue+, `0x7823`) steps it by one and wraps 44 → 0. Values above 44 give unrelated colours, and the 0–44 steps don't follow the usual colour wheel (hue 15 is cyan/blue). For these reasons the app never writes the colour and tells the user to press Fn + ] on the keyboard instead. A PC can't press Fn itself, because the firmware handles Fn internally.

The app writes brightness, effect and speed live, queueing only the newest value while a slider is dragged. It saves once, 0.9 s after you stop adjusting.

### Fn layer (keymap layer 1)

- The Fn key is `MO(1)` (`0x5221`).
- This firmware uses the **new** QMK keycode numbers: lighting keys are `0x7820–0x782A` and firmware-update mode is `0x7C00`.
- Keyboard-specific functions are `0x7F00 + index`, in the order of the VIA JSON `customKeycodes`: 2.4G, BT1–3, Win lock, scan delay, OLED set, OLED power, Mac, F-key swap, LED trend, all LEDs off, test, Win+Tab, Win+E.
- The page reads both layers with bulk `0x12` reads. On first open it saves the factory Fn layer to `fn-layer-factory.txt`, which "Restore" uses. Each change is a single `0x13` write followed by a read-back. "Restore all" only touches keys on the map, never the knob's slots.

## Command-line test hooks

These run without opening the window. Output goes to the file you name.

| Command | Writes to the keyboard? | What it does |
|---|---|---|
| `--probe out.txt` | No | Lists the keyboard's HID interfaces and reads the screen config. |
| `--render in.gif out.png` | No | Renders the frames that would be sent into a contact sheet. |
| `--upload in.gif log.txt [--dry]` | Yes (not with `--dry`) | Sends the file to Screen 1. `--dry` only logs the packets. |
| `--sync [out.txt]` | Yes | Sets the keyboard clock. |
| `--knob-probe out.txt` | No | Reads the knob settings. |
| `--knob-selftest out.txt` | Same values | Writes the current knob values back unchanged. |
| `--knob-cleanup out.txt` | Yes | Clears key (0,15) on each layer if something was written there. |
| `--keymap out.txt` | No | Dumps the whole 8 × 16 keymap of every layer. |
| `--light-probe out.txt` | No* | Reads the lighting values. *If the name ends in `w.txt`, it also writes the current brightness back unchanged. |
| `--light-watch out.txt seconds` | No | Logs every change of the lighting values, for example while you press the keyboard's own lighting keys. |
| `--light-set out.txt b0 b1` | Yes (not saved) | Writes raw colour bytes. For research only. |
| `--shot out.png [--load f] [--slot n] [--knob\|--light\|--fn] [--bottom]` | No | Opens the UI, saves a screenshot, then closes. `--load` replaces the screen's picture in your saved settings. |
