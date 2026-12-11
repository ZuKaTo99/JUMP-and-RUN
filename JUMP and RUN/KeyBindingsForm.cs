using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class KeyBindingsForm : GameMenuForm
    {
        private Keys[][] draft=KeyboardBindings.Snapshot();
        private readonly MenuButton[,] fields=new MenuButton[7,2];
        private readonly Label feedback=new Label();
        private int captureAction=-1,captureSlot;

        internal KeyBindingsForm()
        {
            Text="Tastenbelegung";ClientSize=new Size(780,660);MinimumSize=new Size(700,600);StartPosition=FormStartPosition.CenterParent;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(24,16,24,12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,80));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,70));root.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
            root.Controls.Add(MenuHeading("DEINE TASTEN","Feld wählen und Taste drücken. Esc: abbrechen · Entf: Belegung löschen."),0,0);
            var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Card,Margin=Padding.Empty};
            var table=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=3,RowCount=8,Padding=new Padding(12)};
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            table.Controls.Add(MenuLabel("AKTION",9,true),0,0);table.Controls.Add(MenuLabel("TASTE 1",9,true),1,0);table.Controls.Add(MenuLabel("TASTE 2",9,true),2,0);
            foreach(var action in KeyboardBindings.Actions)
            {
                int index=(int)action;table.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
                var label=MenuLabel(KeyboardBindings.Titles[index]);label.Dock=DockStyle.Fill;label.AutoSize=false;label.TextAlign=ContentAlignment.MiddleLeft;table.Controls.Add(label,0,index+1);
                for(int slot=0;slot<2;slot++)
                {
                    int selectedSlot=slot;var button=MenuAction("","bind"+action+slot);button.Margin=new Padding(0,4,8,4);
                    button.Click+=(_,__)=>BeginCapture(index,selectedSlot);fields[index,slot]=button;table.Controls.Add(button,slot+1,index+1);
                }
            }
            scroll.Controls.Add(table);root.Controls.Add(scroll,0,1);
            feedback.Dock=DockStyle.Fill;feedback.ForeColor=Muted;feedback.Padding=new Padding(0,10,0,0);root.Controls.Add(feedback,0,2);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));
            var reset=MenuAction("Standardtasten","bindingsReset");reset.Dock=DockStyle.Left;reset.Width=190;reset.Click+=(_,__)=>{captureAction=-1;draft=KeyboardBindings.Defaults();feedback.Text="Standardbelegung vorbereitet. Mit Übernehmen speichern.";RefreshFields();};
            var back=MenuAction("Zurück","bindingsBack");back.Margin=new Padding(0,0,10,0);back.Click+=(_,__)=>Close();
            var apply=MenuAction("Übernehmen","bindingsApply",true);apply.Margin=Padding.Empty;apply.Click+=(_,__)=>ApplyBindings();
            footer.Controls.Add(reset,0,0);footer.Controls.Add(back,1,0);footer.Controls.Add(apply,2,0);root.Controls.Add(footer,0,3);
            Controls.Add(root);AcceptButton=apply;CancelButton=back;Shown+=(_,__)=>apply.Select();RefreshFields();
        }
        private void BeginCapture(int action,int slot)
        {captureAction=action;captureSlot=slot;feedback.ForeColor=Accent;feedback.Text="Neue Taste für „"+KeyboardBindings.Titles[action]+"“ drücken. Esc bricht ab.";RefreshFields();}
        private void AssignKey(Keys key)
        {
            if(captureAction<0)return;
            key=KeyboardBindings.Canonical(key);
            if(key!=Keys.Escape)draft[captureAction][captureSlot]=key==Keys.Delete?Keys.None:key;
            captureAction=-1;feedback.ForeColor=Muted;feedback.Text="Änderungen werden mit Übernehmen gespeichert.";RefreshFields();
        }
        private void RefreshFields()
        {
            for(int action=0;action<7;action++)for(int slot=0;slot<2;slot++)
            {
                var button=fields[action,slot];button.Text=captureAction==action && captureSlot==slot?"Taste drücken …":KeyboardBindings.KeyName(draft[action][slot]);
                button.AccessibleName=KeyboardBindings.Titles[action]+", Taste "+(slot+1)+": "+button.Text;
            }
        }
        private void ApplyBindings()
        {
            if(captureAction>=0){feedback.Text="Zuerst die Tastenwahl abschließen oder mit Esc abbrechen.";return;}
            if(!KeyboardBindings.TryApply(draft,out string error)){feedback.ForeColor=Color.Gold;feedback.Text=error;return;}
            bool saved=AppSettings.Save();feedback.ForeColor=saved?Accent:Color.Gold;
            feedback.Text=saved?"Tastenbelegung gespeichert.":"Tastenbelegung übernommen. Das Speichern wird erneut versucht.";
        }
        protected override bool ProcessCmdKey(ref Message message,Keys keyData)
        {
            if(captureAction>=0 && (message.Msg==0x100 || message.Msg==0x104)){AssignKey(keyData);return true;}
            return base.ProcessCmdKey(ref message,keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(captureAction>=0){AssignKey(e.KeyCode);e.Handled=true;e.SuppressKeyPress=true;return;}
            base.OnKeyDown(e);
        }
    }
}
