// A teljes vizsgálat végigjátszása valódi Windows-hívásokkal, de szimulált USB-eszközökkel. Csak Windowson (vagy Wine alatt) fut.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using UsbVizsgalo;

static class FolyamatTeszt
{
    static int ok, bad;
    static void T(string n, bool c, string extra = "") { if (c) { ok++; Console.WriteLine("  jó: " + n); } else { bad++; Console.WriteLine("  HIBA: " + n + "  " + extra); } }
    static readonly object Zar = new object();
    static List<string> present = new List<string>(); static Dictionary<string, UsbDeviceInfo> infos = new Dictionary<string, UsbDeviceInfo>(); static Dictionary<string, string> parents = new Dictionary<string, string>();

    static UsbDeviceInfo D(string id, int port, string hub, params int[][] ifs)
    {
        var d = new UsbDeviceInfo { InstanceId = id, Vid = Convert.ToInt32(id.Substring(8, 4), 16), Pid = Convert.ToInt32(id.Substring(17, 4), 16), Port = port, HubId = hub, DescriptorOk = true, Product = "Teszt " + id.Substring(8, 4) };
        int n = 0; foreach (var i in ifs) d.Interfaces.Add(new UsbInterfaceInfo { Config = 1, Number = n++, Cls = i[0], Sub = i[1], Proto = i[2] });
        lock (Zar) { infos[id] = d; parents[id] = hub; } return d;
    }
    static void Plug(params string[] id) { lock (Zar) present.AddRange(id); }
    static void Unplug(string id) { lock (Zar) present.Remove(id); }
    static readonly int[] Mouse = { 3, 1, 2 }, Kbd = { 3, 1, 1 }, Store = { 8, 6, 0x50 }, Hub = { 9, 0, 0 };
    static void Wait(Session s, TestPhase p, int ms = 60000) { var t = Stopwatch.StartNew(); while (s.Phase != p && t.ElapsedMilliseconds < ms) Thread.Sleep(20); if (s.Phase != p) Console.WriteLine("  IDŐTÚLLÉPÉS, állapot: " + s.Phase + " " + s.FatalError); }
    static Session Begin(DeviceKind k) { var s = new Session(k, true); s.Start(); Wait(s, TestPhase.WaitPlug); return s; }
    static Verdict End(Session s) { s.RequestFinish(); Wait(s, TestPhase.Done); return s.Read(e => Judge.Evaluate(e)); }
    static string Dump(Session s, Verdict v) { return v.Overall + ": " + string.Join(" / ", v.Findings.Select(f => f.Sev + " " + f.Title + " [" + string.Join("; ", f.Items.ToArray()) + "]").ToArray()); }
    static HandleInfo H(string id) { return new HandleInfo { Handle = new IntPtr(id.GetHashCode()), PhysicalId = id, ArrivedWall = DateTime.Now }; }

