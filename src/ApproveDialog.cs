// Új billentyűzet engedélyezése. Számra kell kattintani: egy kábelbe rejtett chip vakon tud egeret mozgatni, de a képernyőt nem látja.
using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace UsbVizsgalo
{
    class ApproveDialog : Form
    {
        readonly string id; readonly int answer; readonly FlatButton deny = new FlatButton(); readonly FlatButton[] keys = new FlatButton[9];
        readonly string name; string text, status = ""; bool working;
        public bool Approved;
        static readonly Random rnd = new Random();

        public ApproveDialog(KeyboardNode k)
        {
            id = k.Id; answer = rnd.Next(1, 10); name = k.PhysicalId.Length > 0 ? k.PhysicalId : k.Id;
            try { if (k.PhysicalId.Length > 0) { var d = UsbProbe.Read(k.PhysicalId); if (d != null) name = d.DisplayName + " (" + d.VidPid + ")"; } } catch (Exception) { /* a név csak tájékoztatás */ }
            Text = L.AppName; Icon = SystemIcons.Shield; BackColor = Theme.Card; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; TopMost = true; ShowInTaskbar = true; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; KeyPreview = true; DoubleBuffered = true;
            text = L.T("Ha kábelt, töltőt, egeret vagy pendrive-ot dugtál be, ne engedélyezd: húzd ki. Egy kábelnek nem kell billentyűzetnek lennie.\n\nHa tényleg új billentyűzetet dugtál be, kattints erre a számra:",
                "If you plugged in a cable, charger, mouse or USB stick, do not allow it: unplug it. A cable has no reason to be a keyboard.\n\nIf you really plugged in a new keyboard, click this number:",
                "Wenn du ein Kabel, Ladegerät, eine Maus oder einen USB-Stick eingesteckt hast, erlaube es nicht: Zieh es ab. Ein Kabel muss keine Tastatur sein.\n\nWenn du wirklich eine neue Tastatur eingesteckt hast, klicke auf diese Zahl:");
            int[] order = Enumerable.Range(1, 9).OrderBy(x => rnd.Next()).ToArray();
            for (int i = 0; i < 9; i++) { int n = order[i]; keys[i] = new FlatButton { Text = n.ToString(), TabStop = false }; keys[i].Click += delegate { Choose(n); }; Controls.Add(keys[i]); }
            deny.Primary = true; deny.Text = L.T("Tiltva marad", "Keep it blocked", "Gesperrt lassen"); deny.Click += delegate { Close(); }; Controls.Add(deny); AcceptButton = deny; CancelButton = deny;
            // A számot egy már működő billentyűzeten is be lehet ütni; az új még le van tiltva, tehát az nem tud válaszolni.
            KeyPress += delegate(object s, KeyPressEventArgs e) { if (e.KeyChar >= '1' && e.KeyChar <= '9') Choose(e.KeyChar - '0'); };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (working) e.Cancel = true; };
            Arrange();
        }

        int textH, titleH, nameH, numH;
        void Arrange()
        {
            int w = Theme.S(460), m = Theme.S(24), y = m;
            using (var g = CreateGraphics()) { titleH = Theme.Measure(g, Title, Theme.Title, w - 2 * m); nameH = Theme.Measure(g, name, Theme.Bold, w - 2 * m); textH = Theme.Measure(g, text, Theme.Base, w - 2 * m); numH = Theme.Measure(g, "8", Theme.Big, w); }
            y += titleH + Theme.S(6) + nameH + Theme.S(12) + textH + Theme.S(6) + numH + Theme.S(12);
            int b = Theme.S(52), gap = Theme.S(8), x0 = (w - 3 * b - 2 * gap) / 2;
            for (int i = 0; i < 9; i++) keys[i].SetBounds(x0 + i % 3 * (b + gap), y + i / 3 * (b + gap), b, b);
            y += 3 * (b + gap) + Theme.S(12); deny.SetBounds(m, y, w - 2 * m, Theme.S(44)); y += Theme.S(44) + m;
            ClientSize = new Size(w, y);
        }
        string Title { get { return L.T("Új billentyűzet kér engedélyt", "A new keyboard asks for permission", "Eine neue Tastatur bittet um Erlaubnis"); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int m = Theme.S(24), w = ClientSize.Width - 2 * m, y = m;
            Theme.Draw(g, Title, Theme.Title, new Rectangle(m, y, w, titleH), Theme.Text); y += titleH + Theme.S(6);
            Theme.Draw(g, name, Theme.Bold, new Rectangle(m, y, w, nameH), Theme.Warn); y += nameH + Theme.S(12);
            Theme.Draw(g, status.Length > 0 ? status : text, Theme.Base, new Rectangle(m, y, w, textH + Theme.S(200)), Theme.Text);
            if (status.Length == 0) TextRenderer.DrawText(g, answer.ToString(), Theme.Big, new Rectangle(0, y + textH + Theme.S(6), ClientSize.Width, numH), Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }

        void Choose(int n)
        {
            if (working) return;
            if (n != answer) { Close(); return; }                            // rossz szám: marad a tiltás, a főablakból újra kérhető
            working = true; foreach (var k in keys) k.Visible = false; deny.Enabled = false;
            status = L.T("Engedélyezem…\n\nHa 15 másodperc múlva sem működik, húzd ki, és dugd vissza ugyanabba a portba.", "Allowing it…\n\nIf it does not work after 15 seconds, unplug it and plug it back into the same port.", "Wird erlaubt…\n\nWenn sie nach 15 Sekunden nicht geht, zieh sie ab und stecke sie wieder in denselben Anschluss.");
            Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err; int r = Privileged.Run("engedelyez", id, out err);
                BeginInvoke((Action)delegate
                {
                    working = false; Approved = r == Privileged.Ok;
                    if (r == Privileged.Ok || r == Privileged.Refused) { Close(); return; }
                    TopMost = false;
                    MessageBox.Show(this, r == Privileged.NeedsReplug ? L.T("A Windows még nem engedte be. Húzd ki a billentyűzetet, dugd vissza, és engedélyezd újra. Ha így sem megy, kapcsold ki a kábelvédelmet, dugd be, majd kapcsold vissza.", "Windows has not let it in yet. Unplug the keyboard, plug it back in and allow it again. If that fails, switch off cable protection, plug it in, then switch protection back on.", "Windows hat sie noch nicht zugelassen. Zieh die Tastatur ab, stecke sie wieder ein und erlaube sie erneut. Klappt das nicht, schalte den Kabelschutz aus, stecke sie ein und schalte ihn wieder ein.") : err, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Close();
                });
            });
        }
    }
}
