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

### Knob press shortcuts (F21 / F22)

The firmware stores Ctrl/Shift/Alt/Win on the knob press but ignores them, so a press shortcut with modifiers is performed by the app. The knob sends F21 (normal layer) or F22 (Fn layer), the same hook swallows it, and the app sends the shortcut (`Switcher.Assist`, saved as `pressAssist0` / `pressAssist1`). Win + L uses `LockWorkStation`, because Windows ignores a simulated Win + L.

**Task view (Win + Tab)** takes two presses:

1. The first press sends Win + Tab. A 50 ms timer then notes which window takes the foreground (for up to 2 s). It never waits on the hook thread.
2. A second press while that window is still in front sends Enter, which opens the highlighted window. Turning the knob with "Arrows ← →" moves the highlight. Enter is also sent when the foreground window is `XamlExplorerHostIslandWindow` or `MultitaskingViewFrame` (Task view or Alt + Tab on Windows 11 / 10), so it works when they were opened some other way.
3. Pressing while "Switch windows" holds Alt releases Alt, which picks that window.

Before this, the "Task view" press was the keyboard's own key `0x7F0D`, which simply opens and closes Task view. Presets saved with it are converted when they are loaded. The knob page shows a hint when the keyboard still has the old key.

### Next knob preset (F20 on Fn + N)

Knob presets live in the app (`knob-presets.txt`), so switching them from the keyboard goes through the app. The switch "Fn + N switches to the next preset" on the Knob page writes F20 (`0x006F`) to Fn + N, which is layer 1, key (4,7). It saves the old value as `presetKeyOld` in the settings and puts it back when the switch is turned off. Any Fn key can also be given "Next knob preset" on the Fn keys page.

The hook swallows F20 and reacts once per press, not on key repeat. The knob page then writes the next preset: the one after the preset on the knob, or after the last one applied, wrapping around. A note at the bottom of the screen shows its name. That window never takes the focus or the mouse (`WS_EX_NOACTIVATE`, `WS_EX_TRANSPARENT`). A second press while the first one is still being written is queued.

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

The app writes brightness, effect and speed live, queueing only the newest value while a slider is dragged. It saves once, 0.9 s after you stop adjusting. While the page is open it reads brightness, effect and speed again every 2 s (not within 2.5 s of a change made in the app), so changes made with the keyboard's Fn keys show up. To list those Fn keys it also reads keymap layer 1 when the page opens.

**Per-key colours (not available so far).** Every effect lights the whole keyboard. What was checked:

