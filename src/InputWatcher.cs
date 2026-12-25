// Rejtett ablak, amely eszközönként megkülönböztetve kapja a leütéseket.
// Adatvédelem: csak a program indulása UTÁN bedugott eszköz leütéseit nézi. A saját billentyűzeted leütéseit azonnal eldobja.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace UsbVizsgalo
{
    public class HandleInfo
    {
        public IntPtr Handle; public string PhysicalId = "", InstanceId = ""; public bool IsKeyboard; public long ArrivedAt; public DateTime ArrivedWall;
        public bool WasHereBefore;      // a program indulásakor is be volt dugva (pl. alvásból ébredéskor újra bejelentkezik)
        public readonly KeyAnalyzer Analyzer = new KeyAnalyzer();
    }

    class InputWatcher : NativeWindow, IDisposable
    {
        public bool Active { get; private set; }
        public string Error = "";
        public event Action<HandleInfo, string, Injection> KeyPressed;  // eszköz, billentyű neve, gépi gépelés oka vagy null
        public event Action<HandleInfo> KeyboardArrived;                // új billentyűzet kezdett működni
        public event Action<HandleInfo, bool> MouseUsed;                // eszköz, kattintás volt-e
        public event Action DevicesChanged;

        readonly HashSet<IntPtr> old = new HashSet<IntPtr>();
        readonly HashSet<string> oldIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<IntPtr, HandleInfo> fresh = new Dictionary<IntPtr, HandleInfo>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        byte[] buf = new byte[256];

        public InputWatcher()
        {
            CreateHandle(new CreateParams { Caption = "UsbVizsgaloFigyelo" });
            uint n = 0, sz = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICELIST));
            Native.GetRawInputDeviceList(null, ref n, sz);
            var list = new Native.RAWINPUTDEVICELIST[n + 16]; n = (uint)list.Length;
            uint got = Native.GetRawInputDeviceList(list, ref n, sz);
            if (got != uint.MaxValue) for (int i = 0; i < got; i++) { old.Add(list[i].hDevice); string id = Resolve(list[i].hDevice); if (id.Length > 0) oldIds.Add(id); }

            uint fl = Native.RIDEV_INPUTSINK | Native.RIDEV_DEVNOTIFY;
            var r = new[]
            {
                new Native.RAWINPUTDEVICE { UsagePage = 1, Usage = 6, Flags = fl, Target = Handle },
                new Native.RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = fl, Target = Handle }
            };
            Active = Native.RegisterRawInputDevices(r, (uint)r.Length, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
            if (!Active) Error = new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
        }

        HandleInfo Info(IntPtr h)
        {
            HandleInfo i;
            if (fresh.TryGetValue(h, out i)) { if (i.PhysicalId.Length == 0) { i.PhysicalId = Resolve(h); i.WasHereBefore = oldIds.Contains(i.PhysicalId); } return i; }
            i = new HandleInfo { Handle = h, ArrivedAt = clock.ElapsedMilliseconds, ArrivedWall = DateTime.Now, PhysicalId = Resolve(h) };
            string path = PathOf(h); i.InstanceId = InstanceIdFromPath(path); i.IsKeyboard = path.IndexOf("{884b96c3-56ef-11d1-bc8c-00a0c91405dd}", StringComparison.OrdinalIgnoreCase) >= 0;
            i.WasHereBefore = oldIds.Contains(i.PhysicalId); fresh[h] = i;
            if (i.IsKeyboard && KeyboardArrived != null) KeyboardArrived(i);
            return i;
        }

        static string PathOf(IntPtr h)
        {
            uint n = 0; Native.GetRawInputDeviceInfoW(h, Native.RIDI_DEVICENAME, null, ref n);
            if (n == 0) return "";
            var sb = new StringBuilder((int)n + 2);
            return Native.GetRawInputDeviceInfoW(h, Native.RIDI_DEVICENAME, sb, ref n) == uint.MaxValue ? "" : sb.ToString();
        }

        static string Resolve(IntPtr h)
        {
            string id = InstanceIdFromPath(PathOf(h));
            return id.Length == 0 ? "" : UsbProbe.PhysicalParent(id) ?? "";
        }

        public static string InstanceIdFromPath(string p)
        {
            if (p.StartsWith(@"\\?\") || p.StartsWith(@"\??\")) p = p.Substring(4);
            int i = p.LastIndexOf("#{", StringComparison.Ordinal);
            return i <= 0 ? "" : p.Substring(0, i).Replace('#', '\\');
        }

        protected override void WndProc(ref Message m)
        {
            try
            {
                if (m.Msg == Native.WM_INPUT) OnInput(m.LParam);
                else if (m.Msg == Native.WM_INPUT_DEVICE_CHANGE)
                {
                    if (m.WParam.ToInt64() == 2) { old.Remove(m.LParam); fresh.Remove(m.LParam); }
                    else if (m.WParam.ToInt64() == 1 && !old.Contains(m.LParam)) Info(m.LParam);
                }
                else if (m.Msg == Native.WM_DEVICECHANGE && DevicesChanged != null) DevicesChanged();
            }
            catch (Exception ex) { Error = ex.Message; }
            base.WndProc(ref m);
        }

        void OnInput(IntPtr l)
        {
            uint head = (uint)(8 + 2 * IntPtr.Size), size = 0;
            Native.GetRawInputData(l, Native.RID_INPUT, null, ref size, head);
            if (size == 0) return;
            if (buf.Length < size) buf = new byte[size];
            uint cap = (uint)buf.Length;
            if (Native.GetRawInputData(l, Native.RID_INPUT, buf, ref cap, head) == uint.MaxValue) return;
            IntPtr dev = IntPtr.Size == 8 ? new IntPtr(BitConverter.ToInt64(buf, 8)) : new IntPtr(BitConverter.ToInt32(buf, 8));
            if (dev == IntPtr.Zero || old.Contains(dev)) return;            // régi eszköz: nem nézünk bele
            int type = BitConverter.ToInt32(buf, 0), o = (int)head;
            var i = Info(dev);
            if (type == 1)
            {
                int vk = BitConverter.ToUInt16(buf, o + 6); bool isDown = (BitConverter.ToUInt16(buf, o + 2) & 1) == 0;
                long now = clock.ElapsedMilliseconds;
                Injection why = i.Analyzer.Feed(now, vk, isDown, now - i.ArrivedAt);
                if (i.Analyzer.LastWasPress && KeyPressed != null) KeyPressed(i, i.Analyzer.LastKeyText, why);
            }
            else if (type == 0 && MouseUsed != null)
            {
                int b = BitConverter.ToUInt16(buf, o + 4);
                bool click = (b & 0x0155) != 0;                             // bármelyik gomb lenyomása
                bool moved = BitConverter.ToInt32(buf, o + 12) != 0 || BitConverter.ToInt32(buf, o + 16) != 0;
                if (click || moved) MouseUsed(i, click);
            }
        }

        public void Dispose() { DestroyHandle(); }
    }
}
