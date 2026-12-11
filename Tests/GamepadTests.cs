using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void PollMenuPad(Form form)
    {
        object navigation=typeof(GameMenuForm).GetField("gamepadNavigation",Flags).GetValue(form);
        Call(navigation,"Poll");
    }
    static void TestGamepadInput()
    {
        TestControllerWorker();
        Type device=GameType("GamepadDevice");GamepadState state=new GamepadState{Connected=true};
        SetStatic(device,"ReadOverride",new Func<GamepadState>(()=>state));
        try
        {
            Expect(Marshal.SizeOf(device.GetNestedType("NativeState",Flags))==16,"XInput state layout does not match native ABI");
            using(var game=Seeded(936))
            {
                FlatPacingScene(game);Release(game,Keys.D);Set(game,"velX",0f);
                state.X=8999;Call(game,"PollGamepadInput");Expect(!(bool)Get(game,"rightHeld"),"Centered stick drifts");
                state.X=20000;Call(game,"PollGamepadInput");float x=(float)Get(game,"playerX");Call(game,"UpdateGame",1f/180f);
                Expect((float)Get(game,"playerX")>x,"Controller movement does not reach physics");
                state.X=0;state.Buttons=0x1000;Call(game,"PollGamepadInput");Call(game,"UpdateGame",1f/180f);
                Expect((float)Get(game,"velY")<0 && (int)Get(game,"airJumpsLeft")==1,"Controller jump fails");
                Call(game,"PollGamepadInput");Call(game,"UpdateGame",1f/180f);Expect((int)Get(game,"airJumpsLeft")==1,"Held A consumes double jump");
                state.Buttons=0;Call(game,"PollGamepadInput");state.Buttons=0x1000;Call(game,"PollGamepadInput");Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"airJumpsLeft")==0,"Controller double jump fails");
                state.Buttons=0x4000;Call(game,"PollGamepadInput");Expect((int)Get(game,"_dashCount")==1,"Controller dash fails");
                Call(game,"PollGamepadInput");Expect((int)Get(game,"_dashCount")==1,"Held X retriggers dash");
                state.Buttons=0x0004;Call(game,"PollGamepadInput");Press(game,Keys.D);
                Expect((bool)Get(game,"leftHeld") && (bool)Get(game,"rightHeld"),"Mixed keyboard/controller input loses a device");
                state.Buttons=0;Call(game,"PollGamepadInput");Expect(!(bool)Get(game,"leftHeld") && (bool)Get(game,"rightHeld"),"Controller release clears keyboard input");
                Call(game,"PauseGameLoop");Expect(!(bool)Get(game,"rightHeld") && !(bool)Get(game,"leftHeld"),"Pause keeps movement held");
            }
        }
        finally{SetStatic(device,"ReadOverride",new Func<GamepadState>(()=>default(GamepadState)));}
        Console.WriteLine("PASS: XInput ABI, stick deadzone, movement/jump/double jump/dash, held-button edges, independent keyboard/controller state and pause cleanup");
    }

    static void TestControllerWorker()
    {
        Type device=GameType("GamepadDevice");int ui=Thread.CurrentThread.ManagedThreadId,workerId=ui,calls=0;
        using(var entered=new ManualResetEvent(false))using(var firstRelease=new ManualResetEvent(false))
        using(var secondEntered=new ManualResetEvent(false))using(var secondRelease=new ManualResetEvent(false))
        {
            SetStatic(device,"ReadOverride",null);
            SetStatic(device,"NativeReadOverride",new Func<GamepadState>(()=>
            {
                workerId=Thread.CurrentThread.ManagedThreadId;
                if(Interlocked.Increment(ref calls)==1){entered.Set();firstRelease.WaitOne();}
                else{secondEntered.Set();secondRelease.WaitOne();}
                return new GamepadState{Connected=true,X=20000};
            }));
            try
            {
                Call(device,"Read");Expect(entered.WaitOne(2000),"Controller worker did not start");
                var watch=Stopwatch.StartNew();for(int i=0;i<600;i++)Call(device,"Read");watch.Stop();
                Expect(workerId!=ui && calls==1 && watch.ElapsedMilliseconds<250,"Blocked native controller reader stalls the UI or creates polling backlog");
                firstRelease.Set();Expect(SpinWait.SpinUntil(()=>(bool)Get(Call(device,"Read"),"Connected"),2000),"Worker state never reaches the UI snapshot");
                Expect(secondEntered.WaitOne(2000),"Controller worker did not start its next poll");Thread.Sleep(300);
                Expect(!(bool)Get(Call(device,"Read"),"Connected"),"Blocked controller leaves stale held movement active");
            }
            finally
            {
                firstRelease.Set();secondRelease.Set();Call(device,"Dispose");SetStatic(device,"NativeReadOverride",null);
                SetStatic(device,"ReadOverride",new Func<GamepadState>(()=>default(GamepadState)));
            }
        }
        Expect(Get(device,"worker")==null,"Controller worker survived disposal");
        Console.WriteLine("PASS: native controller reads stay on one worker, blocked drivers cannot stall UI reads and stale movement expires");
    }

    static void TestGamepadMenus()
    {
        Type device=GameType("GamepadDevice");GamepadState state=new GamepadState{Connected=true};Form1 running=null;
        SetStatic(device,"ReadOverride",new Func<GamepadState>(()=>state));
        SetStatic(GameType("GameWindowHooks"),"BeforeShow",new Action<Form>(form=>{form.Opacity=0;form.ShowInTaskbar=false;}));
        AppSettings.AutoRun=false;AppSettings.Fullscreen=false;AppSettings.StartMaximized=false;
        try
        {
            using(var driver=new NativeFlowDriver())using(var root=new LauncherForm())
            {
                driver.ExpectWindow("LauncherForm",form=>
                {
                    Expect(form.ContainsFocus,"Controller test launcher lacks input focus");
                    state.Buttons=0x1000;PollMenuPad(form);
                });
                driver.ExpectWindow("Form1",form=>
                {
                    running=(Form1)form;Call(running,"PollGamepadInput");
                    Expect((float)Get(running,"jumpBufferTimer")==0,"Menu A becomes an accidental gameplay jump");
                    state.Buttons=0;Call(running,"PollGamepadInput");state.Buttons=0x0010;Call(running,"PollGamepadInput");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {Expect(!ClockRunning(running),"Controller Start does not pause clock");state.Buttons=0x1000;PollMenuPad(form);});
                driver.ExpectWindow("Form1",form=>
                {
                    Expect(ClockRunning(running),"Controller A does not resume clock");Call(running,"PollGamepadInput");
                    Expect((float)Get(running,"jumpBufferTimer")==0,"Resume A triggers unwanted jump");
                    state.Buttons=0;Call(running,"PollGamepadInput");state.Buttons=0x0010;Call(running,"PollGamepadInput");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {
                    for(int i=0;i<4;i++){state.Buttons=0;PollMenuPad(form);state.Buttons=0x0002;PollMenuPad(form);}
                    Expect(MenuControl(form,"pauseExitToMenu").Focused,"Controller menu navigation cannot reach exit");
                    state.Buttons=0x1000;PollMenuPad(form);
                });
                driver.ExpectWindow("RunResultsForm",form=>{state.Buttons=0x2000;PollMenuPad(form);});
                driver.ExpectWindow("LauncherForm",form=>
                {Expect(running.IsDisposed,"Controller return leaves old game alive");form.Close();});
                root.ShowDialog();driver.Verify();Expect(driver.Completed==7,"Controller native menu cycle missed a transition");
            }
            state=new GamepadState{Connected=true};
            using(var driver=new NativeFlowDriver())using(var game=new Form1())
            {
                driver.ExpectWindow("Form1",form=>{running=(Form1)form;state.Buttons=0x0010;Call(running,"PollGamepadInput");});
                driver.ExpectWindow("PauseMenuForm",form=>ClickMenu(form,"pauseResume"));
                driver.ExpectWindow("Form1",form=>
                {
                    state.Buttons=0;Call(running,"PollGamepadInput");Expect(ClockRunning(running),"Held Start immediately pauses again");
                    state.Connected=false;Call(running,"PollGamepadInput");
                });
                driver.ExpectWindow("PauseMenuForm",form=>
                {Expect(!ClockRunning(running),"Disconnecting active controller leaves game running");ClickMenu(form,"pauseResume");});
                driver.ExpectWindow("Form1",form=>
                {Expect(ClockRunning(running),"Keyboard fallback cannot resume after controller disconnect");form.Close();});
                game.ShowDialog();driver.Verify();Expect(driver.Completed==5,"Disconnect/recovery flow missed a transition");
            }
            state=new GamepadState{Connected=true};
            using(var settings=new SettingsForm())
            {
                ShowTransparentMenu(settings);var slider=(TrackBar)Get(settings,"_vol");slider.Focus();int volume=slider.Value;
                if(volume==100){slider.Value=50;volume=50;}
                state.Buttons=0x0008;PollMenuPad(settings);Expect(slider.Value>volume,"Controller cannot adjust volume");
                state.Buttons=0;PollMenuPad(settings);var fullscreen=(CheckBox)Get(settings,"_fullscreen");fullscreen.Focus();bool check=fullscreen.Checked;
                state.Buttons=0x1000;PollMenuPad(settings);Expect(fullscreen.Checked!=check,"Controller cannot toggle options");
                state.Buttons=0;PollMenuPad(settings);Call(settings,"OnDeactivate",EventArgs.Empty);bool after=fullscreen.Checked;
                state.Buttons=0x1000;PollMenuPad(settings);Expect(fullscreen.Checked==after,"Controller acts on a background menu");
            }
        }
        finally
        {SetStatic(device,"ReadOverride",new Func<GamepadState>(()=>default(GamepadState)));SetStatic(GameType("GameWindowHooks"),"BeforeShow",null);}
        Console.WriteLine("PASS: twelve real controller-driven modal transitions, A/B menu actions, no carried-button jumps, held Start, disconnect pause, keyboard fallback and settings navigation");
    }
}
