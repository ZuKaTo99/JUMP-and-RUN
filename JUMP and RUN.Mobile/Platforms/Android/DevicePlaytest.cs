#if DEBUG
using Android.OS;
using Android.Views;
using JUMP_and_RUN;
using System.Reflection;
using System.Text.Json;
using Rect=System.Drawing.RectangleF;
namespace JumpRun.Mobile;
internal sealed partial class GamePage
{
    // Debug-only native event checks use their own save root on the device.
    private async Task RunDevicePlaytest(MainActivity activity)
    {
        var passed=new List<string>();string failure=null;
        long start=SystemClock.UptimeMillis();var contacts=new Dictionary<int,(float X,float Y)>();
        var location=new int[2];float density=activity.Resources.DisplayMetrics.Density;
        void Check(bool condition,string name){if(!condition)throw new Exception(name);passed.Add(name);Android.Util.Log.Info("JUMP_RUN_TEST",name);}
        T Read<T>(string name)=>(T)typeof(Form1).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(world);
        void Send(int id,Rect area,TouchPhase phase)
        {
            var view=(Android.Views.View)NativeInput.Surface;view.GetLocationInWindow(location);
            float x=(area.X+area.Width/2)*density+location[0],y=(area.Y+area.Height/2)*density+location[1];
            if(phase==TouchPhase.Down)contacts[id]=(x,y);
            var ids=contacts.Keys.ToArray();int index=Array.IndexOf(ids,id);
            var properties=ids.Select(key=>new MotionEvent.PointerProperties {Id=key,ToolType=MotionEventToolType.Finger}).ToArray();
            var positions=ids.Select(key=>new MotionEvent.PointerCoords {X=contacts[key].X,Y=contacts[key].Y,Pressure=1,Size=.1f}).ToArray();
            var action=phase==TouchPhase.Down?(contacts.Count==1?MotionEventActions.Down:MotionEventActions.PointerDown):(contacts.Count==1?MotionEventActions.Up:MotionEventActions.PointerUp);
            int encoded=(int)action;if(contacts.Count>1)encoded|=index<<8;
            using var e=MotionEvent.Obtain(start,SystemClock.UptimeMillis(),(MotionEventActions)encoded,contacts.Count,properties,positions,0,0,1,1,0,0,InputSourceType.Touchscreen,0);
            activity.DispatchTouchEvent(e);
            if(phase==TouchPhase.Up)contacts.Remove(id);
            foreach(var value in properties)value.Dispose();foreach(var value in positions)value.Dispose();
        }
        try
        {
            await Task.Delay(350);Check(screen==GameScreen.Main&&ready,"App starts with all thirteen textures");
            Check(surface.Width>surface.Height,"Landscape layout");
            BeginRun();await Task.Delay(100);float x=Read<float>("playerX");
            Send(0,touch.RightArea,TouchPhase.Down);await Task.Delay(100);
            Send(1,touch.JumpArea,TouchPhase.Down);await Task.Delay(55);
            Check(Read<bool>("rightHeld")&&Read<bool>("jumpHeld")&&Read<float>("velY")<0,"Two native pointers move and jump simultaneously");
            Send(1,touch.JumpArea,TouchPhase.Up);await Task.Delay(45);Send(1,touch.JumpArea,TouchPhase.Down);await Task.Delay(45);
            Check(Read<int>("airJumpsLeft")==0,"Native double jump");
            Send(2,touch.DashArea,TouchPhase.Down);await Task.Delay(40);
            Check(Read<int>("_dashCount")==1&&Read<bool>("rightHeld"),"Three native pointers retain movement and dash");
            Send(2,touch.DashArea,TouchPhase.Up);Send(1,touch.JumpArea,TouchPhase.Up);await Task.Delay(80);
            Check(Read<float>("playerX")>x,"Generated world advances through actual inputs");
            Send(3,touch.PauseArea,TouchPhase.Down);contacts.Clear();
            Check(screen==GameScreen.Pause&&!Read<bool>("rightHeld")&&!Read<bool>("jumpHeld"),"Native pause clears all contacts");
            float stopped=Read<float>("playerX");await Task.Delay(180);Check(Read<float>("playerX")==stopped,"Pause freezes simulation");
            Resume();Check(!Read<bool>("rightHeld")&&!Read<bool>("jumpHeld"),"Resume requires fresh contacts");
            Suspend();await Task.Delay(100);Restored();Check(screen==GameScreen.Pause,"Lifecycle restoration stays paused");
            await ShowResult(true);Check(result!=null&&screen==GameScreen.Result,"Actual run opens mobile result");
            int bank=AppSettings.TotalCoins;CoinDetails();Check(screen==GameScreen.Details,"Coin detail opens");Back();Check(screen==GameScreen.Result&&AppSettings.TotalCoins==bank,"Detail back retains result and rewards");
            FinishIntro();BeginRun();Check(world.Coins==0&&world.Score==0&&world.Deaths==0,"Replay resets run");
            Pause();await ShowResult(true);MainMenu();Check(screen==GameScreen.Main,"Return to main menu");
            AppSettings.AddCoins(123);AppSettings.Save();AppSettings.UsePlayer("OtherDeviceProfile");AppSettings.UsePlayer("Spieler");
            Check(AppSettings.TotalCoins==bank+123,"Device save and profile reload preserve coins");
            Shop();Check(screen==GameScreen.Shop,"Offline shop opens");Settings();Check(screen==GameScreen.Settings,"Settings opens");Scores();Milestones();MainMenu();
            Check(screen==GameScreen.Main,"Score and milestone menus return cleanly");
            await Flush();
        }
        catch(Exception error){failure=error.ToString();Android.Util.Log.Error("JUMP_RUN_TEST",failure);}
        finally
        {
            string path=Path.Combine(FileSystem.AppDataDirectory,"device-tests","report.json");Directory.CreateDirectory(Path.GetDirectoryName(path));
            await File.WriteAllTextAsync(path,JsonSerializer.Serialize(new{Version=AppBuildInfo.ReleaseLabel,Model=Android.OS.Build.Model,Android=Android.OS.Build.VERSION.Release,Width=surface.Width,Height=surface.Height,Passed=passed,Failure=failure},new JsonSerializerOptions{WriteIndented=true}));
            Android.Util.Log.Info("JUMP_RUN_TEST","COMPLETE "+passed.Count+" checks; success="+(failure==null));
        }
    }
}
#endif
