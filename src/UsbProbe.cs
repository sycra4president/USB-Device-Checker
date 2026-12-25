// Az USB-eszközök felderítése: eszközfa a Windowstól, nyers leíró közvetlenül az eszköztől.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace UsbVizsgalo
{
    class KeyboardNode { public string Id, PhysicalId; public int Problem; }

    static class UsbProbe
    {
        static Native.DEVPROPKEY KeyBusDesc = new Native.DEVPROPKEY("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4);
        static Native.DEVPROPKEY KeyFirstInstall = new Native.DEVPROPKEY("83da6326-97a6-4088-9453-a1923f573b29", 101);
        static Native.DEVPROPKEY KeyProvider = new Native.DEVPROPKEY("a8b865dd-2e3d-4094-ad97-e593a70c75d6", 9);
        static Native.DEVPROPKEY KeyInf = new Native.DEVPROPKEY("a8b865dd-2e3d-4094-ad97-e593a70c75d6", 5);

        // Tesztkampók: valódi USB nélkül is végigjátszható a teljes vizsgálat. A kész programban mindig üresek.
        public static Func<List<string>> FakeList; public static Func<string, UsbDeviceInfo> FakeRead; public static Func<string, string> FakeParent;

        static string[] Multi(char[] b, int n)
        {
            return new string(b, 0, Math.Min(n, b.Length)).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>A most csatlakoztatott fizikai USB-eszközök (gyökér-elosztók és részfunkciók nélkül).</summary>
        public static List<string> ListPresent()
        {
            if (FakeList != null) return FakeList();
            return ListAll("USB").Where(IsPhysical).ToList();
        }

        static List<string> ListAll(string enumerator)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int len;
                int r = Native.CM_Get_Device_ID_List_SizeW(out len, enumerator, Native.IDLIST_ENUMERATOR | Native.IDLIST_PRESENT);
                if (r != 0) throw new InvalidOperationException(L.T("Az USB-eszközök listája nem kérhető le", "The list of USB devices is not available", "Die Liste der USB-Geräte ist nicht abrufbar") + " (CM " + r + ").");
                var buf = new char[len + 512];
                r = Native.CM_Get_Device_ID_ListW(enumerator, buf, buf.Length, Native.IDLIST_ENUMERATOR | Native.IDLIST_PRESENT);
                if (r == 0) return Multi(buf, buf.Length).ToList();
                System.Threading.Thread.Sleep(30);        // közben változott a lista: újra
            }
            throw new InvalidOperationException(L.T("Az USB-eszközök listája folyamatosan változik.", "The list of USB devices keeps changing.", "Die Liste der USB-Geräte ändert sich ständig."));
        }

        public static bool IsPhysical(string id)
        {
            string u = id.ToUpperInvariant();
            if (!u.StartsWith("USB\\") || u.StartsWith("USB\\ROOT_HUB")) return false;
            int a = u.IndexOf('\\', 4);
            string hw = a > 0 ? u.Substring(4, a - 4) : u.Substring(4);
            return hw.IndexOf("&MI_", StringComparison.Ordinal) < 0;
        }

        static string Prop(uint dn, uint p)
        {
            uint t; int len = 4096; var b = new byte[len];
            if (Native.CM_Get_DevNode_Registry_PropertyW(dn, p, out t, b, ref len, 0) != 0 || len < 2) return "";
            return Encoding.Unicode.GetString(b, 0, len).TrimEnd('\0');
        }

        static int PropInt(uint dn, uint p)
        {
            uint t; int len = 4; var b = new byte[4];
            if (Native.CM_Get_DevNode_Registry_PropertyW(dn, p, out t, b, ref len, 0) != 0) return -1;
            return BitConverter.ToInt32(b, 0);
        }

        static string PropEx(uint dn, Native.DEVPROPKEY k)
        {
            uint t; int len = 2048; var b = new byte[len];
            if (Native.CM_Get_DevNode_PropertyW(dn, ref k, out t, b, ref len, 0) != 0 || len < 2) return "";
            return Encoding.Unicode.GetString(b, 0, len).TrimEnd('\0');
        }

        static DateTime? PropDate(uint dn, Native.DEVPROPKEY k)
        {
            uint t; int len = 8; var b = new byte[8];
            if (Native.CM_Get_DevNode_PropertyW(dn, ref k, out t, b, ref len, 0) != 0 || len != 8) return null;
            try { return DateTime.FromFileTime(BitConverter.ToInt64(b, 0)); } catch (ArgumentOutOfRangeException) { return null; }
        }

        public static string IdOf(uint dn)
        {
            var sb = new StringBuilder(512);
            return Native.CM_Get_Device_IDW(dn, sb, sb.Capacity, 0) == 0 ? sb.ToString() : "";
        }

        /// <summary>Egy részfunkciótól (pl. HID-gyűjtemény) felfelé megkeresi a fizikai USB-eszközt.</summary>
        public static string PhysicalParent(string id)
        {
            uint dn;
            if (Native.CM_Locate_DevNodeW(out dn, id, 0) != 0) return null;
            for (int i = 0; i < 12; i++)
            {
                string s = IdOf(dn);
                if (s.Length > 0 && IsPhysical(s)) return s;
                uint p; if (Native.CM_Get_Parent(out p, dn, 0) != 0) return null;
                dn = p;
            }
            return null;
        }

        public static string ParentId(string id)
        {
            if (FakeParent != null) return FakeParent(id);
            uint dn, p;
            if (Native.CM_Locate_DevNodeW(out dn, id, 0) != 0 || Native.CM_Get_Parent(out p, dn, 0) != 0) return "";
            return IdOf(p);
        }

        public static bool Disable(string id)
        {
            uint dn;
            return Native.CM_Locate_DevNodeW(out dn, id, 0) == 0 && Native.CM_Disable_DevNode(dn, 0) == 0;
        }

        /// <summary>Bedugott, de a Windows által be nem engedett billentyűzetek. Csak akkor van értelme, ha a kábelvédelem be van kapcsolva.</summary>
        public static List<KeyboardNode> BlockedKeyboards()
        {
            var r = new List<KeyboardNode>();
            foreach (string id in ListAll("HID"))
            {
                uint dn, st, prob;
                if (Native.CM_Locate_DevNodeW(out dn, id, 0) != 0 || !IsKeyboard(dn)) continue;
                if (Native.CM_Get_DevNode_Status(out st, out prob, dn, 0) != 0) continue;
                if ((st & 0x400) == 0 || prob == 22) continue;              // nincs vele gond, vagy a felhasználó maga tiltotta le
                r.Add(new KeyboardNode { Id = id, PhysicalId = PhysicalParent(id) ?? "", Problem = (int)prob });
            }
            return r;
        }

        public static bool KeyboardWorks(string id)
        {
            uint dn, st, prob;
            return Native.CM_Locate_DevNodeW(out dn, id, 0) == 0 && Native.CM_Get_DevNode_Status(out st, out prob, dn, 0) == 0 && (st & 0x8) != 0 && (st & 0x400) == 0;
        }

        static bool IsKeyboard(uint dn)
        {
            string hw = Prop(dn, Native.CM_DRP_HARDWAREID).ToUpperInvariant();
            return hw.Contains("HID_DEVICE_SYSTEM_KEYBOARD") || hw.Contains("HID_DEVICE_UP:0001_U:0006") || hw.Contains("HID_DEVICE_UP:0001_U:0007");
        }

        public static DateTime? FirstInstall(string id)
        {
            uint dn; return Native.CM_Locate_DevNodeW(out dn, id, 0) == 0 ? PropDate(dn, KeyFirstInstall) : null;
        }

        /// <summary>Újrapróbáltatja a Windowszal a szülő alatti, félbemaradt telepítéseket.</summary>
        public static void RetryInstall(string id)
        {
            uint dn, p;
            if (Native.CM_Locate_DevNodeW(out dn, id, 0) != 0) return;
            if (Native.CM_Get_Parent(out p, dn, 0) != 0) p = dn;
            Native.CM_Reenumerate_DevNode(p, 1 | 2);                        // SYNCHRONOUS | RETRY_INSTALLATION
        }

        static void Collect(uint dn, int depth, List<NodeInfo> list)
        {
            if (depth > 10 || list.Count > 200) return;
            var n = new NodeInfo { Id = IdOf(dn), Depth = depth, Cls = Prop(dn, Native.CM_DRP_CLASS), Service = Prop(dn, Native.CM_DRP_SERVICE), Provider = PropEx(dn, KeyProvider), Inf = PropEx(dn, KeyInf) };
            n.Desc = Prop(dn, Native.CM_DRP_FRIENDLYNAME); if (n.Desc.Length == 0) n.Desc = Prop(dn, Native.CM_DRP_DEVICEDESC);
            n.HardwareIds = Prop(dn, Native.CM_DRP_HARDWAREID).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
            list.Add(n);
            uint c;
            if (Native.CM_Get_Child(out c, dn, 0) != 0) return;
            for (int i = 0; i < 64; i++)
            {
                Collect(c, depth + 1, list);
                uint s; if (Native.CM_Get_Sibling(out s, c, 0) != 0) break;
                c = s;
            }
        }

        static int Hex(string u, string tag)
        {
            int i = u.IndexOf(tag, StringComparison.Ordinal), v;
            return i >= 0 && u.Length >= i + 8 && int.TryParse(u.Substring(i + 4, 4), System.Globalization.NumberStyles.HexNumber, null, out v) ? v : -1;
        }

        public static UsbDeviceInfo Read(string id)
        {
            if (FakeRead != null) return FakeRead(id);
            uint dn;
            if (Native.CM_Locate_DevNodeW(out dn, id, 0) != 0) return null;
            var d = new UsbDeviceInfo { InstanceId = id, Name = PropEx(dn, KeyBusDesc), FirstInstall = PropDate(dn, KeyFirstInstall), Port = PropInt(dn, Native.CM_DRP_ADDRESS) };
            if (d.Name.Length == 0) d.Name = Prop(dn, Native.CM_DRP_DEVICEDESC);
            string u = id.ToUpperInvariant();
            d.Vid = Hex(u, "VID_"); d.Pid = Hex(u, "PID_");
            Collect(dn, 0, d.Nodes);
            uint p; if (Native.CM_Get_Parent(out p, dn, 0) == 0) d.HubId = IdOf(p);
            try { ReadDescriptors(d); }
            catch (Exception ex) { d.DescriptorError = ex.Message; }
            return d;
        }

        static void ReadDescriptors(UsbDeviceInfo d)
        {
            if (d.HubId.Length == 0 || d.Port <= 0) throw new InvalidOperationException(L.T("nem található a hozzá tartozó USB-port", "its USB port was not found", "der zugehörige USB-Anschluss wurde nicht gefunden"));
            int len; Guid g = Native.GUID_USB_HUB;
            if (Native.CM_Get_Device_Interface_List_SizeW(out len, ref g, d.HubId, 0) != 0 || len < 2) throw new InvalidOperationException(L.T("az USB-elosztó nem érhető el", "the USB hub is not accessible", "der USB-Hub ist nicht erreichbar"));
            var buf = new char[len];
            if (Native.CM_Get_Device_Interface_ListW(ref g, d.HubId, buf, len, 0) != 0) throw new InvalidOperationException(L.T("az USB-elosztó nem érhető el", "the USB hub is not accessible", "der USB-Hub ist nicht erreichbar"));
            string path = Multi(buf, len).FirstOrDefault();
            if (path == null) throw new InvalidOperationException(L.T("az USB-elosztó nem érhető el", "the USB hub is not accessible", "der USB-Hub ist nicht erreichbar"));

            using (var h = Native.CreateFileW(path, Native.GENERIC_WRITE, Native.SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                var info = new byte[35 + 11 * 30]; int ret;
                BitConverter.GetBytes(d.Port).CopyTo(info, 0);
                if (!Native.DeviceIoControl(h, Native.IOCTL_USB_GET_CONNECTION_INFO_EX, info, info.Length, info, info.Length, out ret, IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (BitConverter.ToInt32(info, 31) != 1) throw new InvalidOperationException(L.T("a porton most nincs működő eszköz", "no working device on the port right now", "am Anschluss ist gerade kein funktionierendes Gerät"));
                int vid = BitConverter.ToUInt16(info, 4 + 8), pid = BitConverter.ToUInt16(info, 4 + 10);
                if (d.Vid >= 0 && (vid != d.Vid || pid != d.Pid)) throw new InvalidOperationException(L.T("a porton másik eszköz válaszolt", "another device answered on the port", "am Anschluss hat ein anderes Gerät geantwortet"));
                d.Vid = vid; d.Pid = pid;
                d.DevClass = info[4 + 4]; d.DevSub = info[4 + 5]; d.DevProto = info[4 + 6];
                int iMan = info[4 + 14], iProd = info[4 + 15], iSer = info[4 + 16];
                d.NumConfigs = info[4 + 17];

                bool any = false;
                for (int c = 0; c < Math.Min(d.NumConfigs, 8); c++)
                {
                    var head = GetDescriptor(h, d.Port, 2, c, 0, 9);
                    if (head == null || head.Length < 9) continue;
                    int total = head[2] | (head[3] << 8);
                    var full = GetDescriptor(h, d.Port, 2, c, 0, Math.Max(9, Math.Min(total, 8192)));
                    if (full == null) continue;
                    d.Interfaces.AddRange(FunctionMap.ParseConfig(full, c + 1)); any = true;
                }
                if (!any) throw new InvalidOperationException(L.T("az eszköz nem adta ki a leíróját", "the device did not return its descriptor", "das Gerät hat seinen Deskriptor nicht geliefert"));
                d.DescriptorOk = true;
                d.Manufacturer = GetString(h, d.Port, iMan); d.Product = GetString(h, d.Port, iProd); d.Serial = GetString(h, d.Port, iSer);
            }
        }

        static byte[] GetDescriptor(Microsoft.Win32.SafeHandles.SafeFileHandle h, int port, int type, int index, int lang, int len)
        {
            var b = new byte[12 + len]; int ret;
            BitConverter.GetBytes(port).CopyTo(b, 0);
            b[4] = 0x80; b[5] = 6;                                   // GET_DESCRIPTOR
            b[6] = (byte)index; b[7] = (byte)type;
            b[8] = (byte)lang; b[9] = (byte)(lang >> 8);
            b[10] = (byte)len; b[11] = (byte)(len >> 8);
            if (!Native.DeviceIoControl(h, Native.IOCTL_USB_GET_DESCRIPTOR, b, b.Length, b, b.Length, out ret, IntPtr.Zero) || ret <= 12) return null;
            var r = new byte[ret - 12]; Array.Copy(b, 12, r, 0, r.Length); return r;
        }

        static string GetString(Microsoft.Win32.SafeHandles.SafeFileHandle h, int port, int index)
        {
            if (index == 0) return "";
            var b = GetDescriptor(h, port, 3, index, 0x0409, 255);
            if (b == null || b.Length < 4 || b[1] != 3) return "";
            int n = Math.Min(b[0], b.Length) - 2;
            if (n <= 0) return "";
            string s = Encoding.Unicode.GetString(b, 2, n & ~1);
            return new string(s.Where(ch => !char.IsControl(ch)).ToArray()).Trim();   // az eszköz szövege idegen adat
        }
    }
}
