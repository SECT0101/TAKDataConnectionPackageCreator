using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace Tdcpc
{
    partial class MainForm
    {
        readonly DataGridView batchGrid = new DataGridView
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = true, AllowUserToDeleteRows = true, RowHeadersWidth = 28,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EditMode = DataGridViewEditMode.EditOnEnter,
        };
        readonly TextBox batchOut = new TextBox { Width = 420 };
        const int ColCert = 0, ColBrowse = 1, ColCall = 2, ColTeam = 3, ColRole = 4, ColPw = 5;

        TabPage BuildBatchTab()
        {
            var page = new TabPage("Batch") { Padding = new Padding(6), UseVisualStyleBackColor = true };
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(Ui.Note("One package per person, all with the same servers, files and settings from the other tabs, " +
                                   "but each with their own client certificate, callsign, team and role. Leave the certificate blank for enrollment servers. " +
                                   "A blank certificate password uses the one on the Servers tab. Each package is named after the callsign."), 0, 0);

            batchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Client certificate (.p12)", Width = 300 });
            batchGrid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "...", UseColumnTextForButtonValue = true, Width = 34 });
            batchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Callsign", Width = 130 });
            var team = new DataGridViewComboBoxColumn { HeaderText = "Team", Width = 110, FlatStyle = FlatStyle.Flat };
            team.Items.Add(""); team.Items.AddRange(PackageBuilder.Teams);
            batchGrid.Columns.Add(team);
            var role = new DataGridViewComboBoxColumn { HeaderText = "Role", Width = 130, FlatStyle = FlatStyle.Flat };
            role.Items.Add(""); role.Items.AddRange(PackageBuilder.Roles);
            batchGrid.Columns.Add(role);
            batchGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cert password (blank = Servers tab)", Width = 200 });
            t.Controls.Add(batchGrid, 0, 1);

            var b = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            b.Controls.Add(Ui.Button("Add certificates...", (s, e) => BatchAddCerts()));
            b.Controls.Add(Ui.Button("Import CSV...", (s, e) => BatchImportCsv()));
            b.Controls.Add(Ui.Button("Save CSV template...", (s, e) => BatchSaveTemplate()));
            b.Controls.Add(Ui.Button("Remove selected", (s, e) =>
            {
                foreach (DataGridViewRow r in batchGrid.SelectedRows) if (!r.IsNewRow) batchGrid.Rows.Remove(r);
                SaveBatch();
            }));
            b.Controls.Add(Ui.Button("Clear", (s, e) => { batchGrid.Rows.Clear(); SaveBatch(); }));
            t.Controls.Add(b, 0, 2);

            var o = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            o.Controls.Add(Ui.Label("Save packages to folder:"));
            o.Controls.Add(batchOut);
            o.Controls.Add(Ui.Button("Browse...", (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Folder for the packages" })
                {
                    if (Directory.Exists(batchOut.Text)) d.SelectedPath = batchOut.Text;
                    if (d.ShowDialog(this) == DialogResult.OK) batchOut.Text = d.SelectedPath;
                }
            }));
            var go = Ui.Button("Build All Packages", (s, e) => BuildBatch(), 170);
            go.Font = new System.Drawing.Font(Font, System.Drawing.FontStyle.Bold);
            go.Height = 30;
            o.Controls.Add(go);
            t.Controls.Add(o, 0, 3);
            page.Controls.Add(t);

            batchOut.TextChanged += (s, e) => { if (!loading) cfg.BatchOutputFolder = batchOut.Text.Trim(); };
            batchGrid.CellContentClick += (s, e) =>
            {
                if (e.ColumnIndex != ColBrowse || e.RowIndex < 0) return;
                using (var d = new OpenFileDialog { Filter = "Certificates (*.p12;*.pfx)|*.p12;*.pfx", Title = "Client certificate for this person" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    batchGrid.EndEdit();
                    if (batchGrid.Rows[e.RowIndex].IsNewRow) batchGrid.Rows.Add();
                    var row = batchGrid.Rows[e.RowIndex];
                    row.Cells[ColCert].Value = d.FileName;
                    if (string.IsNullOrEmpty(row.Cells[ColCall].Value as string))
                        row.Cells[ColCall].Value = Path.GetFileNameWithoutExtension(d.FileName);
                    SaveBatch();
                }
            };
            batchGrid.CellFormatting += (s, e) =>
            {
                if (e.ColumnIndex == ColPw && e.Value is string && ((string)e.Value).Length > 0)
                { e.Value = new string('*', ((string)e.Value).Length); e.FormattingApplied = true; }
            };
            batchGrid.EditingControlShowing += (s, e) =>
            {
                var tb = e.Control as TextBox;
                if (tb != null) tb.UseSystemPasswordChar = batchGrid.CurrentCell.ColumnIndex == ColPw;
            };
            batchGrid.CellEndEdit += (s, e) => SaveBatch();
            batchGrid.UserDeletedRow += (s, e) => SaveBatch();
            batchGrid.DataError += (s, e) => { e.ThrowException = false; };
            return page;
        }

        void LoadBatch()
        {
            bool was = loading;
            loading = true;
            batchGrid.Rows.Clear();
            foreach (var r in cfg.BatchRows)
            {
                int i = batchGrid.Rows.Add();
                var row = batchGrid.Rows[i];
                row.Cells[ColCert].Value = r.CertPath;
                row.Cells[ColCall].Value = r.Callsign;
                row.Cells[ColTeam].Value = Array.IndexOf(PackageBuilder.Teams, r.Team) >= 0 ? r.Team : "";
                row.Cells[ColRole].Value = Array.IndexOf(PackageBuilder.Roles, r.Role) >= 0 ? r.Role : "";
                row.Cells[ColPw].Value = r.Password ?? "";
            }
            batchOut.Text = cfg.BatchOutputFolder;
            loading = was;
        }

        void SaveBatch()
        {
            if (loading || batchGrid.Columns.Count == 0) return;
            var rows = new List<BatchRow>();
            foreach (DataGridViewRow row in batchGrid.Rows)
            {
                if (row.IsNewRow) continue;
                var r = new BatchRow
                {
                    CertPath = (row.Cells[ColCert].Value as string ?? "").Trim(),
                    Callsign = (row.Cells[ColCall].Value as string ?? "").Trim(),
                    Team = row.Cells[ColTeam].Value as string ?? "",
                    Role = row.Cells[ColRole].Value as string ?? "",
                    Password = row.Cells[ColPw].Value as string ?? "",
                };
                if (r.CertPath.Length + r.Callsign.Length + r.Team.Length + r.Role.Length == 0) continue;
                rows.Add(r);
            }
            cfg.BatchRows = rows;
            cfg.BatchOutputFolder = batchOut.Text.Trim();
        }

        void BatchAddCerts()
        {
            using (var d = new OpenFileDialog { Multiselect = true, Filter = "Certificates (*.p12;*.pfx)|*.p12;*.pfx", Title = "Pick the client certificates (one per person)" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                SaveBatch();
                foreach (var f in d.FileNames)
                    cfg.BatchRows.Add(new BatchRow { CertPath = f, Callsign = Path.GetFileNameWithoutExtension(f) });
                LoadBatch();
            }
        }

        void BatchImportCsv()
        {
            using (var d = new OpenFileDialog { Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*", Title = "Import a batch list" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SaveBatch();
                    var rows = PackageBuilder.ReadCsv(d.FileName);
                    cfg.BatchRows.AddRange(rows);
                    LoadBatch();
                    SetStatus("Imported " + rows.Count + " row(s).");
                }
                catch (Exception ex) { Ui.Error(this, "Could not read that CSV:\r\n" + ex.Message); }
            }
        }

        void BatchSaveTemplate()
        {
            using (var d = new SaveFileDialog { Filter = "CSV files (*.csv)|*.csv", FileName = "tdcpc_batch.csv", Title = "Save a CSV template" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { PackageBuilder.WriteCsvTemplate(d.FileName); SetStatus("Template saved. Fill it in (Excel works), then Import CSV."); }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            }
        }

        void BuildBatch()
        {
            batchGrid.EndEdit();
            CommitPendingEdits();
            if (cfg.BatchRows.Count == 0) { Ui.Error(this, "Add at least one person to the list first."); return; }
            string dir = batchOut.Text.Trim();
            if (dir.Length == 0 || !Directory.Exists(dir)) { Ui.Error(this, "Choose a folder to save the packages in."); return; }

            var report = new List<string>();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int ok = 0, skipped = 0;
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (var row in cfg.BatchRows)
                {
                    string who = PackageBuilder.BatchName(row);
                    var c = PackageBuilder.ForBatchRow(cfg, row);
                    var problems = new List<string>();
                    bool good = CheckBeforeBuild(c, false, problems);
                    if (!good)
                    {
                        skipped++;
                        report.Add("SKIPPED " + who + ": " + string.Join("; ", problems.ToArray()));
                        continue;
                    }
                    string file = PackageBuilder.SafeName(who);
                    string candidate = file;
                    for (int i = 2; !usedNames.Add(candidate); i++) candidate = file + "_" + i;
                    string path = Path.Combine(dir, candidate + ".zip");
                    SetStatus("Building " + who + "...");
                    Application.DoEvents();
                    try
                    {
                        PackageBuilder.Build(c, path);
                        ok++;
                        report.Add("OK      " + who + " -> " + Path.GetFileName(path) + (problems.Count > 0 ? "  (note: " + string.Join("; ", problems.ToArray()) + ")" : ""));
                    }
                    catch (Exception ex) { skipped++; report.Add("FAILED  " + who + ": " + ex.Message); }
                }
            }
            finally { Cursor = Cursors.Default; }
            lastOutputFolder = dir;
            SetStatus("Batch: " + ok + " built, " + skipped + " skipped.", skipped == 0 ? Ui.Good : Ui.Warn);
            using (var f = new ReportForm("Batch results: " + ok + " built, " + skipped + " skipped", string.Join("\r\n", report.ToArray()), dir))
                f.ShowDialog(this);
        }
    }

    /// <summary>Scrollable text report with an "Open folder" button.</summary>
    sealed class ReportForm : Form
    {
        public ReportForm(string title, string text, string folder)
        {
            Text = title;
            Size = new System.Drawing.Size(760, 420);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            var box = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = text, Font = Ui.Mono };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4) };
            var close = new Button { Text = "Close", DialogResult = DialogResult.OK, Width = 90 };
            bar.Controls.Add(close);
            if (!string.IsNullOrEmpty(folder))
                bar.Controls.Add(Ui.Button("Open folder", (s, e) => { try { System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\""); } catch { } }, 110));
            Controls.Add(box);
            Controls.Add(bar);
            AcceptButton = close;
        }
    }
}
