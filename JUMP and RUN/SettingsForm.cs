using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public class SettingsForm : GameMenuForm
    {
        private readonly TrackBar _vol=new TrackBar();
        private readonly CheckBox _fullscreen=new CheckBox(),_maximized=new CheckBox(),_autoRun=new CheckBox();
        private readonly Label _volLabel=new Label(),_player=new Label(),_feedback=new Label();

        public SettingsForm()
        {
            Text="Einstellungen";ClientSize=new Size(680,600);MinimumSize=new Size(600,540);
            StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(28,18,28,12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,84));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,66));
            var header=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
            header.Controls.Add(MenuLabel("EINSTELLUNGEN",22,true),0,0);
            _player.Text="Spieler: "+AppSettings.PlayerName;_player.Dock=DockStyle.Fill;_player.AutoEllipsis=true;_player.ForeColor=Muted;_player.Font=MenuFont(10);
            header.Controls.Add(_player,0,1);root.Controls.Add(header,0,0);
            var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Card,Padding=new Padding(20,12,20,12),Margin=Padding.Empty};
            var body=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=11,Margin=Padding.Empty};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            body.Controls.Add(MenuLabel("TON",11,true),0,0);
            _volLabel.AutoSize=true;_volLabel.ForeColor=Color.Gainsboro;_volLabel.Margin=new Padding(0,4,0,0);
            body.Controls.Add(_volLabel,0,1);
            _vol.Minimum=0;_vol.Maximum=100;_vol.Value=AppSettings.Volume;_vol.TickFrequency=10;_vol.Dock=DockStyle.Fill;_vol.AutoSize=true;_vol.AccessibleName="Lautstärke";
            _vol.ValueChanged+=(_,__)=>_volLabel.Text="Lautstärke: "+_vol.Value+" %";_volLabel.Text="Lautstärke: "+_vol.Value+" %";
            body.Controls.Add(_vol,0,2);
            var preview=MenuAction("Ton testen","soundPreview");preview.Dock=DockStyle.Left;preview.Width=152;preview.Height=38;
            preview.Click+=(_,__)=>GameAudio.Play(GameSound.Coin,_vol.Value);
            var tools=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,WrapContents=false,Margin=Padding.Empty};tools.Controls.Add(preview);
            var controls=MenuAction("Steuerung","settingsControls");controls.Dock=DockStyle.None;controls.Width=152;controls.Height=38;controls.Margin=new Padding(10,0,0,8);
            controls.Click+=(_,__)=>{using(var guide=new ControlsForm())guide.ShowDialog(this);};tools.Controls.Add(controls);body.Controls.Add(tools,0,3);
            body.Controls.Add(MenuLabel("ANZEIGE",11,true),0,4);
            ConfigureOption(_fullscreen,"Vollbild",AppSettings.Fullscreen);
            ConfigureOption(_maximized,"Fenster maximiert starten",AppSettings.StartMaximized);
            body.Controls.Add(_fullscreen,0,5);body.Controls.Add(_maximized,0,6);
            _fullscreen.CheckedChanged+=(_,__)=>_maximized.Enabled=!_fullscreen.Checked;_maximized.Enabled=!_fullscreen.Checked;
            body.Controls.Add(MenuLabel("SPIELMODUS",11,true),0,7);
            ConfigureOption(_autoRun,"Hardcore · automatisches Laufen",AppSettings.AutoRun);body.Controls.Add(_autoRun,0,8);
            body.Controls.Add(MenuLabel("Moduswechsel gelten ab dem nächsten Run.",9),0,9);
            _feedback.AutoSize=true;_feedback.MaximumSize=new Size(480,0);_feedback.ForeColor=Muted;_feedback.Margin=new Padding(0,14,0,6);
            body.Controls.Add(_feedback,0,10);scroll.Controls.Add(body);root.Controls.Add(scroll,0,1);
            var bottom=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Padding=new Padding(0,14,0,0),Margin=Padding.Empty};
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,148));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
            var back=MenuAction("Zurück","settingsBack");back.Margin=new Padding(0,0,10,0);back.Click+=(_,__)=>Close();
            var save=MenuAction("Übernehmen","settingsSave",true);save.Margin=Padding.Empty;
            save.Click+=(_,__)=>SaveOptions();
            bottom.Controls.Add(back,1,0);bottom.Controls.Add(save,2,0);root.Controls.Add(bottom,0,2);Controls.Add(root);
            AcceptButton=save;CancelButton=back;
        }
        private void ConfigureOption(CheckBox option,string text,bool value)
        {option.Text=text;option.AutoSize=true;option.ForeColor=Color.Gainsboro;option.Font=MenuFont(11);option.Margin=new Padding(0,7,0,7);option.Checked=value;}
        private void SaveOptions()
        {
            AppSettings.Volume=_vol.Value;AppSettings.Fullscreen=_fullscreen.Checked;AppSettings.StartMaximized=_maximized.Checked;AppSettings.AutoRun=_autoRun.Checked;
            bool saved=AppSettings.Save();_feedback.ForeColor=saved?Accent:Color.Gold;
            _feedback.Text=saved?"Einstellungen übernommen.":"Übernommen. Das Speichern wird automatisch erneut versucht.";
        }
    }
}
