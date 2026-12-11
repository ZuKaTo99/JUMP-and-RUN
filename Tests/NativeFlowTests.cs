using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    sealed class NativeFlowDriver : IDisposable
    {
        sealed class Step {internal string Type;internal Action<Form> Action;}
        readonly Queue<Step> steps=new Queue<Step>();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer {Interval=20};
        readonly Stopwatch watch=Stopwatch.StartNew();
        internal Exception Failure;
        internal int Completed;
        internal NativeFlowDriver(){timer.Tick+=Tick;timer.Start();}
        internal void ExpectWindow(string type,Action<Form> action){steps.Enqueue(new Step{Type=type,Action=action});}
        void Fail(Exception error)
        {
            if(Failure!=null)return;
            Failure=error;timer.Stop();
            foreach(var form in Application.OpenForms.Cast<Form>().Reverse().ToArray())form.Close();
        }
        void Tick(object sender,EventArgs e)
        {
            if(watch.Elapsed.TotalSeconds>15){Fail(new Exception("Native UI flow timed out at step "+Completed+" expecting "+(steps.Count==0?"closing":steps.Peek().Type)));return;}
            var current=Application.OpenForms.Cast<Form>().LastOrDefault(f=>f.Visible && f.Enabled && !f.IsDisposed);
            if(current==null || steps.Count==0 || current.GetType().Name!=steps.Peek().Type)return;
            var step=steps.Dequeue();
            current.BeginInvoke((MethodInvoker)(()=>
            {
                try {step.Action(current);Completed++;}
                catch(Exception error){Fail(error);}
            }));
        }
        internal void Verify()
        {
            if(Failure!=null)throw Failure;
            Expect(steps.Count==0,"Native UI flow closed before all decisions: "+steps.Count);
        }
        public void Dispose(){timer.Stop();timer.Dispose();}
    }

    static bool PreprocessKey(Form form,Keys key,bool repeated)
    {
        Message message=Message.Create(form.Handle,0x0100,(IntPtr)(int)key,(IntPtr)(repeated?0x40000001:1));
        return form.PreProcessMessage(ref message);
    }
    [DllImport("user32.dll",EntryPoint="SendMessageW")]
    static extern IntPtr SendFlowMessage(IntPtr window,int message,IntPtr key,IntPtr flags);
    static void NativeFlowKey(Form form,Keys key,bool repeated=false)
    {
        // Target only this test process's own window; no desktop/global input.
        if(!PreprocessKey(form,key,repeated))
            SendFlowMessage(form.Handle,0x0100,(IntPtr)(int)key,(IntPtr)(repeated?0x40000001:1));
    }
    static void NativeFlowKeyUp(Form form,Keys key)
    {SendFlowMessage(form.Handle,0x0101,(IntPtr)(int)key,(IntPtr)unchecked((int)0xc0000001));}
    static void ClickMenu(Form form,string name){((Button)MenuControl(form,name)).PerformClick();}
    static bool ClockRunning(Form1 game){return (bool)Get(Get(game,"_timer"),"Enabled");}

    static void TestDashDirection()
    {
        AppSettings.AutoRun=false;
        using(var game=Seeded(924))
        {
            FlatPacingScene(game);Release(game,Keys.D);Set(game,"playerX",300f);Set(game,"velX",-150f);
            Call(game,"UpdateGame",1f/180f);Expect((bool)Get(game,"_runnerFacesLeft"),"Facing depends on rendering instead of physics");
            Set(game,"velX",0f);Press(game,Keys.ShiftKey);
            Expect((int)Get(game,"_dashDir")==-1,"Idle dash ignores last left-facing direction");
            float before=(float)Get(game,"playerX");Call(game,"UpdateGame",1f/180f);
            Expect((float)Get(game,"playerX")<before,"Left-facing idle dash moves right");
            Release(game,Keys.ShiftKey);Set(game,"_dashCooldown",0f);Set(game,"_dashTimer",0f);Set(game,"_airDashesLeft",1);
            Press(game,Keys.D);Press(game,Keys.ShiftKey);Expect((int)Get(game,"_dashDir")==1,"Explicit right input does not override idle facing");
            Release(game,Keys.ShiftKey);Release(game,Keys.D);Set(game,"_dashCooldown",0f);Set(game,"_dashTimer",0f);Set(game,"_airDashesLeft",1);
            Set(game,"velX",-80f);Press(game,Keys.ShiftKey);Expect((int)Get(game,"_dashDir")==-1,"Coasting dash ignores current movement");
            Release(game,Keys.ShiftKey);Set(game,"_dashCooldown",0f);Set(game,"_dashTimer",0f);Set(game,"_airDashesLeft",1);
            Set(game,"AutoRunner",true);Press(game,Keys.A);Press(game,Keys.ShiftKey);Expect((int)Get(game,"_dashDir")==1,"Automatic mode dashes backwards");
            Release(game,Keys.ShiftKey);Call(game,"CreateLevel");Expect(!(bool)Get(game,"_runnerFacesLeft"),"New run retains old left-facing direction");
            Set(game,"AutoRunner",false);int count=(int)Get(game,"_dashCount");
            using(var bitmap=new Bitmap(900,500))using(var g=Graphics.FromImage(bitmap))
                Call(game,"DrawPlayerWithCosmetics",g);
            Expect(!(bool)Get(game,"_runnerFacesLeft") && (int)Get(game,"_dashCount")==count,"Rendering changes dash/facing gameplay state");
        }
        Console.WriteLine("PASS: idle/coasting/explicit-direction dashes, automatic mode, new-run facing and render-independent orientation");
    }

    static void TestNativeMenuFlow(string output)
    {
        Expect(AppSettings.UsePlayer("NativeFlow"),"Cannot select native flow profile");
        AppSettings.AutoRun=false;AppSettings.Fullscreen=false;AppSettings.StartMaximized=false;SaveEventually();
        int records=HighscoreStore.LoadAll().Count;
        float distance=PlayerStatsStore.Get(AppSettings.PlayerName).MetersLifetime;
        int bank=AppSettings.TotalCoins;
        Form1 running=null;
        float pausedX=0,pausedY=0,pausedTime=0;
        Action<Form> prepare=form=>{form.Opacity=0;form.ShowInTaskbar=false;};
        SetStatic(GameType("GameWindowHooks"),"BeforeShow",prepare);
        try
        {
            using(var driver=new NativeFlowDriver())
            using(var launcher=new LauncherForm())
            {
                driver.ExpectWindow("LauncherForm",form=>ClickMenu(form,"play"));
                driver.ExpectWindow("Form1",form=>
                {
                    running=(Form1)form;Expect((bool)Get(running,"_gameStarted"),"Real game Shown did not initialize run");
                    Set(running,"farthestX",(float)Get(running,"runStartX")+8*50f);Set(running,"_bonusScore",550);
                    Set(running,"playerY",running.ClientSize.Height-40f);Set(running,"invulnTimer",0f);Set(running,"_activeCheckpointId",-1);
                    Call(running,"AdvanceGameFrame",1f/60f);Expect((bool)Get(running,"_runResultPending"),"Native fixture fatal step did not request result");
                    Set(running,"_gameHasFocus",true);Call(running,"Timer_Tick",running,EventArgs.Empty);
                });
                driver.ExpectWindow("RunResultsForm",form=>
                {
                    Expect((bool)Get(running,"_runResultOpen") && !ClockRunning(running),"Real modal result does not pause clock");
                    WaitRunWrites();
                    Expect(HighscoreStore.LoadAll().Count==records+1,"Native death result lost/doubled run");
                    Expect(((Control)form.AcceptButton).Focused,"Death result focus disagrees with primary replay action");
                    Expect(PreprocessKey(form,Keys.Enter,true) && form.DialogResult==DialogResult.None,"Held Enter activates result action");
                    CaptureMenu(form,Path.Combine(output,"native-death-result.png"));Expect(PreprocessKey(form,Keys.Enter,false),"Fresh Enter does not restart through the actual result dialog");
                });
                driver.ExpectWindow("Form1",form=>
                {
                    Expect(ReferenceEquals(form,running) && (int)Get(running,"deaths")==0,"Real replay replaces/leaks game or does not reset run");
                    Set(running,"farthestX",(float)Get(running,"runStartX")+5*50f);
                    NativeFlowKey(running,Keys.Escape);
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {
                    Expect(!ClockRunning(running),"Native pause does not stop clock");
                    pausedX=(float)Get(running,"playerX");pausedY=(float)Get(running,"playerY");pausedTime=(float)Get(running,"_bgTime");
                    Expect(PreprocessKey(form,Keys.Escape,true) && form.DialogResult==DialogResult.None,"Held Escape dismisses native pause");
                    ClickMenu(form,"pauseOpenSettings");
                });
                driver.ExpectWindow("SettingsForm",form=>
                {
                    Expect(!ClockRunning(running),"Native settings resumes game underneath");
                    ((TrackBar)Get(form,"_vol")).Value=37;ClickMenu(form,"settingsSave");ClickMenu(form,"settingsBack");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {
                    Expect(!ClockRunning(running),"Closing settings resumes run before Weiter");
                    Near((float)Get(running,"playerX"),pausedX,"Player moves under settings");Near((float)Get(running,"playerY"),pausedY,"Player falls under settings");
                    Near((float)Get(running,"_bgTime"),pausedTime,"World time moves under settings");
                    ClickMenu(form,"pauseToggleFullscreen");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {
                    Expect((bool)Get(running,"_isFullscreen") && !ClockRunning(running),"Fullscreen action escapes paused state");
                    ClickMenu(form,"pauseToggleFullscreen");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {
                    Expect(!(bool)Get(running,"_isFullscreen") && !ClockRunning(running),"Window action escapes paused state");
                    Expect(PreprocessKey(running,Keys.F11,true) && !(bool)Get(running,"_isFullscreen"),"Held F11 toggles native fullscreen");
                    Near((float)Get(running,"playerY"),pausedY,"Window round-trip changes paused landing position");
                    Expect(PreprocessKey(form,Keys.Escape,false),"Fresh Escape does not resume actual modal pause");
                });
                driver.ExpectWindow("Form1",form=>
                {
                    Expect(ClockRunning(running),"Weiter does not resume real game clock");
                    Call(running,"HandleGameDeactivation");Expect(!ClockRunning(running) && (bool)Get(running,"_focusPausePending"),"Focus loss does not require resume confirmation");
                    Call(running,"HandleGameActivation");Call(running,"HandleGameActivation");
                    Expect(!ClockRunning(running),"Focus restoration resumes before pause dialog");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {
                    Expect(!ClockRunning(running) && !(bool)Get(running,"_focusPausePending"),"Focus pause did not consume pending confirmation");
                    CaptureMenu(form,Path.Combine(output,"native-focus-pause.png"));ClickMenu(form,"pauseResume");
                });
                driver.ExpectWindow("Form1",form=>
                {
                    Expect(ClockRunning(running),"Clock does not resume after focus pause");
                    NativeFlowKey(running,Keys.R);WaitRunWrites();Expect(HighscoreStore.LoadAll().Count==records+2,"Real quick restart loses previous run");
                    Expect(PreprocessKey(running,Keys.R,true),"Repeated native R is not consumed");NativeFlowKey(running,Keys.R,true);
                    Expect(HighscoreStore.LoadAll().Count==records+2,"Held R repeatedly records/restarts run");NativeFlowKeyUp(running,Keys.R);
                    Set(running,"farthestX",(float)Get(running,"runStartX")+3*50f);NativeFlowKey(running,Keys.Escape);
                });
                driver.ExpectWindow("PauseMenuForm",form=>ClickMenu(form,"pauseExitToMenu"));
                driver.ExpectWindow("RunResultsForm",form=>
                {
                    WaitRunWrites();
                    Expect(HighscoreStore.LoadAll().Count==records+3 && !ClockRunning(running),"Real pause-exit result loses run or resumes");
                    Expect(form.AcceptButton==MenuControl(form,"resultMenu"),"Native pause exit has wrong default action");
                    Expect(PreprocessKey(form,Keys.Enter,false),"Fresh Enter does not select native main-menu action");
                });
                driver.ExpectWindow("LauncherForm",form=>
                {
                    Expect(running.IsDisposed,"Old game remains alive behind launcher");
                    Expect(HighscoreStore.LoadAll().Count==records+3,"Returning to launcher records same run twice");
                    Near(PlayerStatsStore.Get(AppSettings.PlayerName).MetersLifetime,distance+16,"Native run cycle duplicates lifetime distance");
                    Expect(AppSettings.Volume==37 && AppSettings.TotalCoins==bank,"Return to launcher loses settings/profile balance");
                    ClickMenu(form,"play");
                });
                driver.ExpectWindow("Form1",form=>
                {
                    Expect(!ReferenceEquals(running,form),"Starting from launcher reuses disposed game");running=(Form1)form;
                    Expect((int)Get(running,"score")==0 && (int)Get(running,"deaths")==0,"New game retains previous run state");
                    NativeFlowKey(running,Keys.Escape);
                });
                driver.ExpectWindow("PauseMenuForm",form=>ClickMenu(form,"pauseExitToMenu"));
                driver.ExpectWindow("RunResultsForm",form=>ClickMenu(form,"resultMenu"));
                driver.ExpectWindow("LauncherForm",form=>
                {
                    Expect(HighscoreStore.LoadAll().Count==records+3,"Empty new run creates misleading record");
                    Expect(Application.OpenForms.Cast<Form>().Count(f=>f is Form1)==0,"Game window leaked after second return");form.Close();
                });
                launcher.ShowDialog();driver.Verify();
                Expect(driver.Completed==19,"Native UI sequence missed a step");
            }
        }
        finally{SetStatic(GameType("GameWindowHooks"),"BeforeShow",null);AppSettings.Fullscreen=false;AppSettings.AutoRun=false;SaveEventually();}
        Console.WriteLine("PASS: 19 real modal transitions: launcher, fatal result/replay, pause/settings, two fullscreen changes, repeat-key filtering, focus pause, restart, result/menu and clean second game; transparent isolated windows");
    }
}
