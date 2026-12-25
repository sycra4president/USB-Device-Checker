// Menthető jelentés (egyetlen HTML-fájl). Az eszköztől kapott szöveget kódolva írjuk ki.
using System;
using System.Linq;
using System.Net;
using System.Text;

namespace UsbVizsgalo
{
    static class Report
    {
        static string H(string s) { return WebUtility.HtmlEncode(s ?? ""); }
        static string Hex(System.Drawing.Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        public static string Html(Evidence e, Verdict v)
        {
            var b = new StringBuilder();
            b.Append("<!DOCTYPE html><html lang=\"").Append(L.Code).Append("\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>").Append(L.AppName).Append("</title><style>body{font:15px/1.5 'Segoe UI',Arial,sans-serif;color:#16202c;background:#f1f4f8;margin:0;padding:24px}main{max-width:860px;margin:auto}.k{background:#fff;border:1px solid #d9e0e8;border-radius:9px;padding:14px 18px;margin:10px 0}h1{font-size:25px;margin:0}h2{font-size:17px;margin:26px 0 6px}h3{font-size:15px;margin:0}p{margin:4px 0;color:#546170}ul{margin:6px 0 0;padding-left:20px}li,td,th{overflow-wrap:anywhere;font-size:13.5px}table{border-collapse:collapse;width:100%}td,th{text-align:left;border-bottom:1px solid #e4e9ef;padding:5px 8px 5px 0;vertical-align:top}.s{font-weight:600}</style></head><body><main>");
            b.Append("<div class=\"k\" style=\"background:").Append(Hex(Theme.Soft(v.Overall))).Append(";border-color:").Append(Hex(Theme.Of(v.Overall))).Append("\"><h1 style=\"color:").Append(Hex(Theme.Of(v.Overall))).Append("\">").Append(H(v.Headline)).Append("</h1><p>").Append(H(v.Advice)).Append("</p></div>");
            b.Append("<p>").Append(L.T("Készült: ", "Created: ", "Erstellt: ")).Append(DateTime.Now.ToString("yyyy.MM.dd. HH:mm")).Append(L.T(" · gép: ", " · PC: ", " · PC: ")).Append(H(Environment.MachineName)).Append(" · " + L.AppName + " ").Append(Program.Version).Append(e.StaticOnly ? " · " + L.T("gyorsellenőrzés", "quick check", "Schnellprüfung") : " · " + L.T("érintetlen figyelés: ", "hands-off watch: ", "unberührt beobachtet: ") + (int)e.HandsOffSeconds + " s, " + L.T("használat: ", "use: ", "Benutzung: ") + (int)e.UseSeconds + " s").Append("</p>");
            foreach (var f in v.Findings)
            {
                b.Append("<div class=\"k\"><h3><span class=\"s\" style=\"color:").Append(Hex(Theme.Of(f.Sev))).Append("\">").Append(Theme.Word(f.Sev)).Append(":</span> ").Append(H(f.Title)).Append("</h3><p>").Append(H(f.Text)).Append("</p>");
                if (f.Items.Count > 0) b.Append("<ul>").Append(string.Concat(f.Items.Select(i => "<li>" + H(i) + "</li>").ToArray())).Append("</ul>");
                b.Append("</div>");
            }
            if (e.Device != null)
            {
                var d = e.Device;
                b.Append("<h2>").Append(L.T("Az eszköz adatai", "Device details", "Gerätedaten")).Append("</h2><div class=\"k\"><table>");
                Row(b, L.T("Név", "Name", "Name"), d.DisplayName); Row(b, L.T("Azonosító (gyártó:termék)", "ID (vendor:product)", "Kennung (Hersteller:Produkt)"), d.VidPid); Row(b, L.T("Sorozatszám", "Serial number", "Seriennummer"), d.Serial); Row(b, L.T("Windows-azonosító", "Windows ID", "Windows-Kennung"), d.InstanceId);
                Row(b, L.T("Első csatlakoztatás", "First connected", "Erstmals angeschlossen"), d.FirstInstall.HasValue ? d.FirstInstall.Value.ToString("yyyy.MM.dd. HH:mm") : "");
                foreach (var i in d.Interfaces) Row(b, L.T("Bejelentett felület ", "Announced interface ", "Gemeldete Schnittstelle ") + i.Number + (i.Alt > 0 ? "/" + i.Alt : ""), L.T("osztály ", "class ", "Klasse ") + i.Cls.ToString("X2") + L.T(", alosztály ", ", subclass ", ", Unterklasse ") + i.Sub.ToString("X2") + L.T(", protokoll ", ", protocol ", ", Protokoll ") + i.Proto.ToString("X2") + (d.NumConfigs > 1 ? L.T(", üzemmód ", ", mode ", ", Betriebsart ") + i.Config : ""));
                b.Append("</table></div><h2>").Append(L.T("Amit a Windows létrehozott hozzá", "What Windows created for it", "Was Windows dafür angelegt hat")).Append("</h2><div class=\"k\"><table><tr><th>").Append(L.T("Elem", "Item", "Element")).Append("</th><th>").Append(L.T("Osztály", "Class", "Klasse")).Append("</th><th>").Append(L.T("Driver", "Driver", "Treiber")).Append("</th></tr>");
                foreach (var n in d.Nodes) b.Append("<tr><td>").Append(H(n.Desc)).Append("<br>").Append(H(n.Id)).Append("</td><td>").Append(H(n.Cls)).Append("</td><td>").Append(H((n.Provider + " " + n.Inf).Trim())).Append("</td></tr>");
                b.Append("</table></div>");
            }
            if (e.Processes.Count > 0)
            {
                b.Append("<h2>").Append(L.T("A csatlakoztatás után indult programok", "Programs started after plugging in", "Nach dem Einstecken gestartete Programme")).Append("</h2><div class=\"k\"><ul>");
                foreach (var p in e.Processes) b.Append("<li>").Append(p.When.Year > 2000 ? p.When.ToString("HH:mm:ss") + "  " : "").Append(H(Judge.Describe(p))).Append("</li>");
                b.Append("</ul></div>");
            }
            b.Append("<h2>").Append(L.T("Amit ez a vizsgálat nem láthat", "What this test cannot see", "Was diese Prüfung nicht sehen kann")).Append("</h2><div class=\"k\"><ul>").Append(string.Concat(Judge.Limits.Select(l => "<li>" + H(l) + "</li>").ToArray())).Append("</ul></div><p>").Append(H(L.MadeBy)).Append(" · ").Append(H(L.Free)).Append("</p></main></body></html>");
            return b.ToString();
        }
        static void Row(StringBuilder b, string k, string v) { if (!string.IsNullOrEmpty(v)) b.Append("<tr><th>").Append(H(k)).Append("</th><td>").Append(H(v)).Append("</td></tr>"); }
    }
}
