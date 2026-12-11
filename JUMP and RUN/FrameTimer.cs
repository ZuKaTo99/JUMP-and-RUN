using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace JUMP_and_RUN
{
    // Ein schlafender Taktgeber; Spielzustand und Zeichnen bleiben im UI-Thread.
    internal sealed class FrameTimer : IDisposable
    {
        private readonly Control _owner;
        private readonly AutoResetEvent _changed = new AutoResetEvent(false);
        private Thread _thread;
        private int _enabled, _disposed, _generation, _queued;
        private double _interval = 1000.0 / 60.0;
        internal bool HighResolution { get; private set; }
        public event EventHandler Tick;
        public bool Enabled => Volatile.Read(ref _enabled) != 0;
        public double Interval
        {
            get => Volatile.Read(ref _interval);
            set
            {
                if (double.IsNaN(value) || value < 1 || value > 1000) throw new ArgumentOutOfRangeException(nameof(value));
                Volatile.Write(ref _interval,value);
                if (Volatile.Read(ref _disposed)==0) _changed.Set();
            }
        }

        private sealed class TimerHandle : WaitHandle
        {
            internal TimerHandle(SafeWaitHandle handle) { SafeWaitHandle=handle; }
        }

        // https://learn.microsoft.com/windows/win32/api/synchapi/nf-synchapi-createwaitabletimerexw
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        private static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,string name,uint flags,uint access);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,IntPtr callback,IntPtr argument,bool resume);

        internal FrameTimer(Control owner)
        {
            _owner=owner;
            _owner.HandleDestroyed+=OwnerHandleDestroyed;
            _owner.HandleCreated+=OwnerHandleCreated;
        }
        private void OwnerHandleDestroyed(object sender,EventArgs e)
        {
            // Windows kann einen geposteten Aufruf zusammen mit dem Handle verwerfen.
            // Alte Aufrufe dürfen den neuen Handle weder blockieren noch freigeben.
            Interlocked.Increment(ref _generation);
            Interlocked.Exchange(ref _queued,0);
        }
        private void OwnerHandleCreated(object sender,EventArgs e)
        {
            if(Volatile.Read(ref _disposed)==0)_changed.Set();
        }
        public void Start()
        {
            if (Volatile.Read(ref _disposed)!=0) return;
            if (!_owner.IsHandleCreated) { var handle=_owner.Handle; }
            if (Enabled) return;
            Interlocked.Increment(ref _generation); Volatile.Write(ref _enabled,1);
            if (_thread==null)
            {
                _thread=new Thread(Run) {IsBackground=true,Name="Game frame clock"};
                _thread.Start();
            }
            _changed.Set();
        }
        public void Stop()
        {
            if (Volatile.Read(ref _disposed)!=0) return;
            Volatile.Write(ref _enabled,0); Interlocked.Increment(ref _generation);
            Interlocked.Exchange(ref _queued,0); _changed.Set();
        }

        private void PostTick(int generation)
        {
            if (Interlocked.CompareExchange(ref _queued,generation,0)!=0) return;
            if(generation!=Volatile.Read(ref _generation) || !Enabled || !_owner.IsHandleCreated)
            {Interlocked.CompareExchange(ref _queued,0,generation);return;}
            try
            {
                _owner.BeginInvoke((MethodInvoker)(()=>
                {
                    bool current=Interlocked.CompareExchange(ref _queued,0,generation)==generation;
                    if (current && Volatile.Read(ref _disposed)==0 && Enabled && generation==Volatile.Read(ref _generation))
                        Tick?.Invoke(this,EventArgs.Empty);
                }));
            }
            catch (InvalidOperationException) { Interlocked.CompareExchange(ref _queued,0,generation); }
        }

        private void Run()
        {
            SafeWaitHandle native=null;
            try
            {
                native=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);
                HighResolution=!native.IsInvalid;
                if (native.IsInvalid)
                {
                    native.Dispose(); native=CreateWaitableTimerExW(IntPtr.Zero,null,0,0x100002);
                }
                using (var timer=new TimerHandle(native))
                {
                    var waits=new WaitHandle[]{_changed,timer}; long deadline=0;
                    while (Volatile.Read(ref _disposed)==0)
                    {
                        if (!Enabled) { _changed.WaitOne(); deadline=0; continue; }
                        int generation=Volatile.Read(ref _generation);
                        long step=Math.Max(1,(long)(Interval*Stopwatch.Frequency/1000.0));
                        if (deadline==0) deadline=Stopwatch.GetTimestamp()+step;
                        long remaining=deadline-Stopwatch.GetTimestamp();
                        if (remaining>0)
                        {
                            long due=-Math.Max(1,(long)(remaining*10000000.0/Stopwatch.Frequency));
                            if (!native.IsInvalid && SetWaitableTimer(native,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                            {
                                if (WaitHandle.WaitAny(waits)==0) { deadline=0; continue; }
                            }
                            else
                            {
                                if (_changed.WaitOne(Math.Max(1,(int)Math.Ceiling(remaining*1000.0/Stopwatch.Frequency))))
                                { deadline=0; continue; }
                            }
                        }
                        if (!Enabled || Volatile.Read(ref _disposed)!=0) { deadline=0; continue; }
                        PostTick(generation);
                        deadline+=step;
                        long now=Stopwatch.GetTimestamp();
                        if (deadline<=now) deadline=now+step;
                    }
                }
            }
            finally { native?.Dispose(); _changed.Dispose(); }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed,1)!=0) return;
            _owner.HandleDestroyed-=OwnerHandleDestroyed;
            _owner.HandleCreated-=OwnerHandleCreated;
            Volatile.Write(ref _enabled,0); Interlocked.Increment(ref _generation); _changed.Set();
            if (_thread==null) _changed.Dispose();
            else _thread.Join(250);
        }
    }
}
