using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public enum PauseAction {Resume,Restart,OpenSettings,ToggleFullscreen,ExitToMenu}
    public class PauseMenuForm : GameMenuForm
    {
        public PauseAction Action {get;private set;}=PauseAction.Resume;
        public PauseMenuForm(bool isFullscreen,string playerName)
        {
            Text="Pause";ClientSize=new Size(500,470);MinimumSize=new Size(500,470);
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(28,20,28,16)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,50));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
            root.Controls.Add(MenuLabel("RUN PAUSIERT",22,true),0,0);
            var info=MenuLabel((string.IsNullOrWhiteSpace(playerName)?"Spieler":playerName)+"  ·  "+(isFullscreen?"Vollbild":"Fenster"));
            info.AutoSize=false;info.Dock=DockStyle.Fill;info.AutoEllipsis=true;root.Controls.Add(info,0,1);
            var actions=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty};
            MenuButton resume=null;
            string[] labels={"Weiter","Run neu starten","Einstellungen",isFullscreen?"Zum Fenster wechseln":"Zum Vollbild wechseln","Run beenden"};
            PauseAction[] values={PauseAction.Resume,PauseAction.Restart,PauseAction.OpenSettings,PauseAction.ToggleFullscreen,PauseAction.ExitToMenu};
            for(int i=0;i<values.Length;i++)
            {
                var value=values[i];var button=MenuAction(labels[i],"pause"+value,i==0);
                button.Click+=(_,__)=>{Action=value;DialogResult=DialogResult.OK;};
                actions.RowStyles.Add(new RowStyle(SizeType.Percent,20));actions.Controls.Add(button,0,i);if(i==0)resume=button;
            }
            root.Controls.Add(actions,0,2);root.Controls.Add(MenuLabel("ESC setzt deinen Run fort.",9),0,3);Controls.Add(root);
            AcceptButton=resume;CancelButton=resume;
        }
    }
}
