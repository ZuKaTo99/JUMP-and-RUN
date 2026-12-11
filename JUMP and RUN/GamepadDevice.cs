using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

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
