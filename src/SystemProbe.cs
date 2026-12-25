// A gép állapota: futó programok, kapcsolatok, és az előtte/utána összehasonlításhoz szükséges pillanatkép.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32;

namespace UsbVizsgalo
{
    class Snapshot
    {
        // kategória -> (azonosító -> leírás)
        public readonly Dictionary<Cat, Dictionary<string, string>> Data = new Dictionary<Cat, Dictionary<string, string>>();
        public readonly HashSet<Cat> Failed = new HashSet<Cat>();

        public static Snapshot Take(List<string> problems)
        {
            var s = new Snapshot();
            s.Add(Cat.Autorun, problems, Autoruns);
            s.Add(Cat.Service, problems, Services);
            s.Add(Cat.Task, problems, Tasks);
            s.Add(Cat.Program, problems, Programs);
            s.Add(Cat.StoreApp, problems, StoreApps);
            s.Add(Cat.Driver, problems, Drivers);
            s.Add(Cat.Adapter, problems, Adapters);
            s.Add(Cat.Dns, problems, Dns);
            s.Add(Cat.Proxy, problems, Proxy);
            s.Add(Cat.Hosts, problems, Hosts);
            s.Add(Cat.RootCert, problems, RootCerts);
            s.Add(Cat.Drive, problems, Drives);
            return s;
        }

        void Add(Cat cat, List<string> problems, Action<Dictionary<string, string>> fill)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try { fill(d); }
            catch (Exception ex) { Failed.Add(cat); lock (problems) problems.Add(Judge.CatName(cat) + ": " + ex.Message); }
            Data[cat] = d;
        }

        /// <summary>Ami az első képen nem volt, vagy megváltozott. Sikertelenül olvasott kategóriát nem hasonlítunk.</summary>
        public static List<ChangeItem> Diff(Snapshot a, Snapshot b)
        {
            var r = new List<ChangeItem>();
            foreach (var cat in b.Data.Keys)
            {
                if (a.Failed.Contains(cat) || b.Failed.Contains(cat) || !a.Data.ContainsKey(cat)) continue;
                var old = a.Data[cat];
                foreach (var p in b.Data[cat])
                {
                    string o;
                    if (!old.TryGetValue(p.Key, out o))
                    {
                        // Új hálózati kártya DNS-e nem a meglévő beállítás megváltozása.
                        if (cat == Cat.Dns) r.Add(new ChangeItem(Cat.Adapter, p.Key, null, "DNS: " + p.Value));
                        else r.Add(new ChangeItem(cat, p.Key, null, p.Value));
                    }
                    else if (o != p.Value && cat != Cat.Service && cat != Cat.Program && cat != Cat.StoreApp && cat != Cat.Adapter && cat != Cat.Drive)
                        r.Add(new ChangeItem(cat, p.Key, o, p.Value));
                }
            }
            return r;
        }

        static RegistryKey Open(RegistryHive hive, bool wow, string path)
        {
            var view = !Environment.Is64BitOperatingSystem ? RegistryView.Default : wow ? RegistryView.Registry32 : RegistryView.Registry64;
            using (var b = RegistryKey.OpenBaseKey(hive, view)) return b.OpenSubKey(path);
        }

        static void Autoruns(Dictionary<string, string> d)
        {
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (bool wow in new[] { false, true })
                    foreach (string sub in new[] { "Run", "RunOnce" })
                        using (var k = Open(hive, wow, @"SOFTWARE\Microsoft\Windows\CurrentVersion\" + sub))
                            if (k != null) foreach (string n in k.GetValueNames()) d[n + " [" + sub + "]"] = Convert.ToString(k.GetValue(n));
            foreach (var f in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup })
            {
                string p = Environment.GetFolderPath(f);
                if (Directory.Exists(p)) foreach (string x in Directory.GetFiles(p)) if (!x.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)) d[Path.GetFileName(x) + " [Startup]"] = x;
            }
        }

