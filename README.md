# USB Device Checker

**English** · [Magyar](README.hu.md) · [Deutsch](README.de.md)

Shows what a plugged-in USB device really does, and stops a cable that secretly pretends to be a keyboard.

Windows 10 and 11 · no installation · does not use the internet · Hungarian, English and German interface · made by **Sycra4President**

Inside the program it is called *USB Inspector* (English), *USB Vizsgáló* (Hungarian) and *USB-Prüfer* (German).

> **This program is free. If you paid for it, you were scammed.** Ask for your money back and open an issue to say where it was sold.

![A new keyboard asks for permission](kepek/engedely-en.png)

*The pictures were made with simulated devices.*

## Why

There are devices that look like a charging cable, a mouse or a USB stick but contain a tiny chip. They present themselves as a keyboard and type commands in your name within seconds. People who have never heard of them do not suspect anything.

A plain explanation you can send to anyone: **[Smart cables: what they are and how to protect yourself](docs/CABLES.en.md)**

## What it does

### 1. Cable protection

> ⚠️ **New in 1.1 and still experimental.** It passed all tests with simulated devices, but it has not been confirmed on a real PC yet. Keep a mouse at hand when you switch it on, and please report what you see in an issue.

When it is on, Windows **lets a new keyboard work only with your permission**. If a "cable" suddenly registers as a keyboard, it stays blocked and the program asks you. This also covers a dormant cable that wakes up weeks later.

- Your current keyboards keep working.
- A new barcode scanner, wireless receiver or macro mouse may also ask, because they register as keyboards too.
- The same keyboard in another USB port may count as new. **Keep a mouse at hand.**
- The program then starts with Windows, in the tray.

**Try it after switching it on:** plug in a spare keyboard. If it does not type and the question appears, protection works.

**Emergency exit:** if something goes wrong, right-click `kabelvedelem-ki.bat` and choose "Run as administrator". It can be done with a mouse alone.

### 2. Device test

1. Unplug the device you want to test and start the program.
2. Choose what you bought it as, then press **Start test**.
3. Plug it in when told and do not touch it for 30 seconds. Then use it if asked.
4. Read the result. You can save it as a report.

| Result | Meaning |
|---|---|
| Green | Nothing suspicious seen while watching. |
| Blue | No suspicious sign, but read the note. |
| Yellow | Something is worth looking into. |
| Red | Unplug it. |

**A cable that does not register with the PC never gets green:** a dormant smart cable behaves exactly like a normal one.

![Testing a cable](kepek/kabel-en.png)

## What it checks

1. **Identity:** raw USB descriptors and the Windows device tree, including functions the device should not have.
2. **Typing:** keystrokes are attributed per device (Raw Input). Anything typed in the hands-off phase, 8 keys within 240 ms, or Win+R / Win+X within 20 seconds of plugging in is flagged.
3. **Transformation:** a different identity or different functions on the same port.
4. **Processes:** programs started after plugging in, their signature and TCP connections.
5. **Leftovers:** autostart, services, scheduled tasks, programs, drivers, DNS, proxy, hosts file and root certificates, before and after.

A detailed description of the rules and the code is in [docs/HOGYAN-MUKODIK.md](docs/HOGYAN-MUKODIK.md) (Hungarian only for now).

## What it cannot see

- A dormant cable during a test. Only cable protection helps against that.
- Radio or SIM hardware inside the device, passive keyloggers, Thunderbolt memory access.
- Keystrokes of devices that were already plugged in when the program started.

## Download and build

Ready-made zip: [Releases](../../releases). It is not digitally signed, so Windows may warn you. If you do not trust an unknown exe (a good habit), run `fordit.bat` on Windows. It builds the program with the compiler already included in Windows.

## Privacy

Nothing is sent anywhere. A saved report contains your PC's name, the device's serial number and program paths, which may include your user name. **Read it before sharing it in public.**

## License

[MIT with Commons Clause](LICENSE): free to use (also inside a company), modify and share. **Selling it, or a service that essentially consists of it, is not allowed.** The source code is public, but this is not "open source" by the OSI definition. No warranty, use at your own risk.
