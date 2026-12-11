using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public class HighscoresForm : GameMenuForm
    {
        private readonly MenuListView _list=new MenuListView();
        private readonly List<HighscoreEntry> _rows=new List<HighscoreEntry>(),_all=new List<HighscoreEntry>();
        private readonly TextBox _search=new TextBox();
        private readonly CheckBox _mine=new CheckBox();
        private readonly ComboBox _sort=new ComboBox();
        private readonly ComboBox _mode=new ComboBox();
        private readonly Label _status=new Label(),_empty=new Label(),_totals=new Label();
        private readonly ImageList _rowHeightImages=new ImageList();
        private readonly MenuButton _btnReset,_btnDelete,_btnBack;
        private bool _archivePending;
        private static readonly CultureInfo De=CultureInfo.GetCultureInfo("de-DE");

        public HighscoresForm()
        {
            Text="Bestenliste";ClientSize=new Size(1020,650);MinimumSize=new Size(800,540);
            StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(24,16,24,12)};
            foreach(float height in new[]{74f,38f,46f,40f})root.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,66));
            root.Controls.Add(MenuHeading("BESTENLISTE","Jeder Run zählt. Finde deinen nächsten Bestwert."),0,0);
            _totals.Dock=DockStyle.Fill;_totals.ForeColor=Accent;_totals.AutoEllipsis=true;root.Controls.Add(_totals,0,1);
            var filters=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            filters.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,156));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
            _search.Dock=DockStyle.Fill;_search.Font=MenuFont(11);_search.BackColor=Card;_search.ForeColor=Color.Gainsboro;_search.AccessibleName="Spieler suchen";_search.Margin=new Padding(0,5,16,5);
            _mine.Text="Nur mein Profil";_mine.AutoSize=true;_mine.ForeColor=Color.Gainsboro;_mine.Margin=new Padding(0,7,10,5);
            _sort.Dock=DockStyle.Fill;_sort.DropDownStyle=ComboBoxStyle.DropDownList;_sort.Items.AddRange(new object[]{"Beste Punktzahl","Weiteste Distanz","Neueste Läufe"});_sort.SelectedIndex=0;_sort.AccessibleName="Läufe sortieren";_sort.Margin=new Padding(0,5,0,5);
            filters.Controls.Add(MenuSearch(_search,"Spieler suchen"),0,0);filters.Controls.Add(_mine,1,0);filters.Controls.Add(_sort,2,0);root.Controls.Add(filters,0,2);
            var modes=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
            var modeLabel=MenuLabel("Spielmodus",10);modeLabel.Margin=new Padding(0,8,16,0);modes.Controls.Add(modeLabel);
            _mode.Name="scoresMode";_mode.AccessibleName="Spielmodus der Bestenliste";_mode.DropDownStyle=ComboBoxStyle.DropDownList;_mode.Width=240;_mode.Margin=new Padding(0,4,0,0);
            _mode.Items.AddRange(new object[]{"Alle Modi / Archiv","Normal","Hardcore","Ältere Läufe · Modus unbekannt"});_mode.SelectedIndex=0;
            modes.Controls.Add(_mode);root.Controls.Add(modes,0,3);
            var content=new Panel {Dock=DockStyle.Fill,BackColor=Card,Margin=Padding.Empty,Padding=new Padding(1)};
            _list.Dock=DockStyle.Fill;_list.Font=MenuFont(10);_list.ShowItemToolTips=true;
            _rowHeightImages.ImageSize=new Size(1,34);_list.SmallImageList=_rowHeightImages;
            foreach(string heading in new[]{"#","Spieler","Score","Distanz","Coins","Tode","Datum"})_list.Columns.Add(heading);
            foreach(int index in new[]{2,3,4,5})_list.Columns[index].TextAlign=HorizontalAlignment.Right;
            _empty.TextAlign=ContentAlignment.MiddleCenter;_empty.Dock=DockStyle.Fill;_empty.ForeColor=Muted;_empty.Font=MenuFont(12);
            content.Controls.Add(_list);content.Controls.Add(_empty);root.Controls.Add(content,0,4);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Padding=new Padding(0,16,0,0),Margin=Padding.Empty};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int width in new[]{182,154,130})footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
            _status.Dock=DockStyle.Fill;_status.AutoEllipsis=true;_status.ForeColor=Muted;
            _btnReset=MenuAction("Alle Läufe löschen","scoresReset");_btnDelete=MenuAction("Run löschen","scoresDelete");_btnBack=MenuAction("Zurück","scoresBack",true);
            _btnReset.Margin=_btnDelete.Margin=new Padding(0,0,10,0);_btnBack.Margin=Padding.Empty;
            _btnReset.Click+=(_,__)=>ResetAll();_btnDelete.Click+=(_,__)=>DeleteSelected();_btnBack.Click+=(_,__)=>Close();
            footer.Controls.Add(_status,0,0);footer.Controls.Add(_btnReset,1,0);footer.Controls.Add(_btnDelete,2,0);footer.Controls.Add(_btnBack,3,0);
            root.Controls.Add(footer,0,5);Controls.Add(root);AcceptButton=_btnBack;CancelButton=_btnBack;
            _search.TextChanged+=(_,__)=>ApplyFilters();_mine.CheckedChanged+=(_,__)=>ApplyFilters();_sort.SelectedIndexChanged+=(_,__)=>ApplyFilters();
            _mode.SelectedIndexChanged+=(_,__)=>ApplyFilters();
            _list.SelectedIndexChanged+=(_,__)=>UpdateActions();_list.SizeChanged+=(_,__)=>FitColumns();
            Shown+=(_,__)=>Reload();Reload();
            Shown+=RefreshPendingRuns;
        }
        private async void RefreshPendingRuns(object sender,EventArgs e)
        {
            var pending=HighscoreStore.FlushPendingRunsAsync();
            if(pending.IsCompleted)return;
            _archivePending=true;_status.Text="Run wird noch gespeichert …";UpdateActions();
            await pending;
            if(IsDisposed || Disposing)return;
            _archivePending=false;_status.Text="";Reload();
        }
        private void Reload()
        {
            _all.Clear();_all.AddRange(HighscoreStore.LoadAll());ApplyFilters();
        }
        private void ApplyFilters()
        {
            IEnumerable<HighscoreEntry> filtered=_all;
            if(_mode.SelectedIndex>0)
            {
                RunMode mode=_mode.SelectedIndex==1?RunMode.Normal:_mode.SelectedIndex==2?RunMode.Hardcore:RunMode.Unknown;
                filtered=filtered.Where(e=>e.Mode==mode);
            }
            if(_mine.Checked)filtered=filtered.Where(e=>PlayerProfiles.Key(e.Name)==PlayerProfiles.Key(AppSettings.PlayerName));
            string query=_search.Text.Trim();if(query.Length>0)filtered=filtered.Where(e=>(e.Name??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
            filtered=_sort.SelectedIndex==1?filtered.OrderByDescending(e=>e.Meters).ThenByDescending(e=>e.Score).ThenByDescending(e=>e.TimeUtcTicks)
                :_sort.SelectedIndex==2?filtered.OrderByDescending(e=>e.TimeUtcTicks).ThenByDescending(e=>e.Score)
                :filtered.OrderByDescending(e=>e.Score).ThenByDescending(e=>e.Meters).ThenByDescending(e=>e.TimeUtcTicks);
            _rows.Clear();_rows.AddRange(filtered);
            _list.BeginUpdate();try
            {
                _list.Items.Clear();
                for(int i=0;i<_rows.Count;i++)
                {
                    var entry=_rows[i];
                    var row=new ListViewItem((i+1).ToString(De)){Tag=entry,ToolTipText=(entry.Name??"Spieler")+"  ·  "+entry.Mode+"  ·  "+entry.Score.ToString("N0",De)+" Punkte  ·  "+entry.Meters.ToString("N1",De)+" m"};
                    row.SubItems.Add(entry.Name??"Spieler");row.SubItems.Add(entry.Score.ToString("N0",De));row.SubItems.Add(FormatDistance(entry.Meters));
                    row.SubItems.Add(entry.Coins.ToString("N0",De));row.SubItems.Add(entry.Deaths.ToString("N0",De));
                    row.SubItems.Add(entry.IsLegacy?"Älterer Lauf":new DateTime(entry.TimeUtcTicks,DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yy HH:mm",De));
                    _list.Items.Add(row);
                }
            }
            finally {_list.EndUpdate();}
            _empty.Text=_all.Count==0?"Deine erste Bestmarke wartet.\nStarte einen Run und erreiche mindestens einen Meter.":"Keine Läufe für diese Auswahl.\nPasse Spielmodus, Suche oder Profilfilter an.\nÄltere Rekorde findest du unter Alle Modi / Archiv.";
            _empty.Visible=_rows.Count==0;_list.Visible=_rows.Count>0;
            if(_empty.Visible)_empty.BringToFront();else _list.BringToFront();
            _totals.Text=_rows.Count==0?"Keine Läufe in dieser Auswahl":_rows.Count+" von "+_all.Count+" Läufen  ·  Bestscore: "+_rows.Max(e=>e.Score).ToString("N0",De)+"  ·  Beste Distanz: "+FormatDistance(_rows.Max(e=>e.Meters));
            FitColumns();UpdateActions();
        }
        private void UpdateActions()
        {_btnDelete.Enabled=!_archivePending&&_list.SelectedItems.Count==1;_btnReset.Enabled=!_archivePending&&_all.Count>0;}
        private HighscoreEntry SelectedRun()=>_list.SelectedItems.Count==1?_list.SelectedItems[0].Tag as HighscoreEntry:null;
        private bool DeleteRun(HighscoreEntry entry)
        {
            if(entry==null)return false;
            bool deleted=HighscoreStore.DeleteEntry(entry);_status.Text=deleted?"Run gelöscht.":"Löschen fehlgeschlagen. Bitte erneut versuchen.";
            Reload();return deleted;
        }
        private void DeleteSelected()
        {
            var entry=SelectedRun();if(entry==null)return;
            if(MessageBox.Show(this,"Diesen Run von "+entry.Name+" löschen?\n\n"+entry.Score.ToString("N0",De)+" Punkte  ·  "+FormatDistance(entry.Meters),
                "Run löschen",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)DeleteRun(entry);
        }
        private void ResetAll()
        {
            if(MessageBox.Show(this,"Alle "+_all.Count+" gespeicherten Läufe aus der gesamten Bestenliste löschen?","Bestenliste leeren",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            _status.Text=HighscoreStore.Reset()?"Bestenliste geleert.":"Leeren fehlgeschlagen. Bitte erneut versuchen.";Reload();
        }
        private void FitColumns()
        {
            if(_list.Columns.Count!=7)return;int space=Math.Max(650,_list.ClientSize.Width-24);
            int[] widths={36,space-36-122-90-72-60-136,122,90,72,60,136};
            for(int i=0;i<widths.Length;i++)_list.Columns[i].Width=widths[i];
        }
        private static string FormatDistance(float meters)=>meters>=10000?(meters/1000).ToString("0.0",De)+" km":meters.ToString("0",De)+" m";
        protected override void Dispose(bool disposing)
        {base.Dispose(disposing);if(disposing)_rowHeightImages.Dispose();}
    }
}
