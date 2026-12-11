using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public sealed class ControlsForm : GameMenuForm
    {
        private readonly List<Label> keyLabels=new List<Label>();
        private void RefreshKeys()
        {
            string[] keys={KeyboardBindings.Display(InputAction.Left)+"  |  "+KeyboardBindings.Display(InputAction.Right),KeyboardBindings.Display(InputAction.Jump),
                KeyboardBindings.Display(InputAction.Jump)+" erneut",KeyboardBindings.Display(InputAction.Dash),KeyboardBindings.Display(InputAction.Pause),KeyboardBindings.Display(InputAction.Fullscreen),KeyboardBindings.Display(InputAction.Restart)};
            for(int i=0;i<keys.Length;i++)keyLabels[i].Text=keys[i];
        }
        public ControlsForm()
        {
            Text="Steuerung";ClientSize=new Size(660,590);MinimumSize=new Size(600,560);StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(28,18,28,12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,80));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,62));
            var heading=MenuLabel("DEIN RUNNER. DEINE KONTROLLE.",20,true);heading.Dock=DockStyle.Fill;heading.AutoSize=false;root.Controls.Add(heading,0,0);
            var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Card,Padding=new Padding(16),Margin=Padding.Empty};
            var bindings=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=9,Margin=Padding.Empty};
            bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            string[] keys={"A / D oder ← / →","SPACE","SPACE erneut","SHIFT","ESC","F11","R"};
            string[] descriptions={"Laufen und die Richtung wechseln.","Springen. Kurz antippen für einen kleineren Sprung.","In der Luft einen Doppelsprung ausführen.","Dash in Laufrichtung. Ein Dash ist auch in der Luft möglich.","Den Run pausieren.","Zwischen Fenster und Vollbild wechseln.","Einen neuen Run starten."};
            for(int i=0;i<keys.Length;i++)
            {
                bindings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var key=MenuLabel(keys[i],10,true);key.MinimumSize=new Size(0,30);
                key.MaximumSize=new Size(140,0);keyLabels.Add(key);
                var description=MenuLabel(descriptions[i]);description.Dock=DockStyle.Fill;description.TextAlign=ContentAlignment.MiddleLeft;
                bindings.Controls.Add(key,0,i);bindings.Controls.Add(description,1,i);
            }
            var tips=MenuLabel("Braune Plattformen brechen nach dem Betreten schnell ein.\nViolette Bonuswege sind optional und belohnen anspruchsvollere Sprünge.",10);
            tips.MaximumSize=new Size(530,0);tips.Margin=new Padding(0,20,0,8);bindings.Controls.Add(tips,0,7);bindings.SetColumnSpan(tips,2);
            scroll.Controls.Add(bindings);root.Controls.Add(scroll,0,1);
            var controller=MenuLabel("Controller (XInput): Stick / Steuerkreuz zum Laufen.\nA springt, X oder RB dashen, Start pausiert.\nMenüs: Steuerkreuz / Stick, A bestätigt, B geht zurück.",10);
            controller.MaximumSize=new Size(530,0);controller.Margin=new Padding(0,12,0,12);bindings.Controls.Add(controller,0,8);bindings.SetColumnSpan(controller,2);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty,Padding=new Padding(0,14,0,0)};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
            var customize=MenuAction("Tasten anpassen","controlsBindings");customize.Margin=new Padding(0,0,12,0);
            customize.Click+=(_,__)=>{using(var form=new KeyBindingsForm())form.ShowDialog(this);RefreshKeys();};
            var close=MenuAction("Zurück","controlsBack",true);close.Margin=Padding.Empty;close.Click+=(_,__)=>Close();
            footer.Controls.Add(customize,1,0);footer.Controls.Add(close,2,0);root.Controls.Add(footer,0,2);Controls.Add(root);AcceptButton=close;CancelButton=close;RefreshKeys();
        }
    }
}
