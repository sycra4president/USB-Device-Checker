// Színek, betűk, méretezés és a rajzolt vezérlők.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace UsbVizsgalo
{
    static class Theme
    {
        public static float Scale = 1f;
        public static int S(int v) { return (int)Math.Round(v * Scale); }

        public static readonly Color Bg = Color.FromArgb(241, 244, 248), Card = Color.White, Line = Color.FromArgb(217, 224, 232), Text = Color.FromArgb(22, 32, 44), Muted = Color.FromArgb(84, 97, 112),
            Accent = Color.FromArgb(13, 92, 176), AccentDark = Color.FromArgb(9, 71, 138), Navy = Color.FromArgb(17, 34, 54),
            Ok = Color.FromArgb(22, 128, 72), Note = Color.FromArgb(56, 104, 158), Warn = Color.FromArgb(168, 98, 0), Red = Color.FromArgb(190, 34, 34);

        public static Font Base, Bold, Title, Head, Small, Big;
        public static void Init()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
            string f = "Segoe UI";
            Base = new Font(f, 10f); Bold = new Font(f, 10f, FontStyle.Bold); Head = new Font(f, 11.5f, FontStyle.Bold); Title = new Font(f, 15f, FontStyle.Bold); Big = new Font(f, 18f, FontStyle.Bold); Small = new Font(f, 9f);
        }
        public static Color Of(Sev s) { return s == Sev.Red ? Red : s == Sev.Warn ? Warn : s == Sev.Note ? Note : Ok; }
        public static Color Soft(Sev s) { return s == Sev.Red ? Color.FromArgb(253, 236, 235) : s == Sev.Warn ? Color.FromArgb(255, 244, 224) : s == Sev.Note ? Color.FromArgb(233, 241, 250) : Color.FromArgb(229, 245, 236); }
        public static string Word(Sev s) { return s == Sev.Red ? L.T("Gyanús", "Suspicious", "Verdächtig") : s == Sev.Warn ? L.T("Nézz utána", "Look into it", "Nachprüfen") : s == Sev.Note ? L.T("Megjegyzés", "Note", "Hinweis") : L.T("Rendben", "OK", "In Ordnung"); }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath(); int d = Math.Max(1, rad * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        public static void FillRound(Graphics g, Rectangle r, int rad, Color fill, Color? border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(r, rad)) { using (var b = new SolidBrush(fill)) g.FillPath(b, p); if (border.HasValue) using (var pen = new Pen(border.Value)) g.DrawPath(pen, p); }
        }
        public const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        public static int Measure(Graphics g, string t, Font f, int w) { return TextRenderer.MeasureText(g, t, f, new Size(Math.Max(20, w), int.MaxValue), Wrap).Height; }
        public static void Draw(Graphics g, string t, Font f, Rectangle r, Color c) { TextRenderer.DrawText(g, t, f, r, c, Wrap); }

        /// <summary>Állapotjel: a színen kívül az alakja is mást mond.</summary>
        public static void Mark(Graphics g, Sev s, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Of(s)))
            {
                if (s == Sev.Warn) g.FillPolygon(b, new[] { new PointF(r.X + r.Width / 2f, r.Y), new PointF(r.Right, r.Bottom - 1), new PointF(r.X, r.Bottom - 1) });
                else g.FillEllipse(b, r);
            }
            float u = r.Width / 20f;
            using (var p = new Pen(Color.White, Math.Max(1.6f, 2.2f * u)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float x = r.X, y = r.Y;
                if (s == Sev.Ok) g.DrawLines(p, new[] { new PointF(x + 5.6f * u, y + 10.4f * u), new PointF(x + 8.8f * u, y + 13.6f * u), new PointF(x + 14.6f * u, y + 6.8f * u) });
                else if (s == Sev.Red) { g.DrawLine(p, x + 6.6f * u, y + 6.6f * u, x + 13.4f * u, y + 13.4f * u); g.DrawLine(p, x + 13.4f * u, y + 6.6f * u, x + 6.6f * u, y + 13.4f * u); }
                else if (s == Sev.Warn) { g.DrawLine(p, x + 10 * u, y + 7.4f * u, x + 10 * u, y + 12.2f * u); g.DrawLine(p, x + 10 * u, y + 15.8f * u, x + 10 * u, y + 15.9f * u); }
                else { g.DrawLine(p, x + 10 * u, y + 9.4f * u, x + 10 * u, y + 14.4f * u); g.DrawLine(p, x + 10 * u, y + 5.6f * u, x + 10 * u, y + 5.7f * u); }
            }
        }
    }

    class FlatButton : Button
    {
        public bool Primary; bool hover, press;
        public FlatButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Font = Theme.Bold; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { press = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { press = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent == null ? Theme.Bg : Parent.BackColor);
            Color fill = !Enabled ? Color.FromArgb(226, 231, 237) : Primary ? (press || hover ? Theme.AccentDark : Theme.Accent) : (press || hover ? Color.FromArgb(234, 240, 247) : Theme.Card);
            Color txt = !Enabled ? Color.FromArgb(120, 131, 143) : Primary ? Color.White : Theme.Accent;
            Theme.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(7), fill, Primary || !Enabled ? (Color?)null : Theme.Line);
            if (Focused && ShowFocusCues) using (var p = Theme.Round(new Rectangle(Theme.S(3), Theme.S(3), Width - Theme.S(7), Height - Theme.S(7)), Theme.S(5))) using (var pen = new Pen(Primary ? Color.White : Theme.Accent)) g.DrawPath(pen, p);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(6), 0, Width - Theme.S(12), Height), txt, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>A három lépés, mindig látszik, hol tartunk és mi a dolgod.</summary>
    class StepsView : Control
    {
        public int Current = -1; public double Progress; public bool AllDone;
        public string[] Titles = new string[0], Texts = new string[0];
        public StepsView() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); }
        public int Needed(int width)
        {
            using (var g = CreateGraphics()) { int y = 0; for (int i = 0; i < Titles.Length; i++) y += RowHeight(g, i, width); return y; }
        }
        int RowHeight(Graphics g, int i, int width) { int tw = width - Theme.S(38); return Theme.Measure(g, Titles[i], Theme.Bold, tw) + Theme.S(2) + Theme.Measure(g, Texts[i], Theme.Small, tw) + Theme.S(14) + Theme.S(10); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); int y = 0, d = Theme.S(24);
            for (int i = 0; i < Titles.Length; i++)
            {
                bool done = AllDone || i < Current, cur = i == Current && !AllDone; int tw = Width - Theme.S(38);
                var c = new Rectangle(0, y, d, d);
                if (done) Theme.Mark(g, Sev.Ok, c);
                else
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var b = new SolidBrush(cur ? Theme.Accent : Theme.Card)) g.FillEllipse(b, c);
                    using (var p = new Pen(cur ? Theme.Accent : Color.FromArgb(160, 172, 186), Theme.Scale * 1.4f)) g.DrawEllipse(p, c);
                    TextRenderer.DrawText(g, (i + 1).ToString(), Theme.Bold, c, cur ? Color.White : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                int x = Theme.S(36), h1 = Theme.Measure(g, Titles[i], Theme.Bold, tw), h2 = Theme.Measure(g, Texts[i], Theme.Small, tw);
                Theme.Draw(g, Titles[i], Theme.Bold, new Rectangle(x, y + Theme.S(2), tw, h1), cur ? Theme.Accent : Theme.Text);
                Theme.Draw(g, Texts[i], Theme.Small, new Rectangle(x, y + Theme.S(4) + h1, tw, h2), Theme.Muted);
                if (cur && Progress > 0)
                {
                    var bar = new Rectangle(x, y + Theme.S(8) + h1 + h2, tw, Theme.S(6));
                    Theme.FillRound(g, bar, Theme.S(3), Theme.Line, null);
                    int w = (int)(tw * Math.Min(1, Progress)); if (w > Theme.S(6)) Theme.FillRound(g, new Rectangle(bar.X, bar.Y, w, bar.Height), Theme.S(3), Theme.Accent, null);
                }
                y += RowHeight(g, i, Width);
            }
        }
    }

    class Block
    {
        public enum Kind { Banner, Heading, Card, Plain }
        public Kind Type; public Sev Sev; public bool HasSev = true; public string Title = "", Text = "", Action = ""; public List<string> Items = new List<string>(); public Action OnAction;
        public Rectangle Bounds, ActionBounds;
    }

    /// <summary>Görgethető lista kártyákból. A magasság a tényleges szöveghez igazodik, semmi nincs levágva.</summary>
    class ResultView : Panel
    {
        List<Block> blocks = new List<Block>(); string signature = ""; Block hot;
        public ResultView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AutoScroll = true; TabStop = true; BackColor = Theme.Bg;
        }
        public void SetBlocks(List<Block> b, bool top)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var x in b) sb.Append(x.Type).Append(x.Sev).Append(x.Title).Append('\n').Append(x.Text).Append('\n').Append(string.Join("\n", x.Items.ToArray())).Append(x.Action).Append('\f');
            string s = sb.ToString(); if (s == signature && !top) return;
            signature = s; blocks = b; hot = null; DoLayoutBlocks(); if (top) AutoScrollPosition = new Point(0, 0); Invalidate();
        }
        protected override void OnMouseEnter(EventArgs e) { if (Form.ActiveForm != null && !(Form.ActiveForm.ActiveControl is ComboBox)) Focus(); base.OnMouseEnter(e); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); DoLayoutBlocks(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.PageDown || k == Keys.PageUp || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = e.KeyCode == Keys.Down ? Theme.S(48) : e.KeyCode == Keys.Up ? -Theme.S(48) : e.KeyCode == Keys.PageDown ? Height - Theme.S(40) : e.KeyCode == Keys.PageUp ? Theme.S(40) - Height : 0;
            if (d != 0) { AutoScrollPosition = new Point(0, Math.Max(0, -AutoScrollPosition.Y + d)); Invalidate(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        int Pad { get { return Theme.S(14); } }
        bool busy;
        void DoLayoutBlocks()
        {
            if (busy || !IsHandleCreated) return; busy = true;
            using (var g = CreateGraphics())
            {
                int w = Math.Max(Theme.S(200), Width - SystemInformation.VerticalScrollBarWidth - Theme.S(6)), y = 0;
                foreach (var b in blocks) { int h = PaintBlock(g, b, new Point(0, y), w, false); b.Bounds = new Rectangle(0, y, w, h); y += h + (b.Type == Block.Kind.Heading ? Theme.S(6) : Theme.S(10)); }
                AutoScrollMinSize = new Size(0, y + Theme.S(6));
            }
            busy = false;
        }

        int PaintBlock(Graphics g, Block b, Point at, int w, bool draw)
        {
            int p = Pad, x = at.X, y = at.Y, h;
            if (b.Type == Block.Kind.Heading) { h = Theme.Measure(g, b.Title, Theme.Head, w); if (draw) Theme.Draw(g, b.Title, Theme.Head, new Rectangle(x, y + Theme.S(6), w, h), Theme.Text); return h + Theme.S(8); }
            if (b.Type == Block.Kind.Plain) { h = Theme.Measure(g, b.Text, Theme.Small, w - Theme.S(4)); if (draw) Theme.Draw(g, b.Text, Theme.Small, new Rectangle(x, y, w - Theme.S(4), h), Theme.Muted); return h; }
            bool ban = b.Type == Block.Kind.Banner; int mark = ban ? Theme.S(40) : Theme.S(20), gap = ban ? Theme.S(16) : Theme.S(12);
            int tx = x + p + (b.HasSev ? mark + gap : 0), actW = 0;
            if (b.Action.Length > 0) actW = TextRenderer.MeasureText(g, b.Action, Theme.Bold).Width + Theme.S(24);
            int tw = w - (tx - x) - p - (actW > 0 ? actW + Theme.S(10) : 0);
            Font tf = ban ? Theme.Big : Theme.Bold;
            int pt = ban ? Theme.S(18) : Theme.S(12);
            int h1 = Theme.Measure(g, b.Title, tf, tw), h2 = b.Text.Length > 0 ? Theme.Measure(g, b.Text, Theme.Base, tw) + Theme.S(3) : 0, hi = 0;
            var hs = new List<int>(); foreach (string s in b.Items) { int q = Theme.Measure(g, s, Theme.Small, tw - Theme.S(14)); hs.Add(q); hi += q + Theme.S(4); }
            if (hi > 0) hi += Theme.S(6);
            h = Math.Max(pt * 2 + h1 + h2 + hi, pt * 2 + (b.HasSev ? mark : 0));
            if (!draw) return h;
            var r = new Rectangle(x, y, w - 1, h - 1);
            Theme.FillRound(g, r, Theme.S(9), ban ? Theme.Soft(b.Sev) : Theme.Card, ban ? Theme.Of(b.Sev) : Theme.Line);
            if (b.HasSev) Theme.Mark(g, b.Sev, new Rectangle(x + p, y + pt + (ban ? 0 : Theme.S(0)), mark, mark));
            int cy = y + pt; if (ban && pt * 2 + h1 + h2 + hi < h) cy = y + (h - h1 - h2 - hi) / 2;
            Theme.Draw(g, b.Title, tf, new Rectangle(tx, cy, tw, h1), ban ? Theme.Of(b.Sev) : Theme.Text); cy += h1;
            if (h2 > 0) { Theme.Draw(g, b.Text, Theme.Base, new Rectangle(tx, cy + Theme.S(3), tw, h2), ban ? Theme.Text : Theme.Muted); cy += h2; }
            if (hi > 0) cy += Theme.S(6);
            for (int i = 0; i < b.Items.Count; i++)
            {
                int lh = Theme.Small.Height; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var br = new SolidBrush(Theme.Muted)) g.FillEllipse(br, tx + Theme.S(2), cy + lh / 2f - Theme.S(2), Theme.S(4), Theme.S(4));
                Theme.Draw(g, b.Items[i], Theme.Small, new Rectangle(tx + Theme.S(14), cy, tw - Theme.S(14), hs[i]), Theme.Text); cy += hs[i] + Theme.S(4);
            }
            if (actW > 0)
            {
                var a = new Rectangle(x + w - p - actW, y + (h - Theme.S(32)) / 2, actW, Theme.S(32)); b.ActionBounds = new Rectangle(a.X, a.Y - AutoScrollPosition.Y, a.Width, a.Height);
                Theme.FillRound(g, a, Theme.S(6), b == hot ? Color.FromArgb(226, 236, 248) : Color.FromArgb(240, 245, 251), Theme.Line);
                TextRenderer.DrawText(g, b.Action, Theme.Bold, a, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            return h;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor);
            foreach (var b in blocks) { var r = b.Bounds; r.Y += AutoScrollPosition.Y; if (r.Bottom < 0 || r.Y > Height) continue; PaintBlock(g, b, r.Location, r.Width, true); }
        }
        Block Hit(Point p) { p.Y -= AutoScrollPosition.Y; foreach (var b in blocks) if (b.OnAction != null && b.ActionBounds.Contains(p)) return b; return null; }
        protected override void OnMouseMove(MouseEventArgs e) { var n = Hit(e.Location); if (n != hot) { hot = n; Cursor = n == null ? Cursors.Default : Cursors.Hand; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseClick(MouseEventArgs e) { var b = Hit(e.Location); if (b != null) b.OnAction(); base.OnMouseClick(e); }
        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
    }
}