- **VIA.** The VIA definition that ships with the keyboard (`Timeless65 USB.JSON`) has only brightness, effect (0–18), speed and colour, all on channel 3. A read-only probe (VIA `0x08` "get value", channels 0–8 × ids 0–12) found real values only at channel 3, ids 1–4. Every other channel and id echoes the request back with zeros. The "keyboard value" reads (`0x02`, ids 1, 2, 4) also return only zeros.
- **The chip is an Evision VS11K09A.** The official app is Evision's generic driver (profile `DeviceNUMInfo` = `eevision_A_kb_001_20180108_ak60`). MI_03 is Evision's protocol, and config bytes 1–2 and 8–9 hold the lighting that VIA shows (effect, brightness, saturation, hue). The generic driver has a per-key "Custom" effect (mode 20 = `0x14`, as in OpenRGB's Evision support) and a per-key editor. Its key map gives each key a light index (in that generic map H, J, K, L are 69–72).
- **Custom mode exists, but nothing can fill it.** Tested on a real keyboard (2026-12-01, with the owner watching):
  - VIA effect 20 is refused: the keyboard falls back to effect 1 (Wave).
  - Writing `0x14` (20) to config byte 1 with MI_03 `0x06` is accepted. VIA then reads effect 20 too, and every key goes dark, as expected for an empty per-key colour table.
  - Evision's "read custom colour data" (`0x10`) and "write custom colour data" (`0x11`, tried with red for light indices 69–72 = H J K L) both answer with status `FF` in byte 7 of the echo. Supported commands answer `00` there. Nothing lit up.
  - Config reads (`0x05`) past byte `0x36` return `FF` up to `0x3F` and zeros after that, so there's no colour table in reach.
  - The effect was then set back to 7 the same way.

  Without the command that loads the colour table, per-key colours can't be set. Blind tries of other command numbers weren't made, because unknown MI_03 commands could hit flash (`0x23` already erases the screen memory).
- **No mixing.** Even where the custom mode exists, it shows a fixed colour per key for the whole keyboard. No mode keeps some keys solid while the rest animates.

### Fn layer (keymap layer 1)

- The Fn key is `MO(1)` (`0x5221`).
- This firmware uses the **new** QMK keycode numbers, for example lighting keys `0x7820–0x782A`.
- Keyboard-specific functions are `0x7F00 + index`, in the order of the VIA JSON `customKeycodes`. The app names them after what the manual says the factory keys do:

| Code | VIA JSON name | Factory key | What it does (manual) |
|---|---|---|---|
| `7F00` | 2.4G | Fn + R | 2.4 GHz. Tap to reconnect, hold to pair the receiver |
| `7F01–7F03` | BT1–BT3 | Fn + Q / W / E | Bluetooth device 1–3. Tap to connect, hold to pair |
| `7F04` | Win lock | Fn + Win | Turns the Windows key off and on |
| `7F05` | scan delay | Fn + H | Not in the manual |
| `7F06` | OLED set | Fn + Enter | Switches what the screen shows |
| `7F07` | OLED power | Fn + B | Turns the screen animation off and on |
| `7F08` | Mac | Fn + A | Windows / macOS mode (swaps Win and Alt) |
| `7F09` | F-key swap | Fn + Tab | Switches Fn + 1 … = to the "2nd layer combination" (see below) |
| `7F0A` | LED trend | Fn + [ | Lighting direction |
| `7F0B` | all LEDs off | Fn + Space | Backlight and screen off and on |
| `7F0C` | test | Fn + Backspace | Not in the manual |
| `7F0D`, `7F0E` | Win+Tab, Win+E | (none) | The keyboard's own Win + Tab and Win + E |

- **`0x7C00` on Fn + Esc.** In QMK this number is the bootloader key, but the manual says Fn + Esc types ` ~ on a short press and restores the factory settings when held for 3 seconds. The app describes it that way.
- **The second set ("2nd Layer Combination").** After Fn + Tab, the manual lists Fn + 1 … = as screen brightness − / +, Win + Tab (Mission Control on macOS), Win + E (Launchpad), backlight − / +, previous / play-pause / next, mute, volume − / +. These are not stored in the keymap: layers 2 and 3 are plain copies of layer 0. The firmware does this itself, so the app shows the set but can't change it.
- Layer 1 also holds keys that aren't on the ANSI board (for other layouts), for example (3,12) = next effect and (5,12) = `MO(1)`. The page only shows and edits the 63 ANSI keys.
- The page reads both layers with bulk `0x12` reads, again each time the page is opened. On first open it saves the factory Fn layer to `fn-layer-factory.txt`, which "Restore" uses. Each change is a single `0x13` write followed by a read-back. "Restore all" only touches keys on the map, never the knob's slots. A key that is transparent (`0x0001`) and a key that holds its own normal keycode count as the same.
- F20–F24 are not offered as plain Fn functions, because the app's keyboard hook listens for them: F20 is "Next knob preset" (offered under that name), F21/F22 are the knob press helpers, and F23/F24 are "Switch windows".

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
| `--shot out.png --light [--fx n] [--bottom]` or `--shot out.png --knob [--bottom]` | No | Lighting page: preview effect `n` (as when pointing at it). `--bottom` scrolls the right-hand column of the Lighting or Knob page to the end. |
| `--shot out.png --fn [--second] [--select row,col] [--tab n] [--clock]` | No | Fn keys page: show the second set, pick a key (matrix row and column, e.g. `2,1` for Q), open an editor tab (0–5), draw a clock instead of your picture on the keyboard's screen. |
