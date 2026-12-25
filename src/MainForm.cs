// Főablak.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace UsbVizsgalo
{
    class MainForm : Form
    {
        readonly Panel header = new Panel(), left = new Panel(), footer = new Panel();
        readonly ComboBox kind = new ComboBox(), lang = new ComboBox();
        readonly FlatButton go = new FlatButton { Primary = true }, second = new FlatButton(), save = new FlatButton(), admin = new FlatButton();
        readonly StepsView steps = new StepsView();
        readonly ResultView view = new ResultView();
        readonly CheckBox guard = new CheckBox(), autostart = new CheckBox();
        readonly Label kindLabel = new Label(), guardHint = new Label();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 250 };
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ToolStripMenuItem miOpen = new ToolStripMenuItem(), miExit = new ToolStripMenuItem();
        readonly InputWatcher input;
        Session session; Evidence shownEvidence; Verdict shownVerdict; bool showingDevices, demo, reallyClose, trayTold, secondOn, saveOn, startHidden, loading = true; int listVersion;
        Func<string> alert;                                                     // figyelmeztetés a főoldal tetején

        public MainForm(string[] args)
        {
            startHidden = args.Contains("/talca");
            BackColor = Theme.Bg; Font = Theme.Base; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
            ClientSize = new Size(Theme.S(1060), Theme.S(748)); MinimumSize = new Size(Theme.S(840), Theme.S(690)); StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { Icon = SystemIcons.Shield; }

            header.BackColor = Theme.Navy; header.Paint += PaintHeader; Controls.Add(header);
            footer.BackColor = Theme.Card; footer.Paint += PaintFooter; Controls.Add(footer);
            left.BackColor = Theme.Card; left.Paint += delegate(object s, PaintEventArgs e) { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, left.Width - 1, 0, left.Width - 1, left.Height); }; Controls.Add(left);
            view.Parent = this;

            lang.DropDownStyle = ComboBoxStyle.DropDownList; lang.Font = Theme.Small; lang.Items.AddRange(L.Names); lang.SelectedIndex = Array.IndexOf(L.Codes, L.Code); lang.AccessibleName = "Nyelv / Language / Sprache"; header.Controls.Add(lang);
            lang.SelectedIndexChanged += delegate { L.Code = L.Codes[lang.SelectedIndex]; Settings.Set("nyelv", L.Code); Relabel(); };
            kindLabel.Font = Theme.Bold; kindLabel.ForeColor = Theme.Text; kindLabel.AutoSize = true; left.Controls.Add(kindLabel);
            kind.DropDownStyle = ComboBoxStyle.DropDownList; kind.Font = Theme.Base; left.Controls.Add(kind);
            kind.SelectedIndexChanged += delegate { if (!loading) { UpdateSteps(); DoLayout(); } };
            steps.BackColor = Theme.Card; left.Controls.Add(steps);
            go.Click += delegate { OnGo(); }; left.Controls.Add(go);
            second.Click += delegate { OnSecond(); }; left.Controls.Add(second);
            save.Click += delegate { SaveReport(); }; left.Controls.Add(save);
            foreach (var c in new[] { guard, autostart }) { c.Font = Theme.Base; c.ForeColor = Theme.Text; c.CheckAlign = ContentAlignment.TopLeft; c.TextAlign = ContentAlignment.TopLeft; left.Controls.Add(c); }
            guard.Checked = Settings.Get("orszem", "1") != "0"; guard.CheckedChanged += delegate { Settings.Set("orszem", guard.Checked ? "1" : "0"); };
            autostart.AutoCheck = false; autostart.Click += delegate { Admin(autostart.Checked ? "indul-ki" : "indul-be"); };
            guardHint.Font = Theme.Small; guardHint.ForeColor = Theme.Muted; left.Controls.Add(guardHint);
            admin.Click += delegate { RestartAsAdmin(); }; left.Controls.Add(admin);

            input = new InputWatcher(); input.KeyPressed += OnKey; input.MouseUsed += delegate(HandleInfo h, bool c) { if (session != null) session.OnMouse(h, c); };
            input.KeyboardArrived += OnKeyboardArrived;
            input.DevicesChanged += delegate { if (showingDevices) RefreshDeviceListSoon(); };

            tray.Icon = Icon; tray.Visible = true; tray.DoubleClick += delegate { Restore(); }; tray.BalloonTipClicked += delegate { Restore(); };
            miOpen.Click += delegate { Restore(); }; miExit.Click += delegate { reallyClose = true; Close(); };
            var menu = new ContextMenuStrip(); menu.Items.Add(miOpen); menu.Items.Add(miExit); tray.ContextMenuStrip = menu;

            timer.Tick += delegate { Tick(); }; timer.Start();
            Resize += delegate { DoLayout(); if (WindowState == FormWindowState.Minimized && (guard.Checked || prot == ProtState.On)) { Hide(); if (!trayTold) { trayTold = true; tray.ShowBalloonTip(4000, L.AppName, L.T("Tovább figyelek a tálcán. Dupla kattintással nyílik meg.", "Still watching from the tray. Double-click to open.", "Ich beobachte im Infobereich weiter. Doppelklick zum Öffnen."), ToolTipIcon.Info); } } };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!reallyClose && e.CloseReason == CloseReason.UserClosing && Busy && !Ask(L.T("Fut a vizsgálat. Biztosan kilépsz?", "A test is running. Really quit?", "Eine Prüfung läuft. Wirklich beenden?"))) { e.Cancel = true; return; }
                // Bekapcsolt védelemnél a bezárás is a tálcára tesz: a program nélkül nem volna, aki az új billentyűzetre rákérdez.
                if (!reallyClose && e.CloseReason == CloseReason.UserClosing && prot == ProtState.On) { e.Cancel = true; WindowState = FormWindowState.Minimized; return; }
                if (session != null) session.Cancel(); tray.Visible = false;
            };
            Shown += delegate { ActiveControl = go; DoLayout(); if (args.Contains("/pelda:rossz")) ShowDemo(true); else if (args.Contains("/pelda:jo")) ShowDemo(false); };
            RefreshProtection(); loading = false; ShowDevices(); Relabel();
        }

        // A Windowszal induláskor nem villan fel az ablak, csak a tálcaikon jelenik meg.
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden) { startHidden = false; if (!IsHandleCreated) CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.ChangeWindowMessageFilterEx(Handle, Program.ShowMessage, 1, IntPtr.Zero); }

        bool Busy { get { return session != null && session.Phase != TestPhase.Done; } }
        DeviceKind Kind { get { return (DeviceKind)Math.Max(0, kind.SelectedIndex); } }
        bool Ask(string q) { return MessageBox.Show(this, q, L.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes; }

        protected override void WndProc(ref Message m) { if (Program.ShowMessage != 0 && m.Msg == (int)Program.ShowMessage) Restore(); base.WndProc(ref m); }
        void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); Native.SetForegroundWindow(Handle); if (showingDevices) RefreshDeviceList(); }

        // ---------------------------------------------------------------- feliratok és elrendezés
        void Relabel()
        {
            Text = L.AppName; tray.Text = L.AppName; miOpen.Text = L.T("Megnyitás", "Open", "Öffnen"); miExit.Text = L.T("Kilépés", "Quit", "Beenden");
            kindLabel.Text = L.T("Minek vetted ezt az eszközt?", "What did you buy this device as?", "Als was hast du das Gerät gekauft?"); kind.AccessibleName = kindLabel.Text;
            int sel = Math.Max(0, kind.SelectedIndex); loading = true; kind.Items.Clear(); foreach (DeviceKind k in Enum.GetValues(typeof(DeviceKind))) kind.Items.Add(Judge.KindName(k)); kind.SelectedIndex = sel; loading = false;
            save.Text = L.T("Jelentés mentése", "Save report", "Bericht speichern");
            guard.Text = L.T("Zárolja a gépet, ha egy új eszköz magától gépelni kezd", "Lock the PC if a new device starts typing by itself", "PC sperren, wenn ein neues Gerät von selbst tippt");
            autostart.Text = L.T("Induljon a Windowszal, a tálcán", "Start with Windows, in the tray", "Mit Windows im Infobereich starten");
            guardHint.Text = L.T("Addig véd, amíg a program fut. Kicsinyítve a tálcán figyel tovább.", "Protects while the program is running. Minimized, it keeps watching from the tray.", "Schützt, solange das Programm läuft. Minimiert wacht es im Infobereich weiter.");
            admin.Text = L.T("Indítás rendszergazdaként", "Run as administrator", "Als Administrator starten");
            UpdateSteps(); DoLayout(); header.Invalidate(); footer.Invalidate();
            if (showingDevices) RenderDevices(lastDevices, lastError); else if (shownVerdict != null) { shownVerdict = Judge.Evaluate(shownEvidence); RenderResult(false); } else if (session != null) RenderLive();
        }

        void PaintHeader(object s, PaintEventArgs e)
        {
            var g = e.Graphics; int x = Theme.S(22);
            TextRenderer.DrawText(g, L.AppName, Theme.Title, new Point(x, Theme.S(9)), Color.White, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, L.T("Megmutatja, mit csinál valójában a bedugott eszköz", "Shows what a plugged-in device really does", "Zeigt, was ein eingestecktes Gerät wirklich tut"), Theme.Small, new Point(x + 1, Theme.S(38)), Color.FromArgb(190, 205, 222), TextFormatFlags.NoPadding);
            string r = Program.Version + (Program.IsAdmin ? "  ·  " + L.T("rendszergazdaként fut", "running as administrator", "läuft als Administrator") : "");
            TextRenderer.DrawText(g, r, Theme.Small, new Rectangle(0, 0, lang.Left - Theme.S(14), header.Height), Color.FromArgb(190, 205, 222), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        void PaintFooter(object s, PaintEventArgs e)
        {
            var g = e.Graphics; var r = new Rectangle(Theme.S(20), 0, footer.Width - Theme.S(40), footer.Height);
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, 0, 0, footer.Width, 0);
            TextRenderer.DrawText(g, L.MadeBy, Theme.Small, r, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, L.Free, Theme.Small, r, Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        void DoLayout()
        {
            if (WindowState == FormWindowState.Minimized || ClientSize.Width < 50 || kindLabel.Text.Length == 0) return;
            int hh = Theme.S(66), fh = Theme.S(28), lw = Theme.S(340), m = Theme.S(20), w = lw - 2 * m, y = m, bh = ClientSize.Height - hh - fh;
            header.SetBounds(0, 0, ClientSize.Width, hh); header.Invalidate(); footer.SetBounds(0, ClientSize.Height - fh, ClientSize.Width, fh); footer.Invalidate();
            lang.SetBounds(ClientSize.Width - Theme.S(118), (hh - lang.Height) / 2, Theme.S(98), lang.Height);
            left.SetBounds(0, hh, lw, bh);
            view.SetBounds(lw + Theme.S(20), hh + Theme.S(16), ClientSize.Width - lw - Theme.S(26), bh - Theme.S(18));
            kindLabel.Location = new Point(m - Theme.S(3), y); y += kindLabel.Height + Theme.S(6);
            kind.SetBounds(m, y, w, kind.Height); y += kind.Height + Theme.S(16);
            go.SetBounds(m, y, w, Theme.S(44)); y += Theme.S(52);
            second.Visible = secondOn; save.Visible = saveOn;
            if (secondOn) { second.SetBounds(m, y, w, Theme.S(36)); y += Theme.S(44); }
            if (saveOn) { save.SetBounds(m, y, w, Theme.S(36)); y += Theme.S(44); }
            y += Theme.S(10); steps.SetBounds(m, y, w, steps.Needed(w));

            int b = left.Height - m + Theme.S(6), gh, hh2, ah;
            using (var g = CreateGraphics()) { gh = Theme.Measure(g, guard.Text, Theme.Base, w - Theme.S(24)) + Theme.S(4); hh2 = Theme.Measure(g, guardHint.Text, Theme.Small, w - Theme.S(20)) + Theme.S(4); ah = Theme.Measure(g, autostart.Text, Theme.Base, w - Theme.S(24)) + Theme.S(4); }
            if (!Program.IsAdmin) { b -= Theme.S(34); admin.SetBounds(m, b, w, Theme.S(34)); b -= Theme.S(10); }
            b -= hh2; guardHint.SetBounds(m + Theme.S(18), b, w - Theme.S(18), hh2); b -= gh; guard.SetBounds(m, b, w, gh); b -= ah + Theme.S(4); autostart.SetBounds(m, b, w, ah);
            bool room = b > steps.Bottom; guard.Visible = guardHint.Visible = autostart.Visible = room; admin.Visible = room && !Program.IsAdmin;
        }

        void UpdateSteps()
        {
            var p = session == null ? TestPhase.Idle : session.Phase; var k = Kind; bool passive = Session.Passive(k);
            string use = k == DeviceKind.Eger ? L.T("Mozgasd, görgess, és nyomd meg minden gombját.", "Move it, scroll, and press every button.", "Bewege sie, scrolle und drücke jede Taste.")
                : k == DeviceKind.Billentyuzet ? L.T("Gépelj rajta valamit, és próbáld ki a különleges gombjait.", "Type something and try its special keys.", "Tippe etwas und probiere die Sondertasten aus.")
                : k == DeviceKind.Pendrive ? L.T("Várj, amíg megjelenik a meghajtó. Ne nyiss meg róla semmit.", "Wait until the drive appears. Do not open anything on it.", "Warte, bis das Laufwerk erscheint. Öffne nichts davon.")
                : k == DeviceKind.Fejhallgato ? L.T("Játssz le rajta valamit, és nyomkodd a gombjait.", "Play something on it and press its buttons.", "Spiele etwas ab und drücke seine Tasten.")
                : L.T("Próbáld ki minden funkcióját.", "Try all of its functions.", "Probiere alle Funktionen aus.");
            string plugT = L.T("Dugd be, amikor szólok", "Plug it in when told", "Einstecken, wenn ich es sage"), waitT = L.T("Ne nyúlj hozzá 30 másodpercig", "Do not touch it for 30 seconds", "30 Sekunden nicht berühren"), waitX = L.T("Ha ilyenkor gépel vagy kattint, az nem te vagy.", "If it types or clicks now, that is not you.", "Wenn es jetzt tippt oder klickt, bist das nicht du.");
            if (passive)
            {
                steps.Titles = new[] { plugT, waitT };
                steps.Texts = new[] { k == DeviceKind.Kabel ? L.T("A kábel másik végén ne legyen semmi, telefon se.", "Leave the other end of the cable empty, no phone.", "Am anderen Ende des Kabels darf nichts hängen, auch kein Telefon.") : L.T("Kapcsold is be, ha van kapcsolója.", "Switch it on if it has a switch.", "Schalte es ein, falls es einen Schalter hat."), waitX };
            }
            else
            {
                steps.Titles = new[] { plugT, waitT, L.T("Használd legalább 30 másodpercig", "Use it for at least 30 seconds", "Mindestens 30 Sekunden benutzen") };
                steps.Texts = new[] { L.T("Ha már be van dugva, húzd ki, és dugd vissza.", "If it is already plugged in, unplug it and plug it back in.", "Falls es schon steckt, zieh es ab und stecke es wieder ein."), waitX, use };
            }
            steps.AllDone = p == TestPhase.Evaluating || (p == TestPhase.Done && session != null);
            steps.Current = p == TestPhase.WaitPlug ? 0 : p == TestPhase.HandsOff ? 1 : p == TestPhase.Use ? 2 : -1;
            steps.Progress = session == null ? 0 : session.PhaseProgress; steps.Invalidate();

            string gt, st = "", cancel = L.T("Megszakítás", "Cancel", "Abbrechen"); bool ge = true, sv = false;
            switch (p)
            {
                case TestPhase.Baseline: gt = L.T("Alapállapot rögzítése…", "Recording the starting state…", "Ausgangszustand wird erfasst…"); ge = false; break;
                case TestPhase.WaitPlug:
                    sv = true;
                    if (passive) { gt = L.T("Bedugtam", "I plugged it in", "Eingesteckt"); st = cancel; }
                    else { gt = L.T("Most dugd be az eszközt", "Plug in the device now", "Jetzt das Gerät einstecken"); ge = false; st = L.T("Bedugtam, de nem látja", "I plugged it in, but it is not found", "Eingesteckt, wird aber nicht erkannt"); }
                    break;
                case TestPhase.HandsOff: gt = L.T("Figyelek…", "Watching…", "Ich beobachte…"); ge = false; sv = true; st = cancel; break;
                case TestPhase.Use: ge = steps.Progress >= 1; gt = ge ? L.T("Kész, mutasd az eredményt", "Done, show the result", "Fertig, Ergebnis zeigen") : L.T("Használd az eszközt…", "Use the device…", "Gerät benutzen…"); sv = !ge; st = L.T("Mutasd most az eredményt", "Show the result now", "Ergebnis jetzt zeigen"); break;
                case TestPhase.Evaluating: gt = L.T("Kiértékelés…", "Evaluating…", "Auswertung…"); ge = false; break;
                default: gt = session == null ? L.T("Vizsgálat indítása", "Start test", "Prüfung starten") : L.T("Új vizsgálat", "New test", "Neue Prüfung"); sv = session != null || shownVerdict != null; st = L.T("Vissza a főoldalra", "Back to the main page", "Zurück zur Startseite"); break;
            }
            bool layout = secondOn != sv; secondOn = sv; if (go.Text != gt) go.Text = gt; if (go.Enabled != ge) { if (!ge && go.Focused) view.Focus(); go.Enabled = ge; } if (second.Text != st) second.Text = st;
            bool sa = !Busy && shownVerdict != null && !demo; if (saveOn != sa) { saveOn = sa; layout = true; }
            kind.Enabled = !Busy; if (layout) DoLayout();
        }

        // ---------------------------------------------------------------- vizsgálat
        void OnGo()
        {
            if (Busy) { if (session.Phase == TestPhase.WaitPlug) session.MarkPlugged(); else session.RequestFinish(); return; }
            demo = false; showingDevices = false; shownVerdict = null; shownEvidence = null; alert = null;
            session = new Session(Kind, input.Active); session.Start(); UpdateSteps(); DoLayout(); RenderLive();
        }
        void OnSecond()
        {
            if (Busy)
            {
                if (session.Phase == TestPhase.HandsOff || (session.Phase == TestPhase.WaitPlug && Session.Passive(Kind))) session.Cancel(); else { session.RequestFinish(); return; }
            }
            session = null; ShowDevices(); UpdateSteps();
        }

        int slow;
        void Tick()
        {
            if (++slow % 12 == 0) WatchBlocked();
            if (session == null) return;
            var p = session.Phase;
            if (p == TestPhase.Done && shownVerdict == null)
            {
                shownEvidence = session.Read(e => e); shownVerdict = session.Read(e => Judge.Evaluate(e)); UpdateSteps(); RenderResult(true);
                if (!Visible) tray.ShowBalloonTip(5000, L.AppName, shownVerdict.Headline, ToolTipIcon.Info);
                return;
            }
            if (p != TestPhase.Done) { UpdateSteps(); RenderLive(); }
        }

        // ---------------------------------------------------------------- tartalom
        void RenderLive()
        {
            var p = session.Phase; var b = new List<Block>(); bool passive = Session.Passive(Kind);
            string t, x;
            switch (p)
            {
                case TestPhase.Baseline: t = L.T("Megjegyzem, mi van most a gépen", "Noting what is on the PC now", "Ich merke mir, was jetzt auf dem PC ist"); x = L.T("Pár másodperc. Addig még ne dugd be az eszközt.", "A few seconds. Do not plug in the device yet.", "Ein paar Sekunden. Stecke das Gerät noch nicht ein."); break;
                case TestPhase.WaitPlug: t = L.T("Most dugd be az eszközt", "Plug in the device now", "Stecke das Gerät jetzt ein"); x = L.T("Ha már be volt dugva, húzd ki, várj egy másodpercet, és dugd vissza.", "If it was already plugged in, unplug it, wait a second, and plug it back in.", "Falls es schon steckte: abziehen, eine Sekunde warten, wieder einstecken.") + (passive ? " " + L.T("Utána nyomd meg a „Bedugtam” gombot.", "Then press “I plugged it in”.", "Drücke danach „Eingesteckt“.") : ""); break;
                case TestPhase.HandsOff: t = L.T("Most ne nyúlj semmihez", "Do not touch anything now", "Jetzt nichts berühren"); x = L.T("Hagyd az asztalon. A saját billentyűzetedet és egeredet se használd, amíg nem szólok.", "Leave it on the desk. Do not use your own keyboard and mouse either until told.", "Lass es auf dem Tisch. Benutze auch deine eigene Tastatur und Maus nicht, bis ich es sage."); break;
                case TestPhase.Use: t = L.T("Most használd", "Now use it", "Jetzt benutzen"); x = steps.Texts[steps.Texts.Length - 1]; break;
                default: t = L.T("Összehasonlítom a gépet a kezdeti állapottal", "Comparing the PC with the starting state", "Vergleich mit dem Ausgangszustand"); x = L.T("Mindjárt kész.", "Almost done.", "Gleich fertig."); break;
            }
            b.Add(new Block { Type = Block.Kind.Banner, Sev = Sev.Note, Title = t, Text = x });
            if (p >= TestPhase.HandsOff)
            {
                var v = session.Read(e => Judge.Evaluate(e)); var d = session.Read(e => e.Device);
                if (d != null) { b.Add(DeviceBlock(d)); b.Add(Head(L.T("Eddig ezt látom", "Seen so far", "Bisher gesehen"))); foreach (var f in v.Findings) b.Add(Card(f)); }
                else if (p == TestPhase.HandsOff) b.Add(new Block { Type = Block.Kind.Plain, Text = L.T("Eddig nem jelentkezett be semmi a gépnél.", "Nothing has registered with the PC so far.", "Bisher hat sich nichts am PC angemeldet.") });
            }
            view.SetBlocks(b, false);
        }

        static Block Head(string t) { return new Block { Type = Block.Kind.Heading, Title = t }; }
        static Block Card(Finding f) { return new Block { Type = Block.Kind.Card, Sev = f.Sev, Title = f.Title, Text = f.Text, Items = f.Items.ToList() }; }
        static Block DeviceBlock(UsbDeviceInfo d) { return new Block { Type = Block.Kind.Card, HasSev = false, Title = d.DisplayName, Text = L.T("Azonosító: ", "ID: ", "Kennung: ") + d.VidPid + (d.Serial.Length > 0 && d.Serial.Length < 40 ? "  ·  " + L.T("sorozatszám: ", "serial number: ", "Seriennummer: ") + d.Serial : "") }; }

        void RenderResult(bool top)
        {
            var b = new List<Block>(); var v = shownVerdict; var e = shownEvidence;
            if (demo) b.Add(new Block { Type = Block.Kind.Card, Sev = Sev.Note, Title = L.T("Ez csak példa, nem valódi eszköz", "This is only an example, not a real device", "Das ist nur ein Beispiel, kein echtes Gerät"), Text = L.T("Ilyen eredményt látnál, ha egy ilyen eszközt vizsgálnál.", "This is the result you would see for such a device.", "So sähe das Ergebnis bei einem solchen Gerät aus.") });
            b.Add(new Block { Type = Block.Kind.Banner, Sev = v.Overall, Title = v.Headline, Text = v.Advice });
            if (e.Device != null) { var db = DeviceBlock(e.Device); if (e.StaticOnly && e.Kind != DeviceKind.Egyeb) db.Text += "  ·  " + L.T("ennek néztem: ", "judged as: ", "beurteilt als: ") + Judge.KindName(e.Kind); b.Add(db); }
            b.Add(Head(L.T("Mit találtam", "What was found", "Was gefunden wurde"))); foreach (var f in v.Findings) b.Add(Card(f));
            b.Add(Head(L.T("Amit ez a vizsgálat nem láthat", "What this test cannot see", "Was diese Prüfung nicht sehen kann")));
            b.Add(new Block { Type = Block.Kind.Card, HasSev = false, Title = L.T("Ezért nincs százszázalékos zöld", "Why there is no 100% green", "Warum es kein hundertprozentiges Grün gibt"), Items = Judge.Limits.ToList() });
            view.SetBlocks(b, top);
        }

        void ShowDemo(bool bad)
        {
            session = null; demo = true; showingDevices = false; shownEvidence = bad ? Demo.BadMouse() : Demo.CleanMouse(); shownVerdict = Judge.Evaluate(shownEvidence); UpdateSteps(); RenderResult(true);
        }

        // ---------------------------------------------------------------- főoldal
        List<UsbDeviceInfo> lastDevices; string lastError;
        void ShowDevices() { shownVerdict = null; shownEvidence = null; demo = false; showingDevices = true; RefreshProtection(); RefreshDeviceList(); }
        bool listQueued;
        void RefreshDeviceListSoon()
        {
            if (listQueued) return; listQueued = true;
            var t = new System.Windows.Forms.Timer { Interval = 900 }; t.Tick += delegate { t.Stop(); t.Dispose(); listQueued = false; if (showingDevices) RefreshDeviceList(); }; t.Start();
        }
        void RefreshDeviceList()
        {
            int ver = ++listVersion;
            RenderDevices(lastDevices, lastError);
            if (!IsHandleCreated) { EventHandler h = null; h = delegate { HandleCreated -= h; if (showingDevices) RefreshDeviceList(); }; HandleCreated += h; return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<UsbDeviceInfo> l = null; string err = null;
                try { l = UsbProbe.ListPresent().Select(UsbProbe.Read).Where(d => d != null).ToList(); } catch (Exception ex) { err = ex.Message; }
                try { BeginInvoke((Action)delegate { if (ver != listVersion) return; lastDevices = l; lastError = err; if (showingDevices) RenderDevices(l, err); }); } catch (InvalidOperationException) { /* közben bezárták az ablakot */ }
            });
        }

        Block ProtectionBlock()
        {
            string t = L.T("Kábelvédelem", "Cable protection", "Kabelschutz") + ": ";
            switch (prot)
            {
                case ProtState.On:
                    return new Block { Type = Block.Kind.Card, Sev = Sev.Ok, Title = t + L.T("bekapcsolva", "on", "eingeschaltet"), Text = L.T("Új billentyűzet csak akkor működik, ha engedélyezed. Ha egy kábel annak adja ki magát, letiltva marad, és szólok.", "A new keyboard works only if you allow it. If a cable pretends to be one, it stays blocked and you get a warning.", "Eine neue Tastatur funktioniert nur, wenn du sie erlaubst. Gibt sich ein Kabel als Tastatur aus, bleibt es gesperrt und du wirst gewarnt."), Action = L.T("Kikapcsolás", "Switch off", "Ausschalten"), OnAction = delegate { Admin("vedelem-ki"); } };
                case ProtState.Broken:
                    return new Block { Type = Block.Kind.Card, Sev = Sev.Warn, Title = t + L.T("megsérült", "damaged", "beschädigt"), Text = L.T("Valami átírta a beállítását, most nem véd. Kapcsold be újra.", "Something changed its settings, it is not protecting now. Switch it on again.", "Etwas hat die Einstellung verändert, der Schutz wirkt gerade nicht. Schalte ihn wieder ein."), Action = L.T("Javítás", "Repair", "Reparieren"), OnAction = delegate { Admin("vedelem-be"); } };
                case ProtState.Foreign:
                    return new Block { Type = Block.Kind.Card, Sev = Sev.Note, Title = t + L.T("nem kapcsolható be", "not available", "nicht verfügbar"), Text = L.T("Ezen a gépen már van eszközökre vonatkozó házirend, valószínűleg a céges rendszergazdától. Kérdezd meg őt.", "This PC already has a device policy, probably set by the company administrator. Ask them.", "Auf diesem PC gibt es bereits eine Geräterichtlinie, vermutlich vom Firmenadministrator. Frag dort nach.") };
                default:
                    return new Block { Type = Block.Kind.Card, Sev = Sev.Note, Title = t + L.T("kikapcsolva", "off", "ausgeschaltet"), Text = L.T("Bekapcsolva a Windows új billentyűzetet csak az engedélyeddel enged működni. Így a kábelbe rejtett chip akkor sem tud gépelni, ha hetek múlva ébred fel.", "When on, Windows lets a new keyboard work only with your permission. So a chip hidden in a cable cannot type, even if it wakes up weeks later.", "Eingeschaltet lässt Windows eine neue Tastatur nur mit deiner Erlaubnis zu. So kann ein im Kabel versteckter Chip auch dann nicht tippen, wenn er erst Wochen später aufwacht."), Action = L.T("Bekapcsolás", "Switch on", "Einschalten"), OnAction = EnableProtection };
            }
        }

        void RenderDevices(List<UsbDeviceInfo> l, string err)
        {
            var b = new List<Block>();
            if (alert != null) b.Add(new Block { Type = Block.Kind.Banner, Sev = Sev.Red, Title = L.T("Figyelem", "Warning", "Achtung"), Text = alert() });
            if (!input.Active) b.Add(new Block { Type = Block.Kind.Card, Sev = Sev.Warn, Title = L.T("A leütések figyelése nem működik", "Watching keystrokes does not work", "Die Beobachtung der Anschläge funktioniert nicht"), Text = input.Error });
            foreach (var k in blocked)
            {
                var kk = k; string n = k.PhysicalId.Length > 0 ? k.PhysicalId : k.Id; var d = l == null ? null : l.FirstOrDefault(q => string.Equals(q.InstanceId, kk.PhysicalId, StringComparison.OrdinalIgnoreCase)); if (d != null) n = d.DisplayName + " (" + d.VidPid + ")";
                b.Add(new Block { Type = Block.Kind.Card, Sev = Sev.Warn, Title = L.T("Letiltott új billentyűzet: ", "Blocked new keyboard: ", "Gesperrte neue Tastatur: ") + n, Text = L.T("Ha kábelt vagy töltőt dugtál be, húzd ki: annak nem kell billentyűzetnek lennie.", "If you plugged in a cable or charger, unplug it: it has no reason to be a keyboard.", "Wenn du ein Kabel oder Ladegerät eingesteckt hast, zieh es ab: Es muss keine Tastatur sein."), Action = L.T("Engedélyezés", "Allow", "Erlauben"), OnAction = delegate { AskFor(kk); } });
            }
            b.Add(ProtectionBlock());
            b.Add(Head(L.T("Most bedugott USB-eszközök", "USB devices plugged in now", "Jetzt eingesteckte USB-Geräte")));
            if (err != null) b.Add(new Block { Type = Block.Kind.Card, Sev = Sev.Warn, Title = L.T("Nem sikerült lekérdezni az eszközöket", "Could not read the devices", "Geräte konnten nicht abgefragt werden"), Text = err });
            else if (l == null) b.Add(new Block { Type = Block.Kind.Plain, Text = L.T("Eszközök beolvasása…", "Reading devices…", "Geräte werden gelesen…") });
            else if (l.Count == 0) b.Add(new Block { Type = Block.Kind.Plain, Text = L.T("Nem látok USB-eszközt.", "No USB device found.", "Kein USB-Gerät gefunden.") });
            else foreach (var d in l.OrderBy(q => q.Functions.Contains(Func.Hub)))
                {
                    var dd = d; string f = string.Join(", ", d.Functions.OrderBy(q => q).Select(FunctionMap.Name).ToArray());
                    b.Add(new Block { Type = Block.Kind.Card, HasSev = false, Title = d.DisplayName, Text = (f.Length > 0 ? f : L.T("Nem jelentett be ismert funkciót", "It announced no known function", "Keine bekannte Funktion gemeldet")) + "  ·  " + d.VidPid, Action = L.T("Gyorsellenőrzés", "Quick check", "Schnellprüfung"), OnAction = delegate { QuickCheck(dd); } });
                }
            b.Add(new Block { Type = Block.Kind.Plain, Text = L.T("A gyorsellenőrzés csak azt nézi meg, minek adja ki magát az eszköz. Hogy mit csinál, azt a bal oldali vizsgálat mutatja meg.", "The quick check only looks at what the device claims to be. The test on the left shows what it does.", "Die Schnellprüfung zeigt nur, als was sich das Gerät ausgibt. Was es tut, zeigt die Prüfung links.") });
            b.Add(new Block { Type = Block.Kind.Card, HasSev = false, Title = L.T("Kíváncsi vagy, milyen egy támadó eszköz?", "Curious what an attack device looks like?", "Neugierig, wie ein Angriffsgerät aussieht?"), Text = L.T("Megmutatom, mit írna ki egy egérnek álcázott, gépelő eszközre.", "See the result for a typing device disguised as a mouse.", "So sähe das Ergebnis bei einem als Maus getarnten, tippenden Gerät aus."), Action = L.T("Példa megnyitása", "Open example", "Beispiel öffnen"), OnAction = delegate { ShowDemo(true); } });
            view.SetBlocks(b, false);
        }

        public static DeviceKind Guess(UsbDeviceInfo d)
        {
            var f = d.Functions;
            if (f.Contains(Func.Mouse)) return DeviceKind.Eger;
            if (f.Contains(Func.Storage)) return DeviceKind.Pendrive;
            if (f.Contains(Func.Camera) || f.Contains(Func.Hub) || f.Contains(Func.Network)) return DeviceKind.Egyeb;
            if (f.Contains(Func.Keyboard)) return DeviceKind.Billentyuzet;
            if (f.Contains(Func.Speaker)) return DeviceKind.Fejhallgato;
            return DeviceKind.Egyeb;
        }
        void QuickCheck(UsbDeviceInfo d)
        {
            showingDevices = false; demo = false; session = null;
            shownEvidence = new Evidence { StaticOnly = true, Finished = true, Device = d, Kind = Guess(d) }; shownVerdict = Judge.Evaluate(shownEvidence); UpdateSteps(); RenderResult(true);
        }

        // ---------------------------------------------------------------- kábelvédelem
        ProtState prot; List<KeyboardNode> blocked = new List<KeyboardNode>(); readonly HashSet<string> asked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> seenOnce = new HashSet<string>(StringComparer.OrdinalIgnoreCase); bool adminBusy, watching, asking;

        void RefreshProtection()
        {
            try { prot = Protection.Get(); autostart.Checked = Autostart.IsOn; } catch (Exception) { prot = ProtState.Off; }
        }

        void EnableProtection()
        {
            if (Ask(L.T("A kábelvédelem bekapcsolása után új billentyűzet csak az engedélyeddel működik.\n\n•  A mostani billentyűzeteid működnek tovább.\n•  Új vonalkódolvasó, vezeték nélküli vevő vagy makrós egér is kérhet engedélyt, mert ezek is billentyűzetként jelentkeznek be.\n•  Ugyanaz a billentyűzet másik USB-portba dugva újnak számíthat. Tarts kéznél egeret.\n•  Ha távoli asztallal (RDP) használod ezt a gépet, előbb próbáld ki, hogy azon át működik-e a gépelés.\n\nBármikor kikapcsolható. A program a Program Files mappába másolja magát, és a Windowszal együtt indul.\n\nBekapcsoljam?",
                "With cable protection on, a new keyboard works only with your permission.\n\n•  Your current keyboards keep working.\n•  A new barcode scanner, wireless receiver or macro mouse may also ask, because they register as keyboards too.\n•  The same keyboard in another USB port may count as new. Keep a mouse at hand.\n•  If you use this PC through Remote Desktop (RDP), first check that typing works through it.\n\nYou can switch it off at any time. The program copies itself to Program Files and starts with Windows.\n\nSwitch it on?",
                "Mit eingeschaltetem Kabelschutz funktioniert eine neue Tastatur nur mit deiner Erlaubnis.\n\n•  Deine jetzigen Tastaturen funktionieren weiter.\n•  Auch ein neuer Barcodescanner, Funkempfänger oder eine Makromaus kann nachfragen, weil sie sich ebenfalls als Tastatur anmelden.\n•  Dieselbe Tastatur an einem anderen USB-Anschluss kann als neu gelten. Halte eine Maus bereit.\n•  Wenn du diesen PC über Remotedesktop (RDP) benutzt, prüfe zuerst, ob das Tippen darüber geht.\n\nJederzeit abschaltbar. Das Programm kopiert sich in den Ordner „Programme“ und startet mit Windows.\n\nEinschalten?")))
                Admin("vedelem-be");
        }

        void Admin(string op)
        {
            if (adminBusy) return; adminBusy = true; UseWaitCursor = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err; int r; try { r = Privileged.Run(op, null, out err); } catch (Exception ex) { r = Privileged.Failed; err = ex.Message; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        adminBusy = false; UseWaitCursor = false; RefreshProtection(); if (showingDevices) RefreshDeviceList();
                        if (r != Privileged.Ok && r != Privileged.Refused) MessageBox.Show(this, L.T("Nem sikerült: ", "It failed: ", "Fehlgeschlagen: ") + err, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        /// <summary>3 másodpercenként megnézi, van-e letiltott új billentyűzet. Kétszer egymás után kell látni, hogy ne kérdezzen telepítés közben.</summary>
        void WatchBlocked()
        {
            if (prot != ProtState.On || watching || adminBusy || asking) return; watching = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<KeyboardNode> l = null; var st = ProtState.On;
                try { l = UsbProbe.BlockedKeyboards(); st = Protection.Get(); } catch (Exception) { /* a következő körben újra */ }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        watching = false; if (l == null) return;
                        if (st != prot) { prot = st; if (st == ProtState.Broken) { alert = () => L.T("A kábelvédelem beállítását valami átírta. Kapcsold be újra.", "Something changed the cable protection settings. Switch it on again.", "Etwas hat die Einstellung des Kabelschutzes verändert. Schalte ihn wieder ein."); Balloon(); } if (showingDevices) RefreshDeviceList(); }
                        var now = new HashSet<string>(l.Select(k => k.Id), StringComparer.OrdinalIgnoreCase); asked.IntersectWith(now);
                        var sure = l.Where(k => seenOnce.Contains(k.Id)).ToList(); seenOnce = now;
                        bool diff = sure.Count != blocked.Count || sure.Any(k => blocked.All(o => o.Id != k.Id)); blocked = sure;
                        if (diff && showingDevices) RefreshDeviceList();
                        var n = sure.FirstOrDefault(k => !asked.Contains(k.Id)); if (n != null) AskFor(n);
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        void AskFor(KeyboardNode k)
        {
            if (asking) return; asking = true; asked.Add(k.Id);
            try { using (var d = new ApproveDialog(k)) { d.ShowDialog(); if (d.Approved) blocked.RemoveAll(q => q.Id == k.Id); } }
            finally { asking = false; if (showingDevices) RefreshDeviceList(); }
        }

        void Balloon() { tray.ShowBalloonTip(10000, L.AppName, alert(), ToolTipIcon.Warning); if (showingDevices) RefreshDeviceList(); }

        /// <summary>Önellenőrzés: ha bekapcsolt védelem mellett mégis életre kel egy sosem engedélyezett új billentyűzet, azt nem hallgatjuk el.</summary>
        void OnKeyboardArrived(HandleInfo h)
        {
            if (prot != ProtState.On || h.WasHereBefore || adminBusy || asking || h.InstanceId.Length == 0) return;
            try
            {
                var first = UsbProbe.FirstInstall(h.InstanceId);
                if (!first.HasValue || first.Value <= Protection.EnabledAt || Protection.WasApproved(h.InstanceId)) return;
            }
            catch (Exception) { return; }
            alert = () => L.T("Egy új billentyűzet átjutott a kábelvédelmen. Ha most nem billentyűzetet dugtál be, húzd ki azonnal.", "A new keyboard got past cable protection. If you did not just plug in a keyboard, unplug it now.", "Eine neue Tastatur ist am Kabelschutz vorbeigekommen. Wenn du gerade keine Tastatur eingesteckt hast, zieh das Gerät sofort ab."); Balloon();
        }

        readonly HashSet<string> handled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void OnKey(HandleInfo h, string text, Injection why)
        {
            bool locked = false; var active = session;
            if (why != null && guard.Checked && (!h.WasHereBefore || Busy) && handled.Add(h.Handle + "|" + h.PhysicalId))
            {
                locked = Native.LockWorkStation();
                if (Program.IsAdmin && h.PhysicalId.Length > 0) { string id = h.PhysicalId; ThreadPool.QueueUserWorkItem(delegate { try { if (UsbProbe.Disable(id) && active != null) active.MarkDisabled(); } catch (Exception) { /* a zárolás ettől még él */ } }); }
                string at = h.ArrivedWall.ToString("HH:mm:ss");
                alert = () => L.T("Egy eszköz magától gépelni kezdett. Húzd ki azt, amit legutóbb bedugtál (" + at + "). Ok: ", "A device started typing by itself. Unplug the one you plugged in last (" + at + "). Reason: ", "Ein Gerät hat von selbst getippt. Zieh das zuletzt eingesteckte ab (" + at + "). Grund: ") + why + "."; Balloon();
            }
            if (session != null) session.OnKey(h, text, why, locked);
        }

        // ---------------------------------------------------------------- egyebek
        void SaveReport()
        {
            using (var d = new SaveFileDialog { Filter = "HTML (*.html)|*.html", FileName = L.T("USB-vizsgalat-", "USB-report-", "USB-Bericht-") + DateTime.Now.ToString("yyyy-MM-dd-HHmm") + ".html" })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { File.WriteAllText(d.FileName, Report.Html(shownEvidence, shownVerdict), new System.Text.UTF8Encoding(true)); Process.Start(d.FileName); }
                    catch (Exception ex) { MessageBox.Show(this, L.T("Nem sikerült menteni: ", "Could not save: ", "Speichern fehlgeschlagen: ") + ex.Message, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
        void RestartAsAdmin()
        {
            if (Busy && !Ask(L.T("Fut a vizsgálat, az újraindítás megszakítja. Folytatod?", "A test is running and will be interrupted. Continue?", "Eine Prüfung läuft und wird abgebrochen. Fortfahren?"))) return;
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/ujraindit") { UseShellExecute = true, Verb = "runas" }); reallyClose = true; Close(); }
            catch (System.ComponentModel.Win32Exception) { /* a felhasználó nemet mondott a kérdésre */ }
        }
    }
}
