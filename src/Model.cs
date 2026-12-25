// Adatmodell: mit tudtunk meg az eszközről és a gépről a vizsgálat alatt.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UsbVizsgalo
{
    /// <summary>Minek vette a felhasználó az eszközt. Ehhez mérjük, amit az eszköz állít magáról.</summary>
    public enum DeviceKind { Eger, Billentyuzet, Kabel, Pendrive, Fejhallgato, CsakTap, Egyeb }

    /// <summary>Amit az eszköz a gép felé ténylegesen tudni állít.</summary>
    public enum Func
    {
        Mouse, Keyboard, Consumer, SystemControl, VendorHid, OtherHid, Storage, CdRom, Network, Serial,
        Microphone, Speaker, Camera, Bluetooth, Hub, Dfu, VendorSpecific, Printer, SmartCard, Phone, Billboard
    }

    public enum Sev { Ok = 0, Note = 1, Warn = 2, Red = 3 }

    /// <summary>Mi változhat a gépen a vizsgálat alatt.</summary>
    public enum Cat { Autorun, Service, Task, Program, StoreApp, Driver, Adapter, Dns, Proxy, Hosts, RootCert, Drive }

    public enum TestPhase { Idle, Baseline, WaitPlug, HandsOff, Use, Evaluating, Done }

    public class UsbInterfaceInfo
    {
        public int Config, Number, Alt, Cls, Sub, Proto;
        public bool Mic, Speaker;
        public string Signature { get { return Config + ":" + Number + ":" + Cls.ToString("X2") + Sub.ToString("X2") + Proto.ToString("X2"); } }
    }

    public class NodeInfo
    {
        public string Id = "", Desc = "", Cls = "", Service = "", Provider = "", Inf = "";
        public string[] HardwareIds = new string[0];
        public int Depth;
    }

    public class UsbDeviceInfo
    {
        public string InstanceId = "", Name = "", Manufacturer = "", Product = "", Serial = "";
        public int Vid = -1, Pid = -1, DevClass, DevSub, DevProto, NumConfigs = 1;
        public string HubId = "";
        public int Port = -1;
        public bool DescriptorOk;
        public string DescriptorError = "";
        public DateTime? FirstInstall;
        public List<UsbInterfaceInfo> Interfaces = new List<UsbInterfaceInfo>();
        public List<NodeInfo> Nodes = new List<NodeInfo>();

        public string VidPid { get { return Vid < 0 ? L.T("ismeretlen", "unknown", "unbekannt") : Vid.ToString("X4") + ":" + Pid.ToString("X4"); } }

        public string DisplayName
        {
            get
            {
                string p = Product.Length > 0 ? Product : Name;
                if (p.Length == 0) p = L.T("Névtelen USB-eszköz", "Unnamed USB device", "Unbenanntes USB-Gerät");
                if (Manufacturer.Length > 0 && p.IndexOf(Manufacturer, StringComparison.OrdinalIgnoreCase) < 0) p = Manufacturer + " " + p;
                return p.Trim();
            }
        }

        public string InterfaceSignature { get { return string.Join("|", Interfaces.Select(i => i.Signature).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToArray()); } }

        public HashSet<Func> Functions { get { return FunctionMap.Derive(this); } }
    }

    public class ProcStart
    {
        public int Pid, ParentPid;
        public string Name = "", Path = "", Parent = "", CommandLine = "", Publisher = "";
        public bool SignatureValid, IsWindows, IsShell;
        public DateTime When;
        public TestPhase Phase;
        public List<string> Remotes = new List<string>();
    }

    /// <summary>Old == null: új elem. Egyébként a korábbi érték.</summary>
    public class ChangeItem
    {
        public Cat Category; public string Name, Old, New;
        public ChangeItem(Cat c, string name, string old, string now) { Category = c; Name = name; Old = old; New = now ?? ""; }
    }

    /// <summary>Miért tartjuk gépinek a gépelést.</summary>
    public class Injection
    {
        public bool RunShortcut; public char Key; public double Seconds; public int Count; public long Millis;
        public override string ToString()
        {
            return RunShortcut
                ? L.T("a csatlakoztatás után " + Seconds.ToString("0.0") + " másodperccel megnyomta a Win+" + Key + " kombinációt (parancsfuttatás)",
                      "it pressed Win+" + Key + " (run a command) " + Seconds.ToString("0.0") + " seconds after being plugged in",
                      "es hat " + Seconds.ToString("0.0") + " Sekunden nach dem Einstecken Win+" + Key + " gedrückt (Befehl ausführen)")
                : L.T(Count + " leütés " + Millis + " ezredmásodperc alatt, ilyen gyorsan ember nem gépel",
                      Count + " keystrokes in " + Millis + " milliseconds, no human types that fast",
                      Count + " Anschläge in " + Millis + " Millisekunden, so schnell tippt kein Mensch");
        }
    }

    /// <summary>Minden megfigyelés egy helyen. Az ítélet kizárólag ebből készül.</summary>
    public class Evidence
    {
        public DeviceKind Kind = DeviceKind.Eger;
        public bool StaticOnly;          // gyorsellenőrzés: nem volt élő figyelés
        public bool Finished;            // lefutott az utána-pillanatkép is
        public bool RawInputActive;      // él-e a billentyűfigyelés
        public bool SnapshotOk;          // sikerült-e az előtte/utána összehasonlítás
        public UsbDeviceInfo Device;
        public DateTime Started = DateTime.Now, PluggedAt;
        public double HandsOffSeconds, UseSeconds;

        public int KeysHandsOff, KeysUse;
        public Injection Injected;
        public bool Locked, Disabled;
        public List<string> Transcript = new List<string>();
        public SortedDictionary<string, int> UseKeys = new SortedDictionary<string, int>();
        public int MovesHandsOff, MovesUse, ClicksUse, ClicksHandsOff;

        public int Reconnects;
        public List<System.Func<string>> Transformations = new List<System.Func<string>>();   // kiíráskor kapja meg a nyelvet
        public List<string> OtherArrivals = new List<string>();

        public List<ProcStart> Processes = new List<ProcStart>();
        public List<ChangeItem> Changes = new List<ChangeItem>();
        public List<string> DriveFiles = new List<string>();
        public List<string> Problems = new List<string>();
    }

    public class Finding
    {
        public Sev Sev; public string Title, Text;
        public List<string> Items = new List<string>();
        public Finding(Sev s, string t, string x) { Sev = s; Title = t; Text = x; }
    }

    public class Verdict
    {
        public Sev Overall; public string Headline = "", Advice = "";
        public List<Finding> Findings = new List<Finding>();
    }
}
