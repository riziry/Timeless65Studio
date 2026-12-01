# Timeless65 Studio

A small, fast Windows app for the **Timeless65** keyboard. It does the job of the official screen-animation app and adds settings for the knob, the backlight and the Fn shortcuts, all in one window.

![Screen page](docs/screen.png)

> **Unofficial.** This is a community project. It is not made, endorsed or supported by the keyboard's manufacturer. It talks to the keyboard with the same USB messages the official tools use, but use it at your own risk.

## Features

**Screen**
- Drop in a GIF, PNG or JPG. It is fitted to the 240 × 480 screen automatically (Fill, Fit inside or Stretch).
- The preview is the real screen size, so what you see is what the keyboard shows.
- Drag to move the picture, scroll to zoom. Rotate, mirror and background colour are one click. Wide pictures get a "Rotate 90°" suggestion.
- Both screens the keyboard can hold, up to 20 frames each, with adjustable speed (100–1000 ms per frame).
- Sync the keyboard clock with one click.

**Knob**
- **Presets:** one click sets the whole knob (turning and pressing, normally and while holding Fn). Two to start with: "Volume & music" (volume and mute; with Fn, tracks and play / pause) and "Scroll & tabs" (scrolling and mute; with Fn, browser tabs and play / pause). Save your own setup as a preset, rename, update or delete presets, and switch them from the tray icon too.
- **Fn + N** goes to the next preset (turn it on on the Knob page). A short note at the bottom of the screen shows which preset is on. This needs the app running (window or tray).
- Choose what turning does: volume, tracks, scrolling, zoom, browser tabs, virtual desktops, arrows, undo/redo and more, or any custom key.
- Choose what pressing does: mute, play/pause, lock PC, screenshot, calculator and more.
- **Task view** on the press: the first press opens Task view, turning with "Arrows ← →" moves between windows, and the next press opens the one you picked. The app does this, so it needs to be running (window or tray).
- Separate settings for normal use and while holding Fn.
- **Switch windows:** turn the knob to move through open windows like Alt + Tab. This one needs the app running in the background (it can sit in the tray and start with Windows).

**Lighting**
- 18 backlight effects, grouped into steady, reacting to typing and moving. Point at one to see an animated preview on a drawing of the keyboard, and click to use it.
- Backlight on/off switch, brightness and speed.
- Lists the keyboard's own lighting keys (Fn + ] for colour, Fn + \ for effect …), read from your Fn layer.
- Follows changes made on the keyboard itself, such as Fn + ↑, while the page is open.
- To change the colour, press **Fn + ]** on the keyboard (see [why](docs/PROTOCOL.md#lighting-custom-values-channel-3)).

**Fn keys**
- See every Fn shortcut on a drawing of the keyboard (with its knob and screen), colour-coded like the manual's sections: connection, system, screen, lighting, media.
- Each shortcut is explained the way the manual explains it, for example "tap to connect to Bluetooth device 1, hold to pair".
- See the **second set** that Fn + Tab switches Fn + 1 … = to (screen brightness, task view, backlight, tracks, volume). It is built into the keyboard, so it can be shown but not changed.
- Change what any Fn + key does: media keys, Windows shortcuts, keys a 65 % keyboard lacks (Delete, Home, End, Page Up/Down, Print Screen, ` ~, F1–F20), lighting, the keyboard's own functions, or any shortcut you press.
- A warning appears before you move the only key that can do something, such as Bluetooth pairing or factory reset.
- Restore one key or all of them to the factory setting.

Knob, lighting and Fn settings are saved inside the keyboard, so they keep working on any PC without this app (except "Switch windows").

| Knob | Lighting | Fn keys |
|---|---|---|
| ![Knob page](docs/knob.png) | ![Lighting page](docs/lighting.png) | ![Fn keys page](docs/fn-keys.png) |

## Download and run

1. Download `Timeless65Studio.exe` from the [Releases](../../releases) page.
2. Connect the keyboard with the **USB cable**.
3. Run the exe. There is nothing to install, and it doesn't need admin rights.

Windows may show a SmartScreen warning because the exe isn't code-signed. Click **More info → Run anyway**, or build it yourself from source (below).

**Requirements:** Windows 10 or 11 (64-bit). It uses .NET Framework 4.8, which is already part of Windows 10 and 11.

Close the official Timeless65 app before using this one, so the two don't talk to the keyboard at the same time.

## Where it keeps its files

Settings and a log are stored in `%LOCALAPPDATA%\Timeless65Studio`. It holds:
- `settings.ini` and one `.ini` per screen
- `screenN.sent`, the frames last sent to each screen
- `fn-layer-factory.txt`, a copy of your factory Fn layer, made the first time you open the Fn keys page
- `knob-presets.txt`, your knob presets (written the first time you change one)
- `log.txt`

**To remove the app:** if you turned on "Start with Windows", turn it off first (Knob page). Then quit it from the tray icon and delete the exe and that folder.

## Build from source

No SDK or Visual Studio needed. Windows already includes the C# compiler:

```bat
build.bat
```

This produces `Timeless65Studio.exe` next to the sources. To make release files, set the version in `AssemblyInfo.cs` and run `dist.bat 1.0.0`. It builds, then puts the exe, a zip (exe + license) and `SHA256SUMS.txt` in `dist\`.

The compiler that ships with Windows supports C# 5, so newer C# features (string interpolation, `?.`, expression-bodied members) won't build.

| File | Contents |
|---|---|
| `App.cs` | Entry point, main window, Screen page, command-line hooks |
| `Media.cs` | Image/GIF loading and rendering to RGB565 |
| `Device.cs` | Screen and clock protocol (MI_03) |
| `Hid.cs` | Low-level HID access |
| `Via.cs` | VIA protocol (knob, lighting, keymap) |
| `Knob.cs`, `Light.cs`, `FnKeys.cs` | The Knob, Lighting and Fn keys pages |
| `Tray.cs` | Tray icon, start with Windows, the Alt + Tab switcher |
| `Ui.cs` | Shared colours and controls |
| `Store.cs` | Settings and log files |
| `AssemblyInfo.cs` | Version number shown in the exe's properties |

How the keyboard's USB protocol works, its quirks, and the command-line test hooks are documented in **[docs/PROTOCOL.md](docs/PROTOCOL.md)**.

## Contributing

Issues and pull requests are welcome. Bug reports are most useful with:
- what you did and what happened
- whether you used the USB cable or the 2.4 GHz dongle
- the relevant lines from `%LOCALAPPDATA%\Timeless65Studio\log.txt`

For changes that write to the keyboard, test them on a real Timeless65 and say so in the pull request.

## License

[MIT](LICENSE). "Timeless65" is the name of the keyboard and belongs to its maker. It is used here only to say which keyboard this app works with.
