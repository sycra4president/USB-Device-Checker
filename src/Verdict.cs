// Az ítélet: a megfigyelésekből érthető megállapítások. Nem nyúl a rendszerhez, ezért külön tesztelhető.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UsbVizsgalo
{
    public static class Judge
    {
        public const int MinHandsOff = 20;   // ennyi másodperc érintetlen figyelés kell a zöldhöz

        public static string KindName(DeviceKind k)
        {
            switch (k)
            {
                case DeviceKind.Eger: return L.T("Egér", "Mouse", "Maus");
                case DeviceKind.Billentyuzet: return L.T("Billentyűzet", "Keyboard", "Tastatur");
                case DeviceKind.Kabel: return L.T("Kábel, töltő", "Cable, charger", "Kabel, Ladegerät");
                case DeviceKind.Pendrive: return L.T("Pendrive, külső meghajtó", "USB stick, external drive", "USB-Stick, externes Laufwerk");
                case DeviceKind.Fejhallgato: return L.T("Fejhallgató, hangszóró", "Headphones, speaker", "Kopfhörer, Lautsprecher");
                case DeviceKind.CsakTap: return L.T("Lámpa, ventilátor, csak áramot kér", "Lamp, fan, only needs power", "Lampe, Ventilator, braucht nur Strom");
                default: return L.T("Egyéb, nem tudom", "Other, not sure", "Anderes, weiß nicht");
            }
        }

        static string One(DeviceKind k)
        {
            switch (k)
            {
                case DeviceKind.Eger: return L.T("egy egér", "a mouse", "eine Maus");
                case DeviceKind.Billentyuzet: return L.T("egy billentyűzet", "a keyboard", "eine Tastatur");
                case DeviceKind.Kabel: return L.T("egy kábel", "a cable", "ein Kabel");
                case DeviceKind.Pendrive: return L.T("egy pendrive", "a USB stick", "ein USB-Stick");
                case DeviceKind.Fejhallgato: return L.T("egy fejhallgató", "a headset", "ein Kopfhörer");
                case DeviceKind.CsakTap: return L.T("egy csak áramot kérő eszköz", "a power-only device", "ein Gerät, das nur Strom braucht,");
                default: return L.T("egy ilyen eszköz", "such a device", "ein solches Gerät");
            }
        }

        public static string CatName(Cat c)
        {
            switch (c)
            {
                case Cat.Autorun: return L.T("Automatikus indítás", "Autostart", "Autostart");
                case Cat.Service: return L.T("Szolgáltatás", "Service", "Dienst");
                case Cat.Task: return L.T("Ütemezett feladat", "Scheduled task", "Geplante Aufgabe");
                case Cat.Program: return L.T("Telepített program", "Installed program", "Installiertes Programm");
                case Cat.StoreApp: return L.T("Áruházi alkalmazás", "Store app", "Store-App");
                case Cat.Driver: return L.T("Driver", "Driver", "Treiber");
                case Cat.Adapter: return L.T("Hálózati kártya", "Network adapter", "Netzwerkkarte");
                case Cat.Dns: return L.T("Névfeloldás (DNS)", "Name resolution (DNS)", "Namensauflösung (DNS)");
                case Cat.Proxy: return "Proxy";
                case Cat.Hosts: return L.T("Hosts-fájl", "Hosts file", "Hosts-Datei");
                case Cat.RootCert: return L.T("Megbízható tanúsítvány", "Trusted certificate", "Vertrauenswürdiges Zertifikat");
                default: return L.T("Meghajtó", "Drive", "Laufwerk");
            }
        }

        /// <summary>Mennyire illik az adott funkció ahhoz, aminek az eszközt megvették.</summary>
        public static Sev Fit(DeviceKind k, Func f)
        {
            if (f == Func.Billboard) return Sev.Note;                    // képkimenetes USB-C kábel, dokkoló: ártalmatlan jelzés
            if (k == DeviceKind.Egyeb) return Sev.Note;
            bool odd = f == Func.VendorHid || f == Func.OtherHid || f == Func.Hub || f == Func.Dfu || f == Func.VendorSpecific || f == Func.Printer || f == Func.SmartCard || f == Func.Phone;
            if (k == DeviceKind.CsakTap) return odd ? Sev.Warn : Sev.Red;
            if (k == DeviceKind.Kabel) return odd || f == Func.Serial ? Sev.Warn : Sev.Red;
            if (k == DeviceKind.Pendrive) return f == Func.Storage ? Sev.Ok : odd || f == Func.CdRom ? Sev.Warn : Sev.Red;
            switch (f)
            {
                case Func.Storage: case Func.CdRom: case Func.Network: return Sev.Red;
                case Func.Consumer: case Func.SystemControl: return Sev.Ok;
                case Func.VendorHid: case Func.OtherHid: case Func.Dfu: case Func.VendorSpecific: return Sev.Note;
                case Func.Serial: case Func.Printer: case Func.SmartCard: case Func.Phone: return Sev.Warn;
                case Func.Mouse: return k == DeviceKind.Eger ? Sev.Ok : k == DeviceKind.Billentyuzet ? Sev.Note : Sev.Warn;
                case Func.Keyboard: return k == DeviceKind.Billentyuzet ? Sev.Ok : k == DeviceKind.Eger ? Sev.Note : Sev.Warn;
                case Func.Microphone: return k == DeviceKind.Fejhallgato ? Sev.Ok : Sev.Red;
                case Func.Speaker: return k == DeviceKind.Fejhallgato ? Sev.Ok : Sev.Warn;
                case Func.Camera: return k == DeviceKind.Fejhallgato ? Sev.Warn : Sev.Red;
                case Func.Bluetooth: return k == DeviceKind.Fejhallgato ? Sev.Note : Sev.Warn;
                case Func.Hub: return k == DeviceKind.Eger ? Sev.Red : k == DeviceKind.Billentyuzet ? Sev.Note : Sev.Warn;
            }
            return Sev.Note;
        }

        static string Why(DeviceKind k, Func f)
        {
            switch (f)
            {
                case Func.Keyboard:
                    return k == DeviceKind.Eger
                        ? L.T("Sok vezeték nélküli vevő és makrós egér ezt teszi, önmagában nem baj. Viszont ezen a csatornán tudna egy átalakított eszköz parancsokat begépelni, ezért figyeljük a leütéseit.",
                              "Many wireless receivers and macro mice do this, it is not a problem by itself. But a tampered device could type commands through this channel, so its keystrokes are watched.",
                              "Viele Funkempfänger und Makromäuse machen das, für sich genommen kein Problem. Über diesen Kanal könnte ein manipuliertes Gerät aber Befehle tippen, deshalb werden seine Anschläge beobachtet.")
                        : L.T("Ezen a csatornán parancsokat tudna begépelni a nevedben.", "Through this channel it could type commands in your name.", "Über diesen Kanal könnte es in deinem Namen Befehle tippen.");
                case Func.Storage: return L.T("Fájlokat tartalmazhat. Ne nyiss meg róla semmit.", "It may contain files. Do not open anything on it.", "Kann Dateien enthalten. Öffne nichts davon.");
                case Func.CdRom: return L.T("Telepítőt kínálhat fel. Ne indítsd el.", "It may offer an installer. Do not run it.", "Bietet eventuell ein Installationsprogramm an. Nicht starten.");
                case Func.Network: return L.T("Hálózati kártyaként magához terelheti a géped forgalmát.", "As a network adapter it could redirect your traffic to itself.", "Als Netzwerkkarte könnte es deinen Datenverkehr zu sich umleiten.");
                case Func.Serial: return k == DeviceKind.Kabel
                        ? L.T("Diagnosztikai, programozó és soros kábelnél ez természetes. Töltőkábelnél nem.", "Normal for diagnostic, programming and serial cables. Not for a charging cable.", "Bei Diagnose-, Programmier- und seriellen Kabeln normal. Bei einem Ladekabel nicht.")
                        : L.T("Ezt főleg programozható lapkák használják.", "Mostly used by programmable chips.", "Wird vor allem von programmierbaren Chips verwendet.");
                case Func.Microphone: return L.T("Hangot tud rögzíteni. Csak akkor rendben, ha hangvezérlésű eszközt vettél.", "It can record sound. Only fine if you bought a voice-controlled device.", "Kann Ton aufnehmen. Nur in Ordnung, wenn du ein Gerät mit Sprachsteuerung gekauft hast.");
                case Func.Camera: return L.T("Képet tud rögzíteni.", "It can record pictures.", "Kann Bilder aufnehmen.");
                case Func.VendorHid: return L.T("Ezen a gyártó programja állítja a DPI-t, a fényeket vagy a makrókat. Gyakori és önmagában ártalmatlan.", "The vendor's software uses it to set DPI, lights or macros. Common and harmless by itself.", "Darüber stellt die Herstellersoftware DPI, Beleuchtung oder Makros ein. Üblich und für sich genommen harmlos.");
                case Func.VendorSpecific: return L.T("Az eszköz nem mondja meg, mire való. Driver nélkül nem csinál semmit.", "The device does not say what it is for. It does nothing without a driver.", "Das Gerät sagt nicht, wofür das ist. Ohne Treiber tut es nichts.");
                case Func.Hub: return L.T("Több eszköz lehet egy házban.", "There may be several devices in one housing.", "Es können mehrere Geräte in einem Gehäuse stecken.");
                case Func.Bluetooth: return L.T("Vezeték nélküli adapter is van benne.", "It also contains a wireless adapter.", "Enthält auch einen Funkadapter.");
                case Func.Dfu: return L.T("Az eszköz belső programja frissíthető rajta.", "The device's internal program can be updated through it.", "Darüber lässt sich das interne Programm des Geräts aktualisieren.");
                case Func.Mouse: return L.T("Mozgatni tudja a kurzort.", "It can move the cursor.", "Kann den Mauszeiger bewegen.");
                case Func.Phone: return k == DeviceKind.Kabel
                        ? L.T("Valószínűleg telefon van a végén. Húzd le, és vizsgáld a kábelt üresen.", "There is probably a phone at the other end. Unplug it and test the cable on its own.", "Vermutlich hängt ein Telefon am anderen Ende. Zieh es ab und prüfe das Kabel allein.")
                        : L.T("Fájlátvitelre képes eszközként jelentkezik.", "It presents itself as a device that can transfer files.", "Meldet sich als Gerät, das Dateien übertragen kann.");
                case Func.Billboard: return L.T("A képkimenetes USB-C kábelek és dokkolók így jelzik, mit tudnak.", "This is how USB-C video cables and docks announce what they support.", "So melden USB-C-Videokabel und Docks, was sie können.");
            }
            return "";
        }

        static string Names(IEnumerable<Func> f) { return string.Join(", ", f.OrderBy(q => q).Select(FunctionMap.Name).ToArray()); }
        static void AddFuncs(Finding x, DeviceKind k, IEnumerable<Func> l) { foreach (var f in l) x.Items.Add((FunctionMap.Name(f) + ": " + Why(k, f)).TrimEnd(' ', ':')); }

        public static Verdict Evaluate(Evidence e)
        {
            var v = new Verdict();
            var F = v.Findings;
            bool live = !e.StaticOnly;

            // ---- nem jelentkezett be semmi
            if (e.Device == null)
            {
                if (!e.Finished) return v;
                if (Passive(e.Kind))
                {
                    if (!e.SnapshotOk) F.Add(SnapshotFailed());
                    if (e.HandsOffSeconds < MinHandsOff) F.Add(TooShort());
                    if (e.Kind == DeviceKind.Kabel)
                    {
                        F.Add(new Finding(Sev.Note, L.T("Nem jelentkezett be a gépnél", "It did not register with the PC", "Es hat sich nicht am PC angemeldet"),
                            L.T("Egy rendes kábel is így viselkedik. De egy alvó okoskábel is: az csak akkor válik láthatóvá, amikor a támadó bekapcsolja. Ezt ránézésre és rövid vizsgálattal nem lehet kizárni.",
                                "A normal cable behaves like this. But so does a dormant smart cable: it only becomes visible when the attacker switches it on. A look or a short test cannot rule that out.",
                                "So verhält sich ein normales Kabel. Aber auch ein schlafendes Spionagekabel: Es wird erst sichtbar, wenn der Angreifer es einschaltet. Ein Blick oder ein kurzer Test kann das nicht ausschließen.")));
                        F.Add(new Finding(Sev.Note, L.T("Mit tegyél, ha nem bízol benne", "What to do if you do not trust it", "Was tun, wenn du ihm nicht traust"), "")
                        {
                            Items = {
                                L.T("Tölts vele fali töltőről, ne a gépről.", "Use it with a wall charger, not with the PC.", "Lade damit am Netzteil, nicht am PC."),
                                L.T("Ha muszáj a gépbe dugni, tegyél elé adatblokkolót.", "If you must plug it into the PC, put a data blocker in front of it.", "Wenn es an den PC muss, setze einen Datenblocker davor."),
                                L.T("Kapcsold be a kábelvédelmet a főoldalon. Az akkor is megállítja, ha később ébred fel és gépelni próbál.", "Switch on cable protection on the main page. It stops the cable even if it wakes up later and tries to type.", "Schalte auf der Startseite den Kabelschutz ein. Er stoppt das Kabel auch dann, wenn es später aufwacht und tippen will.") }
                        });
                    }
                    else F.Add(new Finding(Sev.Ok, L.T("Nem jelentkezett be a gépnél", "It did not register with the PC", "Es hat sich nicht am PC angemeldet"),
                        L.T("A Windows nem lát új eszközt, tehát most csak áramot vesz fel.", "Windows sees no new device, so right now it only draws power.", "Windows sieht kein neues Gerät, es zieht im Moment also nur Strom.")));
                    Finish(v, e);
                    if (v.Overall == Sev.Ok) { v.Headline = L.T("Most csak áramot kér", "Right now it only draws power", "Zieht im Moment nur Strom"); v.Advice = L.T("A figyelés alatt nem jött létre adatkapcsolat.", "No data connection was made while watching.", "Während der Beobachtung entstand keine Datenverbindung."); }
                    else if (v.Overall == Sev.Note) { v.Headline = L.T("Nem csinált semmit, de ez nem bizonyíték", "It did nothing, but that is no proof", "Es tat nichts, aber das ist kein Beweis"); v.Advice = L.T("Az alvó okoskábel is pont ilyen. Olvasd el a lenti tanácsokat.", "A dormant smart cable looks exactly like this. Read the advice below.", "Ein schlafendes Spionagekabel sieht genauso aus. Lies die Hinweise unten."); }
                    return v;
                }
                F.Add(new Finding(Sev.Warn, L.T("Nem látok új eszközt", "No new device found", "Kein neues Gerät gefunden"), L.T("A figyelés alatt nem jelentkezett be új USB-eszköz. Próbáld másik porton, vagy indítsd újra a vizsgálatot, és csak utána dugd be.", "No new USB device registered while watching. Try another port, or restart the test and plug it in only after that.", "Während der Beobachtung hat sich kein neues USB-Gerät angemeldet. Versuche einen anderen Anschluss oder starte die Prüfung neu und stecke es erst danach ein.")));
                Finish(v, e); v.Headline = L.T("Nem volt mit megvizsgálni", "There was nothing to test", "Es gab nichts zu prüfen"); v.Advice = L.T("Indítsd újra a vizsgálatot.", "Start the test again.", "Starte die Prüfung noch einmal.");
                return v;
            }

            var dev = e.Device;
            var funcs = dev.Functions;

            // ---- 1. minek adja ki magát
            var bad = funcs.Where(f => Fit(e.Kind, f) >= Sev.Warn).OrderByDescending(f => Fit(e.Kind, f)).ToList();
            var note = funcs.Where(f => Fit(e.Kind, f) == Sev.Note).OrderBy(q => q).ToList();
            bool readable = dev.DescriptorOk || funcs.Count > 0;
            string derr = dev.DescriptorError.Length > 0 ? " (" + dev.DescriptorError + ")" : "";
            if (!readable)
                F.Add(new Finding(Sev.Warn, L.T("Nem tudtam kiolvasni, mi ez", "Could not read what this is", "Konnte nicht auslesen, was das ist"), L.T("Az eszköz bejelentkezett, de a funkcióit nem sikerült lekérdezni. Ezért nem mondok rá zöldet.", "The device registered, but its functions could not be read. So it does not get a green result.", "Das Gerät hat sich angemeldet, seine Funktionen ließen sich aber nicht abfragen. Deshalb gibt es kein Grün.") + derr));
            else if (bad.Count > 0)
            {
                string on = One(e.Kind);
                var x = new Finding(Fit(e.Kind, bad[0]), L.T("Olyasmit is tud, amit " + on + " nem szokott", "It can do things " + on + " should not", "Kann Dinge, die " + on + " nicht können sollte"), L.T("Ezeket a funkciókat jelentette be a gépnek:", "It announced these functions to the PC:", "Diese Funktionen hat es dem PC gemeldet:"));
                AddFuncs(x, e.Kind, bad); F.Add(x);
            }
            else if (e.Kind == DeviceKind.Egyeb)
            {
                bool combo = funcs.Contains(Func.Keyboard) && (funcs.Contains(Func.Storage) || funcs.Contains(Func.CdRom) || funcs.Contains(Func.Network));
                var x = combo
                    ? new Finding(Sev.Red, L.T("Gyanús párosítás: gépelni is tud és adatot is hordoz", "Suspicious mix: it can type and also carries data", "Verdächtige Mischung: kann tippen und trägt auch Daten"), L.T("A támadó pendrive-ok jellemzően pont így néznek ki.", "Attack USB sticks typically look exactly like this.", "Genau so sehen typische Angriffs-Sticks aus."))
                    : new Finding(Sev.Note, L.T("Ezeket a funkciókat jelentette be", "It announced these functions", "Diese Funktionen hat es gemeldet"), L.T("Nézd meg, illenek-e ahhoz, amit vettél.", "Check whether they match what you bought.", "Prüfe, ob sie zu dem passen, was du gekauft hast."));
                foreach (var f in funcs.OrderBy(q => q)) x.Items.Add(FunctionMap.Name(f));
                F.Add(x);
            }
            else
            {
                bool main = Passive(e.Kind) || (e.Kind == DeviceKind.Eger ? funcs.Contains(Func.Mouse) : e.Kind == DeviceKind.Billentyuzet ? funcs.Contains(Func.Keyboard) : e.Kind == DeviceKind.Pendrive ? funcs.Contains(Func.Storage) : funcs.Contains(Func.Speaker) || funcs.Contains(Func.Microphone));
                if (main) F.Add(new Finding(Sev.Ok, L.T("Annak adja ki magát, aminek vetted", "It says it is what you bought", "Es gibt sich als das aus, was du gekauft hast"), L.T("Bejelentett funkciói: ", "Announced functions: ", "Gemeldete Funktionen: ") + Names(funcs) + ". " + (Fit(e.Kind, Func.Microphone) == Sev.Red
                    ? L.T("Rejtett meghajtót, hálózati kártyát, mikrofont vagy kamerát nem jelentett be.", "It did not announce a hidden drive, network adapter, microphone or camera.", "Ein verstecktes Laufwerk, eine Netzwerkkarte, ein Mikrofon oder eine Kamera hat es nicht gemeldet.")
                    : L.T("Mást nem mondott magáról a gépnek.", "It told the PC nothing else about itself.", "Mehr hat es dem PC nicht über sich gesagt."))));
                else F.Add(new Finding(Sev.Warn, L.T("Nem annak jelentkezett be, aminek vetted", "It did not register as what you bought", "Es hat sich nicht als das angemeldet, was du gekauft hast"),
                    L.T("Ezt választottad: ", "You chose: ", "Du hast gewählt: ") + KindName(e.Kind) + ". " + L.T("Ezt a funkciót nem jelentette be.", "It did not announce this function.", "Diese Funktion hat es nicht gemeldet.") + (funcs.Count > 0 ? " " + L.T("Amit bejelentett: ", "What it announced: ", "Gemeldet hat es: ") + Names(funcs) + "." : "")));
            }
            if (e.Kind != DeviceKind.Egyeb && note.Count > 0)
            {
                var x = new Finding(Sev.Note, L.T("Van még pár mellékfunkciója", "It has some side functions", "Es hat ein paar Nebenfunktionen"), L.T("Ezek gyakoriak, de jó tudni róluk:", "These are common, but good to know about:", "Die sind üblich, aber gut zu wissen:"));
                AddFuncs(x, e.Kind, note); F.Add(x);
            }
            if (!dev.DescriptorOk && readable)
                F.Add(new Finding(Sev.Note, L.T("Csak a Windows eszközlistájából dolgoztam", "Based only on the Windows device list", "Nur nach der Windows-Geräteliste beurteilt"), L.T("Az eszköz nyers leíróját nem sikerült kiolvasni, így driver nélküli, rejtett funkció kimaradhatott.", "The raw descriptor could not be read, so a hidden function without a driver may have been missed.", "Der rohe Deskriptor war nicht lesbar, eine versteckte Funktion ohne Treiber könnte fehlen.") + derr));

            string hobby = FunctionMap.HobbyVendor(dev.Vid);
            if (hobby != null)
                F.Add(new Finding(Sev.Warn, L.T("Programozható lapka azonosítójával jelentkezik", "It uses the ID of a programmable chip", "Meldet sich mit der Kennung eines programmierbaren Chips"), L.T("A gyártókódja (" + dev.VidPid + ") ehhez tartozik: " + hobby + ". Bolti terméknél ez szokatlan, házilag épített eszköznél természetes.", "Its vendor code (" + dev.VidPid + ") belongs to " + hobby + ". Unusual for a shop-bought product, normal for a home-built device.", "Der Herstellercode (" + dev.VidPid + ") gehört zu " + hobby + ". Bei gekaufter Ware ungewöhnlich, bei selbst gebauten Geräten normal.")));
            if (dev.NumConfigs > 1)
                F.Add(new Finding(Sev.Warn, L.T("Több üzemmódja van", "It has several operating modes", "Es hat mehrere Betriebsarten"), L.T("Az eszköz " + dev.NumConfigs + " külön konfigurációt jelentett be. Egyszerű perifériának egy szokott lenni.", "The device announced " + dev.NumConfigs + " separate configurations. A simple peripheral usually has one.", "Das Gerät hat " + dev.NumConfigs + " getrennte Konfigurationen gemeldet. Einfache Geräte haben meist nur eine.")));

            // ---- 2. átalakult-e menet közben
            if (e.Transformations.Count > 0)
            {
                var x = new Finding(Sev.Red, L.T("Menet közben másik eszközzé alakult", "It turned into another device", "Es wurde unterwegs zu einem anderen Gerät"), L.T("Lecsatlakozott, majd ugyanazon a porton más azonosítóval vagy más funkciókkal tért vissza. Egér, billentyűzet vagy kábel ilyet nem csinál.", "It disconnected and came back on the same port with a different ID or different functions. A mouse, keyboard or cable does not do that.", "Es hat sich abgemeldet und kam am selben Anschluss mit anderer Kennung oder anderen Funktionen zurück. Maus, Tastatur oder Kabel tun so etwas nicht."));
                foreach (var t in e.Transformations) x.Items.Add(t()); F.Add(x);
            }
            if (e.Reconnects > 0)
                F.Add(new Finding(e.Reconnects >= 3 ? Sev.Warn : Sev.Note, L.T("Megszakadt a kapcsolata", "Its connection dropped", "Die Verbindung ist abgerissen"), L.T(e.Reconnects + " alkalommal lecsatlakozott és visszajött. Ez többnyire rossz kábel vagy laza csatlakozó.", "It disconnected and came back " + e.Reconnects + " time(s). Usually a bad cable or a loose connector.", "Es hat sich " + e.Reconnects + "-mal ab- und wieder angemeldet. Meist ein schlechtes Kabel oder ein lockerer Stecker.")));

            // ---- 3. gépelés
            if (live)
            {
                if (!e.RawInputActive)
                    F.Add(new Finding(Sev.Warn, L.T("A leütéseket nem tudtam figyelni", "Could not watch keystrokes", "Tastenanschläge konnten nicht beobachtet werden"), L.T("A Windows nem engedte bekapcsolni a figyelést, ezért erről nem tudok nyilatkozni.", "Windows did not allow it, so there is no statement about typing.", "Windows hat das nicht erlaubt, dazu gibt es also keine Aussage.")));
                else if (e.Injected != null || e.KeysHandsOff > 0)
                {
                    var x = new Finding(Sev.Red, e.Injected != null ? L.T("Gépi sebességgel gépelt", "It typed at machine speed", "Es hat in Maschinengeschwindigkeit getippt") : L.T("Magától gépelt", "It typed by itself", "Es hat von selbst getippt"), e.Injected != null
                        ? L.T("Az eszköz úgy gépelt, ahogy ember nem szokott: ", "The device typed in a way humans do not: ", "Das Gerät hat getippt, wie es Menschen nicht tun: ") + e.Injected + ". " + L.T("Pontosan így dolgoznak a támadó USB-eszközök.", "This is exactly how attack USB devices work.", "Genau so arbeiten Angriffsgeräte.")
                        : L.T(e.KeysHandsOff + " leütés érkezett az eszközről, miközben senkinek nem kellett hozzányúlnia. Ha mégis megnyomtál rajta valamit, ismételd meg a vizsgálatot.", e.KeysHandsOff + " keystroke(s) came from the device while nobody was supposed to touch it. If you did press something, repeat the test.", e.KeysHandsOff + " Anschläge kamen vom Gerät, während es niemand berühren sollte. Falls du doch etwas gedrückt hast, wiederhole die Prüfung."));
                    if (e.Transcript.Count > 0) x.Items.Add(L.T("Amit begépelt: ", "What it typed: ", "Getippt wurde: ") + Limit(string.Join(" ", e.Transcript.Select(L.Key).ToArray()), 400));
                    if (e.Locked) x.Items.Add(L.T("A gépet azonnal zároltam.", "The PC was locked immediately.", "Der PC wurde sofort gesperrt."));
                    if (e.Disabled) x.Items.Add(L.T("Az eszközt letiltottam a következő újraindításig.", "The device is disabled until the next restart.", "Das Gerät ist bis zum nächsten Neustart deaktiviert."));
                    F.Add(x);
                }
                else if (e.HandsOffSeconds > 0)
                    F.Add(new Finding(Sev.Ok, L.T("Magától nem gépelt semmit", "It typed nothing by itself", "Es hat von selbst nichts getippt"), L.T((int)e.HandsOffSeconds + " másodpercig érintetlenül figyeltem, egyetlen leütés sem jött róla.", "Watched untouched for " + (int)e.HandsOffSeconds + " seconds, not a single keystroke came from it.", (int)e.HandsOffSeconds + " Sekunden unberührt beobachtet, kein einziger Anschlag kam davon.")));

                if (e.RawInputActive && e.Injected == null && e.KeysUse > 0 && e.Kind != DeviceKind.Billentyuzet)
                {
                    bool harmless = e.UseKeys.Keys.All(KeyAnalyzer.IsHarmlessMouseKey);
                    var x = new Finding(harmless ? Sev.Note : Sev.Warn, L.T("Használat közben billentyűket küldött", "It sent keys while in use", "Es hat bei der Benutzung Tasten gesendet"), harmless
                        ? L.T("Oldalsó gombok és médiagombok szoktak így működni.", "Side buttons and media keys usually work like this.", "Seitentasten und Medientasten funktionieren üblicherweise so.")
                        : L.T("Nézd meg, hogy ezek a gombjaihoz tartoznak-e. Ha nem te nyomtad meg őket, az gyanús.", "Check whether these belong to its buttons. If you did not press them, that is suspicious.", "Prüfe, ob sie zu seinen Tasten gehören. Wenn du sie nicht gedrückt hast, ist das verdächtig."));
                    x.Items.Add(string.Join(", ", e.UseKeys.Select(p => L.Key(p.Key) + " (" + p.Value + "×)").Take(40).ToArray()));
                    F.Add(x);
                }
                if (e.ClicksHandsOff > 0 && e.Kind != DeviceKind.Billentyuzet)
                    F.Add(new Finding(Sev.Warn, L.T("Magától kattintott", "It clicked by itself", "Es hat von selbst geklickt"), L.T(e.ClicksHandsOff + " kattintás érkezett az érintetlen szakaszban. Ha hozzáértél, ismételd meg a vizsgálatot.", e.ClicksHandsOff + " click(s) came during the hands-off phase. If you touched it, repeat the test.", e.ClicksHandsOff + " Klicks kamen in der unberührten Phase. Falls du es berührt hast, wiederhole die Prüfung.")));
                else if (e.MovesHandsOff > 50)
                    F.Add(new Finding(Sev.Note, L.T("Magától mozgott a kurzor", "The cursor moved by itself", "Der Mauszeiger hat sich von selbst bewegt"), L.T("Az érintetlen szakaszban " + e.MovesHandsOff + " mozgásjelet küldött. Olcsó optikánál a fényes asztal is okozhatja.", "It sent " + e.MovesHandsOff + " movement signals during the hands-off phase. With cheap optics a shiny desk can cause this.", "Es hat in der unberührten Phase " + e.MovesHandsOff + " Bewegungssignale gesendet. Bei billiger Optik reicht dafür ein glänzender Tisch.")));
            }

            // ---- 4. programok
            if (live)
            {
                var shells = e.Processes.Where(p => p.IsShell).ToList();
                var foreign = e.Processes.Where(p => !p.IsShell && !p.IsWindows).ToList();
                if (shells.Count > 0)
                {
                    bool typed = e.Injected != null || e.KeysHandsOff > 0;
                    var x = new Finding(typed ? Sev.Red : Sev.Warn, L.T("Parancsfuttató indult a csatlakoztatás után", "A command shell started after plugging in", "Nach dem Einstecken startete eine Befehlszeile"), typed
                        ? L.T("Az eszköz gépelt, és közben parancsfuttató is elindult. Vedd úgy, hogy a gépen lefutott valami.", "The device typed and a command shell started. Assume that something ran on the PC.", "Das Gerät hat getippt und dabei startete eine Befehlszeile. Geh davon aus, dass auf dem PC etwas ausgeführt wurde.")
                        : L.T("Ilyet a Windows és más programok is indítanak időnként, ezért nem biztos, hogy az eszköz miatt volt. Ha nem te indítottad, nézz utána.", "Windows and other programs start these from time to time, so it may not be because of the device. If you did not start it, look into it.", "Windows und andere Programme starten so etwas gelegentlich, es muss also nicht am Gerät liegen. Wenn du es nicht gestartet hast, geh der Sache nach."));
                    foreach (var p in shells.Take(12)) x.Items.Add(Describe(p));
                    F.Add(x);
                }
                if (foreign.Count > 0)
                {
                    bool risky = foreign.Any(p => !p.SignatureValid && p.Remotes.Count > 0);
                    var x = new Finding(risky ? Sev.Red : foreign.Any(p => !p.SignatureValid || p.Remotes.Count > 0) ? Sev.Warn : Sev.Note,
                        risky ? L.T("Ismeretlen program indult, és kiment az internetre", "An unknown program started and went online", "Ein unbekanntes Programm startete und ging ins Internet") : L.T("Új program indult a figyelés alatt", "A new program started while watching", "Während der Beobachtung startete ein neues Programm"),
                        L.T("Nem biztos, hogy az eszköz indította. Ha te nyitottad meg, nincs vele teendő.", "The device may not have started it. If you opened it yourself, there is nothing to do.", "Es muss nicht vom Gerät gestartet worden sein. Hast du es selbst geöffnet, ist nichts zu tun."));
                    foreach (var p in foreign.OrderBy(q => q.SignatureValid).Take(15)) x.Items.Add(Describe(p));
                    F.Add(x);
                }
                if (shells.Count == 0 && foreign.Count == 0)
                    F.Add(new Finding(Sev.Ok, L.T("Nem indult el idegen program", "No foreign program started", "Es startete kein fremdes Programm"), L.T("A csatlakoztatás óta legfeljebb a Windows saját folyamatai indultak.", "Since plugging in, at most Windows' own processes have started.", "Seit dem Einstecken sind höchstens Windows-eigene Prozesse gestartet.")));
            }

            // ---- 5. mi maradt a gépen
            if (live && e.Finished)
            {
                if (!e.SnapshotOk) F.Add(SnapshotFailed());
                else
                {
                    var red = e.Changes.Where(c => c.Category == Cat.Dns || c.Category == Cat.Proxy || c.Category == Cat.Hosts || c.Category == Cat.RootCert).ToList();
                    var warn = e.Changes.Where(c => c.Category == Cat.Autorun || c.Category == Cat.Task || c.Category == Cat.Program || c.Category == Cat.Service || c.Category == Cat.StoreApp).ToList();
                    var rest = e.Changes.Where(c => !red.Contains(c) && !warn.Contains(c)).ToList();
                    if (red.Count > 0)
                    {
                        var x = new Finding(Sev.Red, L.T("Megváltozott a gép internetes beállítása", "The PC's internet settings changed", "Die Interneteinstellungen des PCs haben sich geändert"), L.T("Ezeken át mások is beleláthatnak a forgalmadba. Ha nem te állítottad, állítsd vissza.", "Through these, others could see your traffic. If you did not change them, set them back.", "Darüber könnten andere deinen Datenverkehr mitlesen. Wenn du das nicht warst, stelle es zurück."));
                        foreach (var c in red) x.Items.Add(Describe(c)); F.Add(x);
                    }
                    if (warn.Count > 0)
                    {
                        var x = new Finding(Sev.Warn, L.T("Települt vagy beépült valami", "Something was installed", "Es wurde etwas installiert"), L.T("A periféria helyett legtöbbször a hozzá adott program gyűjt adatot. Ha nem kell, távolítsd el.", "Usually it is the bundled software that collects data, not the device. If you do not need it, remove it.", "Daten sammelt meist nicht das Gerät, sondern die mitgelieferte Software. Wenn du sie nicht brauchst, entferne sie."));
                        foreach (var c in warn.Take(20)) x.Items.Add(Describe(c)); F.Add(x);
                    }
                    if (rest.Count > 0)
                    {
                        var x = new Finding(Sev.Note, L.T("Egyéb változás a gépen", "Other changes on the PC", "Weitere Änderungen am PC"), L.T("Új eszköznél ez természetes lehet:", "This can be normal for a new device:", "Bei einem neuen Gerät kann das normal sein:"));
                        foreach (var c in rest.Take(20)) x.Items.Add(Describe(c)); F.Add(x);
                    }
                    if (e.Changes.Count == 0)
                        F.Add(new Finding(Sev.Ok, L.T("Nem hagyott nyomot a gépen", "It left nothing behind on the PC", "Es hat auf dem PC nichts hinterlassen"), L.T("Nem települt program, driver vagy szolgáltatás, nem került semmi az automatikus indításba, és nem változott a hálózati beállítás.", "No program, driver or service was installed, nothing was added to autostart, and the network settings did not change.", "Kein Programm, Treiber oder Dienst wurde installiert, nichts kam in den Autostart und die Netzwerkeinstellungen blieben gleich.")));
                }
                if (dev.FirstInstall.HasValue && dev.FirstInstall.Value < e.Started.AddMinutes(-1))
                    F.Add(new Finding(Sev.Note, L.T("Ez az eszköz már járt a gépben", "This device was here before", "Dieses Gerät war schon einmal hier"), L.T("Először ekkor: ", "First time: ", "Zum ersten Mal: ") + dev.FirstInstall.Value.ToString("yyyy.MM.dd. HH:mm") + " " + L.T("Ami akkor települt vele, azt a mostani vizsgálat nem látja.", "Whatever was installed with it back then is not visible to this test.", "Was damals mitinstalliert wurde, sieht diese Prüfung nicht.")));
            }
            if (e.DriveFiles.Count > 0)
            {
                var x = new Finding(e.Kind == DeviceKind.Pendrive ? Sev.Warn : Sev.Red, L.T("Futtatható fájl van a meghajtón", "There are executable files on the drive", "Auf dem Laufwerk liegen ausführbare Dateien"), L.T("Ezeket ne indítsd el, amíg nem tudod, honnan vannak:", "Do not run these until you know where they come from:", "Starte sie nicht, solange du nicht weißt, woher sie stammen:"));
                x.Items.AddRange(e.DriveFiles.Take(20)); F.Add(x);
            }
            if (e.OtherArrivals.Count > 0)
            {
                var x = new Finding(Sev.Note, L.T("Másik USB-eszköz is érkezett közben", "Another USB device arrived meanwhile", "Währenddessen kam ein weiteres USB-Gerät dazu"), L.T("Ezeket nem vizsgáltam:", "These were not tested:", "Diese wurden nicht geprüft:"));
                x.Items.AddRange(e.OtherArrivals.Distinct()); F.Add(x);
            }
            if (e.Problems.Count > 0)
            {
                var x = new Finding(Sev.Note, L.T("Amit nem sikerült ellenőrizni", "What could not be checked", "Was nicht geprüft werden konnte"), L.T("Ezeket a lépéseket a Windows nem engedte, vagy hibára futottak:", "Windows did not allow these steps, or they failed:", "Diese Schritte hat Windows nicht erlaubt oder sie sind fehlgeschlagen:"));
                x.Items.AddRange(e.Problems.Distinct().Take(12)); F.Add(x);
            }
            if (live && e.Finished && e.HandsOffSeconds < MinHandsOff) F.Add(TooShort());

            Finish(v, e);
            return v;
        }

        static bool Passive(DeviceKind k) { return k == DeviceKind.Kabel || k == DeviceKind.CsakTap; }

        static Finding SnapshotFailed()
        {
            return new Finding(Sev.Warn, L.T("Az összehasonlítás nem sikerült", "The comparison failed", "Der Vergleich ist fehlgeschlagen"), L.T("A gép előtte és utána állapotát nem tudtam összevetni, ezért nem tudom, települt-e valami.", "The PC's state before and after could not be compared, so it is unknown whether something was installed.", "Der Zustand des PCs vorher und nachher ließ sich nicht vergleichen, daher ist unklar, ob etwas installiert wurde."));
        }
        static Finding TooShort()
        {
            return new Finding(Sev.Warn, L.T("Túl rövid volt a figyelés", "The watch was too short", "Die Beobachtung war zu kurz"), L.T("Legalább " + MinHandsOff + " másodpercnyi érintetlen figyelés kell ahhoz, hogy bármit ki lehessen jelenteni.", "At least " + MinHandsOff + " seconds of hands-off watching are needed to say anything.", "Für eine Aussage braucht es mindestens " + MinHandsOff + " Sekunden unberührte Beobachtung."));
        }

        static void Finish(Verdict v, Evidence e)
        {
            v.Findings = v.Findings.Select((f, i) => new { f, i }).OrderByDescending(x => x.f.Sev).ThenBy(x => x.i).Select(x => x.f).ToList();
            v.Overall = v.Findings.Count == 0 ? Sev.Ok : v.Findings.Max(f => f.Sev);
            string look = L.T("Van, aminek érdemes utánanézni", "Something is worth looking into", "Etwas solltest du nachprüfen");
            if (e.StaticOnly)
            {
                v.Headline = v.Overall == Sev.Red ? L.T("Gyanús funkciókat jelentett be", "It announced suspicious functions", "Es hat verdächtige Funktionen gemeldet") : v.Overall == Sev.Warn ? look
                    : e.Kind == DeviceKind.Egyeb ? L.T("Nézd meg, illenek-e hozzá a funkciói", "Check whether its functions fit", "Prüfe, ob die Funktionen dazu passen") : L.T("A bejelentett funkciói rendben vannak", "Its announced functions look fine", "Die gemeldeten Funktionen sind in Ordnung");
                v.Advice = v.Overall == Sev.Red ? L.T("Húzd ki, és ne használd, amíg nem tudod, miért kellenek ezek.", "Unplug it and do not use it until you know why it needs these.", "Zieh es ab und benutze es nicht, bis du weißt, wozu es sie braucht.")
                    : L.T("Ez csak a bemutatkozása. Hogy mit csinál, azt a teljes vizsgálat mutatja meg.", "This is only how it introduces itself. The full test shows what it does.", "Das ist nur seine Selbstauskunft. Was es wirklich tut, zeigt die vollständige Prüfung.");
                return;
            }
            if (v.Overall == Sev.Red)
            {
                v.Headline = L.T("Gyanús, húzd ki!", "Suspicious, unplug it!", "Verdächtig, zieh es ab!");
                v.Advice = e.Injected != null || e.KeysHandsOff > 0 ? L.T("Futtass teljes víruskeresést, és ha parancs is lefutott, cserélj jelszót egy másik gépről.", "Run a full virus scan. If a command was executed, change your passwords from another PC.", "Starte einen vollständigen Virenscan. Wurde ein Befehl ausgeführt, ändere deine Passwörter an einem anderen PC.")
                    : L.T("Ne használd, amíg a lenti pontokra nincs magyarázat.", "Do not use it until the points below are explained.", "Benutze es nicht, bis die Punkte unten geklärt sind.");
            }
            else if (v.Overall == Sev.Warn) { v.Headline = look; v.Advice = L.T("Nem biztos, hogy baj, de a lenti pontokat nézd át.", "It may be harmless, but go through the points below.", "Es muss nichts Schlimmes sein, aber geh die Punkte unten durch."); }
            else { v.Headline = L.T("Nem láttam gyanúsat", "Nothing suspicious seen", "Nichts Verdächtiges gesehen"); v.Advice = L.T("A figyelés alatt csak a dolgát tette. Ez erős jel, de nem garancia: egy időzített eszköz később is működésbe léphet.", "While watched, it only did its job. That is a strong sign but no guarantee: a timed device can act later.", "Während der Beobachtung tat es nur seine Arbeit. Ein starkes Zeichen, aber keine Garantie: Ein zeitgesteuertes Gerät kann später aktiv werden."); }
        }

        public static string Describe(ProcStart p)
        {
            string s = p.Name;
            if (p.Path.Length > 0) s += "  |  " + p.Path;
            if (p.CommandLine.Length > 0 && p.IsShell) s += "  |  " + L.T("parancs: ", "command: ", "Befehl: ") + Limit(p.CommandLine, 220);
            if (!p.IsWindows && !p.IsShell) s += "  |  " + (p.SignatureValid ? L.T("aláírta: ", "signed by: ", "signiert von: ") + p.Publisher : L.T("nincs érvényes aláírása", "no valid signature", "keine gültige Signatur"));
            if (p.Parent.Length > 0) s += "  |  " + L.T("indította: ", "started by: ", "gestartet von: ") + p.Parent;
            if (p.Remotes.Count > 0) s += "  |  " + L.T("kapcsolódott ide: ", "connected to: ", "verbunden mit: ") + string.Join(", ", p.Remotes.Take(5).ToArray());
            return s;
        }

        static string Describe(ChangeItem c)
        {
            string none = L.T("üres", "empty", "leer"), d = c.Old == null ? c.New : L.T("korábban: ", "before: ", "vorher: ") + (c.Old.Length == 0 ? none : c.Old) + ", " + L.T("most: ", "now: ", "jetzt: ") + (c.New.Length == 0 ? none : c.New);
            return CatName(c.Category) + ": " + c.Name + (d.Length > 0 ? "  |  " + Limit(d, 200) : "");
        }
        static string Limit(string s, int n) { return s.Length <= n ? s : s.Substring(0, n) + "…"; }

        public static string[] Limits
        {
            get
            {
                return new[]
                {
                    L.T("Alvó okoskábelt: amíg a támadó be nem kapcsolja, a gép számára nem létezik. Ellene a kábelvédelem véd.", "A dormant smart cable: until the attacker switches it on, it does not exist for the PC. Cable protection guards against it.", "Ein schlafendes Spionagekabel: Bis der Angreifer es einschaltet, existiert es für den PC nicht. Dagegen hilft der Kabelschutz."),
                    L.T("Saját SIM-kártyás vagy rádiós poloskát: az a géped nélkül küld adatot. Csak szétszedve vagy rádiós méréssel található meg.", "A bug with its own SIM card or radio: it sends data without your PC. Only opening it or a radio measurement can find it.", "Eine Wanze mit eigener SIM-Karte oder Funk: Sie sendet ohne deinen PC. Nur Zerlegen oder eine Funkmessung findet sie."),
                    L.T("Az olcsó vezeték nélküli egerek rádiójának gyengeségeit.", "Weaknesses in the radio of cheap wireless mice.", "Schwächen im Funk billiger kabelloser Mäuse."),
                    L.T("Vírusokat: ez nem víruskereső, a géped többi részét nem vizsgálja át.", "Viruses: this is not an antivirus and does not scan the rest of your PC.", "Viren: Das ist kein Virenscanner, der Rest deines PCs wird nicht untersucht.")
                };
            }
        }
    }
}
