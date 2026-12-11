using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class MenuGamepadNavigation : IDisposable
    {
        private readonly Form form;
        private readonly Timer timer=new Timer {Interval=33};
        private ushort previousButtons;
        private int previousDirection;
        private long nextRepeat;
        private bool active;

        internal MenuGamepadNavigation(Form owner)
        {
            form=owner;timer.Tick+=(_,__)=>Poll();
            form.Activated+=(_,__)=>{active=true;Sync();};
            form.Deactivate+=(_,__)=>active=false;
            form.Shown+=(_,__)=>{Sync();timer.Start();};
        }
        private void Sync(){previousButtons=GamepadDevice.Read().Buttons;previousDirection=0;nextRepeat=0;}
        internal void Poll()
        {
            if(form.IsDisposed || !active || !form.Visible || !form.ContainsFocus || !form.Enabled)return;
            var state=GamepadDevice.Read();ushort pressed=(ushort)(state.Buttons & ~previousButtons);previousButtons=state.Buttons;
            if(!state.Connected){previousDirection=0;return;}
            if((pressed & 0x2000)!=0){DialogKey(Keys.Escape);return;}
            if((pressed & 0x1000)!=0)
            {
                Control focus=Focused(form);
                if(focus is CheckBox check)check.Checked=!check.Checked;
                else if(focus is Button button)button.PerformClick();
                else if(focus is MilestoneBoard)return;
                else if(form is RunResultsForm.DetailsForm && focus is ListView)return;
                else form.AcceptButton?.PerformClick();
                return;
            }
            int direction=state.Downward?1:state.Up?-1:state.Right?2:state.Left?-2:0;
            long now=Stopwatch.GetTimestamp();
            if(direction==0){previousDirection=0;return;}
            if(direction==previousDirection && now<nextRepeat)return;
            nextRepeat=now+(long)(Stopwatch.Frequency*(direction==previousDirection?0.12:0.35));previousDirection=direction;
            Control current=Focused(form);
            if(current is TrackBar slider && Math.Abs(direction)==2)
                slider.Value=Math.Max(slider.Minimum,Math.Min(slider.Maximum,slider.Value+Math.Sign(direction)*slider.SmallChange));
            else if(current is ComboBox combo && Math.Abs(direction)==1 && combo.Items.Count>0)
                combo.SelectedIndex=Math.Max(0,Math.Min(combo.Items.Count-1,combo.SelectedIndex+direction));
            else if(current is MilestoneBoard milestones)milestones.MoveSelection(direction);
            else if(current is ListView list && Math.Abs(direction)==1 && list.Items.Count>0)
            {
                int index=list.SelectedIndices.Count==0?0:Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndices[0]+direction));
                list.SelectedItems.Clear();list.Items[index].Selected=true;list.Items[index].Focused=true;list.EnsureVisible(index);
            }
            else form.SelectNextControl(current,direction>0,true,true,true);
        }
        private void DialogKey(Keys key)
        {
            Message message=Message.Create(form.Handle,0x0100,(IntPtr)(int)key,(IntPtr)1);
            if(!form.PreProcessMessage(ref message))form.CancelButton?.PerformClick();
        }
        private static Control Focused(Control root)
        {
            if(root.Focused)return root;
            foreach(Control child in root.Controls)if(child.ContainsFocus || child.Focused)return Focused(child);
            return null;
        }
        public void Dispose(){timer.Stop();timer.Dispose();}
    }
}
