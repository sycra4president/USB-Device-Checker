// Kábelvédelem: a Windows saját házirendjével új billentyűzet csak engedéllyel működhet.
// Azért házirend, mert az még a driver betöltése előtt állítja meg az eszközt, így gépelni sem tud.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace UsbVizsgalo
{
    enum ProtState { Off, On, Foreign, Broken }

    static class Protection
    {
        const string PolicyRoot = @"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall", PolicyKey = PolicyRoot + @"\Restrictions";
        const string OwnKey = @"SOFTWARE\UsbVizsgalo", KeyboardClass = "{4d36e96b-e325-11ce-bfc1-08002be10318}";

        static RegistryKey Hklm() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default); }

        public static ProtState Get()
        {
            using (var m = Hklm())
            using (var own = m.OpenSubKey(OwnKey))
            using (var pol = m.OpenSubKey(PolicyKey))
            {
                bool mine = own != null && Convert.ToString(own.GetValue("Vedelem")) == "1";
                if (!mine) return pol != null && (pol.ValueCount > 0 || pol.SubKeyCount > 0) ? ProtState.Foreign : ProtState.Off;
                return pol != null && Convert.ToString(pol.GetValue("DenyDeviceClasses")) == "1" && Listed(pol) ? ProtState.On : ProtState.Broken;
            }
        }

        static bool Listed(RegistryKey pol)
        {
            using (var l = pol.OpenSubKey("DenyDeviceClasses"))
                return l != null && l.GetValueNames().Any(n => string.Equals(Convert.ToString(l.GetValue(n)), KeyboardClass, StringComparison.OrdinalIgnoreCase));
        }

        public static void Enable()
        {
            // Más (például céges) házirendhez nem nyúlunk.
            if (Get() == ProtState.Foreign) throw new InvalidOperationException(L.T("Ezen a gépen már van eszközökre vonatkozó házirend, valószínűleg a céges rendszergazdától. Ahhoz nem nyúlok.", "This PC already has a device policy, probably set by the company administrator. I will not touch it.", "Auf diesem PC gibt es bereits eine Geräterichtlinie, vermutlich vom Firmenadministrator. Die fasse ich nicht an."));
            using (var m = Hklm())
            {
                using (var own = m.CreateSubKey(OwnKey)) { own.SetValue("Vedelem", 1, RegistryValueKind.DWord); own.SetValue("Bekapcsolva", DateTime.UtcNow.ToBinary().ToString()); }
                using (var pol = m.CreateSubKey(PolicyKey))
                {
                    pol.SetValue("DenyDeviceClassesRetroactive", 0, RegistryValueKind.DWord);     // a már működő billentyűzetek maradnak
                    using (var l = pol.CreateSubKey("DenyDeviceClasses")) l.SetValue("1", KeyboardClass);
                    pol.SetValue("DenyDeviceClasses", 1, RegistryValueKind.DWord);
                }
            }
        }

        public static void Disable()
        {
            using (var m = Hklm())
            {
                using (var own = m.OpenSubKey(OwnKey)) if (own == null || Convert.ToString(own.GetValue("Vedelem")) != "1") return;   // nem mi tettük be
                using (var pol = m.OpenSubKey(PolicyKey, true))
                    if (pol != null)
                    {
                        pol.DeleteValue("DenyDeviceClasses", false); pol.DeleteValue("DenyDeviceClassesRetroactive", false);
                        bool empty = false;
                        using (var l = pol.OpenSubKey("DenyDeviceClasses", true))
                            if (l != null)
                            {
                                foreach (string n in l.GetValueNames()) if (string.Equals(Convert.ToString(l.GetValue(n)), KeyboardClass, StringComparison.OrdinalIgnoreCase)) l.DeleteValue(n);
                                empty = l.ValueCount == 0;
                            }
                        if (empty) pol.DeleteSubKey("DenyDeviceClasses", false);
                    }
                DropIfEmpty(m, PolicyKey); DropIfEmpty(m, PolicyRoot);
                using (var own = m.OpenSubKey(OwnKey, true)) { own.DeleteValue("Vedelem", false); own.DeleteValue("Bekapcsolva", false); own.DeleteValue("Engedelyezett", false); }
            }
        }

        static void DropIfEmpty(RegistryKey m, string path)
        {
            bool e; using (var k = m.OpenSubKey(path)) e = k != null && k.ValueCount == 0 && k.SubKeyCount == 0;
            if (e) m.DeleteSubKey(path, false);
        }

        static void SetDeny(int v) { using (var m = Hklm()) using (var pol = m.OpenSubKey(PolicyKey, true)) if (pol != null) pol.SetValue("DenyDeviceClasses", v, RegistryValueKind.DWord); }

        public static DateTime EnabledAt
        {
            get
            {
                long t; using (var m = Hklm()) using (var own = m.OpenSubKey(OwnKey))
                    return own != null && long.TryParse(Convert.ToString(own.GetValue("Bekapcsolva")), out t) ? DateTime.FromBinary(t).ToLocalTime() : DateTime.MaxValue;
            }
        }
        public static bool WasApproved(string id)
        {
            using (var m = Hklm()) using (var own = m.OpenSubKey(OwnKey))
            { var l = own == null ? null : own.GetValue("Engedelyezett") as string[]; return l != null && l.Contains(id, StringComparer.OrdinalIgnoreCase); }
        }

        /// <summary>Tesztkampók: a kész programban a valódi Windows-hívások futnak.</summary>
        public static Func<string, bool> Works = UsbProbe.KeyboardWorks; public static Action<string> Retry = UsbProbe.RetryInstall, Reinstall = ReinstallWithPnputil; public static int StepMillis = 1000;

        /// <summary>Egyetlen billentyűzet beengedése. A tiltást csak a telepítés idejére emeljük fel, utána mindenképp visszaáll.</summary>
        public static bool Approve(string id)
        {
            if (Get() != ProtState.On) throw new InvalidOperationException(L.T("A kábelvédelem nincs bekapcsolva.", "Cable protection is not switched on.", "Der Kabelschutz ist nicht eingeschaltet."));
            if (id.Length == 0 || id.IndexOf('"') >= 0) throw new ArgumentException(L.T("Érvénytelen eszközazonosító.", "Invalid device ID.", "Ungültige Geräte-ID."));
            bool ok = false;
            SetDeny(0);
            try
            {
                Retry(id); ok = WaitFor(id, 4);
                if (!ok) { Reinstall(id); ok = WaitFor(id, 10); }
                if (!ok) ok = WaitFor(id, 30);                              // eközben a felhasználó ki- és visszadughatja
            }
            finally { SetDeny(1); }
            if (ok) using (var m = Hklm()) using (var own = m.CreateSubKey(OwnKey))
                { var l = (own.GetValue("Engedelyezett") as string[] ?? new string[0]).ToList(); if (!l.Contains(id, StringComparer.OrdinalIgnoreCase)) l.Add(id); own.SetValue("Engedelyezett", l.ToArray(), RegistryValueKind.MultiString); }
            return ok;
        }

        static bool WaitFor(string id, int steps) { for (int i = 0; i < steps; i++) { if (Works(id)) return true; Thread.Sleep(StepMillis); } return Works(id); }

        static void ReinstallWithPnputil(string id) { Tool("pnputil.exe", "/remove-device \"" + id + "\""); Tool("pnputil.exe", "/scan-devices"); }

        /// <summary>A Windows saját eszközét futtatja, teljes elérési úttal, hogy más ne ugorhasson a helyére.</summary>
        public static int Tool(string exe, string args)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = false, CreateNoWindow = true }))
            { if (!p.WaitForExit(20000)) { try { p.Kill(); } catch (InvalidOperationException) { } return -1; } return p.ExitCode; }
        }
    }

    /// <summary>Indulás a Windowszal: ütemezett feladat, hogy minden bejelentkezéskor rendszergazdaként, kérdés nélkül fusson.</summary>
    static class Autostart
    {
        const string OwnKey = @"SOFTWARE\UsbVizsgalo", TaskName = "USB Vizsgalo";
        public static string InstallDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USB Vizsgalo"); } }
        public static string InstalledExe { get { return Path.Combine(InstallDir, "UsbVizsgalo.exe"); } }
        static RegistryKey Hklm() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default); }

        public static bool IsOn { get { using (var m = Hklm()) using (var k = m.OpenSubKey(OwnKey)) return k != null && Convert.ToString(k.GetValue("Indulas")) == "1"; } }

        /// <summary>
        /// A Program Files mappába másolja magát. Rendszergazdaként induló programot nem szabad a Letöltésekből futtatni:
        /// ott bármely program kicserélhetné, és azzal rendszergazdai jogot kapna.
        /// </summary>
        public static void CopyToProgramFiles()
        {
            string self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (string.Equals(self, InstalledExe, StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(InstallDir); File.Copy(self, InstalledExe, true);
        }

        public static string TaskXml(string user)
        {
            Func<string, string> x = s => System.Security.SecurityElement.Escape(s);
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><Author>" + x(L.Author) + "</Author><Description>USB Vizsgáló / USB Inspector</Description></RegistrationInfo>" +
                "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + x(user) + "</UserId></LogonTrigger></Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + x(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Enabled>true</Enabled></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + x("\"" + InstalledExe + "\"") + "</Command><Arguments>/talca</Arguments></Exec></Actions></Task>";
        }

        public static void Enable(string user)
        {
            CopyToProgramFiles();
            // A leírófájl is védett mappába kerül, hogy a két lépés között ne írhassa át más.
            string xml = Path.Combine(InstallDir, "feladat.xml");
            File.WriteAllText(xml, TaskXml(user), Encoding.Unicode);
            int r; try { r = Protection.Tool("schtasks.exe", "/Create /F /TN \"" + TaskName + "\" /XML \"" + xml + "\""); } finally { File.Delete(xml); }
            if (r != 0) throw new InvalidOperationException(L.T("Az ütemezett feladat nem jött létre (kód: ", "The scheduled task was not created (code: ", "Die geplante Aufgabe wurde nicht angelegt (Code: ") + r + ").");
            using (var m = Hklm()) using (var k = m.CreateSubKey(OwnKey)) k.SetValue("Indulas", 1, RegistryValueKind.DWord);
        }

        public static void Disable()
        {
            Protection.Tool("schtasks.exe", "/Delete /F /TN \"" + TaskName + "\"");
            using (var m = Hklm()) using (var k = m.OpenSubKey(OwnKey, true)) if (k != null) k.DeleteValue("Indulas", false);
        }
    }

    /// <summary>A rendszergazdai lépések. Ha nem így fut a program, egyetlen lépésre kér engedélyt a Windowstól.</summary>
    static class Privileged
    {
        public const int Ok = 0, Failed = 1, NeedsReplug = 2, Refused = 3;

        public static int Run(string op, string id, out string error)
        {
            error = ""; string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            if (Program.IsAdmin) return Do(op, id, user, out error);
            string msg = Path.Combine(Path.GetTempPath(), "usbvizsgalo-" + Guid.NewGuid().ToString("N") + ".txt");
            string args = "/muvelet:" + op + " /nyelv:" + L.Code + " /ki:" + B(msg) + " /user:" + B(user) + (id == null ? "" : " /id:" + B(id));
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, args) { UseShellExecute = true, Verb = "runas" }))
                {
                    p.WaitForExit(); try { if (File.Exists(msg)) { error = File.ReadAllText(msg); File.Delete(msg); } } catch (IOException) { }
                    return p.ExitCode;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return Refused; }        // a felhasználó nemet mondott
        }

        static string B(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
        static string Arg(string[] a, string name) { string x = a.FirstOrDefault(q => q.StartsWith(name, StringComparison.Ordinal)); return x == null ? "" : x.Substring(name.Length); }
        static string D(string s) { return s.Length == 0 ? "" : Encoding.UTF8.GetString(Convert.FromBase64String(s)); }

        /// <summary>A rendszergazdaként indított segédpéldány belépési pontja.</summary>
        public static int FromArgs(string[] a)
        {
            L.Code = Arg(a, "/nyelv:"); string err; int r;
            try { r = Do(Arg(a, "/muvelet:"), D(Arg(a, "/id:")), D(Arg(a, "/user:")), out err); } catch (Exception ex) { r = Failed; err = ex.Message; }
            string f = D(Arg(a, "/ki:"));
            // Csak a saját, még nem létező üzenetfájlunkat írjuk meg: rendszergazdaként ne lehessen velünk más fájlt felülíratni.
            if (err.Length > 0 && Path.GetFileName(f).StartsWith("usbvizsgalo-") && f.EndsWith(".txt"))
                try { using (var s = new FileStream(f, FileMode.CreateNew)) { var b = Encoding.UTF8.GetBytes(err); s.Write(b, 0, b.Length); } } catch (Exception) { /* a kilépési kód így is elárulja, hogy hiba volt */ }
            return r;
        }

        static int Do(string op, string id, string user, out string error)
        {
            error = "";
            try
            {
                switch (op)
                {
                    case "vedelem-be": Protection.Enable(); if (!Autostart.IsOn) Autostart.Enable(user); return Ok;
                    case "vedelem-ki": var blocked = UsbProbe.BlockedKeyboards(); Protection.Disable(); foreach (var k in blocked) UsbProbe.RetryInstall(k.Id); return Ok;
                    case "indul-be": Autostart.Enable(user); return Ok;
                    case "indul-ki": Autostart.Disable(); return Ok;
                    case "engedelyez": return Protection.Approve(id) ? Ok : NeedsReplug;
                }
                error = "?"; return Failed;
            }
            catch (Exception ex) { error = ex.Message; return Failed; }
        }
    }
}
