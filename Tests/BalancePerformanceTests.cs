using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestRunnerArt(string output)
    {
        Type art=GameType("GameArt"); Call(art,"Prepare");
        var atlas=(Bitmap)Get(art,"_runner");
        var frames=(Rectangle[])Get(art,"Frames");
        Expect(atlas.GetPixel(0,0).A==0,"Runner atlas background is opaque");
        Expect(frames.Length==8,"Runner atlas is missing animation states");
        using(var sheet=new Bitmap(640,96))
        using(Graphics g=Graphics.FromImage(sheet))
        using(var font=new Font("Consolas",8))
        {
            g.Clear(Color.FromArgb(8,8,20));
            string[] labels={"RUN 1","RUN 2","RUN 3","RUN 4","IDLE","JUMP","FALL","DASH"};
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            for(int i=0;i<frames.Length;i++)
            {
                Expect(frames[i].Width>0 && frames[i].Height>0 && new Rectangle(Point.Empty,atlas.Size).Contains(frames[i]),"Invalid runner frame "+i);
                Call(art,"DrawRunner",g,new RectangleF(i*80+18,36,44,44),i,i==7,null,new PointF[3]);
                Expect(g.InterpolationMode==System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor,"Sprite changed render state");
                g.DrawString(labels[i],font,Brushes.White,i*80+8,4);
            }
            sheet.Save(Path.Combine(output,"runner-animation-preview.png"));
        }
        Type audio=GameType("GameAudio");
        SetStatic(audio,"SuppressPlayback",false);
        try
        {
            Call(audio,"Prepare",new object[]{(int?)30});
            var clips=(IDictionary)Get(audio,"Clips");
            Expect(clips.Count==7,"Sounds were not loaded before gameplay");
            object first=clips.Values.Cast<object>().First(); Call(audio,"Prepare",new object[]{(int?)30});
            Expect(clips.Values.Cast<object>().Contains(first),"Prepared sounds were rebuilt at unchanged volume");
        }
        finally {Call(audio,"Dispose");SetStatic(audio,"SuppressPlayback",true);}
        Console.WriteLine("PASS: transparent eight-frame runner atlas, render state, sound preloading without playback");
    }
    static void FlatPacingScene(Form1 game)
    {
        AppSettings.AutoRun=false; Call(game,"CreateLevel");
        foreach(string list in WorldLists) List(game,list).Clear();
        float ground=game.ClientSize.Height-40f;
        List(game,"_platforms").Add(new RectangleF(-100000,ground,200000,40));
        List(game,"_platforms").Add(new RectangleF(-1000,ground-75,100000,20));
        Set(game,"_lastPlatform",new RectangleF(1000000,ground-75,300,20));
        Set(game,"_nextEventAtMeters",float.MaxValue);
        Set(game,"spawnX",80f); Set(game,"spawnY",ground-75-44); Call(game,"ResetToSpawn");
        Set(game,"velX",300f); Press(game,Keys.D);
        Call(game,"ApplyCosmeticsFromSettings");
    }
    static void TestFramePacing()
    {
        using(var game=Seeded(92))
        {
            FlatPacingScene(game);
            float before=(float)Get(game,"_bgTime");
            Call(game,"AdvanceGameFrame",1f/360f);
            Near((float)Get(game,"_bgTime"),before,"Sub-step frame advanced variable-step physics");
            Call(game,"AdvanceGameFrame",1f/360f);
            Near((float)Get(game,"_bgTime"),before+1f/180f,"Two half frames lost a physics step");
            float previousRender=(float)Get(game,"RenderPlayerX"),actor=(float)Get(game,"playerX");
            Call(game,"AdvanceGameFrame",1f/720f);
            Expect((float)Get(game,"RenderPlayerX")>previousRender && (float)Get(game,"RenderPlayerX")<actor,"Render interpolation did not advance between physics steps");
            before=(float)Get(game,"_bgTime"); Call(game,"AdvanceGameFrame",0.08f);
            Expect((float)Get(game,"_bgTime")-before>=0.075f,"80ms hitch silently discarded game time");
            Call(game,"ResetToSpawn");
            Near((float)Get(game,"RenderPlayerX"),(float)Get(game,"playerX"),"Respawn interpolated across the world");
            Call(game,"AdvanceGameFrame",0.01f); Call(game,"PauseGameLoop");
            Near((float)Get(game,"RenderPlayerX"),(float)Get(game,"playerX"),"Pause retained a stale render sample");
            Expect(!(bool)Get(game,"_timerResolutionActive"),"Pause retained high-resolution timer request");
        }
        using(var regular=Seeded(93))
        using(var jitter=Seeded(93))
        {
            FlatPacingScene(regular); FlatPacingScene(jitter);
            for(int i=0;i<120;i++) Call(regular,"AdvanceGameFrame",1f/60f);
            float elapsed=0; int index=0;
            float[] schedule={0.005f,0.011f,0.036f,0.08f,0.008f};
            while(elapsed<2f)
            {
                float dt=Math.Min(schedule[index++%schedule.Length],2f-elapsed);
                Call(jitter,"AdvanceGameFrame",dt); elapsed+=dt;
            }
            Expect(Math.Abs((float)Get(regular,"playerX")-(float)Get(jitter,"playerX"))<=1.7f,"Frame timing changes travel speed");
            Expect(Math.Abs((float)Get(regular,"_bgTime")-(float)Get(jitter,"_bgTime"))<=1f/180f+0.0001f,"Jittery frames lose simulated time");
        }
        Console.WriteLine("PASS: fixed physics, interpolation, 80ms hitch recovery, pause/respawn reset and uneven frame timing");
    }
    static void TestDifficultySteps()
    {
        using(var game=Seeded(94))
        {
            Call(game,"CreateLevel"); float start=(float)Get(game,"runStartX");
            float previous=(float)Call(game,"PlatformDifficulty",start);
            foreach(int tier in Enumerable.Range(1,40))
            {
                float before=(float)Call(game,"PlatformDifficulty",start+(tier*300-0.1f)*50);
                float after=(float)Call(game,"PlatformDifficulty",start+tier*300*50);
                Near(before,previous,"Difficulty changed before its 300m boundary");
                Expect(after>before,"Difficulty stopped increasing at tier "+tier);
                previous=after;
            }
            Near((float)Call(game,"SpeedAtMeters",299.9f),300f,"First speed increase happened too early");
            Near((float)Call(game,"SpeedAtMeters",300f),318f,"Speed did not increase at 300m");
            Near((float)Call(game,"SpeedAtMeters",600f),336f,"Speed did not increase at 600m");
            int early=0,late=0;
            for(int i=0;i<4000;i++)
            {
                Set(game,"_chunksSinceHard",0);
                if(Call(game,"PickSectionKind",(float)Call(game,"PlatformDifficulty",start)).ToString()=="Hard") early++;
                if(Call(game,"PickSectionKind",(float)Call(game,"PlatformDifficulty",start+1800*50)).ToString()=="Hard") late++;
            }
            Expect(late>early+400,"Later stages do not contain more hard sections");
        }
        Console.WriteLine("PASS: difficulty rises at every 300m boundary, speed at 300/600m, later sections are harder");
    }
    static bool PlayBonusEntry(Form1 game,RectangleF basis,RectangleF entry,float wind,bool auto,bool doubleJump)
    {
        AppSettings.AutoRun=auto;
        foreach(float fraction in new[]{0f,0.2f,0.4f,0.6f,0.8f,1f})
        foreach(int delay in doubleJump ? new[]{42,54,62} : new[]{-1})
        {
            Call(game,"RestoreCheckpointSnapshot");
            Set(game,"spawnX",basis.Left+4+(basis.Width-44-12)*fraction); Set(game,"spawnY",basis.Top-44);
            Call(game,"ResetToSpawn"); Set(game,"_windVel",wind); Set(game,"invulnTimer",0f);
            Set(game,"deaths",0); Set(game,"_shieldActive",false);
            Set(game,"velX",(float)Call(game,"SpeedAtMeters",((float)Get(game,"playerX")-(float)Get(game,"runStartX"))/50));
            Press(game,Keys.D); Press(game,Keys.Space);
            for(int frame=0;frame<270;frame++)
            {
                if(frame==delay) {Release(game,Keys.Space);Press(game,Keys.Space);}
                Call(game,"UpdateGame",1f/180f);
                RectangleF actor=(RectangleF)Call(game,"PlayerRect");
                if((int)Get(game,"deaths")>0 || actor.Left>entry.Right) break;
                if((bool)Get(game,"onGround") && Math.Abs(actor.Bottom-entry.Top)<0.02f && actor.Right>entry.Left && actor.Left<entry.Right) return true;
            }
        }
        return false;
    }
    static void TestBonusLanes(string output)
    {
        int routes=0,entries=0;
        foreach(bool fast in new[]{false,true})
        {
            bool played=false;
            for(int seed=0;seed<12;seed++)
            using(var game=Seeded(seed))
            {
                AppSettings.AutoRun=false; Call(game,"CreateLevel");
                foreach(string list in WorldLists) List(game,list).Clear();
                List(game,"_runMissions").Clear();
                var basis=new RectangleF(1000,360,360,20);
                List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
                List(game,"_platforms").Add(basis);
                Set(game,"runStartX",fast?-250000f:0f); Set(game,"_nextTopRouteAtMeters",0f);
                Set(game,"_lastPlatform",basis); Set(game,"_lastPlatformTravelX",0f); Set(game,"_lastPlatformTravelY",0f); Set(game,"_lastPlatformIsDynamic",false);
                Call(game,"TrySpawnTopRouteAddOn",basis,460f,0.55f,EnumValue("SectionKind","Normal"));
                var upper=List(game,"_topPlatforms").Cast<RectangleF>().ToArray();
                if(upper.Length==0) continue;
                routes++; RectangleF entry=upper[0];
                Expect(upper.Length>=6,"Bonus route collapsed into a few low stepping stones");
                Expect(basis.Top-entry.Top>110f,"Bonus entry can be reached with an ordinary jump");
                Expect(upper.Skip(1).Min(p=>p.Top)<=172f,"Bonus rail stays too close to the ground");
                Expect(List(game,"_topBonuses").Count>=1,"Bonus route has no final reward");
                foreach(object reward in List(game,"_topBonuses")) Expect((int)Get(reward,"Coins")>=12 && (int)Get(reward,"ScoreBonus")>=600,"Bonus reward is too weak");
                float end=upper.Max(p=>p.Right);
                Call(game,"SpawnPlatformsUntil",end+300);
                foreach(Platform platform in MainRoute(game))
                    foreach(RectangleF bonus in upper)
                        if(platform.Rect.Right>bonus.Left && platform.Rect.Left<bonus.Right)
                            Expect(platform.Rect.Top-bonus.Top>=117.5f,"Main route gives accidental access to bonus rail");
                if(!played)
                {
                    Set(game,"_lastPlatform",new RectangleF(1000000,385,300,20)); Set(game,"_nextEventAtMeters",float.MaxValue);
                    Set(game,"_activeCheckpointId",1); Call(game,"CaptureCheckpointSnapshot");
                    Expect(!PlayBonusEntry(game,basis,entry,0f,false,false),"Single jump reaches the protected bonus entry");
                    foreach(float wind in new[]{-135f,0f,135f})
                    foreach(bool auto in new[]{false,true})
                    { Expect(PlayBonusEntry(game,basis,entry,wind,auto,true),"Double jump cannot reach bonus entry: fast="+fast+" wind="+wind+" auto="+auto); entries++; }
                    Call(game,"ApplyCosmeticsFromSettings"); Set(game,"cameraX",entry.Left-200f);
                    RenderPlaythrough(game,Path.Combine(output,"bonus-entry-"+fast+".png"));
                    Set(game,"cameraX",upper[upper.Length-1].Right-750f);
                    RenderPlaythrough(game,Path.Combine(output,"bonus-rail-"+fast+".png"));
                    played=true;
                }
            }
            Expect(played,"No bonus route generated for speed "+fast);
        }
        Expect(routes>=10,"Bonus generation coverage too small");
        AppSettings.AutoRun=false;
        Console.WriteLine("PASS: "+routes+" elevated bonus routes, separated main lane, final rewards; "+entries+" real double-jump entries, no single-jump entry");
        bool fullHd=false;
        for(int seed=0;seed<6 && !fullHd;seed++)
        using(var game=Seeded(seed))
        {
            game.ClientSize=new Size(1920,1080); Call(game,"CreateLevel");
            foreach(string list in WorldLists) List(game,list).Clear();
            var basis=new RectangleF(1000,940,360,20);
            List(game,"_platforms").Add(new RectangleF(-100000,1040,200000,40));
            List(game,"_platforms").Add(basis);
            Set(game,"runStartX",0f); Set(game,"_nextTopRouteAtMeters",0f);
            Set(game,"_lastPlatform",basis); Set(game,"_lastPlatformTravelX",0f); Set(game,"_lastPlatformTravelY",0f); Set(game,"_lastPlatformIsDynamic",false);
            Call(game,"TrySpawnTopRouteAddOn",basis,1040f,0.55f,EnumValue("SectionKind","Normal"));
            var platforms=List(game,"_topPlatforms").Cast<RectangleF>().ToArray();
            if(platforms.Length==0) continue;
            Expect(platforms.Length>=10,"Full-HD bonus route has too few steps to reach the upper playfield");
            RectangleF end=platforms.Last();
            Expect(end.Top<1080f*0.35f,"Fullscreen bonus rail is still near the floor");
            foreach(var pair in platforms.Zip(platforms.Skip(1),(a,b)=>new[]{a,b}))
                foreach(float wind in new[]{-135f,0f,135f})
                    Expect(CanLand(game,new Platform{Rect=pair[0]},new Platform{Rect=pair[1]},wind),"Fullscreen bonus ascent has an unreachable step");
            Call(game,"SpawnPlatformsUntil",end.Right+300f);
            Set(game,"playerX",end.Left+44f); Set(game,"playerY",end.Top-44f); Set(game,"onGround",true);
            Set(game,"cameraX",end.Left-240f); Call(game,"ApplyCosmeticsFromSettings");
            RenderPlaythrough(game,Path.Combine(output,"bonus-fullhd.png"));
            fullHd=true;
        }
        Expect(fullHd,"No full-HD bonus route generated");
        Console.WriteLine("PASS: fullscreen bonus ascent reaches the upper third with reachable steps in three winds");
    }
    static void BenchmarkRendering(string output)
    {
        var rows=new List<string>{"width,height,scene,frames,mean_ms,p95_ms,max_ms"};
        var cacheRows=new List<string>{"width,height,prepare_ms,cached_pixel_bytes"};
        foreach(Size size in new[]{new Size(900,500),new Size(1920,1080)})
        using(var game=Seeded(95))
        using(var bitmap=new Bitmap(size.Width,size.Height))
        using(Graphics g=Graphics.FromImage(bitmap))
        {
            game.ClientSize=size; FlatPacingScene(game);
            var prepare=Stopwatch.StartNew(); Call(game,"PrepareBackgroundForRun"); prepare.Stop();
            long bytes=0;
            foreach(object layer in (Array)Get(game,"_environmentLayers"))
                foreach(string field in new[]{"Base","Panorama"})
                {
                    var image=Get(layer,field) as Bitmap; if(image!=null) bytes+=(long)image.Width*image.Height*4;
                }
            cacheRows.Add(size.Width+","+size.Height+","+prepare.Elapsed.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)+","+bytes);
            foreach(string scene in new[]{"city","factory","ruins","transition-factory","transition-ruins"})
            {
            int theme=scene.Contains("factory")?1:scene.Contains("ruins")?2:0;
            Set(game,"_bgTheme",theme); Set(game,"farthestX",(float)Get(game,"runStartX")+(theme*300f+(scene.StartsWith("transition")?6f:20f))*50f);
            var times=new List<double>();
            for(int i=0;i<200;i++)
            {
                Call(game,"AdvanceGameFrame",1f/120f);
                var watch=Stopwatch.StartNew();
                Call(game,"Form1_Paint",game,new PaintEventArgs(g,new Rectangle(Point.Empty,size)));
                watch.Stop(); if(i>=20) times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort(); double p95=times[(int)(times.Count*0.95)];
            rows.Add(size.Width+","+size.Height+","+scene+","+times.Count+","+times.Average().ToString(CultureInfo.InvariantCulture)+","+p95.ToString(CultureInfo.InvariantCulture)+","+times.Last().ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("RENDER: "+size+" "+scene+" mean="+times.Average().ToString("0.00")+"ms p95="+p95.ToString("0.00")+"ms (offscreen, no display FPS claim)");
            }
        }
        File.WriteAllLines(Path.Combine(output,"render-times.csv"),rows);
        File.WriteAllLines(Path.Combine(output,"environment-cache.csv"),cacheRows);
    }
}
