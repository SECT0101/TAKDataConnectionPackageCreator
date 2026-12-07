using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Tdcpc
{
    partial class MainForm
    {
        // ======================= Quick Settings =======================

        TabPage quickTab;
        static readonly string[] QuickKeys =
        {
            "locationCallsign", "locationTeam", "atakRoleType", "locationUnitType",
            "coord_display_pref", "alt_display_pref", "rab_rng_units_pref", "speed_unit_pref", "alt_unit_pref",
            "rab_brg_units_pref", "rab_north_ref_pref",
            "locationReportingStrategy", "constantReportingRateReliable",
            "atakScreenLock", "largeTextMode", "deviceProfileEnableOnConnect",
        };

        sealed class QuickRow { public AtakPref Pref; public Control Value; public CheckBox Lock, Hide; }
        readonly List<QuickRow> quickRows = new List<QuickRow>();
        const string NotSet = "(don't change)";

        TabPage BuildQuickSettingsTab()
        {
            quickTab = new TabPage("Quick Settings") { Padding = new Padding(6), UseVisualStyleBackColor = true, AutoScroll = true };
            var g = Ui.Grid(4);
            var intro = Ui.Note("Common ATAK settings. Anything left at \"" + NotSet + "\" stays as it is on the device. " +
                                "Lock = greyed out on the device; Hide = removed from its settings menu. " +
                                "These are ATAK settings: WinTAK and iTAK use the server and certificates but ignore most of them. " +
                                "For a different callsign/team/role per person, use the Batch tab.");
            g.Controls.Add(intro, 0, 0);
            g.SetColumnSpan(intro, 4);
            g.RowCount = 1;
            var hdr = new Font(Font, FontStyle.Bold);
            g.Controls.Add(new Label { Text = "Setting", AutoSize = true, Font = hdr, Margin = new Padding(3, 6, 12, 3) }, 0, 1);
            g.Controls.Add(new Label { Text = "Value", AutoSize = true, Font = hdr, Margin = new Padding(3, 6, 3, 3) }, 1, 1);
            g.Controls.Add(new Label { Text = "Lock", AutoSize = true, Font = hdr, Margin = new Padding(12, 6, 3, 3) }, 2, 1);
            g.Controls.Add(new Label { Text = "Hide", AutoSize = true, Font = hdr, Margin = new Padding(6, 6, 3, 3) }, 3, 1);
            g.RowCount = 2;

            foreach (string key in QuickKeys)
            {
                var p = AtakPrefs.Find(key);
                if (p == null) continue;
                var row = new QuickRow { Pref = p };
                if (p.Kind == PrefKind.Text)
                {
                    var tb = new TextBox { Width = 220 };
                    tb.TextChanged += (s, e) => { if (!loading) SaveQuickSettings(); };
                    row.Value = tb;
                }
                else
                {
                    var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
                    cb.Items.Add(NotSet);
                    if (p.Kind == PrefKind.Bool) { cb.Items.Add("On"); cb.Items.Add("Off"); }
                    else foreach (var en in p.Entries) cb.Items.Add(en);
                    cb.SelectedIndexChanged += (s, e) => { if (!loading) SaveQuickSettings(); };
                    row.Value = cb;
                }
                row.Lock = new CheckBox { AutoSize = true, Margin = new Padding(18, 6, 3, 3), Enabled = p.CanLock };
                row.Hide = new CheckBox { AutoSize = true, Margin = new Padding(10, 6, 3, 3), Enabled = p.CanLock };
                row.Lock.CheckedChanged += (s, e) => { if (!loading) SaveQuickSettings(); };
                row.Hide.CheckedChanged += (s, e) => { if (!loading) SaveQuickSettings(); };
                int r = g.RowCount++;
                g.Controls.Add(Ui.Label(p.Title), 0, r);
                g.Controls.Add(row.Value, 1, r);
                g.Controls.Add(row.Lock, 2, r);
                g.Controls.Add(row.Hide, 3, r);
                quickRows.Add(row);
            }
            quickTab.Controls.Add(g);
            return quickTab;
        }

        void LoadQuickSettings()
        {
            bool was = loading;
            loading = true;
            foreach (var row in quickRows)
            {
                var st = cfg.GetSetting(row.Pref.Key);
                string v = st == null ? null : st.Value;
                if (row.Value is TextBox) row.Value.Text = v ?? "";
                else
                {
                    var cb = (ComboBox)row.Value;
                    int idx = 0;
                    if (v != null)
                    {
                        if (row.Pref.Kind == PrefKind.Bool) idx = v == "true" ? 1 : 2;
                        else for (int i = 0; i < row.Pref.Values.Length; i++) if (row.Pref.Values[i] == v) idx = i + 1;
                    }
                    cb.SelectedIndex = idx;
                }
                row.Lock.Checked = st != null && st.Lock;
                row.Hide.Checked = st != null && st.Hide;
            }
            loading = was;
        }

        void SaveQuickSettings()
        {
            if (quickRows.Count == 0) return;
            foreach (var row in quickRows)
            {
                string v;
                if (row.Value is TextBox) { v = row.Value.Text.Trim(); if (v.Length == 0) v = null; }
                else
                {
                    int idx = ((ComboBox)row.Value).SelectedIndex;
                    if (idx <= 0) v = null;
                    else if (row.Pref.Kind == PrefKind.Bool) v = idx == 1 ? "true" : "false";
                    else v = row.Pref.Values[idx - 1];
                }
                var st = cfg.GetSetting(row.Pref.Key);
                if (st == null) { st = new PrefSetting { Key = row.Pref.Key }; cfg.Settings.Add(st); }
                st.Value = v;
                st.Lock = row.Lock.Checked;
                st.Hide = row.Hide.Checked;
            }
            cfg.Prune();
        }

        // ======================= All Settings =======================

        TabPage allTab;
        readonly TextBox allSearch = new TextBox { Width = 220 };
        readonly ComboBox allCategory = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        readonly CheckBox allOnlySet = new CheckBox { Text = "Only what this package sets", AutoSize = true, Margin = new Padding(12, 5, 3, 3) };
        readonly ListView allList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
        readonly Label edTitle = new Label { AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
        readonly Label edKey = new Label { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 6, 3, 3) };
        readonly ComboBox edCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly TextBox edText = new TextBox { Width = 260 };
        readonly CheckBox edLock = new CheckBox { Text = "Lock (grey out)", AutoSize = true, Margin = new Padding(12, 5, 3, 3) };
        readonly CheckBox edHide = new CheckBox { Text = "Hide from menu", AutoSize = true, Margin = new Padding(6, 5, 3, 3) };
        readonly Label edNote = new Label { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 6, 3, 3) };
        readonly TextBox customKey = new TextBox { Width = 200 };
        readonly TextBox customValue = new TextBox { Width = 160 };
        readonly ComboBox customType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
        string edCurrentKey;

        TabPage BuildAllSettingsTab()
        {
            allTab = new TabPage("All Settings") { Padding = new Padding(6), UseVisualStyleBackColor = true };
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var top = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            top.Controls.Add(Ui.Label("Search:"));
            top.Controls.Add(allSearch);
            top.Controls.Add(Ui.Label("  Category:"));
            top.Controls.Add(allCategory);
            top.Controls.Add(allOnlySet);
            t.Controls.Add(top, 0, 0);

            allList.Columns.Add("Setting", 290);
            allList.Columns.Add("Value", 150);
            allList.Columns.Add("Lock", 45);
            allList.Columns.Add("Hide", 45);
            allList.Columns.Add("Category", 120);
            allList.Columns.Add("Key", 230);
            t.Controls.Add(allList, 0, 1);

            var ed = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
            var l1 = Ui.Flow(); l1.Controls.Add(edTitle); l1.Controls.Add(edKey);
            var l2 = Ui.Flow(); l2.Controls.Add(Ui.Label("Value:")); l2.Controls.Add(edCombo); l2.Controls.Add(edText);
            l2.Controls.Add(Ui.Button("Don't change", (s, e) => ClearSelectedSetting()));
            l2.Controls.Add(edLock); l2.Controls.Add(edHide);
            ed.Controls.Add(l1); ed.Controls.Add(l2); ed.Controls.Add(edNote);
            var grp = new GroupBox { Text = "Selected setting", Dock = DockStyle.Fill, Padding = new Padding(6) };
            grp.Controls.Add(ed);
            t.Controls.Add(grp, 0, 2);

            var cust = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            customType.Items.AddRange(new object[] { "String", "Boolean", "Integer", "Long", "Float" });
            customType.SelectedIndex = 0;
            cust.Controls.Add(Ui.Label("Add a setting by key:"));
            cust.Controls.Add(customKey);
            cust.Controls.Add(Ui.Label("value:"));
            cust.Controls.Add(customValue);
            cust.Controls.Add(customType);
            cust.Controls.Add(Ui.Button("Add", (s, e) => AddCustomSetting()));
            cust.Controls.Add(Ui.Note("(for keys not in the list, e.g. from a newer ATAK or a plugin)"));
            t.Controls.Add(cust, 0, 3);
            allTab.Controls.Add(t);

            allCategory.Items.Add("All categories");
            var cats = new SortedSet<string>();
            foreach (var p in AtakPrefs.All) cats.Add(p.Category);
            foreach (var c in cats) allCategory.Items.Add(c);
            allCategory.Items.Add("Custom");
            allCategory.SelectedIndex = 0;

            allSearch.TextChanged += (s, e) => RefreshAllSettings();
            allCategory.SelectedIndexChanged += (s, e) => RefreshAllSettings();
            allOnlySet.CheckedChanged += (s, e) => RefreshAllSettings();
            allList.SelectedIndexChanged += (s, e) => ShowSelectedSetting();
            edCombo.SelectedIndexChanged += (s, e) => { if (!loading) ApplyEditor(); };
            edText.TextChanged += (s, e) => { if (!loading) ApplyEditor(); };
            edLock.CheckedChanged += (s, e) => { if (!loading) ApplyEditor(); };
            edHide.CheckedChanged += (s, e) => { if (!loading) ApplyEditor(); };
            ShowSelectedSetting();
            return allTab;
        }

        void RefreshAllSettings()
        {
            if (allList.Columns.Count == 0) return;
            string q = allSearch.Text.Trim().ToLowerInvariant();
            string cat = allCategory.SelectedIndex <= 0 ? null : (string)allCategory.SelectedItem;
            string keep = edCurrentKey;
            allList.BeginUpdate();
            allList.Items.Clear();
            ListViewItem select = null;
            var rows = new List<KeyValuePair<AtakPref, PrefSetting>>();
            var known = new HashSet<string>();
            foreach (var p in AtakPrefs.All)
            {
                known.Add(p.Key);
                if (AtakPrefs.ManagedKeys.Contains(p.Key) && !p.CanLock) continue;
                rows.Add(new KeyValuePair<AtakPref, PrefSetting>(p, cfg.GetSetting(p.Key)));
            }
            foreach (var st in cfg.Settings)
                if (!known.Contains(st.Key))
                    rows.Add(new KeyValuePair<AtakPref, PrefSetting>(null, st));

            foreach (var r in rows)
            {
                var p = r.Key; var st = r.Value;
                string title = p != null ? p.Title : st.Key;
                string category = p != null ? p.Category : "Custom";
                string key = p != null ? p.Key : st.Key;
                if (cat != null && category != cat) continue;
                if (allOnlySet.Checked && st == null) continue;
                if (q.Length > 0 && !title.ToLowerInvariant().Contains(q) && !key.ToLowerInvariant().Contains(q) && !category.ToLowerInvariant().Contains(q)) continue;
                string val = st == null || st.Value == null ? "" : (p != null ? p.Display(st.Value) : st.Value);
                if (AtakPrefs.ManagedKeys.Contains(key)) val = "(Servers tab)";
                var it = new ListViewItem(new[] { title, val, st != null && st.Lock ? "Yes" : "", st != null && st.Hide ? "Yes" : "", category, key }) { Tag = key };
                if (st != null) it.Font = new Font(allList.Font, FontStyle.Bold);
                allList.Items.Add(it);
                if (key == keep) select = it;
            }
            allList.EndUpdate();
            if (select != null) { select.Selected = true; select.EnsureVisible(); }
            else ShowSelectedSetting();
        }

        void ShowSelectedSetting()
        {
            bool was = loading;
            loading = true;
            try
            {
                string key = allList.SelectedItems.Count > 0 ? (string)allList.SelectedItems[0].Tag : null;
                edCurrentKey = key;
                bool has = key != null;
                edCombo.Visible = false; edText.Visible = false;
                edLock.Enabled = edHide.Enabled = has;
                if (!has)
                {
                    edTitle.Text = "Pick a setting from the list.";
                    edKey.Text = ""; edNote.Text = ""; edLock.Checked = edHide.Checked = false;
                    return;
                }
                var p = AtakPrefs.Find(key);
                var st = cfg.GetSetting(key);
                edTitle.Text = p != null ? p.Title : key;
                edTitle.Font = new Font(Font, FontStyle.Bold);
                edKey.Text = "key: " + key + (p != null && p.Default != null ? "    ATAK default: " + p.Display(p.Default) : "");
                edLock.Checked = st != null && st.Lock;
                edHide.Checked = st != null && st.Hide;
                bool managed = AtakPrefs.ManagedKeys.Contains(key);
                edLock.Enabled = edHide.Enabled = p == null || p.CanLock;
                if (managed)
                {
                    edNote.Text = "Set on the Servers tab. You can still lock or hide it here.";
                }
                else if (p == null)
                {
                    edText.Visible = true; edText.Text = st != null ? st.Value ?? "" : "";
                    edNote.Text = "Custom setting (" + (st != null && st.JavaClass.Length > 0 ? st.JavaClass : "String") + ").";
                }
                else if (p.Kind == PrefKind.Menu)
                {
                    edNote.Text = "This is a menu or screen in ATAK's settings. It has no value, but it can be locked or hidden.";
                }
                else if (p.Kind == PrefKind.Text)
                {
                    edText.Visible = true; edText.Text = st != null ? st.Value ?? "" : "";
                    edNote.Text = "Leave empty to not change it." + (p.CanLock ? "" : " (ATAK cannot lock or hide this one.)");
                }
                else
                {
                    edCombo.Visible = true;
                    edCombo.Items.Clear();
                    edCombo.Items.Add(NotSet);
                    if (p.Kind == PrefKind.Bool) { edCombo.Items.Add("On"); edCombo.Items.Add("Off"); }
                    else foreach (var en in p.Entries) edCombo.Items.Add(en);
                    int idx = 0;
                    if (st != null && st.Value != null)
                    {
                        if (p.Kind == PrefKind.Bool) idx = st.Value == "true" ? 1 : 2;
                        else for (int i = 0; i < p.Values.Length; i++) if (p.Values[i] == st.Value) idx = i + 1;
                    }
                    edCombo.SelectedIndex = idx;
                    edNote.Text = p.CanLock ? "" : "ATAK cannot lock or hide this one.";
                }
            }
            finally { loading = was; }
        }

        void ApplyEditor()
        {
            string key = edCurrentKey;
            if (key == null) return;
            var p = AtakPrefs.Find(key);
            var st = cfg.GetSetting(key);
            if (st == null) { st = new PrefSetting { Key = key }; cfg.Settings.Add(st); }
            if (edCombo.Visible && p != null)
            {
                int idx = edCombo.SelectedIndex;
                if (idx <= 0) st.Value = null;
                else if (p.Kind == PrefKind.Bool) st.Value = idx == 1 ? "true" : "false";
                else st.Value = p.Values[idx - 1];
            }
            else if (edText.Visible)
            {
                st.Value = edText.Text.Trim().Length == 0 ? null : edText.Text.Trim();
            }
            st.Lock = edLock.Checked;
            st.Hide = edHide.Checked;
            bool custom = p == null;
            cfg.Prune();
            UpdateAllRow(key);
            if (custom && cfg.GetSetting(key) == null) RefreshAllSettings();
        }

        void UpdateAllRow(string key)
        {
            foreach (ListViewItem it in allList.Items)
            {
                if ((string)it.Tag != key) continue;
                var p = AtakPrefs.Find(key);
                var st = cfg.GetSetting(key);
                string val = st == null || st.Value == null ? "" : (p != null ? p.Display(st.Value) : st.Value);
                if (AtakPrefs.ManagedKeys.Contains(key)) val = "(Servers tab)";
                it.SubItems[1].Text = val;
                it.SubItems[2].Text = st != null && st.Lock ? "Yes" : "";
                it.SubItems[3].Text = st != null && st.Hide ? "Yes" : "";
                it.Font = new Font(allList.Font, st != null ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        void ClearSelectedSetting()
        {
            if (edCurrentKey == null) return;
            var st = cfg.GetSetting(edCurrentKey);
            if (st != null) cfg.Settings.Remove(st);
            ShowSelectedSetting();
            UpdateAllRow(edCurrentKey);
            if (AtakPrefs.Find(edCurrentKey) == null) RefreshAllSettings();
        }

        void AddCustomSetting()
        {
            string key = customKey.Text.Trim();
            if (key.Length == 0 || key.Contains(" ")) { Ui.Error(this, "Enter the setting's key (no spaces), e.g. locationCallsign."); return; }
            string type = (string)customType.SelectedItem;
            string val = customValue.Text.Trim();
            if (type == "Boolean" && val != "true" && val != "false") { Ui.Error(this, "A Boolean value must be true or false."); return; }
            var st = cfg.GetSetting(key);
            if (st == null) { st = new PrefSetting { Key = key }; cfg.Settings.Add(st); }
            st.Value = val;
            if (AtakPrefs.Find(key) == null || type != "String") st.JavaClass = type == "String" && AtakPrefs.Find(key) != null ? "" : type;
            customKey.Text = ""; customValue.Text = "";
            edCurrentKey = key;
            allSearch.Text = "";
            allCategory.SelectedIndex = 0;
            RefreshAllSettings();
        }
    }
}
