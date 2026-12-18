# SelfFrame

[Русский](README.ru.md)

See yourself on your Windows laptop while you film with an iPhone.

The back camera of an iPhone is the good one, and it faces away from its own screen. SelfFrame puts the iPhone screen on the laptop over Wi-Fi, turned the right way, with framing guides on top. The video is still recorded by the iPhone in full quality.

![SelfFrame with the grid on](docs/live.png)

## What it does

- Turns the picture upright when the iPhone lies horizontally, in either direction
- Rule of thirds grid that you can resize and move to match the camera picture
- 9:16 frame that shows what survives in a vertical cut
- Take timer on the space bar
- Mirror view, full screen, stay on top
- Tells you when the picture has frozen and offers a restart
- Controls hide by themselves
- English and Russian

![The 9:16 frame](docs/vertical.png)

The 9:16 frame at work: a vertical cut of this shot would lose the speaker.

## Install

1. Download `SelfFrame-Setup.exe` from [Releases](../../releases/latest) and run it.
2. Windows will warn about an unknown publisher, because a code signing certificate costs money. Choose **More info**, then **Run anyway**.
3. Press **Install**.

You need 64-bit Windows 10 or 11 and an iPhone on the same Wi-Fi.

The setup downloads the [uxplay-windows](https://github.com/leapbtw/uxplay-windows) receiver (92 MB) from its own release page and checks its SHA-256 before running it. For an offline install put `uxplaywindows-installer.msi` version 2.0.0.1736 next to the setup.

To remove everything, use **Settings > Apps > SelfFrame**.

## Use

1. Open SelfFrame.
2. On the iPhone open Control Center, tap **Screen Mirroring** and choose **SelfFrame**.
3. Open the camera and put the iPhone in place. If you are upside down, press **Right** (or **Left**) and connect again.

Turn on Do Not Disturb before filming, otherwise notifications show up on the laptop too.

| Key | Action |
| --- | --- |
| Space | Start or stop the take timer |
| G | Grid |
| R | 9:16 frame |
| M | Mirror |
| F or double click | Full screen, Esc to leave |
| T | Keep on top |
| Mouse wheel, right button | Resize and move the guides |

## Good to know

- The take timer only counts. You start the recording on the iPhone yourself.
- The picture arrives with a small delay. It is fine for checking the frame, light and focus.
- Changing the position or the mirror restarts the receiver, so the iPhone has to be connected again.
- Some apps rotate their own screen when the iPhone is horizontal. Use **Portrait** for those.
- On public Wi-Fi close SelfFrame when you are done: others on that network could see the receiver. Closing SelfFrame stops it.
- Tested so far on Windows 11 only. Reports from Windows 10 are welcome.

## If something goes wrong

**SelfFrame is missing from the list on the iPhone.** Check that both devices are on the same Wi-Fi and that the network allows devices to see each other. Guest networks often do not. Restarting the laptop helps too.

**The picture froze.** Press the restart button in the top right corner and connect again. A recording on the iPhone is a separate thing, but check that it is still running.

**The setup failed.** The details are in `%TEMP%\SelfFrame-Setup.log`. The receiver log is `%APPDATA%\SelfFrame\receiver.log`.

## Privacy

SelfFrame sends nothing anywhere and has no analytics. The picture goes from the iPhone to the laptop inside your network and is not saved. To notice a freeze the app compares a checksum of the picture every two seconds. The only download is the receiver, during setup. The firewall rule lets in devices from your local network only.

## Build

Nothing to install, the compiler is part of Windows:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is in `dist`. To work on the interface without an iPhone, run `SelfFrame.exe --demo name`, where `name` is the process name of any program whose window should play the part of the video.

How it works: the window of SelfFrame is transparent, and the borderless video window of the receiver is kept right below it. The controls and guides are drawn on top. The code is two C# files with two XAML files.

## Credits

The hard part, receiving AirPlay, is done by [uxplay-windows](https://github.com/leapbtw/uxplay-windows) by leapbtw, which is built on [UxPlay](https://github.com/FDH2/UxPlay). SelfFrame starts it as a separate program and does not include its code.

SelfFrame is released under the [MIT License](LICENSE). It is not affiliated with Apple. iPhone and AirPlay are trademarks of Apple Inc.
