// Bemutató adatok: így néz ki egy ártalmatlan és egy támadó eszköz eredménye. Nem valódi mérés.
using System;
using System.Collections.Generic;

namespace UsbVizsgalo
{
    static class Demo
    {
        static NodeInfo Hid(string id, int page, int usage, string cls)
        {
            return new NodeInfo { Id = "HID\\" + id, Cls = cls, Desc = cls == "Keyboard" ? "HID Keyboard Device" : cls == "Mouse" ? "HID-compliant mouse" : "HID-compliant device", HardwareIds = new[] { "HID_DEVICE_UP:" + page.ToString("X4") + "_U:" + usage.ToString("X4") }, Provider = "Microsoft", Inf = "input.inf", Depth = 1 };
        }

        public static Evidence CleanMouse()
        {
            var d = new UsbDeviceInfo { InstanceId = @"USB\VID_1A2C&PID_0042\DEMO", Vid = 0x1A2C, Pid = 0x0042, Product = "USB OPTICAL MOUSE", DescriptorOk = true };
            d.Interfaces.Add(new UsbInterfaceInfo { Config = 1, Number = 0, Cls = 3, Sub = 1, Proto = 2 });
            d.Nodes.Add(Hid("DEMO1", 1, 2, "Mouse"));
            return new Evidence { Kind = DeviceKind.Eger, Device = d, RawInputActive = true, SnapshotOk = true, Finished = true, HandsOffSeconds = 30, UseSeconds = 34, MovesUse = 900, ClicksUse = 12, PluggedAt = DateTime.Now };
        }

        public static Evidence BadMouse()
        {
            var d = new UsbDeviceInfo { InstanceId = @"USB\VID_16C0&PID_0486\DEMO", Vid = 0x16C0, Pid = 0x0486, Product = "USB Optical Mouse", DescriptorOk = true };
            d.Interfaces.Add(new UsbInterfaceInfo { Config = 1, Number = 0, Cls = 3, Sub = 1, Proto = 2 });
            d.Interfaces.Add(new UsbInterfaceInfo { Config = 1, Number = 1, Cls = 3, Sub = 1, Proto = 1 });
            d.Interfaces.Add(new UsbInterfaceInfo { Config = 1, Number = 2, Cls = 8, Sub = 6, Proto = 0x50 });
            d.Nodes.Add(Hid("DEMO1", 1, 2, "Mouse")); d.Nodes.Add(Hid("DEMO2", 1, 6, "Keyboard"));
            var e = new Evidence { Kind = DeviceKind.Eger, Device = d, RawInputActive = true, SnapshotOk = true, Finished = true, HandsOffSeconds = 30, UseSeconds = 6, KeysHandsOff = 11, Locked = true, PluggedAt = DateTime.Now, Injected = new Injection { RunShortcut = true, Key = 'R', Seconds = 1.4 } };
            e.Transcript.AddRange(new[] { "Win", "Win+r", "p", "e", "l", "d", "a", "Space", "s", "o", "r", "Enter" });
            e.Processes.Add(new ProcStart { Name = "powershell.exe", Path = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", IsShell = true, Parent = "explorer.exe", CommandLine = "powershell (demo)", Phase = TestPhase.HandsOff });
            return e;
        }
    }
}
