using System;
using System.IO;
using System.Windows.Forms;

namespace Tdcpc
{
    partial class MainForm
    {
        readonly ListView fileList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, AllowDrop = true, HideSelection = false };
        readonly Label fileTotal = new Label { AutoSize = true, Margin = new Padding(12, 9, 3, 3) };
        string lastFileDir = "";

        TabPage BuildFilesTab()
        {
            var page = new TabPage("Files") { Padding = new Padding(6), UseVisualStyleBackColor = true };
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(Ui.Note("Maps and other files to send with the package (optional): KML / KMZ, GeoTIFF, MBTiles / SQLite maps, overlays, " +
                                   "icon sets, CoT .xml, PDFs, photos... anything ATAK, WinTAK or iTAK can import. Drag files here or use the buttons. " +
                                   "A package can be only files, with no server at all."), 0, 0);
            fileList.Columns.Add("File", 260);
            fileList.Columns.Add("Size", 90, HorizontalAlignment.Right);
            fileList.Columns.Add("Folder", 460);
            t.Controls.Add(fileList, 0, 1);
            var b = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            b.Controls.Add(Ui.Button("Add files...", (s, e) => AddFilesDialog()));
            b.Controls.Add(Ui.Button("Add a folder...", (s, e) => AddFolderDialog()));
            b.Controls.Add(Ui.Button("Remove", (s, e) => RemoveFiles()));
            b.Controls.Add(Ui.Button("Clear", (s, e) => { cfg.Files.Clear(); RefreshFiles(); }));
            b.Controls.Add(fileTotal);
            t.Controls.Add(b, 0, 2);
            page.Controls.Add(t);

            fileList.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            fileList.DragDrop += (s, e) =>
            {
                var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths == null) return;
                foreach (var p in paths)
                {
                    if (Directory.Exists(p)) AddFolder(p);
                    else if (File.Exists(p)) AddFile(p);
                }
                RefreshFiles();
            };
            fileList.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) RemoveFiles(); };
            return page;
        }

        void AddFilesDialog()
        {
            using (var d = new OpenFileDialog
            {
                Multiselect = true, Title = "Add files to the package",
                Filter = "Map and TAK files|*.kml;*.kmz;*.tif;*.tiff;*.mbtiles;*.sqlite;*.gpkg;*.xml;*.cot;*.gpx;*.shp;*.zip;*.pdf;*.jpg;*.png|All files (*.*)|*.*"
            })
            {
                if (Directory.Exists(lastFileDir)) d.InitialDirectory = lastFileDir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                foreach (var f in d.FileNames) AddFile(f);
                lastFileDir = Path.GetDirectoryName(d.FileNames[0]);
                RefreshFiles();
            }
        }

        void AddFolderDialog()
        {
            using (var d = new FolderBrowserDialog { Description = "Add every file in this folder (not subfolders)" })
            {
                if (Directory.Exists(lastFileDir)) d.SelectedPath = lastFileDir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                AddFolder(d.SelectedPath);
                lastFileDir = d.SelectedPath;
                RefreshFiles();
            }
        }

        void AddFolder(string dir)
        {
            foreach (var f in Directory.GetFiles(dir))
            {
                var a = File.GetAttributes(f);
                if ((a & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                AddFile(f);
            }
        }

        void AddFile(string path)
        {
            string full = Path.GetFullPath(path);
            foreach (var f in cfg.Files) if (string.Equals(f, full, StringComparison.OrdinalIgnoreCase)) return;
            cfg.Files.Add(full);
        }

        void RemoveFiles()
        {
            foreach (ListViewItem it in fileList.SelectedItems) cfg.Files.Remove((string)it.Tag);
            RefreshFiles();
        }

        void RefreshFiles()
        {
            fileList.BeginUpdate();
            fileList.Items.Clear();
            long total = 0;
            foreach (var f in cfg.Files)
            {
                long size = File.Exists(f) ? new FileInfo(f).Length : 0;
                total += size;
                var it = new ListViewItem(new[] { Path.GetFileName(f), File.Exists(f) ? Ui.FormatSize(size) : "missing", Path.GetDirectoryName(f) }) { Tag = f };
                if (!File.Exists(f)) it.ForeColor = Ui.Bad;
                fileList.Items.Add(it);
            }
            fileList.EndUpdate();
            fileTotal.Text = cfg.Files.Count == 0 ? "No files." : cfg.Files.Count + " file(s), " + Ui.FormatSize(total);
        }
    }
}
