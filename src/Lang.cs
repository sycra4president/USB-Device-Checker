// Háromnyelvű szövegek. A magyar, az angol és a német mindig egymás mellett áll a kódban, így nem tudnak elcsúszni egymástól.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UsbVizsgalo
{
    public static class L
    {
        public static readonly string[] Codes = { "hu", "en", "de" }, Names = { "Magyar", "English", "Deutsch" };
        static int cur = FromWindows();

        static int FromWindows()
        {
            int i = Array.IndexOf(Codes, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            return i >= 0 ? i : 1;                                          // ismeretlen nyelvű Windowson angol
        }
        public static string Code { get { return Codes[cur]; } set { int i = Array.IndexOf(Codes, value); if (i >= 0) cur = i; } }
        public static string T(string hu, string en, string de) { return cur == 0 ? hu : cur == 1 ? en : de; }

        public const string Author = "Sycra4President";
        public static string AppName { get { return T("USB Vizsgáló", "USB Inspector", "USB-Prüfer"); } }
        public static string MadeBy { get { return T("Készítette: ", "Made by ", "Erstellt von ") + Author; } }
        public static string Free { get { return T("Ingyenes program. Ha fizettél érte, átvertek.", "This program is free. If you paid for it, you were scammed.", "Dieses Programm ist kostenlos. Wer dafür bezahlt hat, wurde betrogen."); } }

        /// <summary>Billentyűk neve kijelzéshez. Belül mindig a nyelvfüggetlen név él.</summary>
        public static string Key(string token)
        {
            int i = token.LastIndexOf('+'); string pre = i > 0 ? token.Substring(0, i + 1) : "", k = i > 0 ? token.Substring(i + 1) : token;
            switch (k)
            {
                case "Space": k = T("Szóköz", "Space", "Leertaste"); break;
                case "Backspace": k = T("Törlés vissza", "Backspace", "Rücktaste"); break;
                case "BrowserBack": k = T("Böngésző vissza", "Browser back", "Browser zurück"); break;
                case "BrowserForward": k = T("Böngésző előre", "Browser forward", "Browser vor"); break;
                case "Mute": k = T("Némítás", "Mute", "Stumm"); break;
                case "VolumeDown": k = T("Hangerő le", "Volume down", "Leiser"); break;
                case "VolumeUp": k = T("Hangerő fel", "Volume up", "Lauter"); break;
            }
            return pre + k;
        }
    }

    /// <summary>Felhasználónkénti beállítások egy egyszerű szövegfájlban (név=érték).</summary>
    static class Settings
    {
        static string FilePath { get { return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UsbVizsgalo"), "beallitas.txt"); } }
        static Dictionary<string, string> data;

        static Dictionary<string, string> Data
        {
            get
            {
                if (data != null) return data;
                data = new Dictionary<string, string>();
                try
                {
                    if (File.Exists(FilePath)) foreach (string l in File.ReadAllLines(FilePath)) { int i = l.IndexOf('='); if (i > 0) data[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim(); }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return data;
            }
        }
        public static string Get(string k, string def) { string v; return Data.TryGetValue(k, out v) ? v : def; }
        public static void Set(string k, string v)
        {
            Data[k] = v; var lines = new List<string>(); foreach (var p in Data) lines.Add(p.Key + "=" + p.Value);
            try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllLines(FilePath, lines.ToArray()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
