using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Tdcpc
{
    partial class MainForm : Form
    {
        PackageConfig cfg = new PackageConfig();
        string lastOutputFolder = "";
        bool loading;

        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        readonly TextBox packageName = new TextBox { Width = 300 };
        readonly CheckBox deleteAfter = new CheckBox { Text = "Delete the package from the device after import", AutoSize = true, Margin = new Padding(12, 5, 3, 3) };
        readonly CheckBox showWidget = new CheckBox { Text = "Show the server connection widget (ATAK)", AutoSize = true, Margin = new Padding(12, 5, 3, 3) };
        readonly Label status = new Label { AutoSize = true, Margin = new Padding(6, 9, 3, 3) };
        readonly Label notice = new Label
        {
            AutoSize = true, Margin = new Padding(6, 6, 6, 6), BackColor = Ui.NoticeBack, Padding = new Padding(4),
            Text = "Heads-up: a TAK data package stores the certificate passwords in plain text. Handle the .zip like a key: share it only with the person it is for.",
            MaximumSize = new Size(620, 0)
        };

        public MainForm()
        {
            Text = Program.AppName + " " + Program.Version;
            AutoScaleMode = AutoScaleMode.Font;
            Size = new Size(1000, 760);
            MinimumSize = new Size(880, 620);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildMenu();
            var header = BuildHeader();
            var packageBar = BuildPackageBar();
            var bottom = BuildBottomBar();

            tabs.TabPages.Add(BuildServersTab());
            tabs.TabPages.Add(BuildFilesTab());
            tabs.TabPages.Add(BuildQuickSettingsTab());
            tabs.TabPages.Add(BuildAllSettingsTab());
            tabs.TabPages.Add(BuildBatchTab());
            tabs.TabPages.Add(BuildPreviewTab());
            tabs.TabPages.Add(BuildQrTab());
            tabs.SelectedIndexChanged += (s, e) => OnTabChanged();

            Controls.Add(tabs);
            Controls.Add(packageBar);
            Controls.Add(header);
            Controls.Add(bottom);
            Controls.Add(menu);
            MainMenuStrip = menu;

            packageName.TextChanged += (s, e) => { if (!loading) cfg.PackageName = packageName.Text; };
            deleteAfter.CheckedChanged += (s, e) => { if (!loading) cfg.DeleteAfterImport = deleteAfter.Checked; };
            showWidget.CheckedChanged += (s, e) => { if (!loading) cfg.ShowConnectionWidget = showWidget.Checked; };

            Load += (s, e) => { RestoreLast(); };
            FormClosing += (s, e) => SaveLast();
        }

        // ---------------- layout ----------------

        readonly MenuStrip menu = new MenuStrip();

        void BuildMenu()
        {
            var file = new ToolStripMenuItem("&File");
            file.DropDownItems.Add("&New package", null, (s, e) => NewPackage());
            file.DropDownItems.Add("&Open package (.zip)...", null, (s, e) => OpenPackage());
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("&Load profile...", null, (s, e) => LoadProfile());
            file.DropDownItems.Add("&Save profile...", null, (s, e) => SaveProfile());
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("&Build package...", null, (s, e) => BuildPackage());
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("E&xit", null, (s, e) => Close());
            var help = new ToolStripMenuItem("&Help");
            help.DropDownItems.Add("&How to use", null, (s, e) => ShowHowTo());
            help.DropDownItems.Add("&About", null, (s, e) => { using (var a = new AboutForm()) a.ShowDialog(this); });
            menu.Items.Add(file);
            menu.Items.Add(help);
        }

        Control BuildHeader()
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Ui.OliveDark };
            var logo = new PictureBox { Image = Ui.Resource("logo_small.png"), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(54, 54), Location = new Point(10, 5), BackColor = Color.Transparent };
            var title = new Label { UseMnemonic = false, Text = "TAK DATA CONNECTION PACKAGE CREATOR", ForeColor = Ui.Tan, AutoSize = true, Location = new Point(72, 10), BackColor = Color.Transparent };
            title.Font = new Font(Ui.Mono.FontFamily, 15f, FontStyle.Bold);
            var sub = new Label { UseMnemonic = false, Text = "> TDCPC v" + Program.Version + "_   servers  |  certificates  |  settings  |  maps & files", ForeColor = Ui.TanLight, AutoSize = true, Location = new Point(74, 38), BackColor = Color.Transparent, Font = Ui.Mono };
            p.Controls.Add(logo); p.Controls.Add(title); p.Controls.Add(sub);
            return p;
        }

        Control BuildPackageBar()
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 6, 6, 2), WrapContents = true };
            f.Controls.Add(Ui.Label("Package name:"));
            f.Controls.Add(packageName);
            f.Controls.Add(deleteAfter);
            f.Controls.Add(showWidget);
            return f;
        }

        Control BuildBottomBar()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, Padding = new Padding(4) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var build = new Button { Text = "Build Package...", Width = 150, Height = 34, UseVisualStyleBackColor = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(6) };
            build.Click += (s, e) => BuildPackage();
            t.Controls.Add(notice, 0, 0);
            t.Controls.Add(status, 1, 0);
            t.Controls.Add(build, 2, 0);
            AcceptButton = null;
            return t;
        }

        void SetStatus(string text, Color? color = null)
        {
            status.Text = text;
            status.ForeColor = color ?? SystemColors.ControlText;
        }

        void OnTabChanged()
        {
            var page = tabs.SelectedTab;
            if (page == quickTab) LoadQuickSettings();
            else if (page == allTab) RefreshAllSettings();
            else if (page == previewTab) RefreshPreview();
            else if (page == qrTab) RefreshQrServers();
        }

        // ---------------- whole-config load ----------------

        void LoadConfigIntoUi()
        {
            loading = true;
            try
            {
                packageName.Text = cfg.PackageName;
                deleteAfter.Checked = cfg.DeleteAfterImport;
                showWidget.Checked = cfg.ShowConnectionWidget;
                RefreshServerList(0);
                RefreshFiles();
                LoadQuickSettings();
                RefreshAllSettings();
                LoadBatch();
            }
            finally { loading = false; }
        }

        void NewPackage()
        {
            if (!Ui.Ask(this, "Start a new, empty package? Anything not saved as a profile will be cleared.")) return;
            cfg = new PackageConfig();
            LoadConfigIntoUi();
            SetStatus("New package.");
        }

        void OpenPackage()
        {
            using (var d = new OpenFileDialog { Filter = "Data packages (*.zip;*.dpk)|*.zip;*.dpk|All files (*.*)|*.*", Title = "Open a TAK data package" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string dir = Path.Combine(Path.Combine(Path.GetTempPath(), "TDCPC"), "open_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    var notes = new List<string>();
                    var opened = PackageBuilder.Open(d.FileName, dir, notes);
                    opened.BatchRows = cfg.BatchRows;
                    opened.BatchOutputFolder = cfg.BatchOutputFolder;
                    cfg = opened;
                    LoadConfigIntoUi();
                    string msg = "Opened " + Path.GetFileName(d.FileName) + ": " + cfg.Servers.Count + " server(s), " + cfg.Files.Count + " file(s), " + cfg.Settings.Count + " setting(s).";
                    if (notes.Count > 0) msg += "\r\n\r\n" + string.Join("\r\n", notes.ToArray());
                    msg += "\r\n\r\nThe package's files were copied to a temporary folder; your original .zip is not changed. Build to save a new package.";
                    Ui.Info(this, msg);
                    SetStatus("Opened " + Path.GetFileName(d.FileName));
                }
                catch (Exception ex)
                {
                    Ui.Error(this, "Could not open that package:\r\n" + ex.Message);
                }
            }
        }

        void LoadProfile()
        {
            using (var d = new OpenFileDialog { Filter = "TDCPC profiles (*.tdcpc)|*.tdcpc|All files (*.*)|*.*", Title = "Load a profile", InitialDirectory = ProfilesDir() })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    cfg = PackageConfig.Load(d.FileName);
                    LoadConfigIntoUi();
                    SetStatus("Loaded profile " + Path.GetFileNameWithoutExtension(d.FileName) + ". Enter the certificate passwords on the Servers tab.");
                }
                catch (Exception ex) { Ui.Error(this, "Could not load that profile:\r\n" + ex.Message); }
            }
        }

        void SaveProfile()
        {
            string name = PackageBuilder.SafeName(cfg.PackageName.Length > 0 ? cfg.PackageName : "profile");
            using (var d = new SaveFileDialog { Filter = "TDCPC profiles (*.tdcpc)|*.tdcpc", FileName = name + ".tdcpc", Title = "Save a profile", InitialDirectory = ProfilesDir() })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    PackageConfig.Save(cfg, d.FileName);
                    SetStatus("Profile saved (passwords are never saved).", Ui.Good);
                }
                catch (Exception ex) { Ui.Error(this, "Could not save the profile:\r\n" + ex.Message); }
            }
        }

        static string ProfilesDir()
        {
            string d = Path.Combine(Ui.AppDataDir, "Profiles");
            try { Directory.CreateDirectory(d); } catch { }
            return d;
        }

        // ---------------- remember last entries (no passwords) ----------------

        string LastPath { get { return Path.Combine(Ui.AppDataDir, "last.tdcpc"); } }
        string LastFolderPath { get { return Path.Combine(Ui.AppDataDir, "lastfolder.txt"); } }

        void RestoreLast()
        {
            try
            {
                if (File.Exists(LastPath)) cfg = PackageConfig.Load(LastPath);
                // files that live in an old temp folder are gone; drop them quietly
                cfg.Files.RemoveAll(f => !File.Exists(f));
                foreach (var s in cfg.Servers)
                {
                    if (s.CaCertPath.Length > 0 && !File.Exists(s.CaCertPath)) s.CaCertPath = "";
                    if (s.ClientCertPath.Length > 0 && !File.Exists(s.ClientCertPath)) s.ClientCertPath = "";
                }
                if (File.Exists(LastFolderPath)) lastOutputFolder = File.ReadAllText(LastFolderPath).Trim();
            }
            catch { cfg = new PackageConfig(); }
            LoadConfigIntoUi();
            SetStatus(cfg.Servers.Count + cfg.Files.Count > 0 ? "Restored your last entries. Passwords are not remembered; enter them again." : "Ready.");
        }

        void SaveLast()
        {
            try
            {
                PackageConfig.Save(cfg, LastPath);
                File.WriteAllText(LastFolderPath, lastOutputFolder ?? "");
            }
            catch { }
        }

        // ---------------- build ----------------

        bool CheckBeforeBuild(PackageConfig c, bool interactive, List<string> problemsOut)
        {
            var errors = PackageBuilder.Validate(c);
            if (errors.Count > 0)
            {
                if (problemsOut != null) problemsOut.AddRange(errors);
                if (interactive) Ui.Error(this, "Please fix these first:\r\n\r\n- " + string.Join("\r\n- ", errors.ToArray()));
                return false;
            }
            var warnings = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in c.Servers)
            {
                if (!s.UsesTls) continue;
                CheckCert(s.CaCertPath, s.CaPassword, s.Description + " - CA trust store", warnings, seen);
                if (s.Auth == AuthMode.ClientCertificate)
                    CheckCert(s.ClientCertPath, s.ClientPassword, s.Description + " - client certificate", warnings, seen);
            }
            if (warnings.Count == 0) return true;
            if (problemsOut != null) problemsOut.AddRange(warnings);
            if (!interactive) return !warnings.Exists(w => w.Contains("WRONG PASSWORD"));
            return Ui.Ask(this, "Check these before you hand the package out:\r\n\r\n- " + string.Join("\r\n- ", warnings.ToArray()) +
                          "\r\n\r\nA wrong password means ATAK cannot import the certificate.\r\n\r\nBuild the package anyway?");
        }

        static void CheckCert(string path, string pw, string label, List<string> warnings, HashSet<string> seen)
        {
            if (!seen.Add(path + "\n" + pw)) return;
            var r = Pkcs12.Check(path, pw);
            if (r.IsProblem) warnings.Add(label + ": " + r.Summary());
        }

        void BuildPackage()
        {
            CommitPendingEdits();
            if (!CheckBeforeBuild(cfg, true, null)) return;
            string name = cfg.PackageName.Trim().Length > 0 ? cfg.PackageName.Trim() : (cfg.Servers.Count > 0 ? cfg.Servers[0].Description.Trim() : "DataPackage");
            using (var d = new SaveFileDialog { Filter = "Data package (*.zip)|*.zip", FileName = PackageBuilder.SafeName(name) + ".zip", Title = "Save the data package", OverwritePrompt = true })
            {
                if (Directory.Exists(lastOutputFolder)) d.InitialDirectory = lastOutputFolder;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    SetStatus("Building...");
                    Application.DoEvents();
                    PackageBuilder.Build(cfg, d.FileName);
                    lastOutputFolder = Path.GetDirectoryName(d.FileName);
                    SaveLast();
                    SetStatus("Saved " + Path.GetFileName(d.FileName) + " (" + Ui.FormatSize(new FileInfo(d.FileName).Length) + ")", Ui.Good);
                    Cursor = Cursors.Default;
                    if (Ui.Ask(this, "Package saved:\r\n" + d.FileName + "\r\n\r\nImport it in ATAK, WinTAK or iTAK (Import Manager / Data Packages). Open the folder now?"))
                        ShowInFolder(d.FileName);
                }
                catch (Exception ex)
                {
                    Cursor = Cursors.Default;
                    SetStatus("Build failed.", Ui.Bad);
                    Ui.Error(this, "The package could not be built:\r\n" + ex.Message);
                }
            }
        }

        static void ShowInFolder(string path)
        {
            try { Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { }
        }

        /// <summary>Push any half-typed edits (text boxes) into cfg before building or previewing.</summary>
        void CommitPendingEdits()
        {
            SaveServerEditor();
            SaveQuickSettings();
            SaveBatch();
        }

        void ShowHowTo()
        {
            Ui.Info(this,
                "1. Servers: add each TAK Server. Pick the CA trust store, then either the user's client certificate or enrollment (user name + password, typed on the device or here).\r\n\r\n" +
                "2. Files (optional): add maps (KML/KMZ, GeoTIFF, MBTiles), overlays, icon sets or anything else to send.\r\n\r\n" +
                "3. Quick Settings / All Settings (optional): set callsign, team, role, units and any ATAK setting. Lock greys a setting out on the device; Hide removes it from the menu.\r\n\r\n" +
                "4. Build Package: saves one .zip. Import it on the device (ATAK: Import Manager > Local SD; WinTAK: Data Package Manager; iTAK: open the file in iTAK).\r\n\r\n" +
                "Batch: one package per person, each with their own certificate, callsign, team and role.\r\n" +
                "QR Code: lets iTAK or ATAK add a server by scanning.\r\n" +
                "Profiles (File menu) keep everything except passwords for next time.");
        }
    }
}
