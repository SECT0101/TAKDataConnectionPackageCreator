using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("TAK Data Connection Package Creator")]
[assembly: AssemblyDescription("Builds TAK data packages: server connections, certificates, settings, maps and files.")]
[assembly: AssemblyProduct("TAK Data Connection Package Creator")]
[assembly: AssemblyCompany("SECT0101")]
[assembly: AssemblyCopyright("Copyright (c) 2026 SECT0101. GNU GPL-3.0-or-later.")]
[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyFileVersion("2.0.1.0")]
[assembly: AssemblyInformationalVersion("2.0.1")]
[assembly: ComVisible(false)]

namespace Tdcpc
{
    static class Program
    {
        public const string Version = "2.0.1";
        public const string AppName = "TAK Data Connection Package Creator";

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => ShowCrash(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowCrash(e.ExceptionObject as Exception);
            Application.Run(new MainForm());
        }

        static void ShowCrash(Exception ex)
        {
            try
            {
                MessageBox.Show("Something went wrong:\r\n\r\n" + (ex == null ? "unknown error" : ex.Message) +
                    "\r\n\r\nYour work has not been lost; you can keep going.\r\n\r\nDetails:\r\n" + (ex == null ? "" : ex.ToString()),
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
