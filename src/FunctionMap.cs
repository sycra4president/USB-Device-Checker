// USB-leírók értelmezése, és annak eldöntése, milyen funkciókat jelent be az eszköz.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace UsbVizsgalo
{
    public static class FunctionMap
    {
        public static string Name(Func f)
        {
            switch (f)
            {
                case Func.Mouse: return L.T("Egér", "Mouse", "Maus");
                case Func.Keyboard: return L.T("Billentyűzet", "Keyboard", "Tastatur");
                case Func.Consumer: return L.T("Médiagombok", "Media keys", "Medientasten");
                case Func.SystemControl: return L.T("Rendszergombok (alvás, bekapcsolás)", "System keys (sleep, power)", "Systemtasten (Energiesparen, Ein/Aus)");
                case Func.VendorHid: return L.T("Gyártói vezérlőcsatorna", "Vendor control channel", "Steuerkanal des Herstellers");
                case Func.OtherHid: return L.T("Egyéb beviteli eszköz", "Other input device", "Anderes Eingabegerät");
                case Func.Storage: return L.T("Meghajtó (pendrive)", "Storage drive", "Laufwerk (USB-Stick)");
                case Func.CdRom: return L.T("CD-meghajtó", "CD drive", "CD-Laufwerk");
                case Func.Network: return L.T("Hálózati kártya", "Network adapter", "Netzwerkkarte");
                case Func.Serial: return L.T("Soros port", "Serial port", "Serielle Schnittstelle");
                case Func.Microphone: return L.T("Mikrofon", "Microphone", "Mikrofon");
                case Func.Speaker: return L.T("Hangszóró", "Speaker", "Lautsprecher");
                case Func.Camera: return L.T("Kamera", "Camera", "Kamera");
                case Func.Bluetooth: return L.T("Bluetooth-adapter", "Bluetooth adapter", "Bluetooth-Adapter");
                case Func.Hub: return L.T("Beépített USB-elosztó", "Built-in USB hub", "Eingebauter USB-Hub");
                case Func.Dfu: return L.T("Firmware-frissítő mód", "Firmware update mode", "Firmware-Update-Modus");
                case Func.VendorSpecific: return L.T("Gyártófüggő, meg nem nevezett funkció", "Unnamed vendor-specific function", "Unbenannte herstellerspezifische Funktion");
                case Func.Printer: return L.T("Nyomtató", "Printer", "Drucker");
                case Func.SmartCard: return L.T("Kártyaolvasó (chipkártya)", "Smart card reader", "Chipkartenleser");
                case Func.Phone: return L.T("Telefon vagy fényképezőgép", "Phone or camera", "Telefon oder Kamera");
                case Func.Billboard: return L.T("USB-C jelzőeszköz (Billboard)", "USB-C information device (Billboard)", "USB-C-Informationsgerät (Billboard)");
            }
            return f.ToString();
        }

        /// <summary>
        /// A nyers konfigurációs leíró feldolgozása. Ez az, amit az eszköz maga mond a gépnek,
        /// még mielőtt bármilyen driver települne, tehát rejtett funkció is látszik benne.
        /// </summary>
        public static List<UsbInterfaceInfo> ParseConfig(byte[] d, int configIndex)
        {
            var list = new List<UsbInterfaceInfo>();
            UsbInterfaceInfo cur = null;
            int i = 0;
            while (d != null && i + 2 <= d.Length)
            {
                int len = d[i], type = d[i + 1];
                if (len < 2 || i + len > d.Length) break;       // hibás leíró: nem olvasunk túl rajta
                if (type == 4 && len >= 9)
                {
                    cur = new UsbInterfaceInfo { Config = configIndex, Number = d[i + 2], Alt = d[i + 3], Cls = d[i + 5], Sub = d[i + 6], Proto = d[i + 7] };
                    list.Add(cur);
                }
                else if (type == 0x24 && cur != null && cur.Cls == 1 && cur.Sub == 1 && len >= 6)
                {
                    int term = d[i + 4] | (d[i + 5] << 8);
                    if (d[i + 2] == 2 && (term >> 8) == 2) cur.Mic = true;          // bemeneti terminál: mikrofon
                    if (d[i + 2] == 2 && ((term >> 8) == 4 || (term >> 8) == 5)) { cur.Mic = true; cur.Speaker = true; } // headset, telefon
                    if (d[i + 2] == 3 && (term >> 8) == 3) cur.Speaker = true;      // kimeneti terminál: hangszóró
                    if (d[i + 2] == 3 && ((term >> 8) == 4 || (term >> 8) == 5)) { cur.Mic = true; cur.Speaker = true; }
                }
                i += len;
            }
            return list;
        }

        static void FromInterface(UsbInterfaceInfo f, HashSet<Func> s)
        {
            switch (f.Cls)
            {
                case 0x01: if (f.Mic) s.Add(Func.Microphone); if (f.Speaker) s.Add(Func.Speaker); break;
                case 0x02:
                    if (f.Sub == 0x06 || f.Sub == 0x0C || f.Sub == 0x0D || f.Sub == 0x0E) s.Add(Func.Network);
                    else if (f.Sub == 0x02 && f.Proto == 0xFF) s.Add(Func.Network);   // RNDIS régi jelölése
                    else s.Add(Func.Serial);
                    break;
                case 0x03:
                    if (f.Proto == 1) s.Add(Func.Keyboard); else if (f.Proto == 2) s.Add(Func.Mouse);
                    break;
                case 0x06: s.Add(Func.Phone); break;
                case 0x07: s.Add(Func.Printer); break;
                case 0x08: s.Add(f.Sub == 0x02 || f.Sub == 0x05 ? Func.CdRom : Func.Storage); break;
                case 0x09: s.Add(Func.Hub); break;
                case 0x0B: s.Add(Func.SmartCard); break;
                case 0x0E: case 0x10: s.Add(Func.Camera); break;
                case 0x11: s.Add(Func.Billboard); break;              // képkimenetes USB-C kábelek és dokkolók jelzése
                case 0xE0: if (f.Sub == 1 && f.Proto == 3) s.Add(Func.Network); else s.Add(Func.Bluetooth); break;
                case 0xEF: if (f.Sub == 4) s.Add(Func.Network); break;
                case 0xFE: if (f.Sub == 1) s.Add(Func.Dfu); else s.Add(Func.VendorSpecific); break;
                case 0xFF: s.Add(Func.VendorSpecific); break;
            }
        }

        static void FromNode(NodeInfo n, HashSet<Func> s)
        {
            if (n.Id.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase))
            {
                foreach (string h in n.HardwareIds)
                {
                    int up = h.IndexOf("HID_DEVICE_UP:", StringComparison.OrdinalIgnoreCase);
                    int page, usage;
                    if (up < 0 || h.Length < up + 25) continue;
                    if (!int.TryParse(h.Substring(up + 14, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out page)) continue;
                    if (!int.TryParse(h.Substring(up + 21, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out usage)) continue;
                    if (page == 1 && (usage == 1 || usage == 2)) s.Add(Func.Mouse);
                    else if (page == 1 && (usage == 6 || usage == 7)) s.Add(Func.Keyboard);
                    else if (page == 1 && usage == 0x80) s.Add(Func.SystemControl);
                    else if (page == 0x0C) s.Add(Func.Consumer);
                    else if (page >= 0xFF00) s.Add(Func.VendorHid);
                    else s.Add(Func.OtherHid);
                }
                if (Eq(n.Cls, "Keyboard")) s.Add(Func.Keyboard);
                if (Eq(n.Cls, "Mouse")) s.Add(Func.Mouse);
                return;
            }
            if (Eq(n.Cls, "Net")) s.Add(Func.Network);
            else if (Eq(n.Cls, "Ports") || Eq(n.Cls, "Modem")) s.Add(Func.Serial);
            else if (Eq(n.Cls, "DiskDrive")) s.Add(Func.Storage);
            else if (Eq(n.Cls, "CDROM")) s.Add(Func.CdRom);
            else if (Eq(n.Cls, "Camera") || Eq(n.Cls, "Image")) s.Add(Func.Camera);
            else if (Eq(n.Cls, "Bluetooth")) s.Add(Func.Bluetooth);
            else if (Eq(n.Cls, "WPD") && n.Id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) s.Add(Func.Phone);
            else if (Eq(n.Cls, "SmartCardReader")) s.Add(Func.SmartCard);
            else if (Eq(n.Cls, "Keyboard")) s.Add(Func.Keyboard);
            else if (Eq(n.Cls, "Mouse")) s.Add(Func.Mouse);
        }

        static bool Eq(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public static HashSet<Func> Derive(UsbDeviceInfo dev)
        {
            var s = new HashSet<Func>();
            if (dev.DevClass == 9) s.Add(Func.Hub);
            foreach (var f in dev.Interfaces) FromInterface(f, s);
            foreach (var n in dev.Nodes) FromNode(n, s);
            // A pendrive WPD-csomópontja és a CD-ként is látszó lemez ne duplázzon feleslegesen.
            if (s.Contains(Func.Storage)) s.Remove(Func.Phone);
            return s;
        }

        /// <summary>Fejlesztői lapkák gyártóazonosítói. Boltban vett egérben ilyennek nem kellene lennie.</summary>
        public static string HobbyVendor(int vid)
        {
            switch (vid)
            {
                case 0x2341: case 0x2A03: return "Arduino";
                case 0x2E8A: return "Raspberry Pi";
                case 0x16C0: return "V-USB / Teensy";
                case 0x1B4F: return "SparkFun";
                case 0x239A: return "Adafruit";
                case 0x303A: return "Espressif (ESP32)";
                case 0x03EB: return "Atmel / Microchip";
                case 0x1209: return "pid.codes";
                case 0x1781: return "MECANIQUE / USBtiny";
            }
            return null;
        }
    }
}
