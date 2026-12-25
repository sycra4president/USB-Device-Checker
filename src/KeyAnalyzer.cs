// Eldönti, hogy egy leütéssorozat embertől vagy géptől származik-e. Nem nyúl a rendszerhez, ezért jól tesztelhető.
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace UsbVizsgalo
{
    public class KeyAnalyzer
    {
        public const int BurstKeys = 8;          // ennyi különálló leütés...
        public const int BurstMillis = 240;      // ...ennyi idő alatt: ember erre nem képes
        public const int EarlyWinMillis = 20000; // csatlakoztatás után ennyi ideig gyanús a Win+R / Win+X

        readonly HashSet<int> down = new HashSet<int>();
        readonly Queue<long> presses = new Queue<long>();
        bool win;

        public string LastKeyText { get; private set; }
        public bool LastWasPress { get; private set; }

        /// <returns>Gépi gépelés esetén az ok, egyébként null.</returns>
        public Injection Feed(long t, int vk, bool isDown, long msSinceArrival)
        {
            LastWasPress = false; LastKeyText = null;
            if (vk <= 0 || vk >= 255) return null;                   // kiegészítő álkódok
            if (!isDown)
            {
                down.Remove(vk);
                if (vk == 0x5B || vk == 0x5C) win = false;
                return null;
            }
            if (!down.Add(vk)) return null;                          // nyomva tartás ismétlése nem új leütés
            LastWasPress = true;
            LastKeyText = Describe(vk);
            if (vk == 0x5B || vk == 0x5C) { win = true; }
            presses.Enqueue(t);
            while (presses.Count > BurstKeys) presses.Dequeue();
            if (win && (vk == 'R' || vk == 'X') && msSinceArrival >= 0 && msSinceArrival < EarlyWinMillis)
                return new Injection { RunShortcut = true, Key = (char)vk, Seconds = msSinceArrival / 1000.0 };
            if (presses.Count == BurstKeys && t - presses.Peek() <= BurstMillis)
                return new Injection { Count = BurstKeys, Millis = t - presses.Peek() };
            return null;
        }

        /// <summary>Nyelvfüggetlen név; kiíráskor az L.Key fordítja.</summary>
        string Describe(int vk)
        {
            string k;
            if (vk >= 'A' && vk <= 'Z') k = Has(0x10) || Has(0xA0) || Has(0xA1) ? ((char)vk).ToString() : char.ToLowerInvariant((char)vk).ToString();
            else if (vk >= '0' && vk <= '9') k = ((char)vk).ToString();
            else if (vk >= 0x60 && vk <= 0x69) k = "Num" + (vk - 0x60);
            else switch (vk)
                {
                    case 0x5B: case 0x5C: return "Win";
                    case 0x10: case 0xA0: case 0xA1: return "Shift";
                    case 0x11: case 0xA2: case 0xA3: return "Ctrl";
                    case 0x12: case 0xA4: case 0xA5: return "Alt";
                    case 0x20: k = "Space"; break;
                    case 0x0D: k = "Enter"; break;
                    case 0x08: k = "Backspace"; break;
                    case 0x1B: k = "Esc"; break;
                    case 0xA6: k = "BrowserBack"; break;
                    case 0xA7: k = "BrowserForward"; break;
                    case 0xAD: k = "Mute"; break;
                    case 0xAE: k = "VolumeDown"; break;
                    case 0xAF: k = "VolumeUp"; break;
                    default: k = ((Keys)vk).ToString(); break;
                }
            string m = "";
            if (Has(0x5B) || Has(0x5C)) m += "Win+";
            if (Has(0x11) || Has(0xA2) || Has(0xA3)) m += "Ctrl+";
            if (Has(0x12) || Has(0xA4) || Has(0xA5)) m += "Alt+";
            return m + k;
        }

        bool Has(int vk) { return down.Contains(vk); }

        /// <summary>Oldalsó egérgombok és médiagombok szokásos kódjai.</summary>
        public static bool IsHarmlessMouseKey(string text)
        {
            return text.StartsWith("Browser") || text.StartsWith("Volume") || text == "Mute" || text.StartsWith("Media")
                || text == "Alt+Left" || text == "Alt+Right" || text == "Alt" || text == "Ctrl" || text == "Shift" || text == "Win"
                || text == "Win+d" || text == "Win+Tab" || text == "Ctrl+c" || text == "Ctrl+v" || text == "Ctrl+Oemplus" || text == "Ctrl+OemMinus";
        }
    }
}
