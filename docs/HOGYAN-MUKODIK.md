# Hogyan működik az USB Vizsgáló

Ez a leírás az 1.1.0 verzióhoz készült. Az első fele bárkinek szól, a második annak, aki a kódot is megnézné.

## Az alapgondolat

Egy USB-eszköz nem tud csak úgy belenézni a gépedbe. A gép kérdez, az eszköz válaszol. Kárt azzal tud okozni, hogy **másnak adja ki magát**, mint ami: ha azt mondja, hogy billentyűzet, a Windows elfogadja tőle a leütéseket.

Ezért a program nem az eszköz belsejét vizsgálja, hanem azt, **mit állít magáról és hogyan viselkedik**.

## A vizsgálat menete

| Szakasz | Mi történik | Miért |
|---|---|---|
| 1. Alapállapot | A program feljegyzi, mi fut és mi van beállítva a gépen | Ehhez hasonlít a végén |
| 2. Bedugás | Megvárja az új eszközt, és kiolvassa az adatait | Így biztosan azt nézi, amit most dugtál be |
| 3. Ne nyúlj hozzá (30 mp) | Figyeli, csinál-e valamit magától | Ami ilyenkor gépel, az nem te vagy |
| 4. Használd (legalább 30 mp) | Figyeli, mit küld használat közben | Kiderül, mit csinálnak a gombjai. Kábelnél és lámpánál ez a lépés kimarad |
| 5. Összehasonlítás | Újra feljegyez mindent, és megkeresi az eltérést | Látszik, ha települt vagy átíródott valami |

## Mit miből állapít meg

### Minek adja ki magát?

Két helyről olvas. Az egyik az eszköz **nyers leírója**: ezt maga az eszköz adja, még mielőtt driver települne, ezért a driver nélküli funkció is látszik benne. A másik a **Windows eszközfája**, vagyis amit a rendszer létrehozott hozzá.

A talált funkciókat ahhoz méri, aminek az eszközt vetted. Néhány példa:

| Funkció | Egérnél | Pendrive-nál | Kábelnél |
|---|---|---|---|
| Egér | rendben | piros | piros |
| Billentyűzet | megjegyzés | piros | piros |
| Meghajtó | piros | rendben | piros |
| Hálózati kártya | piros | piros | piros |
| Mikrofon | piros | piros | piros |
| Soros port | sárga | piros | sárga (diagnosztikai kábelnél természetes) |
| Gyártói vezérlőcsatorna | megjegyzés | sárga | sárga |

A billentyűzet egérnél csak megjegyzés, mert sok vezeték nélküli vevő és makrós egér ártatlanul is bejelenti. Ilyenkor a viselkedése dönt.

Külön jelzi, ha az eszköz fejlesztői lapka (például Arduino vagy ESP32) gyártókódjával jelentkezik. Ez a kód hamisítható, ezért a hiánya nem jelent semmit.

### Magától gépel?

A Windows Raw Input felülete megmondja, **melyik eszközről** jött egy leütés. Piros jelzést ad, ha:

- az érintetlen szakaszban akár egyetlen leütés is érkezik,
- 8 külön leütés 240 ezredmásodpercen belül jön (ember ilyen gyorsan nem gépel),
- a bedugás utáni 20 másodpercben Win+R vagy Win+X érkezik.

A lenyomva tartott billentyű ismétlődése nem számít külön leütésnek.

### Átalakul menet közben?

Ha az eszköz lecsatlakozik, és ugyanazon a porton más azonosítóval vagy más funkciókkal tér vissza, az piros. Ha ugyanúgy tér vissza, az kontakthiba: egyszer megjegyzés, háromszortól sárga.

### Elindított valamit?

Kb. 200 ezredmásodpercenként megnézi a futó programokat. A bedugás után indultakat három csoportba teszi:

- **a Windows saját folyamatai:** ezekkel nincs teendő,
- **parancsfuttatók** (PowerShell, cmd és társaik): sárga, ha pedig az eszköz gépelt is, piros,
- **minden más:** megnézi a digitális aláírást, és hogy kapcsolódott-e az internetre. Aláíratlan és kapcsolódó program piros.

### Maradt valami a gépen?

Az előtte és utána állapotot veti össze:

