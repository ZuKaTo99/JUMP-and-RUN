using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static string BonusPerformanceInput(Form1 game)
    {
        Press(game,Keys.D);
        RectangleF actor=(RectangleF)Call(game,"PlayerRect");
        var platforms=List(game,"_topPlatforms").Cast<RectangleF>().OrderBy(p=>p.Left).ToArray();
        bool grounded=(bool)Get(game,"onGround");
        RectangleF current=grounded ? platforms.FirstOrDefault(p=>Math.Abs(actor.Bottom-p.Top)<2 && actor.Right>p.Left && actor.Left<p.Right) : RectangleF.Empty;
        RectangleF next=current.IsEmpty ? platforms.FirstOrDefault(p=>p.Right>actor.Right) : platforms.FirstOrDefault(p=>p.Left>current.Left+10);
        if(grounded)
        {
            Release(game,Keys.Space);
            if(!current.IsEmpty && !next.IsEmpty && actor.Left>=current.Right-44-Math.Max(16,Math.Abs((float)Get(game,"velX"))*0.07f))
            {Press(game,Keys.Space);return "bonus-jump";}
        }
        else if(!next.IsEmpty)
        {
            // In der Luft ist die erste überlappende Fläche häufig noch die
            // Absprungplattform. Daran den Sprung abzubrechen verkürzte ihn
            // ungewollt nach wenigen Frames und erzwang Rettungs-Doppelsprünge.
            if(actor.Bottom>next.Top+12 && (float)Get(game,"velY")>80 && (int)Get(game,"airJumpsLeft")>0)
            {Release(game,Keys.Space);Press(game,Keys.Space);return "bonus-airjump";}
        }
        return "bonus-move";
    }

    static RectangleF[] MakeBonusPerformanceScene(Form1 game, Size size, int biome=0)
    {
        game.ClientSize=size;AppSettings.AutoRun=false;Call(game,"CreateLevel");
        foreach(string list in WorldLists)List(game,list).Clear();
        float ground=size.Height-40f;
        var basis=new RectangleF(1000+biome*15000f,ground-100f,360,20);
        List(game,"_platforms").Add(new RectangleF(-100000,ground,200000,40));List(game,"_platforms").Add(basis);
        Set(game,"runStartX",0f);Set(game,"_nextTopRouteAtMeters",0f);Set(game,"_lastPlatform",basis);
        Set(game,"_difficultyTier",biome);
        for(int attempt=0;attempt<8 && List(game,"_topPlatforms").Count==0;attempt++)
        {
            Set(game,"_nextTopRouteAtMeters",0f);
            Call(game,"TrySpawnTopRouteAddOn",basis,ground,0.55f,EnumValue("SectionKind","Normal"));
        }
        var upper=List(game,"_topPlatforms").Cast<RectangleF>().ToArray();
        if(upper.Length==0)return upper;
        Call(game,"SpawnPlatformsUntil",upper.Last().Right+size.Width+300f);
        Set(game,"_nextEventAtMeters",float.MaxValue);Set(game,"_activeEvent",EnumValue("RunEventKind","None"));
        Set(game,"_lastPlatform",new RectangleF(1000000,ground-75f,300,20));
        Set(game,"spawnX",upper[0].Left+16f);Set(game,"spawnY",upper[0].Top-44f);Call(game,"ResetToSpawn");
        Set(game,"farthestX",upper[0].Left+16f);
        Set(game,"invulnTimer",0f);Call(game,"ApplyCosmeticsFromSettings");Call(game,"PrepareBackgroundForRun");
        return upper;
    }

    static void BenchmarkBonusRoutes(string output)
    {
        var generations=new List<string>{"width,height,seed,bonus_ms,main_ms,platforms,coins,hazards"};
        foreach(Size size in new[]{new Size(900,500),new Size(1920,1080)})
        for(int seed=0;seed<16;seed++)
        using(var game=Seeded(seed))
        {
            game.ClientSize=size;Call(game,"CreateLevel");foreach(string list in WorldLists)List(game,list).Clear();
            float ground=size.Height-40;var basis=new RectangleF(1000,ground-100,360,20);
            List(game,"_platforms").Add(new RectangleF(-100000,ground,200000,40));List(game,"_platforms").Add(basis);
            Set(game,"runStartX",0f);Set(game,"_nextTopRouteAtMeters",0f);Set(game,"_lastPlatform",basis);
            var watch=Stopwatch.StartNew();Call(game,"TrySpawnTopRouteAddOn",basis,ground,0.55f,EnumValue("SectionKind","Normal"));
            double bonusMs=watch.Elapsed.TotalMilliseconds;
            var upper=List(game,"_topPlatforms").Cast<RectangleF>().ToArray();
            watch.Restart();if(upper.Length>0)Call(game,"SpawnPlatformsUntil",upper.Last().Right+300);
            generations.Add(size.Width+","+size.Height+","+seed+","+Milliseconds(bonusMs)+","+Milliseconds(watch.Elapsed.TotalMilliseconds)+","+upper.Length+","+List(game,"_coins").Count+","+List(game,"_hazards").Count);
        }
        File.WriteAllLines(Path.Combine(output,"bonus-generation.csv"),generations);
        var rows=new List<string>{"width,height,scene,frames,mean_ms,p95_ms,max_ms,coins,particles"};
        foreach(Size size in new[]{new Size(900,500),new Size(1920,1080)})
        using(var game=Seeded(0))
        {
            var upper=MakeBonusPerformanceScene(game,size);Expect(upper.Length>0,"Bonus performance scene has no route");
            using(var target=game.CreateGraphics())
            using(var buffer=BufferedGraphicsManager.Current.Allocate(target,new Rectangle(Point.Empty,size)))
            foreach(string scene in new[]{"entry","rail","coin-burst","transition-coin-burst","transition-mine","transition-ice","transition-storm","transition-foundry","transition-hangar","transition-cycle"})
            {
                RectangleF platform=scene=="entry"?upper[0]:upper[Math.Min(upper.Length-1,upper.Length/2+2)];
                Set(game,"playerX",platform.Left+16f);Set(game,"playerY",platform.Top-44);Set(game,"cameraX",platform.Left-240f);Call(game,"ResetRenderInterpolation");
                int theme=scene.Contains("mine")?3:scene.Contains("ice")?4:scene.Contains("storm")?5:scene.Contains("foundry")?6:scene.Contains("hangar")?7:scene.Contains("cycle")?8:scene.StartsWith("transition")?1:0;
                Set(game,"_bgTheme",theme);
                Set(game,"farthestX",scene.StartsWith("transition")?(theme*300f+6f)*50:100f*50);
                Call(game,"ClearParticles");
                if(scene.Contains("burst") || scene.StartsWith("transition"))Call(game,"SpawnBurst",platform.Left+30,platform.Top-20,360,55f,190f,Color.Gold);
                var times=new List<double>();
                for(int frame=0;frame<220;frame++)
                {
                    var watch=Stopwatch.StartNew();
                    Call(game,"OnPaintBackground",new PaintEventArgs(buffer.Graphics,new Rectangle(Point.Empty,size)));
                    Call(game,"Form1_Paint",game,new PaintEventArgs(buffer.Graphics,new Rectangle(Point.Empty,size)));
                    buffer.Render(target);watch.Stop();if(frame>=20)times.Add(watch.Elapsed.TotalMilliseconds);
                }
                times.Sort();rows.Add(size.Width+","+size.Height+","+scene+","+times.Count+","+Milliseconds(times.Average())+","+Milliseconds(times[(int)(times.Count*0.95)])+","+Milliseconds(times.Last())+","+List(game,"_coins").Count+","+List(game,"_particles").Count);
                Console.WriteLine("BONUS: "+size+" "+scene+" mean="+times.Average().ToString("0.00")+"ms p95="+times[(int)(times.Count*0.95)].ToString("0.00")+"ms (hidden native buffer)");
                if(scene=="coin-burst")RenderPlaythrough(game,Path.Combine(output,"bonus-load-"+size.Width+".png"));
            }
        }
        File.WriteAllLines(Path.Combine(output,"bonus-render.csv"),rows);
    }

    static void ProbeBonusAutosaves(string output)
    {
        var rows=new List<string>{"event,elapsed_ms,work_ms,gap_ms,coins"};var clock=new Stopwatch();var gap=new Stopwatch();
        using(var game=Seeded(0))
        using(var context=new ApplicationContext())
        using(var stop=new Timer{Interval=12000})
        {
            MakeBonusPerformanceScene(game,new Size(1920,1080));
            Set(game,"farthestX",306f*50);Set(game,"_bgTheme",1);Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            var cleanups=new List<Action>();
            foreach(var pair in new[]{new{Type=typeof(AppSettings),Name="profile"},new{Type=typeof(PlayerStatsStore),Name="stats"}})
            {
                var timer=(Timer)Get(pair.Type,"_saveDebounce");
                var field=typeof(Timer).GetFields(Flags).First(f=>f.FieldType==typeof(EventHandler));
                var original=(EventHandler)field.GetValue(timer);
                EventHandler wrapper=(s,e)=>{var watch=Stopwatch.StartNew();original(s,e);rows.Add(pair.Name+","+Milliseconds(clock.Elapsed.TotalMilliseconds)+","+Milliseconds(watch.Elapsed.TotalMilliseconds)+",0,"+Get(game,"coinsCollected"));};
                timer.Tick-=original;timer.Tick+=wrapper;cleanups.Add(()=>{timer.Tick-=wrapper;timer.Tick+=original;});
            }
            using(var target=game.CreateGraphics())
            using(var buffer=BufferedGraphicsManager.Current.Allocate(target,new Rectangle(Point.Empty,game.ClientSize)))
            {
                var timer=Get(game,"_timer");var tick=timer.GetType().GetEvent("Tick",Flags);
                tick.RemoveEventHandler(timer,(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),game,game.GetType().GetMethod("Timer_Tick",Flags)));
                tick.AddEventHandler(timer,new EventHandler((s,e)=>
                {
                    double gapMs=gap.Elapsed.TotalMilliseconds;gap.Restart();BonusPerformanceInput(game);
                    var watch=Stopwatch.StartNew();Call(game,"Timer_Tick",s,e);
                    Call(game,"OnPaintBackground",new PaintEventArgs(buffer.Graphics,game.ClientRectangle));
                    Call(game,"Form1_Paint",game,new PaintEventArgs(buffer.Graphics,game.ClientRectangle));buffer.Render(target);
                    rows.Add("frame,"+Milliseconds(clock.Elapsed.TotalMilliseconds)+","+Milliseconds(watch.Elapsed.TotalMilliseconds)+","+Milliseconds(gapMs)+","+Get(game,"coinsCollected"));
                }));
                stop.Tick+=(s,e)=>{Call(game,"PauseGameLoop");context.ExitThread();};
                Set(game,"_gameStarted",true);Set(game,"_gameHasFocus",true);
                try {clock.Start();gap.Start();Call(game,"ResumeGameLoop");stop.Start();Application.Run(context);}
                finally {foreach(var cleanup in cleanups)cleanup();}
            }
        }
        File.WriteAllLines(Path.Combine(output,"bonus-autosaves.csv"),rows);
        Console.WriteLine("RECORDED: twelve-second bonus/transition message-loop test, including real coin and stats debounce callbacks; no visible window");
    }
}