        static void Services(Dictionary<string, string> d)
        {
            using (var k = Open(RegistryHive.LocalMachine, false, @"SYSTEM\CurrentControlSet\Services"))
                if (k != null) foreach (string n in k.GetSubKeyNames())
                    {
                        // A Windows felhasználónként létrehozott példányai (név_1a2b3c) maguktól jönnek-mennek.
                        int us = n.LastIndexOf('_');
                        if (us > 0 && n.Length - us >= 5 && n.Substring(us + 1).All(Uri.IsHexDigit)) continue;
                        try { using (var s = k.OpenSubKey(n)) if (s != null) { string img = Convert.ToString(s.GetValue("ImagePath")); if (img.Length > 0) d[n] = img; } }
                        catch (System.Security.SecurityException) { }
                    }
        }

        static void Tasks(Dictionary<string, string> d)
        {
            using (var k = Open(RegistryHive.LocalMachine, false, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree")) if (k != null) TaskTree(k, "", d, 0);
        }
        static void TaskTree(RegistryKey k, string path, Dictionary<string, string> d, int depth)
        {
            if (depth > 8) return;
            foreach (string n in k.GetSubKeyNames())
            {
                if (depth == 0 && n.Equals("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;   // a Windows saját, folyton változó feladatai
                try
                {
                    using (var s = k.OpenSubKey(n))
                    {
                        if (s == null) continue;
                        if (s.GetValue("Id") != null) d[path + "\\" + n] = "";
                        TaskTree(s, path + "\\" + n, d, depth + 1);
                    }
                }
                catch (System.Security.SecurityException) { }
            }
        }

        static void Programs(Dictionary<string, string> d)
        {
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (bool wow in new[] { false, true })
                    using (var k = Open(hive, wow, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                        if (k != null) foreach (string n in k.GetSubKeyNames())
                                using (var s = k.OpenSubKey(n))
                                {
                                    string name = s == null ? "" : Convert.ToString(s.GetValue("DisplayName"));
                                    if (name.Length > 0) d[name] = Convert.ToString(s.GetValue("Publisher"));
                                }
        }

        static void StoreApps(Dictionary<string, string> d)
        {
            using (var k = Open(RegistryHive.CurrentUser, false, @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                if (k != null) foreach (string n in k.GetSubKeyNames()) { int i = n.IndexOf('_'); string name = i > 0 ? n.Substring(0, i) : n; if (!name.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("Windows.", StringComparison.OrdinalIgnoreCase)) d[name] = n; }
        }

        static void Drivers(Dictionary<string, string> d)
        {
            string inf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF");
            foreach (string f in Directory.GetFiles(inf, "oem*.inf"))
                d[Path.GetFileName(f)] = "";
        }

        /// <summary>Kiolvassa a gyártót a driver .inf fájljából.</summary>
        public static string InfProvider(string infName)
        {
            try
            {
                string p = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF"), infName);
                var lines = File.ReadAllLines(p);
                string prov = null;
                foreach (string l in lines) { int e = l.IndexOf('='); if (e > 0 && l.Substring(0, e).Trim().Equals("Provider", StringComparison.OrdinalIgnoreCase)) { prov = l.Substring(e + 1).Split(';')[0].Trim(); break; } }
                if (prov == null) return "";
                if (prov.StartsWith("%"))
                {
                    string key = prov.Trim('%');
                    foreach (string l in lines) { int e = l.IndexOf('='); if (e > 0 && l.Substring(0, e).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return l.Substring(e + 1).Split(';')[0].Trim().Trim('"'); }
                }
                return prov.Trim('"');
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        static void Adapters(Dictionary<string, string> d)
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.NetworkInterfaceType != NetworkInterfaceType.Loopback) d[n.Name] = n.Description;
        }

        static void Dns(Dictionary<string, string> d)
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.OperationalStatus == OperationalStatus.Up)
                {
                    var list = n.GetIPProperties().DnsAddresses.Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(a => a.ToString()).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                    if (list.Length > 0) d[n.Name] = string.Join(", ", list);
                }
        }

        static void Proxy(Dictionary<string, string> d)
        {
            using (var k = Open(RegistryHive.CurrentUser, false, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                if (k != null)
                {
                    d["ProxyEnable"] = Convert.ToString(k.GetValue("ProxyEnable")) == "1" ? "1" : "0";
                    d["ProxyServer"] = Convert.ToString(k.GetValue("ProxyServer"));
                    d["AutoConfigURL"] = Convert.ToString(k.GetValue("AutoConfigURL"));
                }
        }

        static void Hosts(Dictionary<string, string> d)
        {
            string p = Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts");
            if (!File.Exists(p)) return;
            var act = File.ReadAllLines(p).Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).ToArray();
            d["hosts"] = string.Join("; ", act);
        }

        static void RootCerts(Dictionary<string, string> d)
        {
            foreach (var loc in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
            {
                // A ROOT kulcs a kézzel vagy programmal felvett gyökértanúsítványokat tartalmazza; az AuthRoot-ot a Windows frissíti magától.
                using (var k = Open(loc == StoreLocation.LocalMachine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, false, @"SOFTWARE\Microsoft\SystemCertificates\ROOT\Certificates"))
                    if (k != null) foreach (string n in k.GetSubKeyNames()) d[n] = CertName(loc, n);
            }
        }
        static string CertName(StoreLocation loc, string thumb)
        {
            try
            {
                var st = new X509Store(StoreName.Root, loc); st.Open(OpenFlags.ReadOnly);
                try { var c = st.Certificates.Find(X509FindType.FindByThumbprint, thumb, false); return c.Count > 0 ? c[0].Subject : ""; } finally { st.Close(); }
            }
            catch (System.Security.Cryptography.CryptographicException) { return ""; }
        }

        static void Drives(Dictionary<string, string> d)
        {
            foreach (var x in DriveInfo.GetDrives()) d[x.Name] = x.DriveType.ToString();
        }

        public static List<string> RiskyFiles(string root)
        {
            var r = new List<string>(); var ext = new[] { ".exe", ".lnk", ".scr", ".bat", ".cmd", ".js", ".vbs", ".hta", ".msi", ".ps1", ".com", ".pif", ".iso" };
            foreach (string f in Directory.GetFiles(root))
                if (Path.GetFileName(f).Equals("autorun.inf", StringComparison.OrdinalIgnoreCase) || ext.Contains(Path.GetExtension(f).ToLowerInvariant())) r.Add(f);
            return r;
        }
    }

    static class ProcessProbe
    {
        public class P { public int Pid, Parent; public string Name; }

        public static Dictionary<int, P> List()
        {
            var r = new Dictionary<int, P>();
            IntPtr h = Native.CreateToolhelp32Snapshot(2, 0);
            if (h == new IntPtr(-1)) throw new InvalidOperationException(L.T("a futó programok listája nem kérhető le", "the list of running programs is not available", "die Liste der laufenden Programme ist nicht abrufbar"));
            try
            {
                var e = new Native.PROCESSENTRY32W(); e.dwSize = (uint)Marshal.SizeOf(typeof(Native.PROCESSENTRY32W));
                if (Native.Process32FirstW(h, ref e)) do { r[(int)e.th32ProcessID] = new P { Pid = (int)e.th32ProcessID, Parent = (int)e.th32ParentProcessID, Name = e.szExeFile }; } while (Native.Process32NextW(h, ref e));
            }
            finally { Native.CloseHandle(h); }
            return r;
        }

        public static string PathOf(int pid)
        {
            IntPtr h = Native.OpenProcess(0x1000, false, (uint)pid);
            if (h == IntPtr.Zero) return "";
            try { var sb = new StringBuilder(1024); int n = sb.Capacity; return Native.QueryFullProcessImageNameW(h, 0, sb, ref n) ? sb.ToString() : ""; }
            finally { Native.CloseHandle(h); }
        }

        public static string CommandLine(int pid)
        {
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid))
                    foreach (System.Management.ManagementObject o in s.Get()) return Convert.ToString(o["CommandLine"]);
            }
            catch (Exception) { /* közben kilépett, vagy nincs jogunk: a program neve attól még megvan */ }
            return "";
        }

        static readonly HashSet<string> Shells = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "powershell.exe","pwsh.exe","powershell_ise.exe","cmd.exe","wscript.exe","cscript.exe","mshta.exe","certutil.exe","bitsadmin.exe","curl.exe","schtasks.exe","reg.exe","regsvr32.exe","msiexec.exe","wt.exe","windowsterminal.exe","ftp.exe","installutil.exe","wmic.exe" };

        public static ProcStart Inspect(P p, Dictionary<int, P> all)
        {
            var r = new ProcStart { Pid = p.Pid, ParentPid = p.Parent, Name = p.Name, When = DateTime.Now, Path = PathOf(p.Pid) };
            P par; if (all.TryGetValue(p.Parent, out par)) r.Parent = par.Name;
            r.IsShell = Shells.Contains(p.Name);
            if (r.IsShell) r.CommandLine = CommandLine(p.Pid);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            bool inWin = r.Path.StartsWith(win, StringComparison.OrdinalIgnoreCase) && !r.Path.StartsWith(win + "Temp\\", StringComparison.OrdinalIgnoreCase);
            if (r.IsShell) return r;
            if (inWin) { r.IsWindows = true; return r; }
            if (r.Path.Length == 0) { r.IsWindows = false; r.Publisher = "?"; return r; }
            string pub; r.SignatureValid = Signature.Verify(r.Path, out pub); r.Publisher = pub;
            if (r.SignatureValid && (pub == "Microsoft Corporation" || pub == "Microsoft Windows" || pub == "Microsoft Windows Publisher")) r.IsWindows = true;
            return r;
        }
    }

    static class Signature
    {
        public static bool Verify(string file, out string publisher)
        {
            publisher = "";
            var fi = new Native.WINTRUST_FILE_INFO { cbStruct = (uint)Marshal.SizeOf(typeof(Native.WINTRUST_FILE_INFO)), pcwszFilePath = file };
            IntPtr pf = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Native.WINTRUST_FILE_INFO)));
            try
            {
                Marshal.StructureToPtr(fi, pf, false);
                var d = new Native.WINTRUST_DATA { cbStruct = (uint)Marshal.SizeOf(typeof(Native.WINTRUST_DATA)), dwUIChoice = 2, dwUnionChoice = 1, pFile = pf, dwProvFlags = 0x1000 };
                var g = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                bool ok = Native.WinVerifyTrust(new IntPtr(-1), ref g, ref d) == 0;
                if (ok) publisher = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)).GetNameInfo(X509NameType.SimpleName, false);
                return ok;
            }
            catch (Exception) { return false; }       // ha nem tudjuk ellenőrizni, nem számít megbízhatónak
            finally { Marshal.DestroyStructure(pf, typeof(Native.WINTRUST_FILE_INFO)); Marshal.FreeHGlobal(pf); }
        }
    }

    static class NetProbe
    {
        /// <summary>PID -> külső címek. A gépen belüli kapcsolatokat kihagyjuk.</summary>
        public static List<KeyValuePair<int, string>> Remotes()
        {
            var r = new List<KeyValuePair<int, string>>();
            Table(2, 24, r); Table(23, 56, r);
            return r;
        }

        static void Table(int af, int row, List<KeyValuePair<int, string>> r)
        {
            int size = 0;
            Native.GetExtendedTcpTable(IntPtr.Zero, ref size, false, af, 5, 0);
            if (size <= 0) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                size += 4096;
                IntPtr p = Marshal.AllocHGlobal(size);
                try
                {
                    uint e = Native.GetExtendedTcpTable(p, ref size, false, af, 5, 0);
                    if (e == 122) continue;
                    if (e != 0) return;
                    int n = Marshal.ReadInt32(p);
                    for (int i = 0; i < n; i++)
                    {
                        IntPtr q = new IntPtr(p.ToInt64() + 4 + (long)i * row);
                        IPAddress ip; int port, state, pid;
                        if (af == 2) { state = Marshal.ReadInt32(q, 0); ip = new IPAddress((long)(uint)Marshal.ReadInt32(q, 12)); port = Marshal.ReadInt32(q, 16); pid = Marshal.ReadInt32(q, 20); }
                        else { var b = new byte[16]; Marshal.Copy(new IntPtr(q.ToInt64() + 24), b, 0, 16); ip = new IPAddress(b); port = Marshal.ReadInt32(q, 44); state = Marshal.ReadInt32(q, 48); pid = Marshal.ReadInt32(q, 52); }
                        if (state == 2 || IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) continue;
                        port = ((port & 0xFF) << 8) | ((port >> 8) & 0xFF);
                        r.Add(new KeyValuePair<int, string>(pid, (af == 23 ? "[" + ip + "]" : ip.ToString()) + ":" + port));
                    }
                    return;
                }
                finally { Marshal.FreeHGlobal(p); }
            }
        }
    }
}