- **piros:** névfeloldás (DNS), proxy, hosts-fájl, megbízható tanúsítvány,
- **sárga:** automatikus indítás, ütemezett feladat, szolgáltatás, telepített program, áruházi alkalmazás,
- **megjegyzés:** driver, hálózati kártya, meghajtó.

## Hogyan lesz ebből eredmény

A végeredmény mindig a **legrosszabb megállapítás színe**. Zöldet csak akkor ad, ha minden mérés sikerült: ha nem tudta kiolvasni az eszközt, nem élt a billentyűfigyelés, nem sikerült az összehasonlítás, vagy 20 másodpercnél rövidebb volt az érintetlen szakasz, az eredmény legalább sárga.

**A kábel külön eset.** A rendes kábel nem jelentkezik be a gépnél, az alvó okoskábel sem. A kettő rövid vizsgálattal nem különböztethető meg, ezért a néma kábel soha nem kap zöldet, csak kék megjegyzést és tanácsokat.

## A kábelvédelem

Ez az egyetlen része a programnak, ami az alvó kábel ellen is véd. Nem a kábelt ismeri fel, hanem **azt akadályozza meg, amit tenne**.

### Hogyan

A Windows saját házirendjét használja, amivel cégek is korlátozzák az eszközöket. A program a billentyűzetek eszközosztályát teszi tiltólistára:

- kulcs: `HKLM\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions`
- `DenyDeviceClasses` = 1, alatta a billentyűzet-osztály: `{4d36e96b-e325-11ce-bfc1-08002be10318}`
- `DenyDeviceClassesRetroactive` = 0, vagyis a már telepített billentyűzetek maradnak

A tiltás a driver telepítése előtt érvényesül, ezért az új eszköz egyetlen leütést sem tud leadni.

### Engedélyezés

A program 3 másodpercenként megnézi, van-e letiltott új billentyűzet. Ha igen, rákérdez, és egy véletlen számra kell kattintani. Ennek oka van: egyes okoskábelek egeret is tudnak utánozni, de a képernyőt nem látják, ezért vakon legfeljebb véletlenül találnák el.

Jóváhagyáskor a tiltás csak a telepítés idejére, legfeljebb kb. 45 másodpercre szűnik meg, utána hiba esetén is visszaáll.

### Amit tudni kell róla

- **Csak új billentyűzetet tilt.** Ha egy kábel már a bekapcsolás előtt billentyűzetként települt, az ugyanazon a porton működőnek számít. Tiszta gépen kapcsold be.
- **Rejtett meghajtó vagy hálózati kártya ellen nem véd**, azt a vizsgálat mutatja ki.
- **Meglévő céges házirendhez nem nyúl.** Ha talál ilyet, nem kapcsolható be.
- **Önellenőrzés:** ha bekapcsolt védelem mellett mégis életre kel egy nem engedélyezett új billentyűzet, vagy valami átírja a beállítást, figyelmeztet.
- **Rendszergazdai jogot kap a program induláskor**, ezért a Program Files mappába másolja magát, ahol más program nem írhatja át.
- **Kikapcsolás:** a főoldalon, vagy a program nélkül a `kabelvedelem-ki.bat` fájllal.

## Zárolás gépi gépelésnél

Ha be van kapcsolva a zárolás, a program a vizsgálaton kívül is figyeli az újonnan bedugott eszközöket. Gépi gépelésnél zárolja a Windowst, rendszergazdaként futva pedig le is tiltja az eszközt a következő újraindításig.

**Ez fék, nem páncél.** A zárolás az első gyanús leütés után indul, és egy nagyon gyors parancssor megelőzheti. A kábelvédelem erősebb, mert az első leütést sem engedi át.

## Amit nem lát

