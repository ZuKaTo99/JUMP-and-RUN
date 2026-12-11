global using Form = JUMP_and_RUN.PortableWorldSurface;
global using Timer = JUMP_and_RUN.SaveDebounce;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
[assembly: InternalsVisibleTo("JUMP and RUN.Mobile")]
[assembly: InternalsVisibleTo("MobileTests")]

namespace JUMP_and_RUN
{
    public class PortableWorldSurface
    {
        public Size ClientSize { get; protected set; } = new Size(900,500);
        public bool IsDisposed { get; protected set; }
    }

    // The host pumps save timers on the same thread that owns the game and profile.
    internal sealed class SaveDebounce
    {
        private static readonly List<SaveDebounce> Timers=new List<SaveDebounce>();
        private long due;
        internal int Interval {get;set;}
        internal bool Enabled=>due!=0;
        internal event EventHandler Tick;
        internal SaveDebounce(){Timers.Add(this);}
        internal void Start(){due=Environment.TickCount64+Interval;}
        internal void Stop(){due=0;}
        internal static void Pump(bool force=false)
        {
            long now=Environment.TickCount64;
            for(int i=0;i<Timers.Count;i++)
            {
                var timer=Timers[i];if(timer.due==0 || (!force && timer.due>now))continue;
                timer.due=0;timer.Tick?.Invoke(timer,EventArgs.Empty);
            }
        }
    }

    internal static class KeyboardBindings
    {
        private static Dictionary<string,string> values=new Dictionary<string,string>();
        internal static void ResetDefaults(){values.Clear();}
        internal static void Load(Dictionary<string,string> input){values=new Dictionary<string,string>(input);}
        internal static IEnumerable<string> SettingsLines()=>values.Where(p=>p.Key.StartsWith("Input.",StringComparison.Ordinal)).Select(p=>p.Key+"="+p.Value);
    }
}
