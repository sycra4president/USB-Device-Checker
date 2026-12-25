// Az ítéletlogika, a leíró-értelmező és a gépelésfelismerő tesztjei. Futtatás: ki/Tesztek.exe
using System;
using System.Collections.Generic;
using System.Linq;
using UsbVizsgalo;

static class Tesztek
{
    static int ok, bad;
    static void T(string name, bool c) { if (c) ok++; else { bad++; Console.WriteLine("HIBA: " + name); } }
    static byte[] B(string h) { return h.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Convert.ToByte(x, 16)).ToArray(); }
    static UsbDeviceInfo Dev(string cfg) { var d = new UsbDeviceInfo { Vid = 0x1A2C, Pid = 0x42, DescriptorOk = true, Product = "teszt" }; d.Interfaces = FunctionMap.ParseConfig(B(cfg), 1); return d; }
    static NodeInfo Hid(int page, int usage) { return new NodeInfo { Id = @"HID\X", HardwareIds = new[] { @"HID\VID_1A2C&PID_0042", "HID_DEVICE_UP:" + page.ToString("X4") + "_U:" + usage.ToString("X4"), "HID_DEVICE" } }; }
    static Evidence Ev(DeviceKind k, UsbDeviceInfo d) { return new Evidence { Kind = k, Device = d, RawInputActive = true, SnapshotOk = true, Finished = true, HandsOffSeconds = 30, UseSeconds = 30, PluggedAt = DateTime.Now }; }
    static Sev O(Evidence e) { return Judge.Evaluate(e).Overall; }

    const string Head = "09 02 00 00 01 01 00 A0 32 ";
    const string MouseIf = "09 04 00 00 01 03 01 02 00 09 21 11 01 00 01 22 2E 00 07 05 81 03 04 00 0A ";
    const string KbdIf = "09 04 01 00 01 03 01 01 00 09 21 11 01 00 01 22 41 00 07 05 82 03 08 00 0A ";
    const string StoreIf = "09 04 02 00 02 08 06 50 00 07 05 83 02 40 00 00 07 05 04 02 40 00 00 ";
    const string RndisIf = "09 04 02 00 01 E0 01 03 00 ";
    const string EcmIf = "09 04 02 00 01 02 06 00 00 05 24 00 10 01 ";
    const string AcmIf = "09 04 02 00 01 02 02 01 00 ";
    const string HeadsetIf = "09 04 00 00 00 01 01 00 00 0A 24 01 00 01 46 00 02 01 02 0C 24 02 01 01 01 00 02 03 00 00 00 0C 24 02 04 01 02 00 01 01 00 00 00 09 24 03 06 01 03 00 05 00 ";

    static Injection Type(KeyAnalyzer k, string text, int step, long start, long since)
    {
        Injection r = null; long t = start;
        foreach (char c in text) { r = r ?? k.Feed(t, c, true, since); k.Feed(t + step / 3, c, false, since); t += step; }
        return r;
    }

    static void Collect(List<string> a, Verdict v) { a.Add(v.Headline); a.Add(v.Advice); foreach (var f in v.Findings) { a.Add(f.Title); if (f.Text.Length > 0) a.Add(f.Text); a.AddRange(f.Items); } }

    static int Main()
    {
        L.Code = "hu";
        // ---- leíró-értelmező
        var m = Dev(Head + MouseIf); T("egér leírója", m.Functions.SetEquals(new[] { Func.Mouse }));
        T("egér + billentyűzet", Dev(Head + MouseIf + KbdIf).Functions.SetEquals(new[] { Func.Mouse, Func.Keyboard }));
        T("rejtett tároló", Dev(Head + MouseIf + StoreIf).Functions.Contains(Func.Storage));
        T("RNDIS", Dev(Head + MouseIf + RndisIf).Functions.Contains(Func.Network));
        T("ECM", Dev(Head + MouseIf + EcmIf).Functions.Contains(Func.Network));
        T("soros port", Dev(Head + MouseIf + AcmIf).Functions.Contains(Func.Serial));
        var hs = Dev(Head + HeadsetIf).Functions; T("fejhallgató: mikrofon", hs.Contains(Func.Microphone)); T("fejhallgató: hangszóró", hs.Contains(Func.Speaker));
        T("üres leíró", FunctionMap.ParseConfig(new byte[0], 1).Count == 0); T("null leíró", FunctionMap.ParseConfig(null, 1).Count == 0);
        T("nulla hosszú elem nem végtelen ciklus", FunctionMap.ParseConfig(new byte[] { 0, 4, 0, 0 }, 1).Count == 0);
        T("csonka leíró", FunctionMap.ParseConfig(B("09 04 00 00"), 1).Count == 0);
        var rnd = new Random(7); bool threw = false;
        for (int i = 0; i < 20000; i++) { var x = new byte[rnd.Next(0, 90)]; rnd.NextBytes(x); if (x.Length > 1 && i % 2 == 0) { x[0] = 9; x[1] = 4; } try { var q = new UsbDeviceInfo(); q.Interfaces = FunctionMap.ParseConfig(x, 1); var f = q.Functions; } catch (Exception) { threw = true; } }
        T("20 000 szemét leíró sem dönti le", !threw);

        // ---- HID-azonosítók
        var n = Dev(Head + "09 04 00 00 01 03 00 00 00 "); T("ismeretlen HID leíróból semmi", n.Functions.Count == 0);
        n.Nodes.Add(Hid(1, 2)); n.Nodes.Add(Hid(0xC, 1)); n.Nodes.Add(Hid(0xFF00, 1)); n.Nodes.Add(Hid(1, 0x80));
        T("HID-csomópontok", n.Functions.SetEquals(new[] { Func.Mouse, Func.Consumer, Func.VendorHid, Func.SystemControl }));

        // ---- gépelésfelismerő
        T("gépi sebesség", Type(new KeyAnalyzer(), "POWERSHELLABC", 8, 0, 60000) != null);
        T("25 ms-os gépi gépelés", Type(new KeyAnalyzer(), "POWERSHELLABC", 25, 0, 60000) != null);
        T("gyors ember (70 ms) nem riaszt", Type(new KeyAnalyzer(), "EZEGYNAGYONGYORSGEPIRO", 70, 0, 60000) == null);
        var rep = new KeyAnalyzer(); Injection rr = null; for (int i = 0; i < 100; i++) rr = rr ?? rep.Feed(i * 5, 'A', true, 60000); T("nyomva tartás nem riaszt", rr == null);
        var w = new KeyAnalyzer(); w.Feed(0, 0x5B, true, 1400); T("Win+R korán", w.Feed(30, 'R', true, 1430) != null);
        w = new KeyAnalyzer(); w.Feed(0, 0x5B, true, 90000); T("Win+R később nem", w.Feed(30, 'R', true, 90030) == null);
        w = new KeyAnalyzer(); w.Feed(0, 0x5B, true, 1000); w.Feed(10, 0x5B, false, 1010); T("R a Win elengedése után nem", w.Feed(3000, 'R', true, 4000) == null);
        w = new KeyAnalyzer(); w.Feed(0, 0x11, true, 1); w.Feed(1, 'C', true, 2); T("Ctrl+c felirat", w.LastKeyText == "Ctrl+c");

        // ---- ítélet: egér
        T("tiszta egér zöld", O(Ev(DeviceKind.Eger, Dev(Head + MouseIf))) == Sev.Ok);
        T("egér + csendes billentyűzet: megjegyzés", O(Ev(DeviceKind.Eger, Dev(Head + MouseIf + KbdIf))) == Sev.Note);
        T("egér + tároló piros", O(Ev(DeviceKind.Eger, Dev(Head + MouseIf + StoreIf))) == Sev.Red);
        T("egér + hálózat piros", O(Ev(DeviceKind.Eger, Dev(Head + MouseIf + RndisIf))) == Sev.Red);
        T("egér + mikrofon piros", O(Ev(DeviceKind.Eger, Dev(Head + MouseIf + HeadsetIf))) == Sev.Red);
        T("egér + soros port sárga", O(Ev(DeviceKind.Eger, Dev(Head + MouseIf + AcmIf))) == Sev.Warn);
        T("egérnek mondott billentyűzet sárga", O(Ev(DeviceKind.Eger, Dev(Head + KbdIf))) == Sev.Warn);
        var e = Ev(DeviceKind.Eger, Dev(Head + MouseIf + KbdIf)); e.KeysHandsOff = 1; T("egyetlen magától jött leütés is piros", O(e) == Sev.Red);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf + KbdIf)); e.KeysUse = 2; e.UseKeys["BrowserBack"] = 2; T("oldalsó gomb nem riaszt", O(e) == Sev.Note);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf + KbdIf)); e.KeysUse = 2; e.UseKeys["k"] = 2; T("betűt küldő egér sárga", O(e) == Sev.Warn);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Device.Vid = 0x2341; T("Arduino-azonosító sárga", O(e) == Sev.Warn);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Transformations.Add(() => "x"); T("átalakulás piros", O(e) == Sev.Red);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Reconnects = 1; T("egy megszakadás megjegyzés", O(e) == Sev.Note);

        // ---- más eszközök
        T("billentyűzet zöld", O(Ev(DeviceKind.Billentyuzet, Dev(Head + KbdIf))) == Sev.Ok);
        T("pendrive zöld", O(Ev(DeviceKind.Pendrive, Dev(Head + StoreIf))) == Sev.Ok);
        T("gépelő pendrive piros", O(Ev(DeviceKind.Pendrive, Dev(Head + StoreIf + KbdIf))) == Sev.Red);
        T("fejhallgató zöld", O(Ev(DeviceKind.Fejhallgato, Dev(Head + HeadsetIf))) == Sev.Ok);
        T("lámpa, ami billentyűzet: piros", O(Ev(DeviceKind.CsakTap, Dev(Head + KbdIf))) == Sev.Red);
        T("lámpa, ami nem jelentkezik be: zöld", O(Ev(DeviceKind.CsakTap, null)) == Sev.Ok);
        T("egér, ami nem jelentkezik be: nem zöld", O(Ev(DeviceKind.Eger, null)) == Sev.Warn);
        T("ismeretlen: tároló + billentyűzet piros", O(Ev(DeviceKind.Egyeb, Dev(Head + StoreIf + KbdIf))) == Sev.Red);

        // ---- kábel: a be nem jelentkező kábel soha nem zöld
        var kv = Judge.Evaluate(Ev(DeviceKind.Kabel, null)); T("néma kábel: megjegyzés, nem zöld", kv.Overall == Sev.Note); T("néma kábel: kimondja, hogy ez nem bizonyíték", kv.Headline.Contains("nem bizonyíték"));
        T("kábel, ami billentyűzet: piros", O(Ev(DeviceKind.Kabel, Dev(Head + KbdIf))) == Sev.Red); T("kábel, ami egér: piros", O(Ev(DeviceKind.Kabel, Dev(Head + MouseIf))) == Sev.Red);
        T("kábel, ami meghajtó: piros", O(Ev(DeviceKind.Kabel, Dev(Head + StoreIf))) == Sev.Red); T("diagnosztikai soros kábel: sárga", O(Ev(DeviceKind.Kabel, Dev(Head + AcmIf))) == Sev.Warn);
        T("képkimenetes USB-C kábel: nem riaszt", O(Ev(DeviceKind.Kabel, Dev(Head + "09 04 00 00 00 11 00 00 00 "))) == Sev.Note);
        e = Ev(DeviceKind.Kabel, null); e.HandsOffSeconds = 3; T("túl rövid kábelfigyelés: sárga", O(e) == Sev.Warn);
        e = Ev(DeviceKind.CsakTap, null); e.HandsOffSeconds = 3; T("túl rövid lámpafigyelés: sárga", O(e) == Sev.Warn);

        // ---- nyelvek: minden szöveg kitöltve, és nem marad magyar a másik kettőben
        foreach (string code in L.Codes)
        {
            L.Code = code; var all = new List<string> { L.AppName, L.MadeBy, L.Free }; all.AddRange(Judge.Limits);
            foreach (Func f in Enum.GetValues(typeof(Func))) all.Add(FunctionMap.Name(f)); foreach (Cat c in Enum.GetValues(typeof(Cat))) all.Add(Judge.CatName(c));
            foreach (DeviceKind k in Enum.GetValues(typeof(DeviceKind)))
            {
                all.Add(Judge.KindName(k));
                foreach (string cfg in new[] { MouseIf, KbdIf, StoreIf, RndisIf, AcmIf, HeadsetIf, MouseIf + KbdIf + StoreIf + AcmIf + "09 04 05 00 00 FF 00 00 00 09 04 06 00 00 FE 01 00 00 09 04 07 00 00 0E 01 00 00 09 04 08 00 00 09 00 00 00 09 04 09 00 00 06 01 01 00 09 04 0A 00 00 11 00 00 00 " })
                    foreach (bool stat in new[] { true, false })
                    {
                        var q = Ev(k, Dev(Head + cfg)); q.StaticOnly = stat; q.Injected = stat ? null : new Injection { RunShortcut = true, Key = 'R', Seconds = 1.5 }; q.Transcript.Add("Space"); q.Reconnects = 2; q.Transformations.Add(() => "x"); q.OtherArrivals.Add("x"); q.Problems.Add("x"); q.DriveFiles.Add("x"); q.ClicksHandsOff = 1; q.Locked = q.Disabled = true; q.Device.NumConfigs = 2; q.Device.Vid = 0x2341; q.Device.FirstInstall = new DateTime(2020, 1, 1);
                        q.Processes.Add(new ProcStart { Name = "cmd.exe", IsShell = true, CommandLine = "c", Parent = "p" }); q.Processes.Add(new ProcStart { Name = "x.exe", Path = "p", Remotes = new List<string> { "1.1.1.1:1" } });
                        q.Changes.Add(new ChangeItem(Cat.Proxy, "ProxyServer", "", "x")); q.Changes.Add(new ChangeItem(Cat.Autorun, "n", null, "x")); q.Changes.Add(new ChangeItem(Cat.Driver, "n", null, "x"));
                        Collect(all, Judge.Evaluate(q)); q.Injected = null; q.UseKeys["BrowserBack"] = 1; q.KeysUse = 1; q.ClicksHandsOff = 0; q.MovesHandsOff = 99; q.SnapshotOk = false; q.RawInputActive = true; q.HandsOffSeconds = 5; Collect(all, Judge.Evaluate(q)); q.KeysHandsOff = 2; Collect(all, Judge.Evaluate(q)); q.RawInputActive = false; Collect(all, Judge.Evaluate(q));
                    }
                Collect(all, Judge.Evaluate(Ev(k, null))); Collect(all, Judge.Evaluate(Ev(k, Dev(Head + MouseIf)))); Collect(all, Judge.Evaluate(Ev(k, new UsbDeviceInfo())));
            }
            T(code + ": nincs üres szöveg", all.All(t => t.Trim().Length > 0));
            if (code != "hu") { var hu = all.Where(t => t.IndexOfAny("őűŐŰáéíóúÁÉÍÓÚ".ToCharArray()) >= 0).Distinct().ToList(); T(code + ": nem maradt benne magyar szöveg: " + string.Join(" / ", hu.Take(5).ToArray()), hu.Count == 0); }
            if (code == "en") { var g = all.Where(t => t.IndexOfAny("äöüßÄÖÜ".ToCharArray()) >= 0).ToList(); T("en: nem maradt benne német szöveg: " + string.Join(" / ", g.Take(5).ToArray()), g.Count == 0); }
            Console.WriteLine("  " + code + ": " + all.Distinct().Count() + " különböző szöveg");
        }
        L.Code = "hu";

        // ---- sosem lehet zöld, ha nem láttunk rá
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.RawInputActive = false; T("figyelés nélkül nincs zöld", O(e) == Sev.Warn);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.SnapshotOk = false; T("összehasonlítás nélkül nincs zöld", O(e) == Sev.Warn);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.HandsOffSeconds = 5; T("rövid figyelésre nincs zöld", O(e) == Sev.Warn);
        e = Ev(DeviceKind.Eger, new UsbDeviceInfo { DescriptorError = "x" }); T("kiolvashatatlan eszközre nincs zöld", O(e) == Sev.Warn);
        e = Ev(DeviceKind.CsakTap, null); e.SnapshotOk = false; T("lámpa összehasonlítás nélkül nem zöld", O(e) == Sev.Warn);

        // ---- programok és változások
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Processes.Add(new ProcStart { Name = "powershell.exe", IsShell = true }); T("powershell gépelés nélkül sárga", O(e) == Sev.Warn);
        e.KeysHandsOff = 9; T("powershell gépeléssel piros", O(e) == Sev.Red);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Processes.Add(new ProcStart { Name = "svchost.exe", IsWindows = true }); T("Windows-folyamat zöld", O(e) == Sev.Ok);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Processes.Add(new ProcStart { Name = "x.exe", Path = @"C:\x.exe", Remotes = new List<string> { "1.2.3.4:443" } }); T("aláíratlan program + internet piros", O(e) == Sev.Red);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Processes.Add(new ProcStart { Name = "x.exe", SignatureValid = true, Publisher = "Cég" }); T("aláírt program megjegyzés", O(e) == Sev.Note);
        e = Ev(DeviceKind.Eger, Dev(Head + MouseIf)); e.Changes.Add(new ChangeItem(Cat.Driver, "oem1.inf", null, "")); T("driver megjegyzés", O(e) == Sev.Note);
        e.Changes.Add(new ChangeItem(Cat.Autorun, "x", null, "")); T("automatikus indítás sárga", O(e) == Sev.Warn);
        e.Changes.Add(new ChangeItem(Cat.Proxy, "ProxyServer", "", "1.2.3.4")); T("proxy változás piros", O(e) == Sev.Red);

        // ---- példák
        T("jó példa zöld", O(Demo.CleanMouse()) == Sev.Ok); T("rossz példa piros", O(Demo.BadMouse()) == Sev.Red);
        Console.WriteLine(ok + " rendben, " + bad + " hiba"); return bad == 0 ? 0 : 1;
    }
}
