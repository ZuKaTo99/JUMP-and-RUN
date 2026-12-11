using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestEncounterDesign(string output)
    {
        var kinds=new HashSet<string>();
        int[] pressure=new int[6], lengths=new int[6];
        for(int tier=0;tier<6;tier++)
        using(var game=Seeded(394))
        {
            Call(game,"CreateLevel"); Set(game,"_activeEvent",EnumValue("RunEventKind","None"));
            Set(game,"_eventSection",null); Set(game,"_sectionsSinceRecovery",0);
            int sinceRest=0;
            for(int section=0;section<40;section++)
            {
                // Use the real director at a fixed tier, with the same seed at each tier.
                Set(game,"_lastPlatform",new RectangleF((float)Get(game,"runStartX")+(tier*300+140)*50,340,240,20));
                int count=(int)Call(game,"BeginEncounter",tier*300f+140f);
                string kind=Get(game,"_encounterKind").ToString(); kinds.Add(kind);
                Expect(tier>=2 || kind!="PrecisionSteps","Precision sequence introduced before 600m");
                Expect(tier>=3 || kind!="MixedCrossing","Mixed sequence introduced before 900m");
                if(kind=="Recovery") {Expect(sinceRest<=4,"Too many encounters without recovery");sinceRest=0;Expect(count==2,"Recovery is not short");}
                else sinceRest++;
                for(int step=0;step<count;step++)
                {
                    Set(game,"_encounterStep",step);
                    bool last=step==count-1;
                    bool danger=(bool)Call(game,"EncounterPressureStep",last);
                    Expect(!last || !danger,"Encounter has no safe finish");
                    if(danger)pressure[tier]++;
                }
                lengths[tier]+=count;
            }
            Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            object saved=Get(game,"_checkpointSnapshot"); int serial=(int)Get(saved,"EncounterSerial");
            Call(game,"BeginEncounter",140f); Call(game,"RestoreCheckpointSnapshot");
            Expect((int)Get(game,"_encounterSerial")==serial,"Checkpoint changed encounter cadence");
            Expect(!(bool)Get(game,"_encounterActive"),"Checkpoint resumed generation halfway through an encounter");
        }
        Expect(kinds.Count==9,"Encounter deck does not cover all eight challenges and recovery");
        Expect(lengths[1]>lengths[0] && lengths[2]>lengths[1],"300m stages do not add a task step");
        Expect(pressure[1]>pressure[0] && pressure[2]>pressure[1],"300m stages do not add pressure steps: "+string.Join(",",pressure));
        TestCoinRoutes();
        TestPickupSprites(output);
        TestBonusChallengeRuns(output);
        TestRunMissionRewards();
        Console.WriteLine("PASS: eight encounter types with 600/900m unlocks, bounded recovery, safe finishes, 300/600m pressure and checkpoint continuation");
    }

    static void TestCoinRoutes()
    {
        foreach(bool doubleJump in new[]{false,true})
        foreach(bool auto in new[]{false,true})
        using(var game=Seeded(398))
        {
            AppSettings.AutoRun=auto;Call(game,"CreateLevel");
            foreach(string list in WorldLists)List(game,list).Clear();List(game,"_runMissions").Clear();
            var from=new RectangleF(1000,360,240,20);
            var to=new RectangleF(1340,doubleJump?232:330,240,20);
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
            List(game,"_platforms").Add(from);List(game,"_platforms").Add(to);
            Set(game,"runStartX",1000f);Set(game,"_lastPlatform",new RectangleF(1000000,360,240,20));Set(game,"_nextEventAtMeters",float.MaxValue);
            Call(game,"SpawnJumpCoinRoute",from,to,doubleJump,5);
            int count=List(game,"_coins").Count;Expect(count==5,"Purposeful jump coin route lost samples");
            var samples=(System.Collections.Generic.List<PointF>)Call(game,"CoinJumpTrajectory",from,to,doubleJump);
            float takeoff=Math.Max(from.Left+22,Math.Min(from.Right-18,to.Left+46-300*samples.Last().X));
            Set(game,"spawnX",takeoff-22);Set(game,"spawnY",from.Top-44);Call(game,"ResetToSpawn");
            Set(game,"velX",300f);Set(game,"coinsCollected",0);Set(game,"invulnTimer",0f);
            Press(game,Keys.D);Press(game,Keys.Space);
            bool landed=false;
            for(int frame=0;frame<270;frame++)
            {
                if(doubleJump && frame==50){Release(game,Keys.Space);Press(game,Keys.Space);}
                Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"deaths")==0,"Coin route led the player into death");
                if((bool)Get(game,"onGround") && Math.Abs((float)Get(game,"playerY")+44-to.Top)<0.02f){landed=true;break;}
            }
            Expect(landed,"Coin route jump cannot land");
            Expect((int)Get(game,"coinsCollected")==count,"Coin arc differs from actual held-jump physics");
            List(game,"_coins").Clear();
            object trap=Entity(game,"_hazards","Hazard",new RectangleF(1270,100,26,260));Set(trap,"Kind",EnumValue("HazardKind","Pillar"));
            Call(game,"SpawnJumpCoinRoute",from,to,doubleJump,5);
            Expect(List(game,"_coins").Count==0,"Coin route invites a jump through a hazard");
            Call(game,"SpawnStandingCoins",from,1);
            var standing=(RectangleF)Get(List(game,"_coins")[0],"Rect");
            Expect(!(bool)Call(game,"ObstacleSpaceClear",new RectangleF(standing.Right+6f,standing.Top,20,20)),"Later hazard leaves a coin clear but hits the collecting player's body");
        }
        AppSettings.AutoRun=false;
        Console.WriteLine("PASS: all coins collected through real single/double jumps in both modes; blocked arcs omitted");
    }

    static void TestPickupSprites(string output)
    {
        Type art=GameType("WorldArt");Call(art,"Prepare");
        var sprites=(Bitmap[,])Get(art,"PickupSprites");var frames=(Bitmap[])Get(art,"CoinFrames");
        using(var sheet=new Bitmap(512,180))
        using(var g=Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(23,29,44));
            for(int kind=0;kind<4;kind++)
            for(int size=0;size<4;size++)
            {
                Bitmap sprite=sprites[kind,size];Expect(sprite!=null && sprite.Width<=26,"Pickup cache missing or too large");
                Expect(sprite.GetPixel(0,0).A<20,"Pickup contains an opaque background");
                g.DrawImageUnscaled(sprite,18+kind*120+size*27,18);
                Expect(sprite.GetPixel(sprite.Width/2,sprite.Height-3).A>0 || kind==2,"Pickup cell crop is empty");
            }
            for(int i=0;i<frames.Length;i++){Expect(frames[i]!=null && frames[i].Width==18,"Missing bounded coin frame");g.DrawImageUnscaled(frames[i],18+i*28,70);}
            sheet.Save(Path.Combine(output,"pickup-sprites.png"));
        }
        object cached=sprites[0,0];Call(art,"Prepare");Expect(ReferenceEquals(cached,sprites[0,0]),"Pickup preparation rebuilds the cache during play");
        Console.WriteLine("PASS: transparent pickup cells, sixteen bounded sprites, eight prepared coin animation frames and cache reuse");
    }

    static void TestBonusChallengeRuns(string output)
    {
        foreach(int biome in new[]{0,3,7})
        foreach(Size size in new[]{new Size(900,500),new Size(1920,1080)})
        foreach(bool auto in new[]{false,true})
        using(var game=Seeded(0))
        {
            var upper=MakeBonusPerformanceScene(game,size,biome);Expect(upper.Length>0,"Bonus traversal has no route");
            AppSettings.AutoRun=auto;Set(game,"AutoRunner",auto);List(game,"_runMissions").Clear();
            Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            var rewardIds=new HashSet<int>(List(game,"_topBonuses").Cast<object>().Where(b=>((RectangleF)Get(b,"Rect")).Left<=upper.Last().Right).Select(b=>(int)Get(b,"Id")));
            Expect(rewardIds.Count>0,"Bonus traversal has no final reward");
            if(biome==3 || biome==7)Expect(List(game,"_hazards").Cast<object>().Any(h=>Get(h,"Kind").ToString()=="Saw" && upper.Any(p=>Math.Abs(p.Top-((RectangleF)Get(h,"Rect")).Bottom)<1f)),"Mine/hangar bonus route is missing its saw challenge");
            int hazards=List(game,"_hazards").Cast<object>().Count(h=>((RectangleF)Get(h,"Rect")).Bottom<=upper.Max(p=>p.Top));
            Expect(hazards>=2,"Bonus route has no meaningful obstacle sequence");
            var trace=new List<string>{"frame,x,y,vx,vy,ground,coins,rewards,deaths,action"};
            bool reached=false;
            for(int frame=0;frame<7000;frame++)
            {
                string action=BonusPerformanceInput(game);
                var actor=(RectangleF)Call(game,"PlayerRect");
                foreach(object h in List(game,"_hazards"))
                {
                    if(Get(h,"Kind").ToString()=="Saw" && (bool)Get(game,"onGround"))
                    {
                        var saw=(RectangleF)Get(h,"Rect");float lead=Math.Max(90f,Math.Abs((float)Get(game,"velX"))*0.24f+36f);
                        if(Math.Abs(saw.Bottom-actor.Bottom)<1f && (float)Get(h,"MaxX")+saw.Width>actor.Left && (float)Get(h,"MinX")<actor.Right+lead)
                        {Release(game,Keys.Space);Press(game,Keys.Space);action="saw-jump";}
                    }
                    if(Get(h,"Kind").ToString()!="DropSpike")continue;
                    var rect=(RectangleF)Get(h,"Rect");
                    if(rect.Right<actor.Left || rect.Left>actor.Right+70)continue;
                    if((bool)Get(game,"onGround") && rect.Bottom>=actor.Top-12)
                    {Release(game,Keys.Space);Press(game,Keys.Space);action="drop-jump";}
                }
                Call(game,"UpdateGame",1f/180f);
                if(frame%6==0 || action!="bonus-move")trace.Add(frame+","+Milliseconds((float)Get(game,"playerX"))+","+Milliseconds((float)Get(game,"playerY"))+","+Milliseconds((float)Get(game,"velX"))+","+Milliseconds((float)Get(game,"velY"))+","+Get(game,"onGround")+","+Get(game,"coinsCollected")+","+List(game,"_topBonuses").Count+","+Get(game,"deaths")+","+action);
                if((int)Get(game,"deaths")>0)break;
                bool rewardCollected=!List(game,"_topBonuses").Cast<object>().Any(b=>rewardIds.Contains((int)Get(b,"Id")));
                var finalActor=(RectangleF)Call(game,"PlayerRect");
                if(rewardCollected && (bool)Get(game,"onGround") && Math.Abs(finalActor.Bottom-upper.Last().Top)<1f && finalActor.Left>=upper.Last().Left)
                {reached=true;break;}
                if(finalActor.Left>upper.Last().Right+44f)break;
            }
            string tag=biome+"-"+size.Width+"-"+auto;
            File.WriteAllLines(Path.Combine(output,"bonus-traversal-"+tag+".csv"),trace);
            RenderPlaythrough(game,Path.Combine(output,"bonus-traversal-"+tag+".png"));
            Expect(reached && (int)Get(game,"deaths")==0,"Bonus challenge controller did not finish: "+tag);
            Expect(!List(game,"_topBonuses").Cast<object>().Any(b=>rewardIds.Contains((int)Get(b,"Id"))),"Bonus run passed the final reward without collecting it: "+tag);
        }
        AppSettings.AutoRun=false;
        Console.WriteLine("PASS: twelve continuous bonus ascents/challenge sequences including mine/hangar saws and actual final rewards at window/full-HD sizes in both modes");
    }

    static void TestRunMissionRewards()
    {
        foreach(string kind in new[]{"Coins100","Events2","NoDeath1000","Checkpoints3","PowerUps3","BonusFinish1"})
        using(var game=Seeded(398))
        {
            AppSettings.UsePlayer("Mission-"+kind);Call(game,"CreateLevel");List(game,"_runMissions").Clear();
            object value=EnumValue("RunMissionKind",kind);
            object mission=Activator.CreateInstance(typeof(Form1).GetNestedType("RunMissionState",Flags),true);
            int reward=(int)Call(game,"MissionRewardCoins",value);
            Set(mission,"Kind",value);Set(mission,"RewardCoins",reward);Set(mission,"RewardScore",(int)Call(game,"MissionRewardScore",value));
            List(game,"_runMissions").Add(mission);
            Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            int bank=AppSettings.TotalCoins;
            if(kind=="Coins100")Set(game,"_coinsPickedUpThisRun",100);
            if(kind=="Events2")Set(game,"_eventsSurvivedThisRun",2);
            if(kind=="Checkpoints3")
            {
                Set(game,"_dashCount",100);Call(game,"UpdateRunMissions",0f);
                Expect(!(bool)Get(mission,"Completed"),"Dash spamming still completes a mission");
                Set(game,"_checkpointStreak",3);
            }
            if(kind=="PowerUps3")Set(game,"_shieldPickups",3);
            if(kind=="BonusFinish1")
            {
                object bonus=Entity(game,"_topBonuses","TopBonusPickup",new RectangleF((float)Get(game,"playerX")+12,(float)Get(game,"playerY")+12,24,24));
                Set(bonus,"Id",999999);Set(bonus,"Coins",30);Set(bonus,"ScoreBonus",600);
                Call(game,"CaptureCheckpointSnapshot");Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"_bonusRoutesFinished")==1,"Real bonus pickup does not advance its mission");
                Expect(!List(game,"_topBonuses").Cast<object>().Any(b=>(int)Get(b,"Id")==999999),"Bonus was not collected");
            }
            Call(game,"UpdateRunMissions",1000f);
            Expect((bool)Get(mission,"Completed") && reward>=15,"Mission did not grant a meaningful completion reward: "+kind);
            int expected=reward+(kind=="BonusFinish1"?30:0);
            Expect(AppSettings.TotalCoins-bank==expected && (int)Get(game,"coinsCollected")==expected,"Mission reward differs from bank or run coins: "+kind);
            Call(game,"RestoreCheckpointSnapshot");Call(game,"ResetToSpawn");Call(game,"UpdateGame",1f/180f);Call(game,"UpdateRunMissions",1000f);
            Expect(AppSettings.TotalCoins-bank==expected,"Mission/bonus reward can be repeated after checkpoint respawn: "+kind);
        }
        using(var game=Seeded(399))
        {
            Call(game,"CreateLevel");List(game,"_runMissions").Clear();
            object mission=Activator.CreateInstance(typeof(Form1).GetNestedType("RunMissionState",Flags),true);
            Set(mission,"Kind",EnumValue("RunMissionKind","NoDeath1000"));List(game,"_runMissions").Add(mission);
            Set(game,"deaths",1);Call(game,"UpdateRunMissions",1001f);
            Expect((bool)Get(mission,"Failed") && !(bool)Get(mission,"Completed"),"Failed no-death mission grants a reward");
        }
        Console.WriteLine("PASS: six skill/collection missions, real bonus completion, meaningful single rewards, no dash spam and no respawn farming");
    }

    static void RecordEncounterBalance(string output)
    {
        var rows=new List<string>{"seed,tier,meters,length_m,platforms,dynamic_platforms,hazards,coins,encounter,generate_ms"};
        for(int seed=0;seed<16;seed++)
        using(var game=Seeded(seed))
        {
            Call(game,"CreateLevel");Set(game,"_nextEventAtMeters",float.MaxValue);
            for(int section=0;section<100;section++)
            {
                float start=((RectangleF)Get(game,"_lastPlatform")).Right;
                float meters=(start-(float)Get(game,"runStartX"))/50f;
                int tier=(int)Call(game,"DifficultyTierAtMeters",meters);Set(game,"_difficultyTier",tier);
                int platforms=List(game,"_platforms").Count, moving=List(game,"_movingPlatforms").Count, falling=List(game,"_fallingPlatforms").Count;
                int hazards=List(game,"_hazards").Count+List(game,"_lasers").Count+List(game,"_stompers").Count,coins=List(game,"_coins").Count;
                var watch=System.Diagnostics.Stopwatch.StartNew();Call(game,"SpawnNextSection",460f);watch.Stop();
                int dynamic=List(game,"_movingPlatforms").Count+List(game,"_fallingPlatforms").Count-moving-falling;
                float end=((RectangleF)Get(game,"_lastPlatform")).Right;
                var encounter=game.GetType().GetField("_encounterKind",Flags);
                rows.Add(seed+","+tier+","+Milliseconds(meters)+","+Milliseconds((end-start)/50)+","+(List(game,"_platforms").Count-platforms+dynamic)+","+dynamic+","+(List(game,"_hazards").Count+List(game,"_lasers").Count+List(game,"_stompers").Count-hazards)+","+(List(game,"_coins").Count-coins)+","+(encounter==null?"legacy":encounter.GetValue(game).ToString())+","+Milliseconds(watch.Elapsed.TotalMilliseconds));
                Set(game,"cameraX",end-240);Call(game,"CleanupWorldBehindCamera");
                if(meters>=1800f)break;
            }
        }
        File.WriteAllLines(Path.Combine(output,"encounter-balance.csv"),rows);
        Console.WriteLine("RECORDED: encounter composition, currency and pressure across 16 seeded routes and 300m tiers");
    }
}