    static int Main()
    {
        UsbProbe.FakeList = () => { lock (Zar) return present.ToList(); };
        UsbProbe.FakeRead = id => { lock (Zar) { UsbDeviceInfo d; return infos.TryGetValue(id, out d) ? d : null; } };
        UsbProbe.FakeParent = id => { lock (Zar) { string p; return parents.TryGetValue(id, out p) ? p : ""; } };
        Session.HandsOffTarget = 21; Session.UseTarget = 1;
        L.Code = "hu";
        const string R = @"USB\ROOT_HUB30\1";
        const string A = @"USB\VID_1A2C&PID_0042\1", KB = @"USB\VID_046D&PID_C31C\2", HB = @"USB\VID_05E3&PID_0608\3", K2 = @"USB\VID_1A2C&PID_9999\4", X = @"USB\VID_2341&PID_8036\5";
        D(A, 3, R, Mouse); D(KB, 1, R, Kbd); D(HB, 3, R, Hub); D(K2, 1, HB, Kbd); D(X, 3, R, Mouse, Kbd);
        present.Add(KB);

        Console.WriteLine("1. Ártalmatlan egér");
        var s = Begin(DeviceKind.Eger); Thread.Sleep(500); T("a régi eszközre nem ugrik rá", s.Phase == TestPhase.WaitPlug);
        s.OnKey(H(KB), "a", null, false);
        Plug(A); Wait(s, TestPhase.HandsOff, 3000); T("észreveszi a bedugást", s.Phase == TestPhase.HandsOff);
        s.OnKey(H(KB), "t", null, false); s.OnMouse(H(A), true);
        Wait(s, TestPhase.Use, 30000); s.OnMouse(H(A), true); Thread.Sleep(1200);
        var v = End(s); T("zöld vagy megjegyzés", v.Overall <= Sev.Note, Dump(s, v));
        T("más billentyűzet leütését nem számolja", s.Read(e => e.KeysHandsOff + e.KeysUse) == 0);
        T("a bedugás pillanatában jött kattintás nem számít", s.Read(e => e.ClicksHandsOff) == 0); T("használat közbeni kattintás számít", s.Read(e => e.ClicksUse) == 1);
        T("nincs elakadt lépés", s.Read(e => e.Problems.Count) == 0, string.Join("; ", s.Read(e => e.Problems.ToArray())));

        Console.WriteLine("2. Gépelő egér, parancsfuttatással és automatikus indítással");
        Unplug(A); s = Begin(DeviceKind.Eger);
        s.OnKey(H(X), "Win+r", new Injection { RunShortcut = true, Key = 'R', Seconds = 0.4 }, true);   // gyorsabb, mint ahogy a lista frissül
        Plug(X); Wait(s, TestPhase.HandsOff, 3000);
        T("a felismerés előtti leütés sem vész el", s.Read(e => e.KeysHandsOff) == 1);
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 4 127.0.0.1") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
        // A teszt gyermekfolyamatát a program kihagyja (saját magának számít), ezért a start parancson át is indítunk egyet.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c start /b cmd.exe /c ping -n 5 127.0.0.1") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
        using (var k = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run")) k.SetValue("UsbVizsgaloTeszt", @"C:\rossz.exe");
        Thread.Sleep(3000); v = End(s);
        using (var k = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run")) k.DeleteValue("UsbVizsgaloTeszt", false);
        T("piros", v.Overall == Sev.Red, Dump(s, v)); T("gépelés megállapítva", v.Findings.Any(f => f.Title == "Gépi sebességgel gépelt")); T("zárolás feljegyezve", s.Read(e => e.Locked));
        T("parancsfuttató megállapítva", v.Findings.Any(f => f.Title.StartsWith("Parancsfuttató") && f.Sev == Sev.Red), Dump(s, v));
        T("automatikus indítás megállapítva", v.Findings.Any(f => f.Items.Any(i => i.Contains("UsbVizsgaloTeszt"))), Dump(s, v)); T("fejlesztői lapka megállapítva", v.Findings.Any(f => f.Title.StartsWith("Programozható lapka")));

        Console.WriteLine("3. Menet közben átalakuló egér");
        Unplug(X); s = Begin(DeviceKind.Eger); Plug(A); Wait(s, TestPhase.HandsOff, 3000); Thread.Sleep(600); Unplug(A); Thread.Sleep(500); Plug(X); Thread.Sleep(600);
        s.OnKey(H(X), "x", null, false); v = End(s);
        T("átalakulás piros", v.Findings.Any(f => f.Title.StartsWith("Menet közben másik") && f.Sev == Sev.Red), Dump(s, v)); T("az új alak leütését is számolja", s.Read(e => e.KeysHandsOff) == 1);

        Console.WriteLine("4. Kontakthibás egér");
        Unplug(X); s = Begin(DeviceKind.Eger); Plug(A); Wait(s, TestPhase.HandsOff, 3000); Thread.Sleep(500); Unplug(A); Thread.Sleep(500); Plug(A); Thread.Sleep(600); v = End(s);
        T("megszakadás, nem átalakulás", s.Read(e => e.Reconnects) == 1 && s.Read(e => e.Transformations.Count) == 0, Dump(s, v)); T("rövid figyelésre nem zöld", v.Overall == Sev.Warn);

        Console.WriteLine("5. Egér, amiben elosztó és mögötte billentyűzet van");
        Unplug(A); s = Begin(DeviceKind.Eger); Plug(K2, HB); Wait(s, TestPhase.HandsOff, 3000);
        T("a külső elosztó a vizsgált eszköz", s.Read(e => e.Device.InstanceId) == HB); s.OnKey(H(K2), "q", null, false); v = End(s);
        T("piros, a mögötte lévő gépelt", v.Overall == Sev.Red && s.Read(e => e.KeysHandsOff) == 1, Dump(s, v));

        Console.WriteLine("6. Lámpa, ami nem jelentkezik be");
        Unplug(K2); Unplug(HB); Session.HandsOffTarget = 21; s = Begin(DeviceKind.CsakTap); s.MarkPlugged(); Wait(s, TestPhase.Done, 40000); v = s.Read(e => Judge.Evaluate(e)); T("zöld", v.Overall == Sev.Ok, Dump(s, v));

        Console.WriteLine("6b. Kábelek");
        const string C = @"USB\VID_303A&PID_1001\7"; D(C, 4, R, Kbd);
        s = Begin(DeviceKind.Kabel); s.MarkPlugged(); T("bedugás után vakon figyel", s.Phase == TestPhase.HandsOff); Wait(s, TestPhase.Done, 40000); v = s.Read(e => Judge.Evaluate(e));
        T("néma kábel: magától kiértékel, és nem zöld", v.Overall == Sev.Note, Dump(s, v)); T("végig figyelt", s.Read(e => e.HandsOffSeconds) >= 20.9);
        s = Begin(DeviceKind.Kabel); s.MarkPlugged(); Thread.Sleep(1500); Plug(C); Thread.Sleep(600); s.OnKey(H(C), "p", null, false); Wait(s, TestPhase.Done, 40000); v = s.Read(e => Judge.Evaluate(e));
        T("figyelés közben felébredő kábel: piros", v.Overall == Sev.Red && s.Read(e => e.KeysHandsOff) == 1, Dump(s, v)); Unplug(C);

        Console.WriteLine("6c. Kábelvédelem: házirend be, engedélyezés, ki");
        Vedelem();

        Console.WriteLine("7. Valódi billentyűzet: nem jegyzi fel, mit gépelsz");
        Unplug(KB); Session.HandsOffTarget = 1; s = Begin(DeviceKind.Billentyuzet); Plug(KB); Wait(s, TestPhase.Use, 5000); foreach (char c in "titkosjelszo") s.OnKey(H(KB), c.ToString(), null, false); v = End(s);
        T("csak darabszám marad", s.Read(e => e.KeysUse == 12 && e.Transcript.Count == 0 && e.UseKeys.Count == 0)); T("a jelentésben sincs benne", !Report.Html(s.Read(e => e), v).Contains("jelszo"));

        Console.WriteLine("8. Az eszköz neve nem tud kódot csempészni a jelentésbe");
        var bd = D(@"USB\VID_1111&PID_2222\6", 1, R, Mouse); bd.Product = "<script>alert(1)</script>"; var be = new Evidence { StaticOnly = true, Finished = true, Device = bd }; T("kódolva kerül be", !Report.Html(be, Judge.Evaluate(be)).Contains("<script>"));

        T("elérési út átalakítása", InputPath() == @"HID\VID_046D&PID_C077\7&2a1b&0&0000");
        Console.WriteLine(ok + " rendben, " + bad + " hiba"); return bad == 0 ? 0 : 1;
    }
    const string Pol = @"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions";
    static RegistryKey M() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }
    static object Val(string key, string name) { using (var m = M()) using (var k = m.OpenSubKey(key)) return k == null ? null : k.GetValue(name); }
    static void Vedelem()
    {
        T("alapból kikapcsolt", Protection.Get() == ProtState.Off, Protection.Get().ToString());
        Protection.Enable(); T("bekapcsolva", Protection.Get() == ProtState.On);
        T("a házirend értékei", Convert.ToString(Val(Pol, "DenyDeviceClasses")) == "1" && Convert.ToString(Val(Pol, "DenyDeviceClassesRetroactive")) == "0" && (string)Val(Pol + @"\DenyDeviceClasses", "1") == "{4d36e96b-e325-11ce-bfc1-08002be10318}");
        Protection.StepMillis = 5; bool works = false, lifted = false; int retry = 0, re = 0; const string id = @"HID\VID_046D&PID_C31C\8&1";
        Protection.Works = x => works; Protection.Retry = x => { retry++; lifted = Convert.ToString(Val(Pol, "DenyDeviceClasses")) == "0"; works = true; }; Protection.Reinstall = x => re++;
        T("engedélyezés sikerül", Protection.Approve(id)); T("a tiltás csak közben volt felemelve", lifted && Protection.Get() == ProtState.On); T("elég volt az első próba", retry == 1 && re == 0); T("megjegyezte az engedélyt", Protection.WasApproved(id) && !Protection.WasApproved("más"));
        works = false; Protection.Retry = x => { }; Protection.Reinstall = x => { re++; works = true; }; T("ha kell, újratelepíti", Protection.Approve(id) && re == 1);
        works = false; Protection.Reinstall = x => { }; T("ha sehogy sem megy, ezt mondja", !Protection.Approve(id)); T("sikertelen engedélyezés után is visszaáll a tiltás", Protection.Get() == ProtState.On);
        Protection.Retry = x => { throw new InvalidOperationException("próba"); }; bool threw = false; try { Protection.Approve(id); } catch (InvalidOperationException) { threw = true; } T("hiba esetén is visszaáll a tiltás", threw && Protection.Get() == ProtState.On);
        threw = false; try { Protection.Approve("x\" /y"); } catch (ArgumentException) { threw = true; } T("idézőjeles azonosítót nem enged parancssorba", threw);
        using (var m = M()) using (var k = m.OpenSubKey(Pol, true)) k.SetValue("DenyDeviceClasses", 0, RegistryValueKind.DWord); T("ha más átírja, észreveszi", Protection.Get() == ProtState.Broken); Protection.Enable(); T("javítható", Protection.Get() == ProtState.On);
        Protection.Disable(); T("kikapcsolva", Protection.Get() == ProtState.Off); using (var m = M()) using (var k = m.OpenSubKey(Pol)) T("nem hagy maga után házirendet", k == null);
        using (var m = M()) using (var k = m.CreateSubKey(Pol)) k.SetValue("DenyRemovableDevices", 1, RegistryValueKind.DWord);
        T("céges házirendet felismer", Protection.Get() == ProtState.Foreign); threw = false; try { Protection.Enable(); } catch (InvalidOperationException) { threw = true; } T("céges házirendhez nem nyúl", threw && Val(Pol, "DenyDeviceClasses") == null);
        Protection.Disable(); T("kikapcsoláskor sem törli a céges házirendet", Convert.ToString(Val(Pol, "DenyRemovableDevices")) == "1"); using (var m = M()) m.DeleteSubKeyTree(Pol);
        var xml = new System.Xml.XmlDocument(); xml.LoadXml(Autostart.TaskXml("PC\\A&B <x>").Replace("encoding=\"UTF-16\"", "")); T("a feladat leírója érvényes XML, a névvel együtt", xml.GetElementsByTagName("UserId")[0].InnerText == "PC\\A&B <x>"); T("akkumulátorról is indul, és nem áll le 3 nap után", xml.GetElementsByTagName("DisallowStartIfOnBatteries")[0].InnerText == "false" && xml.GetElementsByTagName("ExecutionTimeLimit")[0].InnerText == "PT0S");
        T("kézi kikapcsoló .bat ugyanazokat a kulcsokat törli", BatOk());
    }
    static bool BatOk() { string b = System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), @"..\kabelvedelem-ki.bat")); return b.Contains(Pol) && b.Contains("DenyDeviceClasses") && b.Contains(@"SOFTWARE\UsbVizsgalo") && b.Contains("USB Vizsgalo"); }
    static string InputPath() { return InputWatcher.InstanceIdFromPath(@"\\?\HID#VID_046D&PID_C077#7&2a1b&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}"); }
}
