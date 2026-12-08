using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Tdcpc
{
    /// <summary>Shared look and small UI helpers.</summary>
    static class Ui
    {
        public static readonly Color OliveDark = Color.FromArgb(44, 49, 19);
        public static readonly Color Olive = Color.FromArgb(75, 83, 32);
        public static readonly Color Ink = Color.FromArgb(27, 29, 16);
        public static readonly Color Tan = Color.FromArgb(194, 178, 128);
        public static readonly Color TanLight = Color.FromArgb(230, 220, 180);
        public static readonly Color Good = Color.FromArgb(0, 110, 40);
        public static readonly Color Bad = Color.FromArgb(180, 20, 20);
        public static readonly Color Warn = Color.FromArgb(160, 90, 0);
        public static readonly Color NoticeBack = Color.FromArgb(255, 246, 210);

        static Font mono;
        public static Font Mono
        {
            get
            {
                if (mono == null)
                {
                    foreach (string name in new[] { "Consolas", "DejaVu Sans Mono", "Liberation Mono", "Courier New" })
                    {
                        var f = new Font(name, 9f);
                        if (f.Name == name) { mono = f; break; }
                        f.Dispose();
                    }
                    if (mono == null) mono = new Font(FontFamily.GenericMonospace, 9f);
                }
                return mono;
            }
        }

        public static bool IsWindows
        {
            get
            {
                var p = Environment.OSVersion.Platform;
                return p != PlatformID.Unix && p != PlatformID.MacOSX;
            }
        }

        static Icon appIcon;
        /// <summary>The TDCPC icon, from the exe on Windows or the embedded .ico elsewhere.</summary>
        public static Icon AppIcon
        {
            get
            {
                if (appIcon != null) return appIcon;
                try
                {
                    Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TDCPC.ico");
                    if (s != null) appIcon = new Icon(s);
                }
                catch { }
                if (appIcon == null)
                    try { appIcon = Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath); } catch { }
                return appIcon;
            }
        }

        /// <summary>Opens a folder in the file manager (Explorer on Windows, the desktop's default on Linux).</summary>
        public static void OpenFolder(string folder, string selectFile)
        {
            try
            {
                if (IsWindows)
                {
                    if (selectFile != null) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + selectFile + "\"");
                    else System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\"");
                }
                else
                {
                    var psi = new System.Diagnostics.ProcessStartInfo("xdg-open") { UseShellExecute = false };
                    psi.Arguments = "\"" + folder.Replace("\"", "\\\"") + "\"";
                    System.Diagnostics.Process.Start(psi);
                }
            }
            catch { }
        }

        public static Image Resource(string name)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return s == null ? null : Image.FromStream(s);
        }

        public static Label Label(string text, bool autosize = true)
        {
            return new Label { UseMnemonic = false, Text = text, AutoSize = autosize, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 3, 3) };
        }

        public static Label Note(string text)
        {
            return new Label { UseMnemonic = false, Text = text, AutoSize = true, ForeColor = Color.FromArgb(80, 80, 80), Margin = new Padding(3, 2, 3, 6), MaximumSize = new Size(820, 0) };
        }

        public static Button Button(string text, EventHandler click, int width = 0)
        {
            var b = new Button { Text = text, AutoSize = width == 0, UseVisualStyleBackColor = true, Margin = new Padding(3) };
            if (width > 0) b.Width = width;
            b.Click += click;
            return b;
        }

        public static TableLayoutPanel Grid(int columns)
        {
            var t = new TableLayoutPanel { ColumnCount = columns, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Padding = new Padding(4) };
            return t;
        }

        public static FlowLayoutPanel Flow()
        {
            return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0), Dock = DockStyle.Fill };
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / 1048576.0).ToString("0.#") + " MB";
            return (bytes / 1073741824.0).ToString("0.##") + " GB";
        }

        public static void Error(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static void Info(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static bool Ask(IWin32Window owner, string text)
        {
            return MessageBox.Show(owner, text, Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        public static string AppDataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TDCPC"); }
        }
    }

    /// <summary>A password box with a "Show" checkbox.</summary>
    sealed class PasswordBox : FlowLayoutPanel
    {
        public readonly TextBox Box = new TextBox { Width = 200, UseSystemPasswordChar = true, Margin = new Padding(3, 3, 3, 3) };
        readonly CheckBox show = new CheckBox { Text = "Show", AutoSize = true, Margin = new Padding(6, 5, 3, 3) };

        public PasswordBox()
        {
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = false; Margin = new Padding(0);
            show.CheckedChanged += (s, e) => Box.UseSystemPasswordChar = !show.Checked;
            Controls.Add(Box);
            Controls.Add(show);
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value ?? ""; } }
    }

    /// <summary>A path box with a Browse button.</summary>
    sealed class FileBox : FlowLayoutPanel
    {
        public readonly TextBox Box = new TextBox { Width = 380, Margin = new Padding(3) };
        public string Filter = "All files (*.*)|*.*";
        public string Title = "Choose a file";
        public Func<string> InitialDir;

        public FileBox()
        {
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = false; Margin = new Padding(0);
            Controls.Add(Box);
            Controls.Add(Ui.Button("Browse...", (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = Filter, Title = Title })
                {
                    string cur = Box.Text.Trim();
                    if (cur.Length > 0 && File.Exists(cur)) d.InitialDirectory = Path.GetDirectoryName(cur);
                    else if (InitialDir != null && Directory.Exists(InitialDir() ?? "")) d.InitialDirectory = InitialDir();
                    if (d.ShowDialog(FindForm()) == DialogResult.OK) Box.Text = d.FileName;
                }
            }));
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value ?? ""; } }
    }
}
