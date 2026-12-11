using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public partial class LauncherForm
    {
        private RunnerMenuHero _hero;
        private void BuildMainMenu()
        {
            Text="JUMP & RUN"+AppBuildInfo.WindowTitleSuffix;
            ClientSize=new Size(960,620);MinimumSize=new Size(800,560);StartPosition=FormStartPosition.CenterScreen;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(24,24,24,10)};
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
            var body=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));
            _hero=new RunnerMenuHero {Dock=DockStyle.Fill,Margin=new Padding(0,0,24,0),TabStop=false};body.Controls.Add(_hero,0,0);
            var menu=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Margin=Padding.Empty,AutoScroll=true,AutoScrollMinSize=new Size(0,480)};
            menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(float height in new[]{78f,82f,36f,62f,116f})menu.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            menu.RowStyles.Add(new RowStyle(SizeType.Percent,100));menu.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
            var title=MenuLabel("DEIN NÄCHSTER RUN",21,true);title.Dock=DockStyle.Fill;title.AutoSize=false;title.TextAlign=ContentAlignment.MiddleLeft;
            menu.Controls.Add(title,0,0);menu.Controls.Add(BuildPlayerRow(),0,1);
            _nameLabel=new Label {Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Accent,Font=MenuFont(10),TextAlign=ContentAlignment.MiddleLeft};menu.Controls.Add(_nameLabel,0,2);
            var play=MenuAction("&Spielen","play",true);play.Click+=(_,__)=>
            {
                if(!ApplySelectedPlayer())return;
                Hide();try {using(var game=new Form1())game.ShowDialog();}finally{if(!IsDisposed)Show();}
                if(IsDisposed)return;
                ReloadKnownPlayers(true);UpdateNameLabel();
            };
            menu.Controls.Add(play,0,3);AcceptButton=play;
            var navigation=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty};
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            navigation.RowStyles.Add(new RowStyle(SizeType.Percent,50));navigation.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            var high=MenuAction("Bestenliste","highscores");high.Click+=(_,__)=>{using(var form=new HighscoresForm())form.ShowDialog(this);};
            var milestones=MenuAction("Meilensteine","achievements");milestones.Click+=(_,__)=>{if(ApplySelectedPlayer())using(var form=new AchievementsForm())form.ShowDialog(this);};
            var shop=MenuAction("Werkstatt","shop");shop.Click+=(_,__)=>{if(!ApplySelectedPlayer())return;using(var form=new ShopForm())form.ShowDialog(this);UpdateNameLabel();};
            var settings=MenuAction("Einstellungen","settings");settings.Click+=(_,__)=>{if(!ApplySelectedPlayer())return;using(var form=new SettingsForm())form.ShowDialog(this);UpdateNameLabel();};
            high.Margin=shop.Margin=new Padding(0,0,8,8);
            navigation.Controls.Add(high,0,0);navigation.Controls.Add(milestones,1,0);navigation.Controls.Add(shop,0,1);navigation.Controls.Add(settings,1,1);menu.Controls.Add(navigation,0,4);
            var controls=MenuAction("Steuerung","controls");controls.Dock=DockStyle.Top;controls.Height=42;
            controls.Click+=(_,__)=>{using(var form=new ControlsForm())form.ShowDialog(this);};menu.Controls.Add(controls,0,5);
            var exit=MenuAction("Beenden","exit");exit.Click+=(_,__)=>Close();menu.Controls.Add(exit,0,6);
            body.Controls.Add(menu,1,0);root.Controls.Add(body,0,0);
            var version=MenuLabel(AppBuildInfo.DisplayVersion,9);version.Dock=DockStyle.Fill;version.TextAlign=ContentAlignment.BottomRight;root.Controls.Add(version,0,1);
            Controls.Add(root);UpdateNameLabel();Shown+=(_,__)=>{ReloadKnownPlayers(false);ApplySelectedPlayer();};
        }

        private Panel BuildPlayerRow()
        {
            var panel=new Panel {Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Card,Padding=new Padding(12,8,12,8)};
            var label=MenuLabel("SPIELERPROFIL",9,true);label.Dock=DockStyle.Top;label.Height=22;label.AutoSize=false;
            _playerCombo=new ComboBox {Name="playerProfile",Dock=DockStyle.Top,Font=MenuFont(12),DropDownStyle=ComboBoxStyle.DropDown,
                IntegralHeight=false,MaxDropDownItems=10,DropDownHeight=240,BackColor=Color.FromArgb(22,35,51),ForeColor=Color.White,
                AutoCompleteMode=AutoCompleteMode.SuggestAppend,AutoCompleteSource=AutoCompleteSource.ListItems,AccessibleName="Spielerprofil auswählen oder eingeben"};
            _playerCombo.SelectionChangeCommitted+=(_,__)=>ApplySelectedPlayer();
            _playerCombo.KeyDown+=(_,e)=>{if(e.KeyCode!=Keys.Enter)return;e.Handled=true;e.SuppressKeyPress=true;ApplySelectedPlayer();};
            _playerCombo.Leave+=(_,__)=>ApplySelectedPlayer();panel.Controls.Add(_playerCombo);panel.Controls.Add(label);return panel;
        }
    }
}
