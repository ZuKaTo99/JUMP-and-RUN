using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public sealed class ShopForm : Form
    {
        private Label _coinsLabel, _title, _desc, _price, _ownership, _feedback, _results;
        private int _categoryIndex;
        private readonly UiButton[] _categoryButtons = new UiButton[4];
        private TextBox _search;
        private CheckBox _ownedOnly;
        private UiListView _list;
        private Panel _preview;
        private UiButton _action, _close;
        private ImageList _typeIcons;
        private ShopItem _selected;
        private bool _refreshing;
        private bool _selecting;
        private readonly Timer _previewTimer = new Timer { Interval = 50 };
        private readonly Stopwatch _previewClock = new Stopwatch();
        private readonly List<Font> _fonts = new List<Font>();
        private ImageAttributes _previewTint;
        private Color _previewColor = Color.Empty;
        private Color _auraColor;
        private ShopItem _trail;
        private static readonly Color Ink = Color.FromArgb(8, 12, 22);
        private static readonly Color Accent = Color.FromArgb(70, 225, 235);

        private Font ShopFont(float size, FontStyle style = FontStyle.Regular)
        {
            var font = new Font("Segoe UI", size, style); _fonts.Add(font); return font;
        }

        public ShopForm()
        {
            Text = "Offline-Shop";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true; MinimizeBox = false;
            ClientSize = new Size(1080, 660);
            MinimumSize = new Size(900, 600);
            BackColor = Ink;
            Font = ShopFont(10);
            DoubleBuffered = true;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(13, 20, 33), Margin = Padding.Empty };
            var heading = new Label { Text = "WERKSTATT", Left = 24, Top = 12, Width = 330, Height = 34, Font = ShopFont(21, FontStyle.Bold), ForeColor = Accent };
            var profile = new Label { Text = "Offline-Shop  ·  " + AppSettings.PlayerName, Left = 26, Top = 49, Width = 470, Height = 24, AutoEllipsis = true, ForeColor = Color.Silver };
            _coinsLabel = new Label { Dock = DockStyle.Right, Width = 270, Padding = new Padding(0,0,26,0), TextAlign = ContentAlignment.MiddleRight, Font = ShopFont(19, FontStyle.Bold), ForeColor = Color.Gold };
            header.Controls.Add(heading); header.Controls.Add(profile); header.Controls.Add(_coinsLabel);
            root.Controls.Add(header, 0, 0);

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(24,16,24,8), Margin = Padding.Empty };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            var filters = new Panel { Dock = DockStyle.Fill };
            var categoryRow = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            string[] categoryNames = { "Alle", "Skins", "Trails", "Auren" };
            for (int i = 0; i < categoryNames.Length; i++)
            {
                int category = i;
                var button = new UiButton { Text = categoryNames[i], Width = 68, Height = 31, Font = ShopFont(9,FontStyle.Bold), Margin = new Padding(0,0,6,0), ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(18,26,40), BorderColor = Color.FromArgb(50,65,84) };
                button.Click += (_,__) => SetCategory(category);
                _categoryButtons[i] = button; categoryRow.Controls.Add(button);
            }
            _ownedOnly = new CheckBox { Text = "Nur im Inventar", Dock = DockStyle.Right, AutoSize = true, ForeColor = Color.Gainsboro };
            filters.Controls.Add(categoryRow); filters.Controls.Add(_ownedOnly);
            var searchRow = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0,0,0,6) };
            var searchCaption = new Label { Text = "SUCHE", Dock = DockStyle.Left, Width = 68, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.Silver };
            _search = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(18,26,40), ForeColor = Color.White, Font = ShopFont(11) };
            searchRow.Controls.Add(_search); searchRow.Controls.Add(searchCaption);
            _list = new UiListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, HeaderStyle = ColumnHeaderStyle.Nonclickable, BackColor = Ink, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Font = ShopFont(10) };
            _typeIcons = BuildTypeIcons(); _list.SmallImageList = _typeIcons;
            _list.Columns.Add("Gegenstand", 235);
            _list.Columns.Add("Typ", 88);
            _list.Columns.Add("Coins", 72).TextAlign = HorizontalAlignment.Right;
            _list.Columns.Add("Status", 110);
            _results = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.Silver, Font = ShopFont(9) };
            left.Controls.Add(filters,0,0); left.Controls.Add(searchRow,0,1); left.Controls.Add(_list,0,2); left.Controls.Add(_results,0,3);
            body.Controls.Add(left,0,0);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(22,0,0,0), Margin = Padding.Empty };
            right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,70));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
            _preview = new PreviewPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(12,21,34) };
            _preview.Paint += Preview_Paint;
            _title = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Font = ShopFont(15,FontStyle.Bold), ForeColor = Color.White };
            _price = new Label { Dock = DockStyle.Fill, Font = ShopFont(12,FontStyle.Bold), ForeColor = Color.Gold, TextAlign = ContentAlignment.MiddleLeft };
            _desc = new Label { Dock = DockStyle.Fill, Padding = new Padding(0,6,0,0), ForeColor = Color.Gainsboro, AutoEllipsis = true };
            _ownership = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.Silver };
            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0,6,0,0), Margin = Padding.Empty };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
            _action = new UiButton { Dock = DockStyle.Fill, Text = "Auswählen", Font = ShopFont(10,FontStyle.Bold), BackColor = Color.FromArgb(17,45,52), ForeColor = Color.White, BorderColor = Accent, Margin = new Padding(0,0,10,0) };
            _close = new UiButton { Dock = DockStyle.Fill, Text = "Zurück", BackColor = Color.FromArgb(20,27,40), ForeColor = Color.Gainsboro, BorderColor = Color.FromArgb(70,85,110), Margin = Padding.Empty, DialogResult = DialogResult.Cancel };
            _action.Click += (_,__) => DoAction(); _close.Click += (_,__) => Close();
            buttons.Controls.Add(_action,0,0); buttons.Controls.Add(_close,1,0);
            right.Controls.Add(_preview,0,0); right.Controls.Add(_title,0,1); right.Controls.Add(_price,0,2);
            right.Controls.Add(_desc,0,3); right.Controls.Add(_ownership,0,4); right.Controls.Add(buttons,0,5);
            body.Controls.Add(right,1,0); root.Controls.Add(body,0,1);
            _feedback = new Label { Dock = DockStyle.Fill, Padding = new Padding(26,0,26,0), Text = "Wähle einen Gegenstand für die Vorschau.", TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.Silver, Font = ShopFont(9) };
            root.Controls.Add(_feedback,0,2); Controls.Add(root);
            AcceptButton = _action; CancelButton = _close;

            _ownedOnly.CheckedChanged += (_,__) => RefreshList();
            _search.TextChanged += (_,__) => RefreshList();
            _list.SelectedIndexChanged += (_,__) => OnSelectionChanged();
            _list.SizeChanged += (_,__) => LayoutListColumns();
            _previewTimer.Tick += (_,__) => { if (Visible && WindowState != FormWindowState.Minimized) _preview.Invalidate(); };
            Shown += (_,__) => { LayoutListColumns(); _previewClock.Start(); _previewTimer.Start(); };
            Activated += (_,__) => { if (Visible) _previewTimer.Start(); };
            Deactivate += (_,__) => _previewTimer.Stop();
            FormClosing += (_,__) => AppSettings.Save();
            SetCategory(0);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _previewTimer.Stop(); _previewTimer.Dispose(); _previewTint?.Dispose();
            }
            base.Dispose(disposing);
            if (disposing)
            {
                _typeIcons?.Dispose();
                foreach(var font in _fonts) font.Dispose();
                _fonts.Clear();
            }
        }

        private void SetCategory(int category)
        {
            if (category < 0 || category >= _categoryButtons.Length) throw new ArgumentOutOfRangeException(nameof(category));
            _categoryIndex = category;
            for (int i = 0; i < _categoryButtons.Length; i++)
            {
                _categoryButtons[i].BorderColor = i == category ? Accent : Color.FromArgb(50,65,84);
                _categoryButtons[i].ForeColor = i == category ? Accent : Color.Gainsboro;
                _categoryButtons[i].Invalidate();
            }
            RefreshList();
        }
        private void LayoutListColumns()
        {
            if (_list == null || _list.Columns.Count < 4) return;
            int width = Math.Max(0,_list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-12);
            _list.Columns[1].Width = 82; _list.Columns[2].Width = 64; _list.Columns[3].Width = 104;
            _list.Columns[0].Width = Math.Max(110,width-250);
            // Die native ListView berechnet den Platz für ihre Scrollleiste erst
            // nach dem Spaltenlayout. Die letzte Spalte daran ausrichten.
            _list.Columns[3].Width = -2;
            _list.Columns[3].Width = Math.Max(82,_list.Columns[3].Width-4);
        }

        private static bool IsEquipped(ShopItem item)
        {
            return item.Type == ShopItemType.Skin ? item.Id == AppSettings.EquippedSkinId
                : item.Type == ShopItemType.Trail ? item.Id == AppSettings.EquippedTrailId : item.Id == AppSettings.EquippedAuraId;
        }

        private string GetStatus(ShopItem item) => IsEquipped(item) ? "Aktiv" : AppSettings.OwnsItem(item.Id) ? "Im Inventar" : "Erhältlich";

        private void RefreshList()
        {
            if (_list == null || _refreshing) return;
            string keep = _selected?.Id;
            _refreshing = true; _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                string query = _search.Text.Trim();
                foreach(var item in ShopCatalog.Items)
                {
                    if (_categoryIndex > 0 && (int)item.Type != _categoryIndex-1) continue;
                    if (_ownedOnly.Checked && !AppSettings.OwnsItem(item.Id)) continue;
                    if (query.Length > 0 && item.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0 && item.Description.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0) continue;
                    var row = new ListViewItem(item.Name) { Tag = item, ImageKey = item.Id };
                    row.SubItems.Add(ShopCatalog.TypeLabel(item.Type));
                    row.SubItems.Add(item.Price == 0 ? "Gratis" : item.Price.ToString());
                    row.SubItems.Add(GetStatus(item));
                    row.ForeColor = IsEquipped(item) ? Accent : AppSettings.OwnsItem(item.Id) ? Color.White : Color.FromArgb(175,186,202);
                    _list.Items.Add(row);
                }
            }
            finally { _list.EndUpdate(); _refreshing = false; }
            var choice = _list.Items.Cast<ListViewItem>().FirstOrDefault(row=>((ShopItem)row.Tag).Id==keep) ?? _list.Items.Cast<ListViewItem>().FirstOrDefault();
            SetSelection(choice);
            _coinsLabel.Text = AppSettings.TotalCoins.ToString("N0")+" COINS";
            _results.Text = _list.Items.Count+" Gegenstände  ·  "+_list.Items.Cast<ListViewItem>().Count(row=>AppSettings.OwnsItem(((ShopItem)row.Tag).Id))+" im Inventar";
            LayoutListColumns();
        }

        private void SetSelection(ListViewItem row)
        {
            if (_selecting) return;
            _selecting = true;
            try
            {
                if (_selected?.Id != (row?.Tag as ShopItem)?.Id)
                {
                    _feedback.Text = "Wähle einen Gegenstand für die Vorschau.";
                    _feedback.ForeColor = Color.Silver;
                }
                if (row != null) { row.Selected = true; row.Focused = true; }
                _selected = row?.Tag as ShopItem;
                _title.Text = _selected?.Name ?? "Keine Treffer";
                _desc.Text = _selected?.Description ?? "Versuche einen anderen Suchbegriff oder Filter.";
                UpdateActionButton(); UpdatePreviewStyle(); _preview.Invalidate();
            }
            finally { _selecting = false; }
        }

        private bool SelectItem(string id)
        {
            var row = _list.Items.Cast<ListViewItem>().FirstOrDefault(item=>((ShopItem)item.Tag).Id==id);
            if (row == null) return false;
            foreach(ListViewItem other in _list.SelectedItems) other.Selected = false;
            SetSelection(row); if (_list.IsHandleCreated) row.EnsureVisible(); return true;
        }

        private void OnSelectionChanged()
        {
            if (_refreshing || _selecting) return;
            SetSelection(_list.SelectedItems.Count>0 ? _list.SelectedItems[0] : null);
        }

        private void UpdateActionButton()
        {
            if (_selected == null)
            {
                _price.Text = ""; _ownership.Text = ""; _action.Text = "Auswählen"; _action.Enabled = false; return;
            }
            bool owned = AppSettings.OwnsItem(_selected.Id), equipped = IsEquipped(_selected);
            _price.Text = _selected.Price == 0 ? "GRATIS" : _selected.Price+" COINS";
            _ownership.Text = equipped ? "Aktuell ausgerüstet" : owned ? "Bereits in deinem Inventar"
                : AppSettings.TotalCoins < _selected.Price ? "Dir fehlen "+(_selected.Price-AppSettings.TotalCoins)+" Coins." : "Mit deinen erspielten Coins erhältlich";
            _ownership.ForeColor = equipped ? Accent : Color.Silver;
            _action.Text = equipped ? "Ausgerüstet" : owned ? "Ausrüsten" : "Kaufen und ausrüsten";
            _action.Enabled = !equipped && (owned || AppSettings.TotalCoins >= _selected.Price);
            _action.DisabledForeColor = equipped ? Accent : Color.Gray;
        }

        private void DoAction()
        {
            var item = _selected;
            if (item == null) return;
            bool owned = AppSettings.OwnsItem(item.Id);
            if (!owned)
            {
                if (!AppSettings.TrySpendCoins(item.Price))
                {
                    _feedback.Text = "Für "+item.Name+" fehlen dir noch Coins."; UpdateActionButton(); return;
                }
                AppSettings.GrantItem(item.Id);
            }
            AppSettings.EquipItem(item.Id,item.Type);
            RefreshList();
            _feedback.Text = item.Name+(owned ? " ausgerüstet." : " gekauft und ausgerüstet.");
            _feedback.ForeColor = Accent;
        }

        private void UpdatePreviewStyle()
        {
            var skin = _selected?.Type == ShopItemType.Skin ? _selected : ShopCatalog.Get(AppSettings.EquippedSkinId);
            Color color = skin?.Primary ?? Color.DeepSkyBlue;
            if (_previewTint == null || color != _previewColor)
            {
                _previewTint?.Dispose(); _previewTint = GameArt.CreateTint(color); _previewColor = color;
            }
            var aura = _selected?.Type == ShopItemType.Aura ? _selected : ShopCatalog.Get(AppSettings.EquippedAuraId);
            _auraColor = aura?.Primary ?? Color.Transparent;
            _trail = _selected?.Type == ShopItemType.Trail ? _selected : ShopCatalog.Get(AppSettings.EquippedTrailId);
        }

        private void Preview_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(12,21,34)); g.SmoothingMode = SmoothingMode.AntiAlias;
            int width = _preview.ClientSize.Width, height = _preview.ClientSize.Height;
            if (width < 10 || height < 10) return;
            using(var grid=new Pen(Color.FromArgb(22,70,200,230)))
            {
                for(int x=0;x<width;x+=32) g.DrawLine(grid,x,0,x,height);
                for(int y=0;y<height;y+=32) g.DrawLine(grid,0,y,width,y);
            }
            float feet = height-30, size = Math.Min(156f,Math.Max(64,height-66));
            float center = width*0.60f;
            using(var stage=new SolidBrush(Color.FromArgb(32,48,68)))
                g.FillRectangle(stage,18,feet+2,width-36,4);
            if (_trail != null && _trail.Primary.A>0)
            {
                Color[] rainbow={Color.Red,Color.Orange,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue,Color.Violet};
                for(int i=0;i<18;i++)
                {
                    float t=i/17f;
                    Color c = _trail.Id=="trail_rainbow" ? rainbow[(i+(int)(_previewClock.Elapsed.TotalSeconds*5))%rainbow.Length]
                        : _trail.Secondary.A>0 ? Color.FromArgb((int)(_trail.Primary.R*(1-t)+_trail.Secondary.R*t),(int)(_trail.Primary.G*(1-t)+_trail.Secondary.G*t),(int)(_trail.Primary.B*(1-t)+_trail.Secondary.B*t)) : _trail.Primary;
                    using(var pen=new Pen(Color.FromArgb(40+i*7,c),6) {StartCap=LineCap.Round,EndCap=LineCap.Round})
                        g.DrawLine(pen,center-size*0.95f+i*size*0.035f,feet-size*0.42f,center-size*0.95f+(i+1)*size*0.035f,feet-size*0.42f);
                }
            }
            if (_auraColor.A>0)
            {
                using(var fill=new SolidBrush(Color.FromArgb(35,_auraColor)))
                using(var border=new Pen(Color.FromArgb(160,_auraColor),2))
                { g.FillEllipse(fill,center-size*0.56f,feet-size,size*1.12f,size); g.DrawEllipse(border,center-size*0.56f,feet-size,size*1.12f,size); }
            }
            int frame=(int)(_previewClock.Elapsed.TotalSeconds*12)%4;
            GameArt.DrawRunnerPreview(g,new RectangleF(center-size*0.5f,feet-size,size,size),frame,_previewTint);
        }

        private static ImageList BuildTypeIcons()
        {
            var icons=new ImageList {ColorDepth=ColorDepth.Depth32Bit,ImageSize=new Size(32,42)};
            if (icons.Handle == IntPtr.Zero) throw new InvalidOperationException("Shop icons could not be initialized");
            foreach(var item in ShopCatalog.Items)
            using(var bitmap=new Bitmap(32,42))
            {
                using(Graphics g=Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Transparent); g.SmoothingMode=SmoothingMode.AntiAlias;
                    if(item.Type==ShopItemType.Skin)
                    {
                        using(var tint=GameArt.CreateTint(item.Primary))
                            GameArt.DrawRunnerPreview(g,new RectangleF(2,3,28,36),4,tint);
                    }
                    else if(item.Type==ShopItemType.Trail)
                    {
                        Color[] rainbow={Color.Red,Color.Orange,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue};
                        for(int i=0;i<6;i++)
                        {
                            Color color=item.Id=="trail_rainbow" ? rainbow[i] : item.Secondary.A>0 && i>=3 ? item.Secondary : item.Primary.A>0 ? item.Primary : Color.DimGray;
                            using(var pen=new Pen(color,4)) g.DrawLine(pen,4+i*4,30-i*3,8+i*4,27-i*3);
                        }
                    }
                    else
                    {
                        using(var pen=new Pen(item.Primary.A>0 ? item.Primary : Color.DimGray,2)) g.DrawEllipse(pen,5,10,22,22);
                    }
                }
                icons.Images.Add(item.Id,bitmap);
            }
            return icons;
        }

        private sealed class PreviewPanel : Panel
        {
            internal PreviewPanel() { DoubleBuffered=true; ResizeRedraw=true; }
        }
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
                using (var b = new SolidBrush(Color.FromArgb(22, 34, 52)))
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

                Color back = alt ? Color.FromArgb(16, 24, 38) : Color.FromArgb(11, 18, 30);
                if (selected) back = Color.FromArgb(20, 66, 79);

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
