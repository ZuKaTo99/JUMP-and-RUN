using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public class HighscoresForm : Form
    {
        private readonly ListView _list = new ListView();
        private readonly List<HighscoreEntry> _rows = new List<HighscoreEntry>();

        private readonly Button _btnReset;
        private readonly Button _btnDelete;
        private readonly Button _btnBack;

        private readonly ImageList _rowHeightImages = new ImageList();

        private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

        public HighscoresForm()
        {
            Text = "Bestenliste";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.Black;

            AutoScaleMode = AutoScaleMode.Dpi;

            ClientSize = new Size(980, 560);
            MinimumSize = new Size(980, 560);

            var title = new Label
            {
                Text = "Bestenliste (jeder Run einzeln)",
                Dock = DockStyle.Top,
                Height = 64,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 16f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, 0, 51),
                BackColor = Color.Black
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 78,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(12, 14, 12, 14),
                BackColor = Color.Black
            };

            _btnBack = MakeBtn("Zurück");
            _btnBack.Click += (_, __) => Close();

            _btnDelete = MakeBtn("Eintrag löschen");
            _btnDelete.Click += (_, __) => DeleteSelected();

            _btnReset = MakeBtn("Reset");
            _btnReset.Click += (_, __) => ResetAll();

            bottom.Controls.Add(_btnBack);
            bottom.Controls.Add(_btnDelete);
            bottom.Controls.Add(_btnReset);

            // Content-Panel verhindert, dass Dock-Order irgendwas überdeckt (Header/erste Zeile)
            var content = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                Padding = new Padding(10, 6, 10, 6)
            };

            SetupListView();
            content.Controls.Add(_list);

            Controls.Add(content);
            Controls.Add(bottom);
            Controls.Add(title);

            Shown += (_, __) =>
            {
                Reload();
                FitColumns();

                // 2x: beim ersten Layout kann TopItem noch "komisch" sein, danach sitzt es.
                BeginInvoke((Action)(() =>
                {
                    ScrollToTopHard();
                    FitColumns();
                }));
            };

            Resize += (_, __) => FitColumns();
        }

        private void SetupListView()
        {
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HideSelection = false;
            _list.MultiSelect = false;
            _list.GridLines = false;
            _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;

            _list.BackColor = Color.FromArgb(12, 12, 12);
            _list.ForeColor = Color.BlueViolet;
            _list.BorderStyle = BorderStyle.FixedSingle;

            _list.Font = new Font("Consolas", 12f, FontStyle.Regular);

            _rowHeightImages.ImageSize = new Size(1, 28);
            _list.SmallImageList = _rowHeightImages;

            _list.Columns.Clear();
            _list.Columns.Add("#", 56, HorizontalAlignment.Left);
            _list.Columns.Add("Datum", 110, HorizontalAlignment.Left);
            _list.Columns.Add("Uhr", 78, HorizontalAlignment.Left);
            _list.Columns.Add("Name", 260, HorizontalAlignment.Left);
            _list.Columns.Add("Score", 120, HorizontalAlignment.Right);
            _list.Columns.Add("Distanz", 130, HorizontalAlignment.Right);
            _list.Columns.Add("Coins", 100, HorizontalAlignment.Right);
            _list.Columns.Add("Tode", 90, HorizontalAlignment.Right);

            _list.OwnerDraw = true;
            _list.DrawColumnHeader -= OnDrawColumnHeader;
            _list.DrawItem -= OnDrawItem;
            _list.DrawSubItem -= OnDrawSubItem;

            _list.DrawColumnHeader += OnDrawColumnHeader;
            _list.DrawItem += OnDrawItem;
            _list.DrawSubItem += OnDrawSubItem;
        }

        private void Reload()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            _rows.Clear();

            var all = HighscoreStore.LoadAll();
            if (all.Count == 0)
            {
                _list.EndUpdate();
                return;
            }

            all.Sort((a, b) =>
            {
                int s = b.Score.CompareTo(a.Score);
                if (s != 0) return s;

                int m = b.Meters.CompareTo(a.Meters);
                if (m != 0) return m;

                return b.TimeUtcTicks.CompareTo(a.TimeUtcTicks);
            });

            int cap = Math.Min(350, all.Count);

            for (int i = 0; i < cap; i++)
            {
                var e = all[i];
                _rows.Add(e);

                string date;
                string time;

                if (e.IsLegacy)
                {
                    date = "ALT";
                    time = "";
                }
                else
                {
                    var local = new DateTime(e.TimeUtcTicks, DateTimeKind.Utc).ToLocalTime();
                    date = local.ToString("dd.MM.yy", De);
                    time = local.ToString("HH:mm", De);
                }

                var item = new ListViewItem((i + 1).ToString(De) + ".");
                item.SubItems.Add(date);
                item.SubItems.Add(time);
                item.SubItems.Add((e.Name ?? "Spieler").Trim());
                item.SubItems.Add(e.Score.ToString("N0", De));
                item.SubItems.Add(FormatDistance(e.Meters));
                item.SubItems.Add(e.Coins.ToString("N0", De));
                item.SubItems.Add(e.Deaths.ToString("N0", De));

                _list.Items.Add(item);
            }

            _list.EndUpdate();
        }

        private void ScrollToTopHard()
        {
            if (_list.Items.Count == 0)
                return;

            try
            {
                _list.SelectedIndices.Clear();
                _list.FocusedItem = null;

                _list.TopItem = _list.Items[0];
            }
            catch
            {
            }
        }

        private void DeleteSelected()
        {
            if (_list.SelectedIndices.Count == 0)
                return;

            int idx = _list.SelectedIndices[0];
            if (idx < 0 || idx >= _rows.Count)
                return;

            var entry = _rows[idx];
            var stats = PlayerStatsStore.Get(entry.Name);

            string dt = entry.IsLegacy
                ? "ALT"
                : new DateTime(entry.TimeUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yy HH:mm", De);

            var res = MessageBox.Show(
                "Willst du diesen Run wirklich löschen?\n\n" +
                $"Zeit: {dt}\n" +
                $"Name: {entry.Name}\n" +
                $"Score: {entry.Score.ToString("N0", De)}\n" +
                $"Distanz: {FormatDistance(entry.Meters)}\n" +
                $"Coins (Run): {entry.Coins.ToString("N0", De)}\n" +
                $"Tode (Run): {entry.Deaths.ToString("N0", De)}\n\n" +
                $"Lifetime Coins: {stats.CoinsLifetime.ToString("N0", De)}\n" +
                $"Lifetime Tode: {stats.DeathsLifetime.ToString("N0", De)}",
                "Eintrag löschen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (res != DialogResult.Yes)
                return;

            if (!HighscoreStore.DeleteEntry(entry))
                MessageBox.Show(this, "Der Run konnte nicht gelöscht werden. Bitte lade die Bestenliste erneut und versuche es noch einmal.",
                    "Eintrag löschen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Reload();
            FitColumns();
            ScrollToTopHard();
        }

        private void ResetAll()
        {
            var res = MessageBox.Show(
                "Bestenliste wirklich komplett zurücksetzen?",
                "Reset",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (res != DialogResult.Yes)
                return;

            if (!HighscoreStore.Reset())
                MessageBox.Show(this, "Die Bestenliste konnte nicht zurückgesetzt werden. Bitte versuche es erneut.",
                    "Reset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Reload();
            FitColumns();
            ScrollToTopHard();
        }

        private void FitColumns()
        {
            if (_list.Columns.Count == 0)
                return;

            int w = _list.ClientSize.Width;
            w -= 26; // Border/Scrollbar
            if (w < 400) w = 400;

            int c0 = 60;   // #
            int c1 = 115;  // Datum
            int c2 = 82;   // Uhr
            int c4 = 130;  // Score
            int c5 = 140;  // Distanz
            int c6 = 110;  // Coins
            int c7 = 90;   // Tode

            int fixedW = c0 + c1 + c2 + c4 + c5 + c6 + c7;
            int nameW = w - fixedW;

            if (nameW < 180) nameW = 180;

            _list.Columns[0].Width = c0;
            _list.Columns[1].Width = c1;
            _list.Columns[2].Width = c2;
            _list.Columns[3].Width = nameW;
            _list.Columns[4].Width = c4;
            _list.Columns[5].Width = c5;
            _list.Columns[6].Width = c6;
            _list.Columns[7].Width = c7;
        }

        private Button MakeBtn(string text)
        {
            var b = new Button
            {
                Text = text,
                Width = 190,
                Height = 46,
                Font = new Font("Consolas", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.Red,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false
            };

            b.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var bg = new SolidBrush(Color.FromArgb(10, 10, 10)))
                e.Graphics.FillRectangle(bg, e.Bounds);

            using (var line = new Pen(Color.FromArgb(60, 255, 0, 51)))
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

            TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

            if (e.Header.TextAlign == HorizontalAlignment.Right)
                flags |= TextFormatFlags.Right;
            else if (e.Header.TextAlign == HorizontalAlignment.Center)
                flags |= TextFormatFlags.HorizontalCenter;
            else
                flags |= TextFormatFlags.Left;

            var rect = e.Bounds;
            rect.Inflate(-6, 0);

            TextRenderer.DrawText(e.Graphics, e.Header.Text, _list.Font, rect, Color.BlueViolet, flags);
        }

        private void OnDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            e.DrawDefault = false;
        }

        private void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            bool selected = e.Item.Selected;
            bool alt = (e.ItemIndex % 2) == 1;

            Color bg = alt ? Color.FromArgb(16, 16, 16) : Color.FromArgb(12, 12, 12);
            if (selected)
                bg = Color.FromArgb(70, 255, 0, 51);

            using (var b = new SolidBrush(bg))
                e.Graphics.FillRectangle(b, e.Bounds);

            HighscoreEntry entry = null;
            if (e.ItemIndex >= 0 && e.ItemIndex < _rows.Count)
                entry = _rows[e.ItemIndex];

            Color fg = Color.BlueViolet;
            if (entry != null && entry.IsLegacy)
                fg = Color.FromArgb(190, 150, 220);

            if (selected)
                fg = Color.White;

            TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

            var align = _list.Columns[e.ColumnIndex].TextAlign;
            if (align == HorizontalAlignment.Right)
                flags |= TextFormatFlags.Right;
            else if (align == HorizontalAlignment.Center)
                flags |= TextFormatFlags.HorizontalCenter;
            else
                flags |= TextFormatFlags.Left;

            var rect = e.Bounds;
            rect.Inflate(-6, 0);

            TextRenderer.DrawText(e.Graphics, e.SubItem.Text ?? "", _list.Font, rect, fg, flags);

            using (var pen = new Pen(Color.FromArgb(35, 255, 255, 255)))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        private static string FormatDistance(float meters)
        {
            if (meters >= 10000f)
                return (meters / 1000f).ToString("0.0", De) + " km";

            return meters.ToString("0", De) + " m";
        }
    }
}
