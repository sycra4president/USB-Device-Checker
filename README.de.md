# USB-Prüfer (USB Vizsgáló)

[English](README.md) · [Magyar](README.hu.md) · **Deutsch**

Zeigt, was ein eingestecktes USB-Gerät wirklich tut, und stoppt ein Kabel, das sich heimlich als Tastatur ausgibt.

Windows 10 und 11 · keine Installation · nutzt kein Internet · Oberfläche auf Ungarisch, Englisch und Deutsch · erstellt von **Sycra4President**

> **Dieses Programm ist kostenlos. Wer dafür bezahlt hat, wurde betrogen.** Fordere dein Geld zurück und eröffne ein Issue, wo es verkauft wurde.

![Eine neue Tastatur bittet um Erlaubnis](kepek/engedely-de.png)

*Die Bilder wurden mit simulierten Geräten erstellt.*

## Warum

Es gibt Geräte, die wie ein Ladekabel, eine Maus oder ein USB-Stick aussehen, aber einen winzigen Chip enthalten. Sie geben sich als Tastatur aus und tippen in Sekunden Befehle in deinem Namen. Wer noch nie davon gehört hat, schöpft keinen Verdacht.

Eine verständliche Erklärung zum Weiterschicken: **[Spionagekabel: was das ist und wie du dich schützt](docs/KABEL.de.md)**

## Was es kann

### 1. Kabelschutz

> ⚠️ **Neu in 1.1 und noch experimentell.** Alle Tests mit simulierten Geräten waren erfolgreich, auf einem echten PC wurde er aber noch nicht bestätigt. Halte beim Einschalten eine Maus bereit und berichte in einem Issue, was du siehst.

Eingeschaltet lässt Windows **eine neue Tastatur nur mit deiner Erlaubnis zu**. Meldet sich ein „Kabel“ plötzlich als Tastatur an, bleibt es gesperrt und das Programm fragt nach. Das hilft auch gegen ein schlafendes Kabel, das erst Wochen später aufwacht.

- Deine jetzigen Tastaturen funktionieren weiter.
- Auch ein neuer Barcodescanner, Funkempfänger oder eine Makromaus kann nachfragen, weil sie sich ebenfalls als Tastatur anmelden.
- Dieselbe Tastatur an einem anderen USB-Anschluss kann als neu gelten. **Halte eine Maus bereit.**
- Das Programm startet dann mit Windows im Infobereich.

**Nach dem Einschalten ausprobieren:** Stecke eine Ersatztastatur ein. Tippt sie nicht und erscheint die Frage, wirkt der Schutz.

**Notausgang:** Geht etwas schief, klicke mit rechts auf `kabelvedelem-ki.bat` und wähle „Als Administrator ausführen“. Das geht allein mit der Maus.

### 2. Geräteprüfung

1. Zieh das zu prüfende Gerät ab und starte das Programm.
2. Wähle, als was du es gekauft hast, dann **Prüfung starten**.
3. Stecke es ein, wenn du dazu aufgefordert wirst, und berühre es 30 Sekunden nicht. Benutze es danach, falls verlangt.
4. Lies das Ergebnis. Du kannst es als Bericht speichern.

| Ergebnis | Bedeutung |
|---|---|
| Grün | Während der Beobachtung nichts Verdächtiges gesehen. |
| Blau | Kein verdächtiges Zeichen, aber lies den Hinweis. |
| Gelb | Etwas solltest du nachprüfen. |
| Rot | Abziehen. |

**Ein Kabel, das sich nicht am PC anmeldet, bekommt nie Grün:** Ein schlafendes Spionagekabel verhält sich genau wie ein normales.

## Was es nicht sehen kann

- Ein schlafendes Kabel während der Prüfung. Dagegen hilft nur der Kabelschutz.
- Funk oder SIM-Karte im Gerät, passive Keylogger, Speicherzugriff über Thunderbolt.
- Anschläge von Geräten, die beim Programmstart schon eingesteckt waren.

## Download und Übersetzen

Fertiges Zip: [Releases](../../releases). Es ist nicht digital signiert, Windows kann also warnen. Wenn du einer unbekannten exe nicht traust (gute Angewohnheit), starte unter Windows `fordit.bat`. Damit wird das Programm mit dem in Windows enthaltenen Compiler übersetzt.

## Datenschutz

Es wird nichts verschickt. Ein gespeicherter Bericht enthält den Namen deines PCs, die Seriennummer des Geräts und Programmpfade, in denen dein Benutzername stehen kann. **Lies ihn durch, bevor du ihn öffentlich teilst.**

## Lizenz

[MIT mit Commons Clause](LICENSE): kostenlos nutzen (auch in Firmen), ändern und weitergeben. **Der Verkauf des Programms oder einer Dienstleistung, die im Kern daraus besteht, ist nicht erlaubt.** Der Quellcode ist öffentlich, aber nicht „Open Source“ im Sinne der OSI. Keine Garantie, Benutzung auf eigene Verantwortung.
