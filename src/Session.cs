// Egy vizsgálat lefolyása: alapállapot -> bedugás -> érintetlen szakasz -> használat -> kiértékelés.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace UsbVizsgalo
{
    class Session
    {
        public static int HandsOffTarget = 30, UseTarget = 30;    // másodperc

        readonly object sync = new object();
        readonly Evidence ev = new Evidence();
        readonly List<string> targets = new List<string>();        // a vizsgált eszköz és az átalakulásai
        readonly Dictionary<string, List<Action>> pending = new Dictionary<string, List<Action>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, bool> inTarget = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        volatile bool stop, finish, blind;
        Snapshot before;
        Dictionary<int, ProcessProbe.P> knownProcs;
        Thread main, procs;
        TestPhase phase = TestPhase.Idle;
        DateTime useStart;
        public string FatalError;

        public TestPhase Phase { get { lock (sync) return phase; } }

        public Session(DeviceKind kind, bool rawActive) { ev.Kind = kind; ev.RawInputActive = rawActive; }

        public void Start()
        {
            phase = TestPhase.Baseline;
            main = new Thread(Guarded) { IsBackground = true, Name = "vizsgalat" }; main.Start();
        }

        public void Cancel() { stop = true; }
        public void RequestFinish() { finish = true; }

        /// <summary>Kábelnél és lámpánál nem várunk új eszközre: a rendes kábel nem jelentkezik be. Bedugás után vakon figyelünk.</summary>
        public static bool Passive(DeviceKind k) { return k == DeviceKind.Kabel || k == DeviceKind.CsakTap; }
        public void MarkPlugged() { lock (sync) if (phase == TestPhase.WaitPlug) { blind = true; ev.PluggedAt = DateTime.Now; phase = TestPhase.HandsOff; } }

        void Guarded()
        {
            try { Run(); }
            catch (Exception ex) { lock (sync) { FatalError = ex.Message; ev.Problems.Add(L.T("A vizsgálat megszakadt: ", "The test was interrupted: ", "Die Prüfung wurde abgebrochen: ") + ex.Message); ev.Finished = true; phase = TestPhase.Done; } stop = true; }
        }

        void Run()
        {
            ev.Started = DateTime.Now;
            knownProcs = ProcessProbe.List();
            before = Snapshot.Take(ev.Problems);
            var last = new HashSet<string>(UsbProbe.ListPresent(), StringComparer.OrdinalIgnoreCase);
            if (stop) return;
            lock (sync) phase = TestPhase.WaitPlug;
            procs = new Thread(WatchProcesses) { IsBackground = true, Name = "folyamatok" }; procs.Start();

            DateTime nextRead = DateTime.MaxValue; int reads = 0; bool gone = false;
            while (!stop && !finish)
            {
                Thread.Sleep(200);
                var now = new HashSet<string>(UsbProbe.ListPresent(), StringComparer.OrdinalIgnoreCase);
                var arrived = now.Where(x => !last.Contains(x)).ToList();
                last = now;

                if (targets.Count == 0)
                {
                    if (arrived.Count == 0)
                    {
                        if (!blind) continue;
                        lock (sync) ev.HandsOffSeconds = Math.Min((DateTime.Now - ev.PluggedAt).TotalSeconds, HandsOffTarget);
                        if (ev.HandsOffSeconds >= HandsOffTarget) finish = true;
                        continue;
                    }
                    // Ha elosztó érkezett eszközökkel együtt, a legkülső a vizsgált eszköz.
                    string root = arrived.FirstOrDefault(a => !arrived.Contains(UsbProbe.ParentId(a), StringComparer.OrdinalIgnoreCase)) ?? arrived[0];
                    Adopt(root);
                    foreach (var o in arrived.Where(a => !InTarget(a))) lock (sync) ev.OtherArrivals.Add(NameOf(o));
                    nextRead = DateTime.Now.AddSeconds(1); reads = 0;
                    continue;
                }

                foreach (var a in arrived) HandleArrival(a, ref nextRead);
                gone = !now.Contains(targets[targets.Count - 1]);
                if (!gone && DateTime.Now >= nextRead) { Refresh(targets[targets.Count - 1]); reads++; nextRead = DateTime.Now.AddSeconds(reads < 6 ? 2 : 10); }
                CheckDrives();

                lock (sync)
                {
                    double t = (DateTime.Now - ev.PluggedAt).TotalSeconds;
                    if (phase == TestPhase.HandsOff)
                    {
                        ev.HandsOffSeconds = Math.Min(t, HandsOffTarget);
                        if (t >= HandsOffTarget) { if (Passive(ev.Kind)) finish = true; else { phase = TestPhase.Use; useStart = DateTime.Now; } }
                    }
                    else if (phase == TestPhase.Use) ev.UseSeconds = (DateTime.Now - useStart).TotalSeconds;
                }
            }
            if (stop) return;

            lock (sync) phase = TestPhase.Evaluating;
            if (targets.Count > 0 && !gone) Refresh(targets[targets.Count - 1]);
            CheckDrives();
            Thread.Sleep(300);
            var probs = new List<string>();
            var after = Snapshot.Take(probs);
            var diff = Snapshot.Diff(before, after);
            foreach (var c in diff.Where(x => x.Category == Cat.Driver)) { string p = Snapshot.InfProvider(c.Name); if (p.Length > 0) c.New = p; }
            stop = true;
            if (procs != null) procs.Join(3000);
            lock (sync)
            {
                foreach (string p in probs) if (!ev.Problems.Contains(p)) ev.Problems.Add(p);
                ev.Changes = diff;
                ev.SnapshotOk = before.Failed.Count + after.Failed.Count < 8;
                ev.Finished = true; phase = TestPhase.Done;
            }
        }

        string NameOf(string id)
        {
            try { var d = UsbProbe.Read(id); return d == null ? id : d.DisplayName + " (" + d.VidPid + ")"; } catch (Exception) { return id; }
        }

        void Adopt(string id)
        {
            var d = UsbProbe.Read(id) ?? new UsbDeviceInfo { InstanceId = id };
            List<Action> list;
            lock (sync)
            {
                targets.Add(id); inTarget.Clear();
                ev.Device = d; ev.PluggedAt = DateTime.Now; phase = TestPhase.HandsOff;
                foreach (var k in pending.Keys.ToList()) if (InTargetLocked(k)) { list = pending[k]; pending.Remove(k); foreach (var a in list) a(); }
                pending.Clear();
            }
        }

        void Refresh(string id)
        {
            UsbDeviceInfo n;
            try { n = UsbProbe.Read(id); } catch (Exception ex) { lock (sync) ev.Problems.Add(L.T("Eszköz kiolvasása: ", "Reading the device: ", "Gerät auslesen: ") + ex.Message); return; }
            if (n == null) return;
            lock (sync)
            {
                var o = ev.Device;
                if (o != null && o.InstanceId == n.InstanceId)
                {
                    if (o.DescriptorOk && !n.DescriptorOk) { n.DescriptorOk = true; n.DescriptorError = ""; n.Interfaces = o.Interfaces; n.Manufacturer = o.Manufacturer; n.Product = o.Product; n.Serial = o.Serial; n.NumConfigs = o.NumConfigs; n.DevClass = o.DevClass; }
                    if (n.Nodes.Count < o.Nodes.Count) n.Nodes = o.Nodes;
                }
                ev.Device = n;
            }
        }

        void HandleArrival(string id, ref DateTime nextRead)
        {
            UsbDeviceInfo d = null;
            try { d = UsbProbe.Read(id); } catch (Exception) { }
            if (d == null) d = new UsbDeviceInfo { InstanceId = id };
            lock (sync)
            {
                var o = ev.Device;
                bool sameId = targets.Contains(id, StringComparer.OrdinalIgnoreCase);
                bool samePort = o.HubId.Length > 0 && o.Port > 0 && string.Equals(d.HubId, o.HubId, StringComparison.OrdinalIgnoreCase) && d.Port == o.Port;
                if (sameId || samePort)
                {
                    bool otherIdentity = d.Vid >= 0 && o.Vid >= 0 && (d.Vid != o.Vid || d.Pid != o.Pid);
                    bool otherFuncs = d.DescriptorOk && o.DescriptorOk && d.InterfaceSignature != o.InterfaceSignature;
                    if (otherIdentity || otherFuncs)
                        ev.Transformations.Add(() => o.DisplayName + " (" + o.VidPid + ")  →  " + d.DisplayName + " (" + d.VidPid + "): " + string.Join(", ", d.Functions.OrderBy(q => q).Select(FunctionMap.Name).ToArray()));
                    else ev.Reconnects++;
                    if (!sameId) { targets.Add(id); inTarget.Clear(); }
                    ev.Device = d; nextRead = DateTime.Now.AddSeconds(1);
                }
                else if (InTargetLocked(id))
                    ev.Transformations.Add(() => L.T("Az eszköz mögött újabb USB-eszköz jelent meg: ", "Another USB device appeared behind this one: ", "Hinter dem Gerät ist ein weiteres USB-Gerät aufgetaucht: ") + d.DisplayName + " (" + d.VidPid + ")");
                else ev.OtherArrivals.Add(d.DisplayName + " (" + d.VidPid + ")");
            }
        }

        bool InTarget(string id) { lock (sync) return InTargetLocked(id); }
        bool InTargetLocked(string id)
        {
            bool r;
            if (string.IsNullOrEmpty(id) || targets.Count == 0) return false;
            if (inTarget.TryGetValue(id, out r)) return r;
            string cur = id;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
            {
                if (targets.Contains(cur, StringComparer.OrdinalIgnoreCase)) { r = true; break; }
                try { cur = UsbProbe.ParentId(cur); } catch (Exception) { break; }
            }
            inTarget[id] = r; return r;
        }

        // ---- bevitel (a felület szálán hívják)
        void Route(HandleInfo h, Action a)
        {
            lock (sync)
            {
                if (phase == TestPhase.Idle || phase == TestPhase.Baseline || phase == TestPhase.Evaluating || phase == TestPhase.Done) return;
                if (InTargetLocked(h.PhysicalId)) { a(); return; }
                if (targets.Count == 0 && h.PhysicalId.Length > 0 && h.ArrivedWall >= ev.Started)
                {
                    List<Action> l; if (!pending.TryGetValue(h.PhysicalId, out l)) pending[h.PhysicalId] = l = new List<Action>();
                    if (l.Count < 2000) l.Add(a);
                }
            }
        }

        public void OnKey(HandleInfo h, string text, Injection injection, bool locked)
        {
            Route(h, delegate
            {
                bool hands = phase != TestPhase.Use;
                if (hands) ev.KeysHandsOff++; else ev.KeysUse++;
                // Valódi billentyűzet próbájakor nem jegyezzük fel, mit gépelsz, csak a darabszámot.
                if (hands || ev.Kind != DeviceKind.Billentyuzet || ev.Injected != null)
                {
                    if (ev.Transcript.Count < 300) ev.Transcript.Add(text);
                    if (!hands) { int n; ev.UseKeys.TryGetValue(text, out n); ev.UseKeys[text] = n + 1; }
                }
                if (injection != null && ev.Injected == null) ev.Injected = injection;
                if (locked) ev.Locked = true;
            });
        }

        public void MarkDisabled() { lock (sync) ev.Disabled = true; }

        public void OnMouse(HandleInfo h, bool click)
        {
            Route(h, delegate
            {
                // Az első másodpercekben még a kezedben van, ahogy bedugod: az a mozgás nem számít.
                if (phase != TestPhase.Use && (DateTime.Now - ev.PluggedAt).TotalSeconds < 5) return;
                if (phase != TestPhase.Use) { if (click) ev.ClicksHandsOff++; else ev.MovesHandsOff++; }
                else { if (click) ev.ClicksUse++; else ev.MovesUse++; }
            });
        }

        // ---- programok és kapcsolataik
        void WatchProcesses()
        {
            int self = System.Diagnostics.Process.GetCurrentProcess().Id;
            var mine = new Dictionary<int, ProcStart>(); int tick = 0;
            while (!stop)
            {
                try
                {
                    var cur = ProcessProbe.List();
                    foreach (var p in cur.Values)
                    {
                        ProcessProbe.P k;
                        if (knownProcs.TryGetValue(p.Pid, out k) && k.Name == p.Name && k.Parent == p.Parent) continue;
                        knownProcs[p.Pid] = p;
                        if (p.Pid == self || p.Parent == self) continue;
                        TestPhase ph = Phase;
                        if (ph == TestPhase.WaitPlug) continue;            // a bedugás előtti indulás nem az eszközé
                        var s = ProcessProbe.Inspect(p, cur); s.Phase = ph; mine[p.Pid] = s;
                        lock (sync) if (ev.Processes.Count < 400) ev.Processes.Add(s);
                    }
                    foreach (int gonePid in knownProcs.Keys.Where(x => !cur.ContainsKey(x)).ToList()) { knownProcs.Remove(gonePid); mine.Remove(gonePid); }
                    if (++tick % 3 == 0 && mine.Count > 0)
                        foreach (var r in NetProbe.Remotes())
                        {
                            ProcStart s;
                            if (mine.TryGetValue(r.Key, out s)) lock (sync) if (!s.Remotes.Contains(r.Value) && s.Remotes.Count < 20) s.Remotes.Add(r.Value);
                        }
                }
                catch (Exception ex) { lock (sync) { string m = L.T("Programok figyelése: ", "Watching programs: ", "Programme beobachten: ") + ex.Message; if (!ev.Problems.Contains(m)) ev.Problems.Add(m); } }
                Thread.Sleep(200);
            }
        }

        readonly HashSet<string> scanned = new HashSet<string>();
        void CheckDrives()
        {
            try
            {
                foreach (var d in System.IO.DriveInfo.GetDrives())
                {
                    if (before.Data[Cat.Drive].ContainsKey(d.Name) || scanned.Contains(d.Name)) continue;
                    if (d.DriveType == System.IO.DriveType.Network || !d.IsReady) continue;
                    scanned.Add(d.Name);
                    var f = Snapshot.RiskyFiles(d.Name);
                    lock (sync) ev.DriveFiles.AddRange(f);
                }
            }
            catch (Exception ex) { lock (sync) { string m = L.T("Új meghajtó átnézése: ", "Checking the new drive: ", "Neues Laufwerk prüfen: ") + ex.Message; if (!ev.Problems.Contains(m)) ev.Problems.Add(m); } }
        }

        // ---- a felület ezeken át olvas
        public T Read<T>(Func<Evidence, T> f) { lock (sync) return f(ev); }
        public double PhaseProgress
        {
            get
            {
                lock (sync)
                {
                    if (phase == TestPhase.HandsOff) return Math.Min(1, (DateTime.Now - ev.PluggedAt).TotalSeconds / HandsOffTarget);
                    if (phase == TestPhase.Use) return Math.Min(1, (DateTime.Now - useStart).TotalSeconds / UseTarget);
                    return 0;
                }
            }
        }
    }
}