- **Alvó kábelt a vizsgálat során.** Amelyik a bekapcsolásáig nem jelentkezik be a gépnél, az addig nem létezik a gép számára. Ellene a kábelvédelem való.
- **Azt, ami már a program indulásakor be volt dugva.** Ezeknek a leütéseit nem figyeli, ez az adatvédelem ára.
- **A telefonodat.** A program a Windowst védi.
- **A későbbre időzített támadást**, ha a figyelés addigra véget ért.
- **Thunderbolt-eszközök** közvetlen memóriahozzáférését. Az más támadási mód, ezzel a program nem foglalkozik.
- **Rádiót és SIM-kártyát** az eszköz belsejében.
- **A gép és a billentyűzet közé kötött, csak hallgatózó eszközt.**
- **UDP-forgalmat.** Csak a TCP-kapcsolatokat sorolja fel, és csak a bedugás után indult programokét.
- **200 ezredmásodpercnél rövidebb ideig futó programot**, ha épp két ellenőrzés közé esik.
- **A médiagombok külön csatornáján érkező jeleket.** Azt kiírja, hogy van ilyen csatorna, de a jeleit nem számolja.
- Ha nem rendszergazdaként fut, egy emelt jogú ablak használata közben leütések maradhatnak ki.

## Téves riasztás

- **Vonalkódolvasó:** billentyűzetként működik, és gépi sebességgel gépel. Beolvasáskor ezért pirosat kap, és a zárolás is bekapcsolhat. Ha tudod, hogy ez vonalkódolvasó, a beolvasás közbeni jelzés természetes; a zárolást vedd ki, mielőtt először használod.
- **Makrós egér és billentyűzet:** a makró is gépi gépelés.
- **Közben elindult más program:** frissítés vagy ütemezett feladat is lehet. A program ilyenkor azt írja, mi történt, és nem azt állítja, hogy az eszköz tette.

## A kód

C#, .NET Framework 4.8, külső csomag nélkül. A nyelvi szint C# 5, hogy a Windows beépített fordítója is elboldoguljon vele.

| Fájl | Feladata |
|---|---|
| `src/Session.cs` | a vizsgálat menete, szakaszok és átalakulás |
| `src/UsbProbe.cs` | eszközfa (cfgmgr32) és nyers leíró (USB-elosztó IOCTL) |
| `src/FunctionMap.cs` | a leíró értelmezése, funkciók felismerése |
| `src/Protection.cs` | kábelvédelem, engedélyezés, indulás a Windowszal |
| `src/ApproveDialog.cs` | az engedélykérő ablak |
| `src/Lang.cs` | magyar, angol, német szövegek és beállítások |
| `src/InputWatcher.cs` | eszközönkénti leütésfigyelés (Raw Input) |
| `src/KeyAnalyzer.cs` | gépi gépelés felismerése, a küszöbök a fájl elején |
| `src/SystemProbe.cs` | folyamatok, aláírás, kapcsolatok, pillanatkép |
| `src/Verdict.cs` | az ítélet szabályai és a szövegek |
| `src/MainForm.cs`, `src/Theme.cs` | felület |
| `src/Report.cs` | HTML-jelentés |
| `src/Native.cs` | Windows API-deklarációk |
| `src/Demo.cs` | a beépített példák adatai |

Három döntés, ami végigvonul a kódon:

- **Az ítélet külön él a méréstől.** A `Verdict.cs` nem nyúl a rendszerhez, csak az összegyűjtött adatokból dönt. Ezért USB-eszköz nélkül is tesztelhető.
- **Az eszköztől kapott szöveg idegen adat.** A neve és a sorozatszáma bármi lehet, ezért a leíró olvasása nem megy túl a kapott adaton, a jelentésben pedig minden kódolva jelenik meg.
- **A három nyelv egymás mellett áll.** Minden szöveg `L.T("magyar", "angol", "német")` formában van a kódban, így új szövegnél nem maradhat ki egyik sem.

## Tesztek

- `tesztek/Tesztek.cs`: az ítélet, a leíró-értelmező és a gépelésfelismerő, köztük 20 000 véletlenszerű, hibás leíró. Azt is ellenőrzi, hogy egyik nyelvből se hiányozzon szöveg.
- `tesztek/FolyamatTeszt.cs`: a teljes vizsgálat szimulált eszközökkel: ártalmatlan egér, gépelő egér, átalakuló eszköz, kontakthiba, elosztóba rejtett billentyűzet, felébredő kábel. A kábelvédelem be- és kikapcsolását a rendszerleíró adatbázisban próbálja ki, ezért **csak tesztgépen futtasd, rendszergazdaként**.

Mindkettő a `REF=... ./build.sh test` paranccsal fordul le.
