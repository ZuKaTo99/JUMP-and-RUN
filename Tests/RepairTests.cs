using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestRestoredEffects(string output)
    {
        SaveEventually();
        string settings=(string)Call(typeof(AppSettings),"SettingsPath");
        File.AppendAllText(settings,Environment.NewLine+"ReducedEffects=True"+Environment.NewLine);
        AppSettings.Load();
        using(var game=Seeded(934))
        {
            FlatPacingScene(game);Set(game,"invulnTimer",0f);Call(game,"ClearParticles");
            using(var before=new Bitmap(900,500))using(var after=new Bitmap(900,500))
            {
                using(var g=Graphics.FromImage(before))Call(game,"Form1_Paint",game,new PaintEventArgs(g,game.ClientRectangle));
                Call(game,"SpawnBurst",400f,230f,10,0f,0f,Color.Cyan);
                using(var g=Graphics.FromImage(after))Call(game,"Form1_Paint",game,new PaintEventArgs(g,game.ClientRectangle));
                int changed=0;
                for(int y=215;y<245;y++)for(int x=385;x<415;x++)if(before.GetPixel(x,y)!=after.GetPixel(x,y))changed++;
                Expect(changed>8,"Legacy ReducedEffects flag still suppresses normal visible particles");
                after.Save(Path.Combine(output,"restored-effects.png"));
            }
        }
        using(var scores=new HighscoresForm())
            Expect(((ComboBox)Get(scores,"_mode")).SelectedIndex==0,"Previous scores are hidden on opening scoreboard");
        SaveEventually();Expect(!File.ReadAllText(settings).Contains("ReducedEffects="),"Removed setting is still written");
        Console.WriteLine("PASS: original particle rendering even with old reduction setting, removed configuration flag and visible archive by default");
    }

    static void TestFrameClockHandleChanges()
    {
        using(var owner=new Control())
        {
            var handle=owner.Handle;
            var clock=Activator.CreateInstance(GameType("FrameTimer"),Flags,null,new object[]{owner},null);
            int calls=0;
            clock.GetType().GetEvent("Tick",Flags).AddEventHandler(clock,new EventHandler((_,__)=>calls++));
            try
            {
                for(int round=0;round<12;round++)
                {
                    Call(clock,"Start");var timeout=Stopwatch.StartNew();
                    while((int)Get(clock,"_queued")==0 && timeout.ElapsedMilliseconds<2000)Thread.Sleep(2);
                    Expect((int)Get(clock,"_queued")!=0,"No pending callback for handle-change fixture");
                    int before=calls;Call(owner,"RecreateHandle");
                    var recovery=Stopwatch.StartNew();
                    while(calls==before && recovery.ElapsedMilliseconds<2000){Application.DoEvents();Thread.Sleep(2);}
                    Expect(calls>before,"Frame clock stopped after recreating a handle with a pending callback");
                    Call(clock,"Stop");Application.DoEvents();
                    int stopped=calls;Call(owner,"RecreateHandle");Application.DoEvents();
                    Expect(calls==stopped && !(bool)Get(clock,"Enabled"),"Handle recreation resumed a paused clock");
                }
            }
            finally{((IDisposable)clock).Dispose();}
            Expect(!((Thread)Get(clock,"_thread")).IsAlive,"Handle-change frame clock survived disposal");
        }
        Console.WriteLine("PASS: twelve handle recreations with a queued running frame callback, stop/restart and disposal");
    }
}
