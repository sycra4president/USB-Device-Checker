# USB Vizsgáló

[English](README.md) · **Magyar** · [Deutsch](README.de.md)

Megmutatja, mit csinál valójában egy bedugott USB-eszköz, és megállítja a kábelt, ami titokban billentyűzetnek adja ki magát.

Windows 10 és 11 · telepíteni nem kell · nem használja az internetet · magyar, angol és német felület · készítette: **Sycra4President**

> **Ez a program ingyenes. Ha pénzt kértek érte, átvertek.** Kérd vissza a pénzed, és nyiss egy Issue-t, hogy hol árulták.

![Új billentyűzet kér engedélyt](kepek/engedely-hu.png)

*A képek szimulált eszközökkel készültek.*

## Miért készült

Léteznek töltőkábelnek, egérnek vagy pendrive-nak látszó eszközök, amelyekben apró chip van. Billentyűzetnek adják ki magukat, és pár másodperc alatt parancsokat gépelnek be a nevedben. Aki nem hallott róluk, az nem is gyanakszik.

Közérthető leírás, amit bárkinek továbbküldhetsz: **[Okoskábelek: mi ez, és hogyan védekezz](docs/KABELEK.md)**

## Két dolgot tud

### 1. Kábelvédelem

> ⚠️ **Az 1.1 újdonsága, még kísérleti.** Szimulált eszközökkel minden tesztje rendben lefutott, de valódi gépen még nincs kipróbálva. Legyen kéznél egér, amikor bekapcsolod, és írd meg egy Issue-ban, mit tapasztaltál.

Bekapcsolva a Windows **új billentyűzetet csak az engedélyeddel enged működni**. Ha egy „kábel” egyszer csak billentyűzetként jelentkezik be, letiltva marad, és a program rákérdez. Ez az alvó kábel ellen is véd, amelyik csak hetek múlva ébred fel.

- A mostani billentyűzeteid működnek tovább.
- Új vonalkódolvasó, vezeték nélküli vevő vagy makrós egér is kérhet engedélyt, mert ezek is billentyűzetként jelentkeznek be.
- Ugyanaz a billentyűzet másik USB-portban újnak számíthat. **Tarts kéznél egeret.**
- A program ilyenkor a Windowszal együtt, a tálcán indul.

**Próbáld ki bekapcsolás után:** dugj be egy tartalék billentyűzetet. Ha nem gépel, és megjelenik a kérdés, működik.

**Vészkijárat:** ha valami félresikerül, jobb gomb a `kabelvedelem-ki.bat` fájlon, majd „Futtatás rendszergazdaként”. Egérrel is végigvihető.

### 2. Eszközvizsgálat

1. Húzd ki a vizsgálandó eszközt, és indítsd el a programot.
2. Válaszd ki, minek vetted, majd **Vizsgálat indítása**.
3. Amikor szól, dugd be, és 30 másodpercig ne nyúlj hozzá. Utána, ha kéri, használd.
4. Olvasd el az eredményt. Jelentésként el is mentheted.

| Eredmény | Jelentése |
|---|---|
| Zöld | A figyelés alatt nem láttam gyanúsat. |
| Kék | Nincs gyanús jel, de olvasd el a megjegyzést. |
| Sárga | Van, aminek érdemes utánanézni. |
| Piros | Húzd ki. |

**Kábel soha nem kap zöldet**, ha nem jelentkezik be a gépnél: az alvó okoskábel pont úgy viselkedik, mint a rendes.

![Kábel vizsgálata](kepek/kabel-hu.png)

## Letöltés

A kész program a [Kiadások](../../releases) oldalon van, zipben. Mivel nincs digitálisan aláírva, a Windows figyelmeztethet rá. Ha nem bízol egy ismeretlen exében (jó szokás), fordítsd le magad:

- **Windowson:** futtasd a `fordit.bat` fájlt. A Windows beépített fordítóját használja, nem kell hozzá semmit telepíteni.
- **Linuxon:** `REF=/ut/a/4.8-api ./build.sh`

## Hogyan működik

Részletesen: **[docs/HOGYAN-MUKODIK.md](docs/HOGYAN-MUKODIK.md)**, a korlátaival együtt.

## Adatvédelem

- Csak a program indulása után bedugott eszköz leütéseit nézi. A saját billentyűzetedét nem.
- Ha billentyűzetet vizsgálsz, a használati szakaszban csak a leütések számát tárolja, a tartalmukat nem.
- Semmit nem küld sehova. A jelentés oda kerül, ahová mented.
- A mentett jelentésben benne van a géped neve, az eszköz sorozatszáma és az elindult programok elérési útja (ebben a felhasználóneved is lehet). **Mielőtt nyilvánosan megosztod, nézd át.**

## Hibát találtál?

Nyiss egy Issue-t. Írd meg, milyen eszközt vizsgáltál, mit írt ki a program, és mit vártál helyette.

## Licenc

A forráskód nyilvános, a licenc [MIT + Commons Clause](LICENSE). Röviden:

| Szabad | Tilos |
|---|---|
| ingyen használni, otthon és cégnél is | eladni a programot vagy az átírt változatát |
| átírni, továbbfejleszteni | pénzt kérni olyan szolgáltatásért, ami lényegében ebből a programból áll |
| ingyen továbbadni, a licenc szövegével együtt | a licencet és a szerző nevét kihagyni belőle |

Jogilag az angol szöveg számít, ez csak összefoglaló. A program segítség, nem garancia. Mindenki a saját felelősségére használja.
