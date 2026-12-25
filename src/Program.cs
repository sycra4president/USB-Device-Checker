using System;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("USB Vizsgáló")]
[assembly: AssemblyProduct("USB Vizsgáló")]
[assembly: AssemblyDescription("USB Vizsgáló / USB Inspector / USB-Prüfer - free, made by Sycra4President")]
[assembly: AssemblyCompany("Sycra4President")]
[assembly: AssemblyCopyright("© 2026 Sycra4President")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace UsbVizsgalo
{
    static class Program
    {
        public const string Version = "1.1.0";
        public static uint ShowMessage;

        public static bool IsAdmin
        {
            get { using (var i = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            foreach (string a in args) if (a.StartsWith("/muvelet:", StringComparison.Ordinal)) return Privileged.FromArgs(args);   // rendszergazdai segédpéldány, ablak nélkül
            L.Code = Settings.Get("nyelv", L.Code);
            foreach (string a in args) if (a.StartsWith("/nyelv:", StringComparison.Ordinal)) L.Code = a.Substring(7);

            bool restart = Array.IndexOf(args, "/ujraindit") >= 0, first = false; Mutex mutex = null;
            ShowMessage = Native.RegisterWindowMessageW("UsbVizsgalo.Mutasd");
            try { mutex = new Mutex(false, @"Local\UsbVizsgalo"); first = mutex.WaitOne(restart ? 8000 : 0); }
            catch (AbandonedMutexException) { first = true; }
            catch (UnauthorizedAccessException) { /* rendszergazdaként már fut egy példány */ }
            if (!first) { if (Array.IndexOf(args, "/talca") < 0) Native.PostMessageW(new IntPtr(0xFFFF), ShowMessage, IntPtr.Zero, IntPtr.Zero); return 0; }
            UpdateInstalledCopy();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Init();
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { MessageBox.Show(L.T("Váratlan hiba: ", "Unexpected error: ", "Unerwarteter Fehler: ") + e.Exception.Message + "\n\n" + e.Exception.StackTrace, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error); };
            Application.Run(new MainForm(args));
            mutex.ReleaseMutex();
            return 0;
        }

        /// <summary>Ha újabb verziót indítanak, mint ami a Windowszal együtt indul, a telepített példányt frissítjük.</summary>
        static void UpdateInstalledCopy()
        {
            try
            {
                if (!IsAdmin || !Autostart.IsOn || !System.IO.File.Exists(Autostart.InstalledExe)) return;
                var old = new Version(System.Diagnostics.FileVersionInfo.GetVersionInfo(Autostart.InstalledExe).FileVersion);
                if (old < Assembly.GetExecutingAssembly().GetName().Version) Autostart.CopyToProgramFiles();
            }
            catch (Exception) { /* a frissítés elmaradása nem akadálya az indulásnak */ }
        }
    }
}
