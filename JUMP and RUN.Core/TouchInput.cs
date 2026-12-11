using System;
using System.Collections.Generic;
using System.Drawing;

namespace JUMP_and_RUN
{
    public enum TouchAction {None,Left,Right,Jump,Dash,Pause}
    public enum TouchPhase {Down,Move,Up,Cancel}
    public sealed class TouchInput
    {
        private struct Contact {internal TouchAction Action;internal bool Movement;}
        private readonly Dictionary<long,Contact> contacts=new Dictionary<long,Contact>();
        public RectangleF LeftArea,RightArea,JumpArea,DashArea,PauseArea;
        public bool Left {get;private set;}
        public bool Right {get;private set;}
        public bool Jump {get;private set;}
        public event Action<TouchAction> Pressed;
        private TouchAction Hit(float x,float y)
            =>LeftArea.Contains(x,y)?TouchAction.Left:RightArea.Contains(x,y)?TouchAction.Right:JumpArea.Contains(x,y)?TouchAction.Jump:DashArea.Contains(x,y)?TouchAction.Dash:PauseArea.Contains(x,y)?TouchAction.Pause:TouchAction.None;
        public void Process(long id,float x,float y,TouchPhase phase)
        {
            if(phase==TouchPhase.Cancel){Clear();return;}
            if(phase==TouchPhase.Up)contacts.Remove(id);
            else if(phase==TouchPhase.Down)
            {
                var action=Hit(x,y);contacts[id]=new Contact {Action=action,Movement=action==TouchAction.Left||action==TouchAction.Right};Pressed?.Invoke(action);
            }
            else if(contacts.TryGetValue(id,out var contact) && contact.Movement)
            {var hit=Hit(x,y);contact.Action=hit==TouchAction.Left||hit==TouchAction.Right?hit:TouchAction.None;contacts[id]=contact;}
            Left=Right=Jump=false;
            foreach(var contact in contacts.Values){Left|=contact.Action==TouchAction.Left;Right|=contact.Action==TouchAction.Right;Jump|=contact.Action==TouchAction.Jump;}
        }
        public void Clear(){contacts.Clear();Left=Right=Jump=false;}
    }
}
