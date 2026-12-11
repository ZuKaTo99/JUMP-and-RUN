using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class AchievementsForm : GameMenuForm
    {
        private readonly MenuListView _list=new MenuListView();
        private readonly TextBox _search=new TextBox();
        private readonly ComboBox _category=new ComboBox(),_filter=new ComboBox();
        private readonly Label _counter=new Label(),_detail=new Label(),_empty=new Label();
        private readonly ImageList _rowHeightImages=new ImageList();
        private readonly List<AchievementInfo> _visible=new List<AchievementInfo>();
        private Dictionary<AchievementId,bool> _snapshot;
        private static readonly string[] Groups={"Alle Kategorien","Strecke & Tempo","Münzen & Power-ups","Bewegung","Checkpoints","Events"};

        public AchievementsForm()
        {
            Text="Meilensteine";ClientSize=new Size(960,660);MinimumSize=new Size(800,550);
            StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(24,16,24,12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,78));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));root.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,86));root.RowStyles.Add(new RowStyle(SizeType.Absolute,62));
            root.Controls.Add(MenuHeading("MEILENSTEINE","Deine Fortschritte mit "+AppSettings.PlayerName+"."),0,0);
            _counter.Dock=DockStyle.Fill;_counter.ForeColor=Accent;root.Controls.Add(_counter,0,1);
            var filters=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            filters.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));
            _category.DropDownStyle=_filter.DropDownStyle=ComboBoxStyle.DropDownList;_category.Dock=_filter.Dock=DockStyle.Fill;
            _category.Items.AddRange(Groups);_category.SelectedIndex=0;_category.AccessibleName="Meilensteinkategorie";_category.Margin=new Padding(0,5,10,5);
            _filter.Items.AddRange(new object[]{"Alle Ziele","Offen","Erreicht"});_filter.SelectedIndex=0;_filter.AccessibleName="Meilensteinstatus";_filter.Margin=new Padding(0,5,0,5);
            filters.Controls.Add(MenuSearch(_search,"Ziele suchen"),0,0);filters.Controls.Add(_category,1,0);filters.Controls.Add(_filter,2,0);root.Controls.Add(filters,0,2);
            var content=new Panel {Dock=DockStyle.Fill,BackColor=Card,Margin=Padding.Empty,Padding=new Padding(1)};
            _list.Dock=DockStyle.Fill;_list.Font=MenuFont(10);_list.ShowItemToolTips=true;
            _rowHeightImages.ImageSize=new Size(1,36);_list.SmallImageList=_rowHeightImages;
            foreach(string heading in new[]{"Status","Meilenstein","Ziel"})_list.Columns.Add(heading);
            _empty.Text="Keine Meilensteine für diese Auswahl.\nPasse die Suche oder die Filter an.";_empty.Dock=DockStyle.Fill;_empty.TextAlign=ContentAlignment.MiddleCenter;_empty.ForeColor=Muted;
            content.Controls.Add(_list);content.Controls.Add(_empty);root.Controls.Add(content,0,3);
            _detail.Dock=DockStyle.Fill;_detail.Padding=new Padding(12,12,12,8);_detail.ForeColor=Muted;_detail.BackColor=Card;_detail.Margin=new Padding(0,10,0,0);root.Controls.Add(_detail,0,4);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Padding=new Padding(0,14,0,0),Margin=Padding.Empty};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,166));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));
            var refresh=MenuAction("Aktualisieren","milestonesRefresh");refresh.Margin=new Padding(0,0,10,0);refresh.Click+=(_,__)=>RefreshSnapshot();
            var back=MenuAction("Zurück","milestonesBack",true);back.Margin=Padding.Empty;back.Click+=(_,__)=>Close();
            footer.Controls.Add(refresh,1,0);footer.Controls.Add(back,2,0);root.Controls.Add(footer,0,5);Controls.Add(root);AcceptButton=back;CancelButton=back;
            _search.TextChanged+=(_,__)=>ApplyFilters();_category.SelectedIndexChanged+=(_,__)=>ApplyFilters();_filter.SelectedIndexChanged+=(_,__)=>ApplyFilters();
            _list.SelectedIndexChanged+=(_,__)=>ShowDetail();_list.SizeChanged+=(_,__)=>FitColumns();Shown+=(_,__)=>RefreshSnapshot();RefreshSnapshot();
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
                (_category.SelectedIndex<=0 || GroupOf(a.Id)==Groups[_category.SelectedIndex]) &&
                (_filter.SelectedIndex!=1 || !IsUnlocked(a.Id)) && (_filter.SelectedIndex!=2 || IsUnlocked(a.Id)) &&
                (query.Length==0 || a.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 || a.Description.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)));
            _list.BeginUpdate();try
            {
                _list.Items.Clear();
                foreach(var entry in _visible)
                {
                    bool unlocked=IsUnlocked(entry.Id);
                    var row=new ListViewItem(unlocked?"Erreicht":"Offen"){Tag=entry,ToolTipText=entry.Title+"\n"+entry.Description,ForeColor=unlocked?Accent:Muted};
                    row.SubItems.Add(entry.Title);row.SubItems.Add(entry.Description);_list.Items.Add(row);
                }
            }
            finally {_list.EndUpdate();}
            int unlockedCount=AchievementStore.Catalog.Count(a=>IsUnlocked(a.Id));
            _counter.Text=unlockedCount+" / "+AchievementStore.Catalog.Count+" erreicht  ·  "+_visible.Count+" Ziele in dieser Auswahl";
            _empty.Visible=_visible.Count==0;_list.Visible=_visible.Count>0;
            if(_empty.Visible)_empty.BringToFront();else _list.BringToFront();
            FitColumns();ShowDetail();
        }
        private void ShowDetail()
        {
            var entry=_list.SelectedItems.Count==1?_list.SelectedItems[0].Tag as AchievementInfo:null;
            _detail.Text=entry==null?"Wähle ein Ziel, um die vollständige Beschreibung zu lesen.":entry.Title+"  ·  "+(IsUnlocked(entry.Id)?"Erreicht":"Noch offen")+"\n"+entry.Description;
        }
        private void FitColumns()
        {
            if(_list.Columns.Count!=3)return;int space=Math.Max(600,_list.ClientSize.Width-24);
            _list.Columns[0].Width=92;_list.Columns[1].Width=175;_list.Columns[2].Width=space-267;
        }
        protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing)_rowHeightImages.Dispose();}
    }
}
