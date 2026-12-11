using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class AchievementsForm : GameMenuForm
    {
        private readonly TextBox _search=new TextBox();
        private readonly ComboBox _filter=new ComboBox();
        private readonly Label _counter=new Label(),_detail=new Label(),_empty=new Label();
        private readonly MilestoneBoard _board;
        private readonly MilestoneHeader _header;
        private readonly MilestoneCategoryButton[] _categories=new MilestoneCategoryButton[6];
        private readonly List<AchievementInfo> _visible=new List<AchievementInfo>();
        private Dictionary<AchievementId,bool> _snapshot;
        private int _categoryIndex;
        private static readonly string[] Groups={"Alle Kategorien","Strecke & Tempo","Münzen & Power-ups","Bewegung","Checkpoints","Events"};
        private static readonly string[] ShortGroups={"Alle Ziele","Strecke","Sammlung","Bewegung","Checkpoints","Events"};

        public AchievementsForm()
        {
            Text="Meilensteine";ClientSize=new Size(1000,720);MinimumSize=new Size(800,550);
            StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(24,16,24,12)};
            foreach(int height in new[]{96,46,54})root.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,72));root.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
            _header=new MilestoneHeader(MenuFont(25,FontStyle.Bold),MenuFont(10),MenuFont(16,FontStyle.Bold)) {Dock=DockStyle.Fill,Margin=new Padding(0,0,0,10)};
            root.Controls.Add(_header,0,0);
            var filters=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            filters.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,158));
            filters.Controls.Add(MenuSearch(_search,"Ziele suchen"),0,0);
            _search.BorderStyle=BorderStyle.FixedSingle;
            _filter.DropDownStyle=ComboBoxStyle.DropDownList;_filter.DrawMode=DrawMode.OwnerDrawFixed;_filter.FlatStyle=FlatStyle.Flat;
            _filter.BackColor=Card;_filter.ForeColor=ForeColor;_filter.Font=MenuFont(10);_filter.ItemHeight=25;
            _filter.Dock=DockStyle.Fill;_filter.Margin=new Padding(0,4,0,4);_filter.AccessibleName="Meilensteinstatus";
            _filter.Items.AddRange(new object[]{"Alle Ziele","Noch offen","Erreicht"});_filter.SelectedIndex=0;
            _filter.DrawItem+=(_,e)=>
            {
                using(var brush=new SolidBrush((e.State & DrawItemState.Selected)!=0?Color.FromArgb(29,63,78):Card))e.Graphics.FillRectangle(brush,e.Bounds);
                if(e.Index>=0){var rect=e.Bounds;rect.Inflate(-8,0);TextRenderer.DrawText(e.Graphics,_filter.Items[e.Index].ToString(),_filter.Font,rect,ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);}
            };
            filters.Controls.Add(_filter,1,0);root.Controls.Add(filters,0,1);
            var categories=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=6,RowCount=1,Margin=Padding.Empty};
            categories.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            for(int i=0;i<6;i++)
            {
                int index=i;categories.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/6f));
                var button=new MilestoneCategoryButton {Text=ShortGroups[i],Name="milestoneCategory"+i,AccessibleName=Groups[i],Font=MenuFont(9.5f,FontStyle.Bold),Dock=DockStyle.Fill,Margin=new Padding(0,0,i==5?0:8,8)};
                button.Click+=(_,__)=>{_categoryIndex=index;ApplyFilters();};_categories[i]=button;categories.Controls.Add(button,i,0);
            }
            root.Controls.Add(categories,0,2);
            var content=new Panel {Dock=DockStyle.Fill,Margin=Padding.Empty};
            _board=new MilestoneBoard(MenuFont(11.5f,FontStyle.Bold),MenuFont(9.5f),MenuFont(9,FontStyle.Bold)) {Dock=DockStyle.Fill,Name="milestoneCards",AccessibleName="Meilensteine"};
            _board.SelectionChanged+=(_,__)=>ShowDetail();
            _empty.Text="Hier gibt es gerade keine passenden Ziele.\nPasse die Suche oder die Auswahl an.";_empty.Dock=DockStyle.Fill;_empty.TextAlign=ContentAlignment.MiddleCenter;_empty.ForeColor=Muted;
            content.Controls.Add(_board);content.Controls.Add(_empty);root.Controls.Add(content,0,3);
            _detail.Dock=DockStyle.Fill;_detail.Padding=new Padding(12,9,12,6);_detail.ForeColor=Color.Gainsboro;_detail.BackColor=Card;_detail.Margin=new Padding(0,8,0,0);root.Controls.Add(_detail,0,4);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(0,12,0,0),Margin=Padding.Empty};
            footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));
            _counter.Dock=DockStyle.Fill;_counter.ForeColor=Muted;_counter.Font=MenuFont(9);_counter.TextAlign=ContentAlignment.MiddleLeft;footer.Controls.Add(_counter,0,0);
            var back=MenuAction("Zurück","milestonesBack",true);back.Margin=Padding.Empty;back.Click+=(_,__)=>Close();footer.Controls.Add(back,1,0);
            root.Controls.Add(footer,0,5);Controls.Add(root);AcceptButton=back;CancelButton=back;
            _search.TextChanged+=(_,__)=>ApplyFilters();_filter.SelectedIndexChanged+=(_,__)=>ApplyFilters();Shown+=(_,__)=>RefreshSnapshot();RefreshSnapshot();
        }
        private void RefreshSnapshot(){_snapshot=AchievementStore.GetSnapshot();ApplyFilters();}
        private static string GroupOf(AchievementId id)
        {
            string key=id.ToString();
            if(key.StartsWith("Coins") || key.StartsWith("Combo") || key.StartsWith("Pick") || key.StartsWith("Shield"))return Groups[2];
            if(key.StartsWith("Dash") || key.StartsWith("AirDash") || key.StartsWith("Pad"))return Groups[3];
            if(key.StartsWith("Checkpoint"))return Groups[4];
            if(key.StartsWith("Event"))return Groups[5];
            return Groups[1];
        }
        private bool IsUnlocked(AchievementId id)=>_snapshot!=null && _snapshot.TryGetValue(id,out bool unlocked) && unlocked;
        private void ApplyFilters()
        {
            if(_snapshot==null)return;
            string query=_search.Text.Trim();
            _visible.Clear();_visible.AddRange(AchievementStore.Catalog.Where(a=>
                (_categoryIndex==0 || GroupOf(a.Id)==Groups[_categoryIndex]) &&
                (_filter.SelectedIndex!=1 || !IsUnlocked(a.Id)) && (_filter.SelectedIndex!=2 || IsUnlocked(a.Id)) &&
                (query.Length==0 || a.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 || a.Description.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)));
            var unlockedIds=new HashSet<AchievementId>(_snapshot.Where(pair=>pair.Value).Select(pair=>pair.Key));
            _board.SetEntries(_visible,unlockedIds);
            for(int i=0;i<_categories.Length;i++)
            {
                var entries=AchievementStore.Catalog.Where(a=>i==0 || GroupOf(a.Id)==Groups[i]).ToArray();
                _categories[i].SetProgress(entries.Count(a=>IsUnlocked(a.Id)),entries.Length,i==_categoryIndex);
            }
            int done=AchievementStore.Catalog.Count(a=>IsUnlocked(a.Id));
            _header.SetProgress(done,AchievementStore.Catalog.Count,AppSettings.PlayerName);
            _counter.Text=_visible.Count+(_visible.Count==1?" Ziel in dieser Auswahl":" Ziele in dieser Auswahl");
            _empty.Visible=_visible.Count==0;_board.Visible=_visible.Count>0;
            if(_empty.Visible)_empty.BringToFront();else _board.BringToFront();ShowDetail();
        }
        private void ShowDetail()
        {
            var entry=_board.SelectedEntry;
            _detail.Text=entry==null?"Die Kategorien zeigen deine bereits erreichten Ziele.":entry.Title+"  ·  "+(IsUnlocked(entry.Id)?"Erreicht":"Noch offen")+"\n"+entry.Description;
        }
    }

    internal sealed class MilestoneHeader : Control
    {
        private readonly Font _heading,_small,_number;
        private int _done,_total;private string _player="";
        internal MilestoneHeader(Font heading,Font small,Font number)
        {_heading=heading;_small=small;_number=number;DoubleBuffered=true;}
        internal void SetProgress(int done,int total,string player){_done=done;_total=total;_player=player;Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            using(var gradient=new LinearGradientBrush(ClientRectangle,Color.FromArgb(18,38,53),GameMenuForm.Card,0f))g.FillRectangle(gradient,ClientRectangle);
            using(var pen=new Pen(Color.FromArgb(39,70,88)))g.DrawRectangle(pen,0,0,Width-1,Height-1);
            int right=Math.Max(220,Width-240);
            TextRenderer.DrawText(g,"MEILENSTEINE",_heading,new Rectangle(18,8,right-18,44),Color.White,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,"Deine Erfolge · "+_player,_small,new Rectangle(20,54,right-20,24),GameMenuForm.Muted,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            int percent=_total==0?0:(int)Math.Round(_done*100.0/_total);
            TextRenderer.DrawText(g,percent+" %",_number,new Rectangle(right,12,Width-right-18,30),GameMenuForm.Accent,TextFormatFlags.Right|TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g,_done+" von "+_total+" erreicht",_small,new Rectangle(right,43,Width-right-18,22),GameMenuForm.Muted,TextFormatFlags.Right|TextFormatFlags.NoPrefix);
            var track=new Rectangle(right,70,Width-right-20,5);using(var brush=new SolidBrush(Color.FromArgb(30,49,66)))g.FillRectangle(brush,track);
            if(_total>0)using(var brush=new SolidBrush(GameMenuForm.Accent))g.FillRectangle(brush,track.X,track.Y,track.Width*_done/(float)_total,track.Height);
        }
    }

    internal sealed class MilestoneCategoryButton : Button
    {
        private int _done,_total;private bool _selected,_hover;
        internal MilestoneCategoryButton(){FlatStyle=FlatStyle.Flat;BackColor=GameMenuForm.Card;ForeColor=Color.Gainsboro;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        internal void SetProgress(int done,int total,bool selected){_done=done;_total=total;_selected=selected;Invalidate();}
        protected override void OnMouseEnter(EventArgs e){_hover=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){_hover=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            using(var fill=new SolidBrush(_selected?Color.FromArgb(23,61,72):_hover?Color.FromArgb(25,39,55):GameMenuForm.Card))e.Graphics.FillRectangle(fill,ClientRectangle);
            using(var pen=new Pen(_selected || Focused?GameMenuForm.Accent:Color.FromArgb(37,53,70)))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
            var rect=new Rectangle(4,4,Width-8,20);TextRenderer.DrawText(e.Graphics,Text,Font,rect,_selected?Color.White:ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            rect.Y=24;rect.Height=17;TextRenderer.DrawText(e.Graphics,_done+" / "+_total,Font,rect,_selected?GameMenuForm.Accent:GameMenuForm.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class MilestoneBoard : ScrollableControl
    {
        private readonly Font _titleFont,_descriptionFont,_badgeFont;
        private readonly List<AchievementInfo> _entries=new List<AchievementInfo>();
        private HashSet<AchievementId> _unlocked=new HashSet<AchievementId>();
        private int _selected=-1,_columns=1,_cardWidth=300,_scroll,_contentHeight,_dragOffset;private bool _layout,_dragging;
        private const int Gap=12,CardHeight=118;
        internal event EventHandler SelectionChanged;
        internal AchievementInfo SelectedEntry=>_selected>=0 && _selected<_entries.Count?_entries[_selected]:null;
        internal MilestoneBoard(Font title,Font description,Font badge)
        {
            _titleFont=title;_descriptionFont=description;_badgeFont=badge;BackColor=GameMenuForm.Ink;AutoScroll=false;TabStop=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);
        }
        internal void SetEntries(IEnumerable<AchievementInfo> entries,HashSet<AchievementId> unlocked)
        {
            AchievementId? old=SelectedEntry?.Id;_entries.Clear();_entries.AddRange(entries);_unlocked=unlocked;
            _selected=old.HasValue?_entries.FindIndex(a=>a.Id==old.Value):-1;if(_selected<0 && _entries.Count>0)_selected=0;
            _scroll=0;LayoutCards();SelectionChanged?.Invoke(this,EventArgs.Empty);Invalidate();
        }
        private void LayoutCards()
        {
            if(_layout)return;_layout=true;
            try
            {
                int width=Math.Max(1,ClientSize.Width-20);
                _columns=Math.Max(1,Math.Min(3,(width+Gap)/290));_cardWidth=Math.Max(1,(width-Gap*(_columns-1))/_columns);
                int rows=(_entries.Count+_columns-1)/_columns;_contentHeight=rows==0?0:rows*(CardHeight+Gap)-Gap+4;
                _scroll=Math.Min(_scroll,Math.Max(0,_contentHeight-ClientSize.Height));
            }
            finally{_layout=false;}
            Invalidate();
        }
        internal Rectangle CardBounds(int index)=>new Rectangle(index%_columns*(_cardWidth+Gap),index/_columns*(CardHeight+Gap)-_scroll,_cardWidth,CardHeight);
        private void ScrollTo(int value){_scroll=Math.Max(0,Math.Min(Math.Max(0,_contentHeight-ClientSize.Height),value));Invalidate();}
        private Rectangle ScrollThumb()
        {
            int height=Math.Max(1,ClientSize.Height-4);
            int thumb=Math.Min(height,Math.Max(26,height*ClientSize.Height/Math.Max(1,_contentHeight)));
            int y=2+(height-thumb)*_scroll/Math.Max(1,_contentHeight-ClientSize.Height);
            return new Rectangle(ClientSize.Width-10,y,6,thumb);
        }
        internal void SelectEntry(int index)
        {
            if(_entries.Count==0)return;_selected=Math.Max(0,Math.Min(_entries.Count-1,index));
            var rect=CardBounds(_selected);
            if(rect.Top<0)ScrollTo(_scroll+rect.Top);
            else if(rect.Bottom>ClientSize.Height)ScrollTo(_scroll+rect.Bottom-ClientSize.Height);
            AccessibleName="Meilensteine: "+SelectedEntry.Title;SelectionChanged?.Invoke(this,EventArgs.Empty);Invalidate();
        }
        internal void MoveSelection(int direction)=>SelectEntry(_selected+(Math.Abs(direction)==2?Math.Sign(direction):Math.Sign(direction)*_columns));
        protected override bool IsInputKey(Keys keyData)
        {var key=keyData & Keys.KeyCode;return key==Keys.Left || key==Keys.Right || key==Keys.Up || key==Keys.Down || key==Keys.Home || key==Keys.End || key==Keys.PageUp || key==Keys.PageDown || key==Keys.Enter || key==Keys.Space || base.IsInputKey(keyData);}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch(e.KeyCode)
            {
                case Keys.Enter:case Keys.Space:SelectionChanged?.Invoke(this,EventArgs.Empty);break;
                case Keys.Right:MoveSelection(2);break;case Keys.Left:MoveSelection(-2);break;
                case Keys.Down:MoveSelection(1);break;case Keys.Up:MoveSelection(-1);break;
                case Keys.Home:SelectEntry(0);break;case Keys.End:SelectEntry(_entries.Count-1);break;
                case Keys.PageDown:SelectEntry(_selected+Math.Max(1,ClientSize.Height/(CardHeight+Gap))*_columns);break;
                case Keys.PageUp:SelectEntry(_selected-Math.Max(1,ClientSize.Height/(CardHeight+Gap))*_columns);break;
                default:base.OnKeyDown(e);return;
            }
            e.Handled=e.SuppressKeyPress=true;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();
            if(e.X>=ClientSize.Width-16 && _contentHeight>ClientSize.Height)
            {
                var thumb=ScrollThumb();_dragOffset=thumb.Contains(e.Location)?e.Y-thumb.Y:thumb.Height/2;
                _dragging=Capture=true;DragScroll(e.Y);return;
            }
            for(int i=0;i<_entries.Count;i++)if(CardBounds(i).Contains(e.Location)){SelectEntry(i);break;}
        }
        private void DragScroll(int y)
        {var thumb=ScrollThumb();ScrollTo((int)((long)(y-2-_dragOffset)*Math.Max(0,_contentHeight-ClientSize.Height)/Math.Max(1,ClientSize.Height-4-thumb.Height)));}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(_dragging)DragScroll(e.Y);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);_dragging=Capture=false;}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)_dragging=false;}
        protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);ScrollTo(_scroll-e.Delta*40/120*Math.Max(1,SystemInformation.MouseWheelScrollLines));}
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);LayoutCards();}
        protected override void OnScroll(ScrollEventArgs e){base.OnScroll(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            for(int i=0;i<_entries.Count;i++)
            {
                Rectangle card=CardBounds(i);if(!card.IntersectsWith(e.ClipRectangle))continue;
                bool done=_unlocked.Contains(_entries[i].Id),selected=i==_selected;
                using(var fill=new SolidBrush(selected?Color.FromArgb(22,39,56):GameMenuForm.Card))e.Graphics.FillRectangle(fill,card);
                using(var line=new Pen(selected?GameMenuForm.Accent:Color.FromArgb(36,51,68),selected?2:1))e.Graphics.DrawRectangle(line,card.X+1,card.Y+1,card.Width-3,card.Height-3);
                Color accent=done?Color.FromArgb(100,233,174):Color.FromArgb(123,146,170);
                using(var fill=new SolidBrush(accent))e.Graphics.FillRectangle(fill,card.X+1,card.Y+1,3,card.Height-2);
                var badge=new Rectangle(card.X+14,card.Y+12,82,20);using(var fill=new SolidBrush(done?Color.FromArgb(25,61,53):Color.FromArgb(31,42,58)))e.Graphics.FillRectangle(fill,badge);
                TextRenderer.DrawText(e.Graphics,done?"ERREICHT":"OFFEN",_badgeFont,badge,accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                var title=new Rectangle(card.X+14,card.Y+40,card.Width-28,24);TextRenderer.DrawText(e.Graphics,_entries[i].Title,_titleFont,title,done?Color.White:Color.FromArgb(204,214,228),TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
                var description=new Rectangle(card.X+14,card.Y+69,card.Width-28,40);TextRenderer.DrawText(e.Graphics,_entries[i].Description,_descriptionFont,description,GameMenuForm.Muted,TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.TextBoxControl);
                if(selected && Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(card.X+5,card.Y+5,card.Width-11,card.Height-11),GameMenuForm.Accent,GameMenuForm.Card);
            }
            if(_contentHeight>ClientSize.Height)
            {
                using(var brush=new SolidBrush(GameMenuForm.Card))e.Graphics.FillRectangle(brush,ClientSize.Width-10,2,6,Math.Max(1,ClientSize.Height-4));
                using(var brush=new SolidBrush(_dragging?GameMenuForm.Accent:Color.FromArgb(70,103,127)))e.Graphics.FillRectangle(brush,ScrollThumb());
            }
        }
    }
}
