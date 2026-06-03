using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public sealed class ShopForm : Form
    {
        private Label _coinsLabel;
        private ComboBox _filter;
        private UiListView _list;
        private Panel _preview;
        private Label _title;
        private Label _desc;
        private UiButton _action;
        private UiButton _close;

        private ImageList _typeIcons;
        private ShopItem _selected;

        public ShopForm()
        {
            Text = "Offline Shop";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            ClientSize = new Size(820, 520);
            MinimumSize = new Size(820, 520);

            BackColor = Color.Black;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(16, 12, 16, 10),
                BackColor = Color.FromArgb(10, 10, 10)
            };

            var headTitle = new Label
            {
                Text = "OFFLINE SHOP",
                Dock = DockStyle.Left,
                Width = 240,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Consolas", 18, FontStyle.Bold),
                ForeColor = Color.Lime
            };

            _coinsLabel = new Label
            {
                Dock = DockStyle.Right,
                Width = 260,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Consolas", 13, FontStyle.Bold),
                ForeColor = Color.Gold
            };

            header.Controls.Add(_coinsLabel);
            header.Controls.Add(headTitle);
            Controls.Add(header);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(16, 12, 16, 14)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _filter = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Consolas", 11, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.White
            };
            _filter.Items.Add("Alle");
            _filter.Items.Add("Skins");
            _filter.Items.Add("Trails");
            _filter.Items.Add("Auren");
            _filter.SelectedIndex = 0;
            _filter.SelectedIndexChanged += (_, __) => RefreshList();

            var filterWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            filterWrap.Controls.Add(_filter);

            var leftTop = new Panel { Dock = DockStyle.Fill };
            leftTop.Controls.Add(filterWrap);

            _list = new UiListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BackColor = Color.FromArgb(14, 14, 14),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            _typeIcons = BuildTypeIcons();
            _list.SmallImageList = _typeIcons;

            var colItem = _list.Columns.Add("Item", 240);
            var colTyp = _list.Columns.Add("Typ", 80);
            var colPreis = _list.Columns.Add("Preis", 80);
            var colStat = _list.Columns.Add("Status", 100);

            colItem.TextAlign = HorizontalAlignment.Left;
            colTyp.TextAlign = HorizontalAlignment.Center;
            colPreis.TextAlign = HorizontalAlignment.Right;
            colStat.TextAlign = HorizontalAlignment.Center;

            _list.SelectedIndexChanged += (_, __) => OnSelectionChanged();

            body.Controls.Add(leftTop, 0, 0);

            var rightTop = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(rightTop, 1, 0);

            body.Controls.Add(_list, 0, 1);

            // rechte Seite (Preview + Info + Buttons) -> TableLayout, damit nix mehr abgeschnitten wird
            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10, 0, 0, 0)
            };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 180f)); // Preview
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));  // Title
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));  // Desc (Fill)
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f));  // Buttons

            _preview = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 15, 15)
            };
            _preview.Paint += Preview_Paint;

            _title = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Consolas", 13, FontStyle.Bold),
                ForeColor = Color.White
            };

            _desc = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = new Font("Consolas", 10, FontStyle.Regular),
                ForeColor = Color.Gainsboro,
                Padding = new Padding(0, 6, 0, 0)
            };

            var buttons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 10, 0, 0)
            };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170f));

            _action = new UiButton
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 11, FontStyle.Bold),
                Text = "Kaufen",
                BackColor = Color.FromArgb(22, 22, 22),
                ForeColor = Color.White,
                BorderColor = Color.FromArgb(255, 0, 51)
            };
            _action.Click += (_, __) => DoAction();

            _close = new UiButton
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 11, FontStyle.Bold),
                Text = "Zurück",
                BackColor = Color.FromArgb(18, 18, 18),
                ForeColor = Color.White,
                BorderColor = Color.FromArgb(255, 0, 51)
            };
            _close.Click += (_, __) => Close();

            buttons.Controls.Add(_action, 0, 0);
            buttons.Controls.Add(_close, 1, 0);

            right.Controls.Add(_preview, 0, 0);
            right.Controls.Add(_title, 0, 1);
            right.Controls.Add(_desc, 0, 2);
            right.Controls.Add(buttons, 0, 3);

            body.Controls.Add(right, 1, 1);

            Controls.Add(body);

            // Spaltenbreiten bleiben sauber beim Resize
            Shown += (_, __) => LayoutListColumns();
            Resize += (_, __) => LayoutListColumns();

            RefreshCoins();
            RefreshList();
        }

        private void LayoutListColumns()
        {
            if (_list.Columns.Count < 4) return;

            int w = _list.ClientSize.Width;
            if (w <= 10) return;

            int item = (int)(w * 0.52f);
            int typ = (int)(w * 0.16f);
            int preis = (int)(w * 0.14f);
            int stat = w - item - typ - preis - 4;

            if (stat < 80) stat = 80;

            _list.Columns[0].Width = item;
            _list.Columns[1].Width = typ;
            _list.Columns[2].Width = preis;
            _list.Columns[3].Width = stat;
        }

        private void RefreshCoins()
        {
            _coinsLabel.Text = "Coins: " + AppSettings.TotalCoins;
        }

        private void RefreshList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();

            var items = ShopCatalog.Items;

            int filterIndex = _filter.SelectedIndex;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];

                if (filterIndex == 1 && it.Type != ShopItemType.Skin) continue;
                if (filterIndex == 2 && it.Type != ShopItemType.Trail) continue;
                if (filterIndex == 3 && it.Type != ShopItemType.Aura) continue;

                string status = GetStatus(it);
                string price = it.Price <= 0 ? "-" : it.Price.ToString();

                var li = new ListViewItem(it.Name);
                li.ImageKey = TypeIconKey(it.Type);
                li.SubItems.Add(ShopCatalog.TypeLabel(it.Type));
                li.SubItems.Add(price);
                li.SubItems.Add(status);
                li.Tag = it;

                if (status == "EQUIPPED")
                    li.ForeColor = Color.Lime;
                else if (status == "OWNED")
                    li.ForeColor = Color.White;
                else
                    li.ForeColor = Color.FromArgb(170, 170, 170);

                _list.Items.Add(li);
            }

            _list.EndUpdate();

            if (_list.Items.Count > 0 && _list.SelectedItems.Count == 0)
                _list.Items[0].Selected = true;

            RefreshCoins();
        }

        private static string TypeIconKey(ShopItemType type)
        {
            switch (type)
            {
                case ShopItemType.Trail: return "trail";
                case ShopItemType.Aura: return "aura";
                default: return "skin";
            }
        }

        private string GetStatus(ShopItem it)
        {
            bool owned = AppSettings.OwnsItem(it.Id);
            if (!owned) return "LOCKED";

            bool equipped =
                (it.Type == ShopItemType.Skin && it.Id.Equals(AppSettings.EquippedSkinId, StringComparison.OrdinalIgnoreCase)) ||
                (it.Type == ShopItemType.Trail && it.Id.Equals(AppSettings.EquippedTrailId, StringComparison.OrdinalIgnoreCase)) ||
                (it.Type == ShopItemType.Aura && it.Id.Equals(AppSettings.EquippedAuraId, StringComparison.OrdinalIgnoreCase));

            return equipped ? "EQUIPPED" : "OWNED";
        }

        private void OnSelectionChanged()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _selected = null;
                _title.Text = "";
                _desc.Text = "";
                _action.Enabled = false;
                _preview.Invalidate();
                return;
            }

            _selected = _list.SelectedItems[0].Tag as ShopItem;
            if (_selected == null) return;

            _title.Text = _selected.Name + "  (" + ShopCatalog.TypeLabel(_selected.Type) + ")";
            _desc.Text = _selected.Description;

            UpdateActionButton();
            _preview.Invalidate();
        }

        private void UpdateActionButton()
        {
            if (_selected == null)
            {
                _action.Enabled = false;
                return;
            }

            bool owned = AppSettings.OwnsItem(_selected.Id);
            bool equipped = GetStatus(_selected) == "EQUIPPED";

            if (!owned)
            {
                _action.Text = "Kaufen (" + _selected.Price + ")";
                _action.Enabled = AppSettings.TotalCoins >= _selected.Price;

                _action.ForeColor = Color.White;
                _action.DisabledForeColor = Color.FromArgb(160, 160, 160);
                return;
            }

            if (equipped)
            {
                _action.Text = "Ausgerüstet";
                _action.Enabled = false;

                _action.ForeColor = Color.Lime;
                _action.DisabledForeColor = Color.Lime;
                return;
            }

            _action.Text = "Ausrüsten";
            _action.Enabled = true;

            _action.ForeColor = Color.White;
            _action.DisabledForeColor = Color.FromArgb(160, 160, 160);
        }

        private void DoAction()
        {
            if (_selected == null) return;

            bool owned = AppSettings.OwnsItem(_selected.Id);
            if (!owned)
            {
                if (!AppSettings.TrySpendCoins(_selected.Price))
                {
                    MessageBox.Show("Nicht genug Coins.", "Shop", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshCoins();
                    UpdateActionButton();
                    return;
                }

                AppSettings.GrantItem(_selected.Id);
                AppSettings.EquipItem(_selected.Id, _selected.Type);

                RefreshList();
                return;
            }

            AppSettings.EquipItem(_selected.Id, _selected.Type);
            RefreshList();
        }

        private void Preview_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            var skin = ShopCatalog.Get(AppSettings.EquippedSkinId) ?? ShopCatalog.Get("skin_default");
            var aura = ShopCatalog.Get(AppSettings.EquippedAuraId);

            Color skinColor = skin != null ? skin.Primary : Color.DeepSkyBlue;
            Color auraColor = (aura != null && aura.Primary.A > 0) ? aura.Primary : Color.Transparent;

            Color trailColor = Color.Transparent;
            var trail = ShopCatalog.Get(AppSettings.EquippedTrailId);
            if (trail != null) trailColor = trail.Primary;

            if (_selected != null)
            {
                if (_selected.Type == ShopItemType.Skin) skinColor = _selected.Primary;
                if (_selected.Type == ShopItemType.Aura) auraColor = _selected.Primary;
                if (_selected.Type == ShopItemType.Trail) trailColor = _selected.Primary;
            }

            var r = _preview.ClientRectangle;
            float cx = r.Width * 0.55f;
            float cy = r.Height * 0.55f;

            if (trailColor.A > 0)
            {
                using (var p = new Pen(Color.FromArgb(180, trailColor), 6f))
                    e.Graphics.DrawLine(p, cx - 120f, cy + 8f, cx - 20f, cy + 8f);
            }

            if (auraColor.A > 0)
            {
                using (var b = new SolidBrush(Color.FromArgb(50, auraColor)))
                using (var p = new Pen(Color.FromArgb(140, auraColor), 2f))
                {
                    e.Graphics.FillEllipse(b, cx - 36f, cy - 36f, 72f, 72f);
                    e.Graphics.DrawEllipse(p, cx - 36f, cy - 36f, 72f, 72f);
                }
            }

            using (var b = new SolidBrush(skinColor))
            using (var p1 = new Pen(Color.White, 2f))
            using (var p2 = new Pen(Color.Black, 1f))
            {
                e.Graphics.FillEllipse(b, cx - 22f, cy - 22f, 44f, 44f);
                e.Graphics.DrawEllipse(p1, cx - 22f, cy - 22f, 44f, 44f);
                e.Graphics.DrawEllipse(p2, cx - 21f, cy - 21f, 42f, 42f);
            }
        }

        // ---------------- Icons ----------------

        private static ImageList BuildTypeIcons()
        {
            var il = new ImageList
            {
                ColorDepth = ColorDepth.Depth32Bit,
                ImageSize = new Size(18, 22)
            };

            il.Images.Add("skin", DrawSkinIcon());
            il.Images.Add("trail", DrawTrailIcon());
            il.Images.Add("aura", DrawAuraIcon());

            return il;
        }

        private static Bitmap DrawSkinIcon()
        {
            var bmp = new Bitmap(18, 22);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                var fill = Color.FromArgb(0, 200, 255);
                var outline = Color.White;

                int cx = 9, cy = 11;
                int r = 6;

                using (var b = new SolidBrush(fill))
                    g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);

                using (var p = new Pen(outline, 2f))
                    g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);

                using (var p = new Pen(Color.Black, 1f))
                    g.DrawEllipse(p, cx - r + 1, cy - r + 1, r * 2 - 2, r * 2 - 2);
            }
            return bmp;
        }

        private static Bitmap DrawTrailIcon()
        {
            var bmp = new Bitmap(18, 22);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                var c1 = Color.FromArgb(170, 90, 170, 255);
                var c2 = Color.FromArgb(255, 0, 51);

                using (var pGlow = new Pen(Color.FromArgb(90, c2), 5f))
                    g.DrawLine(pGlow, 3, 14, 15, 8);

                using (var p = new Pen(c1, 3f))
                    g.DrawLine(p, 3, 14, 15, 8);

                using (var p2 = new Pen(Color.White, 1f))
                    g.DrawLine(p2, 4, 13, 14, 9);
            }
            return bmp;
        }

        private static Bitmap DrawAuraIcon()
        {
            var bmp = new Bitmap(18, 22);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                int cx = 9, cy = 11;
                int r = 7;

                var c = Color.Gold;

                using (var b = new SolidBrush(Color.FromArgb(35, c)))
                    g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);

                using (var p = new Pen(Color.FromArgb(200, c), 2f))
                    g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);

                using (var p2 = new Pen(Color.FromArgb(90, 255, 255, 255), 1f))
                    g.DrawEllipse(p2, cx - r + 2, cy - r + 2, r * 2 - 4, r * 2 - 4);
            }
            return bmp;
        }

        // ---------------- UI Controls ----------------

        private sealed class UiButton : Button
        {
            public Color BorderColor { get; set; } = Color.FromArgb(255, 0, 51);
            public Color DisabledForeColor { get; set; } = Color.FromArgb(160, 160, 160);

            private bool _hover;
            private bool _down;

            public UiButton()
            {
                FlatStyle = FlatStyle.Flat;
                UseVisualStyleBackColor = false;
                FlatAppearance.BorderSize = 1;
                FlatAppearance.MouseDownBackColor = Color.FromArgb(30, 30, 30);
                FlatAppearance.MouseOverBackColor = Color.FromArgb(32, 32, 32);

                SetStyle(ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint, true);

                MouseEnter += (_, __) => { _hover = true; Invalidate(); };
                MouseLeave += (_, __) => { _hover = false; _down = false; Invalidate(); };
                MouseDown += (_, __) => { _down = true; Invalidate(); };
                MouseUp += (_, __) => { _down = false; Invalidate(); };
                EnabledChanged += (_, __) => Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);

                Color back = BackColor;
                if (!Enabled) back = Color.FromArgb(16, 16, 16);
                else if (_down) back = Color.FromArgb(28, 28, 28);
                else if (_hover) back = Color.FromArgb(26, 26, 26);

                using (var b = new SolidBrush(back))
                    e.Graphics.FillRectangle(b, ClientRectangle);

                using (var pen = new Pen(BorderColor))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

                var textRect = ClientRectangle;
                textRect.Inflate(-8, -2);

                Color textColor = Enabled ? ForeColor : (DisabledForeColor.IsEmpty ? ForeColor : DisabledForeColor);

                TextRenderer.DrawText(
                    e.Graphics,
                    Text,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private sealed class UiListView : ListView
        {
            public UiListView()
            {
                OwnerDraw = true;

                SetStyle(ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint, true);
            }

            protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
            {
                using (var b = new SolidBrush(Color.FromArgb(35, 0, 10)))
                    e.Graphics.FillRectangle(b, e.Bounds);

                using (var pen = new Pen(Color.FromArgb(60, 60, 60)))
                    e.Graphics.DrawRectangle(pen, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);

                var rect = e.Bounds;
                rect.Inflate(-6, 0);

                using (var f = new Font(Font, FontStyle.Bold))
                {
                    TextRenderer.DrawText(
                        e.Graphics,
                        e.Header.Text,
                        f,
                        rect,
                        Color.White,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }

            protected override void OnDrawItem(DrawListViewItemEventArgs e)
            {
                // Alles in SubItems zeichnen, sonst flackert es manchmal.
            }

            protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
            {
                bool selected = e.Item.Selected;
                bool alt = (e.ItemIndex % 2) == 1;

                Color back = alt ? Color.FromArgb(18, 18, 18) : Color.FromArgb(14, 14, 14);
                if (selected) back = Color.FromArgb(90, 0, 25);

                using (var b = new SolidBrush(back))
                    e.Graphics.FillRectangle(b, e.Bounds);

                using (var pen = new Pen(Color.FromArgb(35, 35, 35)))
                    e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

                var rect = e.Bounds;

                // Icon nur in der ersten Spalte
                if (e.ColumnIndex == 0)
                {
                    rect.Inflate(-6, 0);

                    var il = SmallImageList;
                    if (il != null && !string.IsNullOrWhiteSpace(e.Item.ImageKey) && il.Images.ContainsKey(e.Item.ImageKey))
                    {
                        var img = il.Images[e.Item.ImageKey];
                        int ix = e.Bounds.Left + 6;
                        int iy = e.Bounds.Top + (e.Bounds.Height - img.Height) / 2;
                        e.Graphics.DrawImage(img, ix, iy);

                        rect.X = ix + img.Width + 8;
                        rect.Width = e.Bounds.Right - rect.X - 6;
                    }
                }
                else
                {
                    rect.Inflate(-6, 0);
                }

                var col = Columns[e.ColumnIndex];
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

                if (col.TextAlign == HorizontalAlignment.Center)
                    flags |= TextFormatFlags.HorizontalCenter;
                else if (col.TextAlign == HorizontalAlignment.Right)
                    flags |= TextFormatFlags.Right;
                else
                    flags |= TextFormatFlags.Left;

                Color text = selected ? Color.White : e.Item.ForeColor;

                TextRenderer.DrawText(
                    e.Graphics,
                    e.SubItem.Text,
                    Font,
                    rect,
                    text,
                    flags);
            }
        }
    }
}
