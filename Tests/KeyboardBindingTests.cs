using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static bool ApplyKeyboard(Keys[][] keys)
    {
        object[] args={keys,null};return (bool)GameType("KeyboardBindings").GetMethod("TryApply",Flags).Invoke(null,args);
    }
    static bool KeyboardAction(string action,Keys key)
    {return (bool)Call(GameType("KeyboardBindings"),"IsKey",Enum.Parse(GameType("InputAction"),action),key);}

    static void TestKeyboardBindings(string output)
    {
        Type bindings=GameType("KeyboardBindings");var previous=(Keys[][])Call(bindings,"Snapshot");
        try
        {
            Call(bindings,"ResetDefaults");
            Expect(KeyboardAction("Left",Keys.A) && KeyboardAction("Left",Keys.Left) && KeyboardAction("Dash",Keys.LShiftKey) && KeyboardAction("Dash",Keys.RShiftKey),"Standard controls/shift aliases changed");
            using(var form=(Form)Activator.CreateInstance(GameType("KeyBindingsForm"),true))
            {
                ShowTransparentMenu(form);
                foreach(Size size in new[]{new Size(700,600),new Size(780,660),new Size(1000,760)})
                {form.ClientSize=size;CaptureMenu(form,Path.Combine(output,"bindings-"+size.Width+".png"));CheckMenuBounds(form);}
                ClickMenu(form,"bindJump0");Expect(PreprocessKey(form,Keys.D,false),"Native capture does not consume key");ClickMenu(form,"bindingsApply");
                Expect(((Label)Get(form,"feedback")).Text.Contains("bereits") && KeyboardAction("Jump",Keys.Space),"Duplicate binding is accepted or partially applied");
                ClickMenu(form,"bindJump0");PreprocessKey(form,Keys.J,false);
                ClickMenu(form,"bindDash0");PreprocessKey(form,Keys.K,false);
                ClickMenu(form,"bindPause0");PreprocessKey(form,Keys.P,false);
                ClickMenu(form,"bindRestart0");PreprocessKey(form,Keys.N,false);
                ClickMenu(form,"bindFullscreen0");PreprocessKey(form,Keys.F10,false);
                ClickMenu(form,"bindingsApply");
                Expect(KeyboardAction("Jump",Keys.J) && !KeyboardAction("Jump",Keys.Space) && KeyboardAction("Dash",Keys.K),"Editor does not apply custom jump/dash");
                Expect(((Label)Get(form,"feedback")).Text.Contains("gespeichert"),"Binding save has no inline confirmation");
            }
            using(var game=Seeded(935))
            {
                AppSettings.AutoRun=false;Call(game,"CreateLevel");Set(game,"invulnTimer",0f);
                Press(game,Keys.Space);Call(game,"UpdateGame",1f/180f);Expect((bool)Get(game,"onGround"),"Old jump key remains active");Release(game,Keys.Space);
                NativeFlowKey(game,Keys.J);Call(game,"UpdateGame",1f/180f);
                Expect((float)Get(game,"velY")<0 && (int)Get(game,"airJumpsLeft")==1,"Remapped native jump fails");
                NativeFlowKey(game,Keys.J,true);Call(game,"UpdateGame",1f/180f);Expect((int)Get(game,"airJumpsLeft")==1,"Remapped held jump consumes double jump");
                NativeFlowKeyUp(game,Keys.J);NativeFlowKey(game,Keys.J);Call(game,"UpdateGame",1f/180f);Expect((int)Get(game,"airJumpsLeft")==0,"Remapped double jump fails");
                NativeFlowKey(game,Keys.K);Expect((int)Get(game,"_dashCount")==1,"Remapped native dash fails");NativeFlowKeyUp(game,Keys.K);
                Set(game,"deaths",2);NativeFlowKey(game,Keys.R);Expect((int)Get(game,"deaths")==2,"Old restart key remains active");NativeFlowKeyUp(game,Keys.R);
                NativeFlowKey(game,Keys.N);Expect((int)Get(game,"deaths")==0,"Remapped native restart fails");
                Expect(PreprocessKey(game,Keys.N,true) && PreprocessKey(game,Keys.F10,true) && PreprocessKey(game,Keys.P,true),"Remapped commands do not filter auto-repeat");
            }
            Call(bindings,"ResetDefaults");AppSettings.Load();Expect(KeyboardAction("Jump",Keys.J) && KeyboardAction("Restart",Keys.N),"Custom bindings do not survive settings reload");
            using(var form=(Form)Activator.CreateInstance(GameType("KeyBindingsForm"),true))
            {
                ClickMenu(form,"bindingsReset");form.Close();
                Expect(KeyboardAction("Jump",Keys.J),"Cancelling editor applies unsaved defaults");
            }
            var bad=(Keys[][])Call(bindings,"Snapshot");bad[0][0]=Keys.Tab;
            Expect(!ApplyKeyboard(bad) && KeyboardAction("Jump",Keys.J),"Reserved key is accepted or failed validation mutates current map");
            string path=(string)Call(typeof(AppSettings),"SettingsPath");File.AppendAllText(path,Environment.NewLine+"Input.Jump=INVALID,None"+Environment.NewLine);
            AppSettings.Load();Expect(KeyboardAction("Jump",Keys.Space) && KeyboardAction("Pause",Keys.Escape),"Invalid saved bindings leave player unable to control game");
        }
        finally{Expect(ApplyKeyboard(previous),"Cannot restore keyboard test configuration");SaveEventually();}
        Console.WriteLine("PASS: native editable bindings at three sizes, collision/reserved-key validation, custom jump/double jump/dash/restart, auto-repeat, save/reload, cancellation and safe invalid-file fallback");
    }
}
