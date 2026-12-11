using System.Drawing;
using System.Reflection;
using JUMP_and_RUN;
internal static class Program
{
    private static int checks;
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    private static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
    private static T Field<T>(object instance,string name)=>(T)instance.GetType().GetField(name,Flags).GetValue(instance);
    private static void Set(object instance,string name,object value)=>instance.GetType().GetField(name,Flags).SetValue(instance,value);
    private static void Call(object instance,string name,params object[] args)=>instance.GetType().GetMethod(name,Flags).Invoke(instance,args);
    public static async Task<int> Main(string[] args)
    {
        string output=Path.GetFullPath(args.Length>0?args[0]:Path.Combine(Path.GetTempPath(),"jr-mobile-"+Guid.NewGuid().ToString("N")));
        if(Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())return 2;
        Directory.CreateDirectory(output);GameStorage.RootOverride=Path.Combine(output,"SaveData");
        try
        {
            AppSettings.Load();AppSettings.UsePlayer("MobileTests");GameAudio.SuppressPlayback=true;
            Touches();Physics();Rendering();await Progress();
            string text=$"PASS: {checks} mobile assertions; isolated stores, shared simulation, touch, rendering commands and run archives";
            File.WriteAllText(Path.Combine(output,"result.txt"),text);Console.WriteLine(text);return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);File.WriteAllText(Path.Combine(output,"result.txt"),error.ToString());return 1;}
        finally{AppSettings.Save();PlayerStatsStore.Flush();AchievementStore.Flush();await HighscoreStore.FlushPendingRunsAsync();}
    }
    private static void Touches()
    {
        var input=new TouchInput {LeftArea=new RectangleF(0,0,50,50),RightArea=new RectangleF(50,0,50,50),JumpArea=new RectangleF(150,0,50,50),DashArea=new RectangleF(100,0,50,50),PauseArea=new RectangleF(200,0,50,50)};
        int dashes=0;input.Pressed+=a=>{if(a==TouchAction.Dash)dashes++;};
        input.Process(91,70,20,TouchPhase.Down);input.Process(7,170,20,TouchPhase.Down);input.Process(143,120,20,TouchPhase.Down);
        Check(input.Right&&input.Jump&&dashes==1,"Three simultaneous contacts lose movement/jump/dash");
        input.Process(143,120,20,TouchPhase.Move);Check(dashes==1,"Held dash repeats");
        input.Process(7,170,20,TouchPhase.Up);Check(input.Right&&!input.Jump,"Releasing jump releases another finger");
        input.Process(91,20,20,TouchPhase.Move);Check(input.Left&&!input.Right,"Directional slide failed");
        input.Process(91,170,20,TouchPhase.Move);Check(!input.Left&&!input.Right&&!input.Jump,"Movement contact becomes an action button");
        input.Process(91,70,20,TouchPhase.Move);Check(input.Right,"Movement contact cannot return after sliding outside");
        input.Process(0,0,0,TouchPhase.Cancel);Check(!input.Left&&!input.Right&&!input.Jump,"Cancelled touches remain held");
        input.Process(91,70,20,TouchPhase.Move);Check(!input.Right,"Stale contact moves after cancellation");
        for(int i=0;i<100;i++){input.Process(i,170,20,TouchPhase.Down);input.Process(i,0,0,TouchPhase.Up);Check(!input.Jump,"Pointer reuse keeps jump held");}
    }
    private static void Physics()
    {
        AppSettings.AutoRun=false;
        using(var world=new Form1(607))
        {
            Check(world.GetType().BaseType==typeof(PortableWorldSurface),"Mobile simulation depends on WinForms");
            world.Move(false,true);world.Jump(true);world.Step(1f/60);
            Check(Field<float>(world,"velY")<0 && Field<int>(world,"airJumpsLeft")==1,"Touch jump differs from shared physics");
            world.Jump(false);world.Step(1f/60);world.Jump(true);world.Step(1f/60);
            Check(Field<int>(world,"airJumpsLeft")==0&&Field<float>(world,"velY")<0,"Double jump failed");
            world.Dash();world.Step(1f/180);Check(Field<int>(world,"_dashCount")==1,"Air dash failed");
            world.Dash();Check(Field<int>(world,"_dashCount")==1,"Repeated dash bypasses cooldown");
            world.ClearInput();Check(!Field<bool>(world,"rightHeld")&&!Field<bool>(world,"jumpHeld"),"Pause/lifecycle leaves input held");
            foreach(float meters in new[]{299f,300f,599f,600f,2400f})
            {
                Set(world,"farthestX",Field<float>(world,"runStartX")+meters*50);
                Call(world,"UpdateRunProgress");Check(Math.Abs(world.Meters-meters)<.01f,"Portable meters diverge");
            }
            Set(world,"_activeCheckpointId",0);Call(world,"CaptureCheckpointSnapshot");
            Set(world,"playerY",460f);Set(world,"invulnTimer",0f);world.Step(1f/180);
            Check(world.Deaths==1&&!world.Ended,"Checkpoint death incorrectly ends mobile run");
            Check(Field<float>(world,"playerX")==Field<float>(world,"spawnX"),"Checkpoint does not respawn");
            world.NewRun();Check(world.Score==0&&world.Coins==0&&world.Deaths==0&&!world.Ended,"Replay retains old data");
        }
    }
    private sealed class Sink:IWorldRenderer
    {
        internal int Sprites,Particles;public void Begin(float c,int t,int n,float b,float time){Check(t>=0&&t<8&&b>=0&&b<=1,"Invalid theme command");}
        public void Sprite(WorldSprite kind,RectangleF r,int frame,int color,float amount,bool active){Check(float.IsFinite(r.X)&&float.IsFinite(r.Y)&&r.Width>0&&r.Height>0,"Invalid sprite bounds");Sprites++;}
        public void Particle(float x,float y,float size,int color,float opacity){Check(float.IsFinite(x)&&float.IsFinite(y)&&size>0,"Invalid particle");Particles++;}
    }
    private static void Rendering()
    {
        for(int seed=0;seed<12;seed++)
        using(var world=new Form1(seed))
        {
            var sink=new Sink();float x=Field<float>(world,"playerX");int bank=AppSettings.TotalCoins;
            for(int i=0;i<20;i++)world.DrawWorld(sink);
            Check(sink.Sprites>20,"World emits no prepared rendering data");
            Check(Field<float>(world,"playerX")==x&&AppSettings.TotalCoins==bank,"Drawing changes gameplay/rewards");
        }
    }
    private static async Task Progress()
    {
        AppSettings.UsePlayer("MobileSave");AppSettings.AddCoins(321);AppSettings.GrantItem("skin_neon_red");AppSettings.EquipItem("skin_neon_red",ShopItemType.Skin);AppSettings.Save();
        Check(AppSettings.UsePlayer("MobileOther")&&AppSettings.TotalCoins==0,"Profiles share coins");
        Check(AppSettings.UsePlayer("MobileSave")&&AppSettings.TotalCoins==321&&AppSettings.EquippedSkinId=="skin_neon_red","Mobile save/reload lost shop state");
        using(var world=new Form1(607))
        {
            Set(world,"farthestX",Field<float>(world,"runStartX")+25*50);Set(world,"_mainPathCoins",2);Set(world,"_bonusPathCoins",3);Set(world,"coinsCollected",5);
            var summary=world.Finish();Check(summary.Coins==5&&summary.CoinBreakdown.Total==5&&summary.SkinArgb==ShopCatalog.Get("skin_neon_red").Primary.ToArgb(),"Mobile result snapshot is inconsistent");
            await world.RecordTask;int count=HighscoreStore.LoadAll().Count;world.Finish();await HighscoreStore.FlushPendingRunsAsync();Check(HighscoreStore.LoadAll().Count==count,"Result recorded twice");
            world.NewRun();Check(world.Coins==0&&world.Score==0,"Restart retains snapshot totals");
        }
        Check(GameAudio.Wave(GameSound.Jump).Length>44&&GameAudio.Wave(GameSound.Dash).Length>44,"Shared audio is missing");
    }
}
