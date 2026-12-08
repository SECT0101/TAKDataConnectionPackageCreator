using System;
using System.Drawing;
using System.Windows.Forms;

namespace Tdcpc
{
    sealed class AboutForm : Form
    {
        public AboutForm()
        {
            Text = "About TDCPC";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Ui.OliveDark;
            ClientSize = new Size(640, 430);

            var patch = new PictureBox { Image = Ui.Resource("patch.png"), SizeMode = PictureBoxSizeMode.Zoom, Location = new Point(14, 14), Size = new Size(290, 400), BackColor = Color.Transparent };
            Controls.Add(patch);

            int x = 320, y = 34;
            Func<string, float, FontStyle, Color, Label> add = (text, size, style, color) =>
            {
                var l = new Label { Text = text, AutoSize = false, UseMnemonic = false, ForeColor = color, BackColor = Color.Transparent, Location = new Point(x, y) };
                l.Font = new Font(Ui.Mono.FontFamily, size, style);
                Size need = TextRenderer.MeasureText(text, l.Font, new Size(300, 0), TextFormatFlags.WordBreak);
                l.Size = new Size(306, need.Height + 4);
                Controls.Add(l);
                y += l.Height + 6;
                return l;
            };
            add("TDCPC", 26f, FontStyle.Bold, Ui.Tan);
            add("TAK DATA CONNECTION PACKAGE CREATOR", 10f, FontStyle.Bold, Ui.TanLight);
            add("> v" + Program.Version + "_", 10f, FontStyle.Regular, Ui.Tan);
            y += 6;
            add("Builds TAK data packages: server connections, certificates, ATAK settings, maps and files, for ATAK, WinTAK and iTAK.", 8.5f, FontStyle.Regular, Ui.TanLight);
            add("Copyright (c) 2026 SECT0101. GNU GPL-3.0-or-later.", 8.5f, FontStyle.Regular, Ui.TanLight);
            add("QR encoder: Project Nayuki QR Code generator (MIT). ATAK settings list from the ATAK-CIV source (GPL-3.0).", 8f, FontStyle.Regular, Ui.Tan);
            add("Not affiliated with or endorsed by the TAK Product Center.", 8f, FontStyle.Regular, Ui.Tan);

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(90, 30), Location = new Point(ClientSize.Width - 106, ClientSize.Height - 44), UseVisualStyleBackColor = true, BackColor = SystemColors.Control };
            Controls.Add(ok);
            AcceptButton = CancelButton = ok;
        }
    }
}
