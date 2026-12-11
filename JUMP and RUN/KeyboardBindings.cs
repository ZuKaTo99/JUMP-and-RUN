using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal enum InputAction {Left,Right,Jump,Dash,Pause,Restart,Fullscreen}

    internal static class KeyboardBindings
    {
        internal static readonly InputAction[] Actions=(InputAction[])Enum.GetValues(typeof(InputAction));
        internal static readonly string[] Titles={"Nach links","Nach rechts","Springen","Dash","Pause","Run neu starten","Vollbild / Fenster"};
        private static Keys[][] current=Defaults();
        internal static Keys[][] Defaults()=>new[]{new[]{Keys.A,Keys.Left},new[]{Keys.D,Keys.Right},new[]{Keys.Space,Keys.None},
            new[]{Keys.ShiftKey,Keys.None},new[]{Keys.Escape,Keys.None},new[]{Keys.R,Keys.None},new[]{Keys.F11,Keys.None}};
        internal static Keys[][] Snapshot()
        {
            var copy=new Keys[current.Length][];
            for(int i=0;i<copy.Length;i++)copy[i]=(Keys[])current[i].Clone();
            return copy;
        }
        internal static void ResetDefaults(){current=Defaults();}
        internal static Keys Canonical(Keys key)
        {
            key &= Keys.KeyCode;
            if(key==Keys.LShiftKey || key==Keys.RShiftKey)return Keys.ShiftKey;
            if(key==Keys.LControlKey || key==Keys.RControlKey)return Keys.ControlKey;
            if(key==Keys.LMenu || key==Keys.RMenu)return Keys.Menu;
            return key;
        }
        internal static bool IsKey(InputAction action,Keys key)
        {
            key=Canonical(key);if(key==Keys.None)return false;
            var pair=current[(int)action];return pair[0]==key || pair[1]==key;
        }
        internal static bool IsHeld(InputAction action,HashSet<Keys> held)
        {
            foreach(var key in held)if(IsKey(action,key))return true;
            return false;
        }
        internal static bool TryApply(Keys[][] draft,out string error)
        {
            error=null;
            if(draft==null || draft.Length!=Actions.Length){error="Die Belegung ist unvollständig.";return false;}
            var used=new Dictionary<Keys,int>();var copy=new Keys[draft.Length][];
            for(int i=0;i<draft.Length;i++)
            {
                if(draft[i]==null || draft[i].Length!=2){error="Die Belegung ist unvollständig.";return false;}
                copy[i]=new Keys[2];
                for(int slot=0;slot<2;slot++)
                {
                    Keys key=Canonical(draft[i][slot]);copy[i][slot]=key;
                    if(key==Keys.None)continue;
                    if((int)key<8 || (int)key>254 || !Enum.IsDefined(typeof(Keys),key) || key==Keys.LWin || key==Keys.RWin || key==Keys.Tab)
                    {error="Diese Taste ist für die Fensterbedienung reserviert.";return false;}
                    if(used.TryGetValue(key,out int other))
                    {error=KeyName(key)+" ist bereits für „"+Titles[other]+"“ belegt.";return false;}
                    used.Add(key,i);
                }
                if(copy[i][0]==Keys.None && copy[i][1]==Keys.None){error="Für „"+Titles[i]+"“ muss eine Taste belegt sein.";return false;}
            }
            current=copy;return true;
        }
        internal static string KeyName(Keys key)
        {
            switch(Canonical(key))
            {
                case Keys.None:return "—";case Keys.Space:return "Leertaste";case Keys.ShiftKey:return "Umschalt";
                case Keys.ControlKey:return "Strg";case Keys.Menu:return "Alt";case Keys.Escape:return "Esc";
                case Keys.Enter:return "Eingabe";case Keys.Back:return "Rücktaste";
                case Keys.Left:return "←";case Keys.Right:return "→";case Keys.Up:return "↑";case Keys.Down:return "↓";
                default:return key.ToString();
            }
        }
        internal static string Display(InputAction action)
        {
            var pair=current[(int)action];
            return pair[0]==Keys.None?KeyName(pair[1]):pair[1]==Keys.None?KeyName(pair[0]):KeyName(pair[0])+" / "+KeyName(pair[1]);
        }
        internal static IEnumerable<string> SettingsLines()
        {
            foreach(var action in Actions){var pair=current[(int)action];yield return "Input."+action+"="+pair[0]+","+pair[1];}
        }
        internal static void Load(IDictionary<string,string> values)
        {
            var draft=Defaults();
            foreach(var action in Actions)
            {
                if(!values.TryGetValue("Input."+action,out string text))continue;
                var parts=text.Split(',');
                if(parts.Length!=2 || !Enum.TryParse(parts[0],true,out Keys first) || !Enum.TryParse(parts[1],true,out Keys second))
                {ResetDefaults();return;}
                draft[(int)action]=new[]{first,second};
            }
            if(!TryApply(draft,out string error))ResetDefaults();
        }
    }
}
