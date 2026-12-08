using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Tdcpc
{
    partial class MainForm
    {
        readonly ListBox serverList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        Panel serverEditor;
        readonly TextBox svDesc = new TextBox { Width = 260 };
        readonly TextBox svHost = new TextBox { Width = 260 };
        readonly NumericUpDown svPort = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = 8089, Width = 80 };
        readonly ComboBox svProto = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        readonly RadioButton svAuthCert = new RadioButton { Text = "Client certificate (.p12 for this user)", AutoSize = true };
        readonly RadioButton svAuthEnroll = new RadioButton { Text = "Certificate enrollment (user name + password)", AutoSize = true };
        readonly FileBox svCa = new FileBox { Filter = "Certificates (*.p12;*.pfx)|*.p12;*.pfx;*.P12;*.PFX|All files (*.*)|*.*", Title = "Choose the CA trust store (.p12)" };
        readonly PasswordBox svCaPw = new PasswordBox();
        readonly Label svCaStatus = new Label { AutoSize = true, Margin = new Padding(3, 2, 3, 6) };
        readonly FileBox svClient = new FileBox { Filter = "Certificates (*.p12;*.pfx)|*.p12;*.pfx;*.P12;*.PFX|All files (*.*)|*.*", Title = "Choose the client certificate (.p12)" };
        readonly PasswordBox svClientPw = new PasswordBox();
        readonly Label svClientStatus = new Label { AutoSize = true, Margin = new Padding(3, 2, 3, 6) };
        readonly TextBox svUser = new TextBox { Width = 200 };
        readonly PasswordBox svEnrollPw = new PasswordBox();
        Control rowClient, rowClientPw, rowClientStatus, rowUser, rowEnrollPw, rowEnrollNote, rowCa, rowCaPw, rowCaStatus, rowAuth;
        int editing = -1;
        readonly Timer certTimer = new Timer { Interval = 600 };

        TabPage BuildServersTab()
        {
            var page = new TabPage("Servers") { Padding = new Padding(6), UseVisualStyleBackColor = true };
            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // left: list + buttons
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(Ui.Label("Server connections in this package:"), 0, 0);
            left.Controls.Add(serverList, 0, 1);
            var btns = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            btns.Controls.Add(Ui.Button("Add", (s, e) => AddServer(false), 70));
            btns.Controls.Add(Ui.Button("Copy", (s, e) => AddServer(true), 70));
            btns.Controls.Add(Ui.Button("Remove", (s, e) => RemoveServer(), 70));
            btns.Controls.Add(Ui.Button("Up", (s, e) => MoveServer(-1), 70));
            btns.Controls.Add(Ui.Button("Down", (s, e) => MoveServer(1), 70));
            left.Controls.Add(btns, 0, 2);
            split.Controls.Add(left, 0, 0);

            // right: editor
            serverEditor = new Panel { Dock = DockStyle.Fill };
            var g = Ui.Grid(2);
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            svProto.Items.AddRange(new object[] { "ssl  (TLS, port 8089)", "tcp  (no encryption, port 8087)", "quic (ATAK 5.x, port 8090)" });

            Add(g, "Connection name:", svDesc);
            Add(g, "Server address:", svHost);
            g.Controls.Add(new Label(), 0, g.RowCount); g.Controls.Add(Ui.Note("Host name or IP only, e.g. tak.example.com or 203.0.113.10"), 1, g.RowCount++);
            var portRow = Ui.Flow();
            portRow.Controls.Add(svPort);
            portRow.Controls.Add(Ui.Label("  Protocol:"));
            portRow.Controls.Add(svProto);
            Add(g, "Port:", portRow);
            var authRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            authRow.Controls.Add(svAuthCert);
            authRow.Controls.Add(svAuthEnroll);
            rowAuth = Add(g, "Sign-in:", authRow);

            svCa.InitialDir = () => lastCertDir;
            svClient.InitialDir = () => lastCertDir;
            rowCa = Add(g, "CA trust store:", svCa);
            rowCaPw = Add(g, "CA password:", svCaPw);
            rowCaStatus = Add(g, "", svCaStatus);
            rowClient = Add(g, "Client certificate:", svClient);
            rowClientPw = Add(g, "Client password:", svClientPw);
            rowClientStatus = Add(g, "", svClientStatus);
            rowUser = Add(g, "User name (optional):", svUser);
            rowEnrollPw = Add(g, "Password (optional):", svEnrollPw);
            rowEnrollNote = Add(g, "", Ui.Note("Leave these blank and ATAK asks each person for their own user name and password when it connects. " +
                                                "Whatever you type here is stored in the package in plain text."));
            serverEditor.Controls.Add(g);
            split.Controls.Add(serverEditor, 1, 0);
            page.Controls.Add(split);

            serverList.SelectedIndexChanged += (s, e) => { if (!loading) { SaveServerEditor(); ShowServer(serverList.SelectedIndex); } };
            EventHandler changed = (s, e) => { if (!loading) { SaveServerEditor(); UpdateServerListText(); } };
            svDesc.TextChanged += changed; svHost.TextChanged += changed; svUser.TextChanged += changed;
            svEnrollPw.Box.TextChanged += changed;
            svPort.ValueChanged += changed;
            svProto.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                // follow the usual port when the user hasn't picked their own
                int p = (int)svPort.Value;
                if (p == 8089 || p == 8087 || p == 8090)
                    svPort.Value = svProto.SelectedIndex == 1 ? 8087 : svProto.SelectedIndex == 2 ? 8090 : 8089;
                SaveServerEditor(); UpdateAuthRows(); UpdateServerListText();
            };
            svAuthCert.CheckedChanged += (s, e) => { if (!loading) { SaveServerEditor(); UpdateAuthRows(); } };
            EventHandler certChanged = (s, e) => { if (!loading) { SaveServerEditor(); certTimer.Stop(); certTimer.Start(); } };
            svCa.Box.TextChanged += certChanged; svCaPw.Box.TextChanged += certChanged;
            svClient.Box.TextChanged += certChanged; svClientPw.Box.TextChanged += certChanged;
            certTimer.Tick += (s, e) => { certTimer.Stop(); UpdateCertStatus(); };

            ShowServer(-1);
            return page;
        }

        string lastCertDir = "";

        static Control Add(TableLayoutPanel g, string label, Control c)
        {
            int r = g.RowCount;
            var l = Ui.Label(label);
            g.Controls.Add(l, 0, r);
            g.Controls.Add(c, 1, r);
            g.RowCount = r + 1;
            c.Tag = l;
            return c;
        }

        static void ShowRow(Control c, bool visible)
        {
            c.Visible = visible;
            var l = c.Tag as Control;
            if (l != null) l.Visible = visible;
        }

        void RefreshServerList(int select)
        {
            bool was = loading;
            loading = true;
            serverList.Items.Clear();
            foreach (var s in cfg.Servers) serverList.Items.Add(ServerText(s));
            if (cfg.Servers.Count > 0)
            {
                select = Math.Max(0, Math.Min(select, cfg.Servers.Count - 1));
                serverList.SelectedIndex = select;
            }
            loading = was;
            ShowServer(cfg.Servers.Count > 0 ? serverList.SelectedIndex : -1);
        }

        static string ServerText(ServerConfig s)
        {
            string name = s.Description.Trim().Length > 0 ? s.Description.Trim() : "(new server)";
            return name + "  -  " + (s.Host.Trim().Length > 0 ? s.ConnectString : "no address yet");
        }

        void UpdateServerListText()
        {
            if (editing < 0 || editing >= cfg.Servers.Count || editing >= serverList.Items.Count) return;
            bool was = loading;
            loading = true;
            string t = ServerText(cfg.Servers[editing]);
            if ((string)serverList.Items[editing] != t) serverList.Items[editing] = t;
            loading = was;
        }

        void ShowServer(int index)
        {
            editing = index;
            bool has = index >= 0 && index < cfg.Servers.Count;
            serverEditor.Enabled = has;
            bool was = loading;
            loading = true;
            var s = has ? cfg.Servers[index] : new ServerConfig();
            svDesc.Text = s.Description;
            svHost.Text = s.Host;
            svPort.Value = Math.Max(1, Math.Min(65535, s.Port));
            svProto.SelectedIndex = s.Protocol == "tcp" ? 1 : s.Protocol == "quic" ? 2 : 0;
            svAuthCert.Checked = s.Auth != AuthMode.Enrollment;
            svAuthEnroll.Checked = s.Auth == AuthMode.Enrollment;
            svCa.Text = s.CaCertPath; svCaPw.Text = s.CaPassword;
            svClient.Text = s.ClientCertPath; svClientPw.Text = s.ClientPassword;
            svUser.Text = s.Username; svEnrollPw.Text = s.EnrollPassword;
            loading = was;
            UpdateAuthRows();
            UpdateCertStatus();
        }

        void SaveServerEditor()
        {
            if (editing < 0 || editing >= cfg.Servers.Count) return;
            var s = cfg.Servers[editing];
            s.Description = svDesc.Text;
            s.Host = svHost.Text.Trim();
            s.Port = (int)svPort.Value;
            s.Protocol = svProto.SelectedIndex == 1 ? "tcp" : svProto.SelectedIndex == 2 ? "quic" : "ssl";
            s.Auth = !s.UsesTls ? AuthMode.None : (svAuthEnroll.Checked ? AuthMode.Enrollment : AuthMode.ClientCertificate);
            s.CaCertPath = svCa.Text.Trim(); s.CaPassword = svCaPw.Text;
            s.ClientCertPath = svClient.Text.Trim(); s.ClientPassword = svClientPw.Text;
            s.Username = svUser.Text.Trim(); s.EnrollPassword = svEnrollPw.Text;
            if (File.Exists(s.ClientCertPath)) lastCertDir = Path.GetDirectoryName(s.ClientCertPath);
            else if (File.Exists(s.CaCertPath)) lastCertDir = Path.GetDirectoryName(s.CaCertPath);
        }

        void UpdateAuthRows()
        {
            bool tls = svProto.SelectedIndex != 1;
            bool enroll = svAuthEnroll.Checked;
            serverEditor.SuspendLayout();
            ShowRow(rowAuth, tls);
            ShowRow(rowCa, tls); ShowRow(rowCaPw, tls); ShowRow(rowCaStatus, tls);
            ShowRow(rowClient, tls && !enroll); ShowRow(rowClientPw, tls && !enroll); ShowRow(rowClientStatus, tls && !enroll);
            ShowRow(rowUser, tls && enroll); ShowRow(rowEnrollPw, tls && enroll); ShowRow(rowEnrollNote, tls && enroll);
            serverEditor.ResumeLayout();
        }

        void UpdateCertStatus()
        {
            SetCertLabel(svCaStatus, svCa.Text.Trim(), svCaPw.Text);
            SetCertLabel(svClientStatus, svClient.Text.Trim(), svClientPw.Text);
        }

        static void SetCertLabel(Label l, string path, string pw)
        {
            if (path.Length == 0) { l.Text = ""; return; }
            if (!File.Exists(path)) { l.Text = "File not found"; l.ForeColor = Ui.Bad; return; }
            var r = Pkcs12.Check(path, pw);
            string who = string.IsNullOrEmpty(r.Subject) ? "" : "  (" + r.Subject + ")";
            l.Text = r.Summary() + who;
            l.ForeColor = r.Password == PasswordResult.Wrong ? Ui.Bad : r.IsProblem ? Ui.Warn : r.Password == PasswordResult.Ok ? Ui.Good : SystemColors.ControlText;
        }

        void AddServer(bool copy)
        {
            SaveServerEditor();
            ServerConfig s;
            if (copy && editing >= 0 && editing < cfg.Servers.Count)
            {
                s = cfg.Servers[editing].Clone();
                s.Description = s.Description + " (copy)";
            }
            else
            {
                s = new ServerConfig { Description = cfg.Servers.Count == 0 ? "TAK Server" : "TAK Server " + (cfg.Servers.Count + 1) };
                if (cfg.Servers.Count > 0)
                {
                    // new servers usually share the first one's certificates
                    var f = cfg.Servers[0];
                    s.CaCertPath = f.CaCertPath; s.CaPassword = f.CaPassword;
                    s.ClientCertPath = f.ClientCertPath; s.ClientPassword = f.ClientPassword; s.Auth = f.Auth;
                }
            }
            cfg.Servers.Add(s);
            RefreshServerList(cfg.Servers.Count - 1);
            svDesc.Focus();
            svDesc.SelectAll();
        }

        void RemoveServer()
        {
            if (editing < 0 || editing >= cfg.Servers.Count) return;
            cfg.Servers.RemoveAt(editing);
            int sel = editing;
            editing = -1;
            RefreshServerList(sel);
        }

        void MoveServer(int dir)
        {
            SaveServerEditor();
            int i = editing, j = editing + dir;
            if (i < 0 || j < 0 || j >= cfg.Servers.Count) return;
            var t = cfg.Servers[i]; cfg.Servers[i] = cfg.Servers[j]; cfg.Servers[j] = t;
            editing = -1;
            RefreshServerList(j);
        }
    }
}
