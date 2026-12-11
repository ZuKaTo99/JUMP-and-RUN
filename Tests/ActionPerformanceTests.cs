using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestFrameClockAndAchievementDispatch()
    {
        TestAudioWorker();
        using(var game=Seeded(503))
        {
            Call(game,"CreateLevel"); string geometry=Geometry(game);
            float time=(float)Get(game,"_bgTime"),x=(float)Get(game,"playerX"); int bank=AppSettings.TotalCoins;
            Call(GameType("GameWarmup"),"Prepare"); Call(GameType("GameWarmup"),"Prepare");
            Expect(Geometry(game)==geometry && (float)Get(game,"_bgTime")==time && (float)Get(game,"playerX")==x && AppSettings.TotalCoins==bank,"Warmup changed gameplay state");
        }
        using(var owner=new Control())
        {
            var handle=owner.Handle;
            object timer=Activator.CreateInstance(GameType("FrameTimer"),Flags,null,new object[]{owner},null);
            int calls=0,wrongThread=0,uiThread=Thread.CurrentThread.ManagedThreadId;
            bool stopAfterFirst=true;
            EventHandler tick=(_,__)=>
            {
                calls++;if(Thread.CurrentThread.ManagedThreadId!=uiThread)wrongThread++;
                // DoEvents kann selbst länger als ein Bild dauern. Währenddessen
                // neu fällige Ticks sind kein Rückstau aus der blockierten Zeit.
                if(stopAfterFirst){stopAfterFirst=false;Call(timer,"Stop");}
            };
            timer.GetType().GetEvent("Tick",Flags).AddEventHandler(timer,tick);
            try
            {
                Call(timer,"Start"); Thread.Sleep(100);
                var ready=Stopwatch.StartNew();
                while((int)Get(timer,"_queued")==0 && ready.ElapsedMilliseconds<2000)Thread.Sleep(10);
                Expect(calls==0,"Clock ran gameplay on its worker thread");
                Expect((int)Get(timer,"_queued")!=0,"Clock did not retain one pending UI callback");
                Application.DoEvents(); Expect(calls==1,"Clock queued a backlog while the UI was blocked");
                Call(timer,"Stop"); int stopped=calls;
                Thread.Sleep(40); Application.DoEvents(); Expect(calls==stopped,"Clock ticked after pause");
                Call(timer,"Start"); Thread.Sleep(40); Call(timer,"Stop"); Application.DoEvents();
                Expect(calls==stopped,"Stale callback survived a start/stop cycle");
                Call(timer,"Start"); PumpUntil(()=>calls>=stopped+3); Call(timer,"Stop");
                Expect(wrongThread==0,"Frame callback escaped the UI thread");
            }
            finally {((IDisposable)timer).Dispose();}
            Expect(!((Thread)Get(timer,"_thread")).IsAlive,"Frame clock worker survived disposal");
            ((IDisposable)timer).Dispose();
        }
        Type store=GameType("AchievementStore"),kind=GameType("AchievementId");
        using(var entered=new ManualResetEvent(false))
        using(var release=new ManualResetEvent(false))
        {
            Action<string,string[]> writer=(path,lines)=>
            {
                entered.Set(); release.WaitOne(); Call(GameType("PlayerProfiles"),"WriteAllLines",path,lines);
            };
            SetStatic(store,"WriteOverride",writer);
            try
            {
                AppSettings.UsePlayer("Action-Save-A");
                Expect((bool)Call(store,"Unlock",Enum.Parse(kind,"Dash1")),"Cannot unlock isolated dash achievement");
                Expect(entered.WaitOne(2000),"Background achievement writer did not start");
                Expect((bool)Call(store,"Unlock",Enum.Parse(kind,"Dash5")),"Blocked disk write blocks another unlock");
                AppSettings.UsePlayer("Action-Save-B"); Call(store,"Unlock",Enum.Parse(kind,"AirDash1"));
                AppSettings.UsePlayer("Action-Save-A");
                Expect((bool)Call(store,"IsUnlocked",Enum.Parse(kind,"Dash1")) && (bool)Call(store,"IsUnlocked",Enum.Parse(kind,"Dash5")),"Profile switch lost queued achievements");
            }
            finally {release.Set();SetStatic(store,"WriteOverride",null);Call(store,"Flush");}
        }
        string file=(string)Call(store,"PlayerPath",Call(store,"ActivePlayerKey"));
        Expect(File.ReadAllText(file).Contains("Dash5=1"),"Final achievement snapshot was not written");
        AppSettings.UsePlayer("Action-Save-B");
        file=(string)Call(store,"PlayerPath",Call(store,"ActivePlayerKey"));
        Expect(File.ReadAllText(file).Contains("AirDash1=1") && !File.ReadAllText(file).Contains("Dash5=1"),"Achievement writes mixed profiles");
        AppSettings.UsePlayer("Action-Save-Failure");
        SetStatic(store,"WriteOverride",new Action<string,string[]>((_,__)=>{throw new IOException("Simulated blocked save");}));
        try
        {
            Call(store,"Unlock",Enum.Parse(kind,"Dash1"));
            Expect(!(bool)Call(store,"Flush"),"Failed achievement write reported success");
        }
        finally {SetStatic(store,"WriteOverride",null);}
        Expect((bool)Call(store,"Flush"),"Achievement write did not retry after disk failure");
        file=(string)Call(store,"PlayerPath",Call(store,"ActivePlayerKey"));
        Expect(File.ReadAllText(file).Contains("Dash1=1"),"Achievement retry lost its snapshot");
        AppSettings.UsePlayer("Regression");
        Console.WriteLine("PASS: UI-thread frame clock, bounded callback queue, pause/restart/dispose; blocked achievement I/O stays off gameplay, profiles and failed-write retries preserved");
    }

    static void TestAudioWorker()
    {
        Type audio=GameType("GameAudio"),kind=GameType("GameSound");int ui=Thread.CurrentThread.ManagedThreadId,worker=ui;
        using(var entered=new ManualResetEvent(false))using(var release=new ManualResetEvent(false))
        {
            // Ein typisierter Callback entsteht ohne Abhängigkeit von internen Spieltypen.
            Action<object> blocked=_=>{worker=Thread.CurrentThread.ManagedThreadId;entered.Set();release.WaitOne();};
            var callback=typeof(RegressionTests).GetMethod("AudioPlaybackAdapter",Flags).MakeGenericMethod(kind).Invoke(null,new object[]{blocked});
            SetStatic(audio,"PlaybackOverride",callback);SetStatic(audio,"SuppressPlayback",false);
            try
            {
                Call(audio,"Prepare",new object[]{(int?)1});Call(audio,"Play",Enum.Parse(kind,"Jump"),(int?)1);
                Expect(entered.WaitOne(2000),"Audio playback worker did not start");var watch=Stopwatch.StartNew();
                Call(audio,"Play",Enum.Parse(kind,"Dash"),(int?)1);Call(audio,"Dispose");watch.Stop();
                Expect(worker!=ui && watch.ElapsedMilliseconds<250,"Blocked audio driver stalls gameplay or volume/resource changes");
                Expect(((System.Collections.IDictionary)Get(audio,"Clips")).Count==0,"Retired audio bank remains active");
            }
            finally
            {
                release.Set();Expect(SpinWait.SpinUntil(()=>!(bool)Get(audio,"_playbackRunning"),2000),"Audio worker does not drain after driver release");
                SetStatic(audio,"PlaybackOverride",null);SetStatic(audio,"SuppressPlayback",true);Call(audio,"Dispose");
            }
        }
        Console.WriteLine("PASS: native audio playback and clip retirement stay off the UI thread, including a deliberately blocked driver");
    }
    static Action<T> AudioPlaybackAdapter<T>(Action<object> action){return value=>action(value);}

    static string Milliseconds(double value) => value.ToString("0.0000",CultureInfo.InvariantCulture);

    static void BenchmarkActionFrames(string output)
    {
        var rows=new List<string>{"width,height,target,frame,input,input_ms,update_ms,paint_ms,present_ms,total_ms,particles"};
        foreach(Size size in new[]{new Size(900,500),new Size(1920,1080)})
        foreach(bool buffered in new[]{false,true})
        using(var game=Seeded(501))
        using(var bitmap=new Bitmap(size.Width,size.Height))
        {
            game.ClientSize=size; FlatPacingScene(game);
            using(var target=buffered ? game.CreateGraphics() : Graphics.FromImage(bitmap))
            using(var buffer=buffered ? BufferedGraphicsManager.Current.Allocate(target,new Rectangle(Point.Empty,size)) : null)
            {
            Graphics graphics=buffered ? buffer.Graphics : target;
            Call(game,"PrepareBackgroundForRun"); Set(game,"invulnTimer",0f);
            for(int frame=0;frame<300;frame++)
            {
                string input="move";
                var watch=Stopwatch.StartNew();
                if(frame%90==0 || frame%90==12) {Press(game,Keys.Space);input="jump";}
                if(frame%90==1 || frame%90==13) Release(game,Keys.Space);
                if(frame%90==24) {Press(game,Keys.LShiftKey);input="dash";}
                if(frame%90==25) Release(game,Keys.LShiftKey);
                double inputMs=watch.Elapsed.TotalMilliseconds;
                watch.Restart(); Call(game,"AdvanceGameFrame",1f/120f);
                double updateMs=watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                if(buffered) Call(game,"OnPaintBackground",new PaintEventArgs(graphics,new Rectangle(Point.Empty,size)));
                Call(game,"Form1_Paint",game,new PaintEventArgs(graphics,new Rectangle(Point.Empty,size)));
                double paintMs=watch.Elapsed.TotalMilliseconds;
                watch.Restart(); if(buffered) buffer.Render(target);
                double presentMs=watch.Elapsed.TotalMilliseconds;
                rows.Add(size.Width+","+size.Height+","+(buffered?"winforms-buffer":"bitmap")+","+frame+","+input+","+Milliseconds(inputMs)+","+Milliseconds(updateMs)+","+Milliseconds(paintMs)+","+Milliseconds(presentMs)+","+Milliseconds(inputMs+updateMs+paintMs+presentMs)+","+List(game,"_particles").Count);
            }
            Console.WriteLine("RECORDED: movement, jump, double jump and dash frames at "+size+" on "+(buffered?"native WinForms buffer":"bitmap")+"; audio suppressed for separate timing");
            }
        }
        File.WriteAllLines(Path.Combine(output,"action-frames.csv"),rows);
    }

    static void ProbeSilentNativeAudio(string output)
    {
        var rows=new System.Collections.Concurrent.ConcurrentQueue<string>();
        var enqueue=new List<string>{"attempt,sound,enqueue_ms"};int ui=Thread.CurrentThread.ManagedThreadId,nativeCalls=0,wrongThread=0;
        Type audio=GameType("GameAudio"),kind=GameType("GameSound");
        var streams=new List<MemoryStream>(); var players=new List<SoundPlayer>();
        try
        {
            foreach(string name in new[]{"Jump","Dash"})
            {
                // Null-Amplitude prüft denselben Windows-Treiberpfad ohne Testgeräusche.
                var wave=(byte[])Call(audio,"CreateWave",Enum.Parse(kind,name),0);
                var stream=new MemoryStream(wave,false); streams.Add(stream);
                var player=new SoundPlayer(stream); players.Add(player); player.Load();
            }
            Action<object> playback=value=>
            {
                string name=value.ToString();int attempt=Interlocked.Increment(ref nativeCalls)-1;
                if(Thread.CurrentThread.ManagedThreadId==ui)Interlocked.Increment(ref wrongThread);
                var watch=Stopwatch.StartNew();players[name=="Jump"?0:1].Play();watch.Stop();
                rows.Enqueue(attempt+","+name+","+Milliseconds(watch.Elapsed.TotalMilliseconds));
            };
            var callback=typeof(RegressionTests).GetMethod("AudioPlaybackAdapter",Flags).MakeGenericMethod(kind).Invoke(null,new object[]{playback});
            SetStatic(audio,"PlaybackOverride",callback);SetStatic(audio,"SuppressPlayback",false);Call(audio,"Prepare",new object[]{(int?)1});
            for(int attempt=0;attempt<8;attempt++)
            {
                string name=attempt%2==0?"Jump":"Dash";
                var watch=Stopwatch.StartNew();Call(audio,"Play",Enum.Parse(kind,name),(int?)1);watch.Stop();
                enqueue.Add(attempt+","+name+","+Milliseconds(watch.Elapsed.TotalMilliseconds));
                Thread.Sleep(65);
            }
            Expect(SpinWait.SpinUntil(()=>!(bool)Get(audio,"_playbackRunning"),3000),"Native audio queue did not drain");
            Expect(nativeCalls==8 && wrongThread==0,"Native audio requests are dropped or executed on the UI thread");
            Console.WriteLine("RECORDED: eight silent native audio plays through the actual playback queue, all off the UI thread; producer and driver times recorded separately");
        }
        finally
        {
            SpinWait.SpinUntil(()=>!(bool)Get(audio,"_playbackRunning"),3000);
            SetStatic(audio,"PlaybackOverride",null);SetStatic(audio,"SuppressPlayback",true);Call(audio,"Dispose");
            foreach(var player in players) {player.Stop();player.Dispose();}
            foreach(var stream in streams) stream.Dispose();
            File.WriteAllLines(Path.Combine(output,"native-audio.csv"),new[]{"attempt,sound,play_ms"}.Concat(rows));
            File.WriteAllLines(Path.Combine(output,"audio-enqueue.csv"),enqueue);
        }
    }

    static void ProbeVisibleFullscreen(string output,bool bonus=false,bool generated=false)
    {
        var rows=new List<string>{"event,elapsed_ms,gap_ms,input_ms,work_ms,input,particles,scene,on_bonus,coins,deaths"};
        var elapsed=new Stopwatch(); var between=new Stopwatch();
        using(var game=Seeded(bonus?0:502))
        using(var stop=new System.Windows.Forms.Timer {Interval=bonus || generated?20000:8000})
        {
            float cutAt=float.MaxValue,targetTop=0;
            Func<string> context=()=>","+(generated?"generated-native":bonus?"bonus-transition":"flat")+","+((float)Get(game,"playerY")+44<game.ClientSize.Height-240)+","+Get(game,"coinsCollected")+","+Get(game,"deaths");
            // Eigene sichtbare Testszene, isolierter Spielstand; keine Desktop-Eingaben senden.
            game.Shown-=(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),game,game.GetType().GetMethod("Form1_Shown",Flags));
            game.KeyDown-=(KeyEventHandler)Delegate.CreateDelegate(typeof(KeyEventHandler),game,game.GetType().GetMethod("Form1_KeyDown",Flags));
            game.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape)game.Close();};
            game.Paint-=(PaintEventHandler)Delegate.CreateDelegate(typeof(PaintEventHandler),game,game.GetType().GetMethod("Form1_Paint",Flags));
            game.Paint+=(sender,e)=>
            {
                var watch=Stopwatch.StartNew(); Call(game,"Form1_Paint",sender,e); watch.Stop();
                rows.Add("paint,"+Milliseconds(elapsed.Elapsed.TotalMilliseconds)+",0,0,"+Milliseconds(watch.Elapsed.TotalMilliseconds)+",,"+List(game,"_particles").Count+context());
            };
            var timer=Get(game,"_timer"); int ticks=0;
            var tickEvent=timer.GetType().GetEvent("Tick",Flags);
            tickEvent.RemoveEventHandler(timer,(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),game,game.GetType().GetMethod("Timer_Tick",Flags)));
            EventHandler onTick=(sender,e)=>
            {
                double gap=between.Elapsed.TotalMilliseconds; between.Restart();
                string input="move"; var watch=Stopwatch.StartNew();
                int phase=ticks++%120;
                if(generated)input=PlaythroughFrame(game,ref cutAt,ref targetTop,0,false);
                else if(bonus) input=BonusPerformanceInput(game);
                else
                {
                    if(phase==0 || phase==14) {Press(game,Keys.Space);input="jump";}
                    if(phase==1 || phase==15) Release(game,Keys.Space);
                    if(phase==28) {Press(game,Keys.LShiftKey);input="dash";}
                    if(phase==29) Release(game,Keys.LShiftKey);
                }
                double inputMs=watch.Elapsed.TotalMilliseconds;
                watch.Restart(); Call(game,"Timer_Tick",sender,e); watch.Stop();
                rows.Add("tick,"+Milliseconds(elapsed.Elapsed.TotalMilliseconds)+","+Milliseconds(gap)+","+Milliseconds(inputMs)+","+Milliseconds(watch.Elapsed.TotalMilliseconds)+","+input+","+List(game,"_particles").Count+context());
            };
            tickEvent.AddEventHandler(timer,onTick);
            game.StartPosition=FormStartPosition.Manual; game.FormBorderStyle=FormBorderStyle.None;
            game.Bounds=Screen.PrimaryScreen.Bounds;
            if(bonus)
            {
                var upper=MakeBonusPerformanceScene(game,game.ClientSize);Expect(upper.Length>0,"Live bonus scene did not generate");
                Set(game,"farthestX",306f*50);Set(game,"_bgTheme",1);
                Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            }
            else if(generated){Call(game,"CreateLevel");Call(game,"ApplyCosmeticsFromSettings");Press(game,Keys.D);}
            else FlatPacingScene(game);
            Set(game,"invulnTimer",0f);
            AppSettings.Volume=1; SetStatic(GameType("GameAudio"),"SuppressPlayback",false);
            Call(game,"PrepareBackgroundForRun"); Call(GameType("GameAudio"),"Prepare",new object[]{(int?)1});
            game.Shown+=(_,__)=>
            {
                Set(game,"_gameStarted",true); Set(game,"_gameHasFocus",true);
                elapsed.Start(); between.Start(); Call(game,"ResumeGameLoop"); stop.Start();
            };
            stop.Tick+=(_,__)=>game.Close();
            try {game.ShowDialog();}
            finally {SetStatic(GameType("GameAudio"),"SuppressPlayback",true);File.WriteAllLines(Path.Combine(output,"native-fullscreen.csv"),rows);}
        }
        Console.WriteLine("RECORDED: "+(generated?"20-second generated fullscreen run including actual platform generation and native controller polling":bonus?"20-second native fullscreen bonus route with actual coin collection, jumps and a transition stress fixture":"eight-second visible native fullscreen run with jump, double jump and dash")+"; isolated save, very quiet audio, ESC closes early");
    }
}
