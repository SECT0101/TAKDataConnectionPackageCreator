using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Tdcpc
{
    partial class MainForm
    {
        // ======================= Preview =======================

        TabPage previewTab;
        readonly TextBox previewBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        readonly CheckBox previewShowPw = new CheckBox { Text = "Show passwords", AutoSize = true, Margin = new Padding(12, 6, 3, 3) };

        TabPage BuildPreviewTab()
        {
            previewTab = new TabPage("Preview") { Padding = new Padding(6), UseVisualStyleBackColor = true };
            previewBox.Font = Ui.Mono;
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            bar.Controls.Add(Ui.Note("Exactly what goes into the .zip: the file list, the manifest and the ATAK preferences file."));
            bar.Controls.Add(previewShowPw);
            bar.Controls.Add(Ui.Button("Refresh", (s, e) => RefreshPreview()));
            previewShowPw.CheckedChanged += (s, e) => RefreshPreview();
            previewTab.Controls.Add(previewBox);
            previewTab.Controls.Add(bar);
            return previewTab;
        }

        void RefreshPreview()
        {
            CommitPendingEdits();
            var sb = new StringBuilder();
            var errors = PackageBuilder.Validate(cfg);
            if (errors.Count > 0)
            {
                sb.Append("Still to fix before building:\r\n");
                foreach (var e in errors) sb.Append("  - ").Append(e).Append("\r\n");
                sb.Append("\r\n");
            }
            BuiltPackage plan;
            try { plan = PackageBuilder.Plan(cfg); }
            catch (Exception ex) { previewBox.Text = sb + "Preview not available: " + ex.Message; return; }

            sb.Append("=== Files in the .zip ===\r\n");
            sb.Append("  MANIFEST/manifest.xml\r\n");
            if (plan.PrefEntry != null) sb.Append("  ").Append(plan.PrefEntry).Append("\r\n");
            long total = 0;
            foreach (var e in plan.Entries)
            {
                long size = File.Exists(e.Value) ? new FileInfo(e.Value).Length : 0;
                total += size;
                sb.Append("  ").Append(e.Key.PadRight(48)).Append(Ui.FormatSize(size).PadLeft(10)).Append("    from ").Append(e.Value).Append("\r\n");
            }
            sb.Append("  (about ").Append(Ui.FormatSize(total)).Append(" before compression)\r\n\r\n");
            sb.Append("=== MANIFEST/manifest.xml ===\r\n").Append(plan.Manifest.Replace("\n", "\r\n")).Append("\r\n");
            if (plan.Pref != null)
            {
                string pref = plan.Pref;
                if (!previewShowPw.Checked)
                    pref = Regex.Replace(pref, "(key=\"[A-Za-z]*([Pp]assword|token)[0-9]*\"[^>]*>)([^<]*)(</entry>)",
                        m => m.Groups[1].Value + (m.Groups[3].Value.Length > 0 ? "********" : "") + m.Groups[4].Value);
                sb.Append("=== ").Append(plan.PrefEntry).Append(" ===\r\n").Append(pref.Replace("\n", "\r\n"));
            }
            previewBox.Text = sb.ToString();
        }

        // ======================= QR Code =======================

        TabPage qrTab;
        readonly ComboBox qrServer = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
        readonly PictureBox qrItak = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(260, 260), BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
        readonly PictureBox qrAtak = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(260, 260), BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
        readonly Label qrItakText = new Label { AutoSize = true, MaximumSize = new Size(300, 0) };
        readonly Label qrAtakText = new Label { AutoSize = true, MaximumSize = new Size(300, 0) };
        readonly TextBox qrUser = new TextBox { Width = 160 };
        readonly PasswordBox qrPass = new PasswordBox();
        string qrItakData, qrAtakData;

        TabPage BuildQrTab()
        {
            qrTab = new TabPage("QR Code") { Padding = new Padding(6), UseVisualStyleBackColor = true, AutoScroll = true };
            var g = Ui.Grid(1);
            g.Controls.Add(Ui.Note("Let a phone add a server by scanning: in iTAK or ATAK, add a new server connection and use its QR scan option. " +
                                   "A QR code holds no certificates: the device enrolls with the server's user name and password (TAK Server enrollment, port 8446)."));
            var pick = Ui.Flow();
            pick.Controls.Add(Ui.Label("Server:"));
            pick.Controls.Add(qrServer);
            g.Controls.Add(pick);

            var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
            var left = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(3, 3, 30, 3) };
            left.Controls.Add(new Label { Text = "iTAK", AutoSize = true, Font = new Font(Font.FontFamily, 11f, FontStyle.Bold) });
            left.Controls.Add(Narrow(Ui.Note("Name, address, port and protocol. iTAK then asks for the user name and password.")));
            left.Controls.Add(qrItak);
            left.Controls.Add(qrItakText);
            left.Controls.Add(Ui.Button("Save as PNG...", (s, e) => SaveQr(qrItakData, "iTAK")));
            var right = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            right.Controls.Add(new Label { Text = "ATAK", AutoSize = true, Font = new Font(Font.FontFamily, 11f, FontStyle.Bold) });
            right.Controls.Add(Narrow(Ui.Note("ATAK's enrollment link needs a user name and password. They are not saved anywhere, " +
                                       "but anyone who scans the code can read them.")));
            var cred = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
            cred.Controls.Add(Ui.Label("User name:"), 0, 0); cred.Controls.Add(qrUser, 1, 0);
            cred.Controls.Add(Ui.Label("Password:"), 0, 1); cred.Controls.Add(qrPass, 1, 1);
            right.Controls.Add(cred);
            right.Controls.Add(qrAtak);
            right.Controls.Add(qrAtakText);
            right.Controls.Add(Ui.Button("Save as PNG...", (s, e) => SaveQr(qrAtakData, "ATAK")));
            row.Controls.Add(left, 0, 0);
            row.Controls.Add(right, 1, 0);
            g.Controls.Add(row);
            qrTab.Controls.Add(g);

            qrServer.SelectedIndexChanged += (s, e) => UpdateQr();
            qrUser.TextChanged += (s, e) => UpdateQr();
            qrPass.Box.TextChanged += (s, e) => UpdateQr();
            return qrTab;
        }

        static Control Narrow(Label l) { l.MaximumSize = new Size(300, 0); return l; }

        void RefreshQrServers()
        {
            SaveServerEditor();
            int keep = qrServer.SelectedIndex;
            qrServer.Items.Clear();
            foreach (var s in cfg.Servers) qrServer.Items.Add(ServerText(s));
            if (qrServer.Items.Count > 0) qrServer.SelectedIndex = Math.Max(0, Math.Min(keep, qrServer.Items.Count - 1));
            else UpdateQr();
        }

        void UpdateQr()
        {
            qrItakData = qrAtakData = null;
            SetQr(qrItak, null); SetQr(qrAtak, null);
            int i = qrServer.SelectedIndex;
            if (i < 0 || i >= cfg.Servers.Count)
            {
                qrItakText.Text = "Add a server on the Servers tab first.";
                qrAtakText.Text = "";
                return;
            }
            var s = cfg.Servers[i];
            if (s.Host.Trim().Length == 0) { qrItakText.Text = "This server has no address yet."; qrAtakText.Text = ""; return; }

            // iTAK quick connect: description,host,port,protocol (ssl or tcp only; no commas allowed)
            string desc = s.Description.Replace(",", " ").Trim();
            string proto = s.Protocol == "tcp" ? "tcp" : "ssl";
            qrItakData = desc + "," + s.Host.Trim() + "," + s.Port + "," + proto;
            SetQr(qrItak, qrItakData);
            qrItakText.Text = qrItakData;

            string user = qrUser.Text.Trim(), pw = qrPass.Text;
            if (user.Length == 0 || pw.Length == 0)
            {
                qrAtakText.Text = "Enter a user name and password to make the ATAK code.";
                return;
            }
            qrAtakData = "tak://com.atakmap.app/enroll?host=" + Uri.EscapeDataString(s.Host.Trim()) +
                         "&username=" + Uri.EscapeDataString(user) + "&token=" + Uri.EscapeDataString(pw);
            SetQr(qrAtak, qrAtakData);
            qrAtakText.Text = "tak://com.atakmap.app/enroll?host=" + s.Host.Trim() + "&username=" + user + "&token=********";
        }

        static void SetQr(PictureBox box, string data)
        {
            var old = box.Image;
            box.Image = data == null ? null : QrCode.EncodeText(data, QrCode.Ecc.Medium).ToBitmap(8);
            if (old != null) old.Dispose();
        }

        void SaveQr(string data, string which)
        {
            if (data == null) { Ui.Error(this, "There is no " + which + " QR code to save yet."); return; }
            int i = qrServer.SelectedIndex;
            string name = PackageBuilder.SafeName(i >= 0 && i < cfg.Servers.Count ? cfg.Servers[i].Description : "server") + "_" + which + "_QR.png";
            using (var d = new SaveFileDialog { Filter = "PNG image (*.png)|*.png", FileName = name, Title = "Save the QR code" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                using (var bmp = QrCode.EncodeText(data, QrCode.Ecc.Medium).ToBitmap(12))
                    bmp.Save(d.FileName, ImageFormat.Png);
                SetStatus("QR code saved.", Ui.Good);
            }
        }
    }
}
