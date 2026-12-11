using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace JUMP_and_RUN
{
    public struct GamepadState
    {
        public bool Connected;
        public ushort Buttons;
        public short X,Y;
        internal bool Down(ushort mask)=>Connected && (Buttons & mask)!=0;
        internal bool Left=>Connected && (X < -9000 || Down(0x0004));
        internal bool Right=>Connected && (X > 9000 || Down(0x0008));
        internal bool Up=>Connected && (Y > 9000 || Down(0x0001));
        internal bool Downward=>Connected && (Y < -9000 || Down(0x0002));
    }

    internal static class GamepadDevice
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct NativePad {public ushort Buttons;public byte LeftTrigger,RightTrigger;public short X,Y,RightX,RightY;}
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeState {public uint Packet;public NativePad Pad;}
        private delegate uint Reader(uint index,out NativeState state);
        [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
        private static extern uint ReadModern(uint index,out NativeState state);
        [DllImport("xinput9_1_0.dll",EntryPoint="XInputGetState")]
        private static extern uint ReadLegacy(uint index,out NativeState state);
        private static Reader reader=ReadModern;
        private static int active=-1;
        private static long nextDiscovery;
        internal static Func<GamepadState> ReadOverride {get;set;}
        internal static Func<GamepadState> NativeReadOverride {get;set;}
        private sealed class Sample
        {
            internal readonly GamepadState State;
            internal readonly long Time;
            internal Sample(GamepadState state){State=state;Time=Stopwatch.GetTimestamp();}
        }
        private static Sample latest=new Sample(default(GamepadState));
        private static readonly object workerLock=new object();
        private static Thread worker;
        private static ManualResetEvent stop;

        internal static void Prepare()
        {
            if(ReadOverride!=null)return;
            lock(workerLock)
            {
                if(worker!=null && worker.IsAlive)return;
                var signal=new ManualResetEvent(false);stop=signal;
                worker=new Thread(()=>PollDevice(signal)){IsBackground=true,Name="Controller input"};worker.Start();
            }
        }
        private static void PollDevice(ManualResetEvent signal)
        {
            try
            {
                while(!signal.WaitOne(0))
                {
                    GamepadState state;
                    try{var read=NativeReadOverride;state=read!=null?read():PollNative();}
                    catch{state=default(GamepadState);}
                    Volatile.Write(ref latest,new Sample(state));
                    if(signal.WaitOne(state.Connected?4:100))break;
                }
            }
            finally{signal.Dispose();}
        }
        internal static void Dispose()
        {
            lock(workerLock)
            {
                if(worker==null)return;
                if(worker.IsAlive)
                {
                    try{stop.Set();}catch(ObjectDisposedException){ }
                    worker.Join(250);
                }
                if(!worker.IsAlive){worker=null;stop=null;}
                Volatile.Write(ref latest,new Sample(default(GamepadState)));
            }
        }

        private static uint ReadNative(uint index,out NativeState state)
        {
            state=default(NativeState);if(reader==null)return 1167;
            try{return reader(index,out state);}
            catch(Exception error) when(error is DllNotFoundException || error is EntryPointNotFoundException || error is BadImageFormatException)
            {
                try {reader=ReadLegacy;return reader(index,out state);}
                catch(Exception fallback) when(fallback is DllNotFoundException || fallback is EntryPointNotFoundException || fallback is BadImageFormatException)
                {reader=null;return 1167;}
            }
        }
        internal static GamepadState Read()
        {
            if(ReadOverride!=null)return ReadOverride();
            Prepare();
            var sample=Volatile.Read(ref latest);
            // Ein blockierter Treiber darf weder das Bild anhalten noch eine
            // alte Richtung dauerhaft festhalten. Ein verwendeter Controller pausiert.
            return Stopwatch.GetTimestamp()-sample.Time<=Stopwatch.Frequency/4?sample.State:default(GamepadState);
        }
        private static GamepadState PollNative()
        {
            long now=Stopwatch.GetTimestamp();
            NativeState state;
            if(active>=0)
            {
                if(ReadNative((uint)active,out state)==0)return Convert(state);
                active=-1;nextDiscovery=now+Stopwatch.Frequency/2;return default(GamepadState);
            }
            if(now<nextDiscovery)return default(GamepadState);
            nextDiscovery=now+Stopwatch.Frequency;
            for(uint index=0;index<4;index++)if(ReadNative(index,out state)==0){active=(int)index;return Convert(state);}
            return default(GamepadState);
        }
        private static GamepadState Convert(NativeState state)
            =>new GamepadState {Connected=true,Buttons=state.Pad.Buttons,X=state.Pad.X,Y=state.Pad.Y};
    }
}
