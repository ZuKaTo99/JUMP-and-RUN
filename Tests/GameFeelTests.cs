using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestGameFeel(string output)
    {
        var counts=new Dictionary<string,int>[8];
        var report=new List<string>{"biome,encounter,count"};
        for(int biome=0;biome<8;biome++)
        using(var game=Seeded(941))
        {
            Call(game,"CreateLevel");Set(game,"_activeEvent",EnumValue("RunEventKind","None"));Set(game,"_eventSection",null);
            counts[biome]=new Dictionary<string,int>();
            for(int i=0;i<60;i++)
            {
                float meters=biome*300+140;Set(game,"_lastPlatform",new RectangleF((float)Get(game,"runStartX")+meters*50,340,240,20));
                int length=(int)Call(game,"BeginEncounter",meters);string kind=Get(game,"_encounterKind").ToString();
                if(i==0 && biome>0)Expect(kind=="Recovery" && length==2,"Environment change has no short safe transition");
                counts[biome][kind]=counts[biome].ContainsKey(kind)?counts[biome][kind]+1:1;
            }
            foreach(var pair in counts[biome])report.Add(biome+","+pair.Key+","+pair.Value);
            Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");int stage=(int)Get(game,"_directorStage");
            Set(game,"_directorStage",99);Call(game,"RestoreCheckpointSnapshot");Expect((int)Get(game,"_directorStage")==stage,"Respawn loses environment director position");
        }
        Func<int,string,int> count=(biome,kind)=>counts[biome].ContainsKey(kind)?counts[biome][kind]:0;
        Expect(count(1,"TimingGates")>count(0,"TimingGates"),"Factory does not emphasize timing gates");
        Expect(count(2,"CrumbleBridge")>count(0,"CrumbleBridge"),"Ruins do not emphasize fragile crossings");
        Expect(count(3,"MixedCrossing")+count(3,"MovingCrossing")>count(0,"MixedCrossing")+count(0,"MovingCrossing"),"Mine does not emphasize moving crossings");
        Expect(count(4,"PrecisionSteps")>count(0,"PrecisionSteps"),"Cooling station lacks precision passages");
        File.WriteAllLines(Path.Combine(output,"biome-encounters.csv"),report);
        TestLandingCoins();TestTruncatedBonus();TestLandingPose(output);
        Console.WriteLine("PASS: eight environment encounter profiles, safe transitions, checkpoint director state, actual landing-coin collection, no truncated-route jackpot and landing animation");
    }
    static void TestLandingCoins()
    {
        foreach(bool automatic in new[]{false,true})
        using(var game=Seeded(942))
        {
            AppSettings.AutoRun=automatic;Call(game,"CreateLevel");foreach(string list in WorldLists)List(game,list).Clear();List(game,"_runMissions").Clear();
            var from=new RectangleF(1000,350,240,20);var to=new RectangleF(1380,350,260,20);
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));List(game,"_platforms").Add(from);List(game,"_platforms").Add(to);
            Set(game,"_lastPlatform",new RectangleF(1000000,350,240,20));Set(game,"_nextEventAtMeters",float.MaxValue);
            Set(game,"playerX",from.Right-44-12);Set(game,"playerY",from.Top-44);Set(game,"velX",300f);Set(game,"velY",0f);Set(game,"onGround",true);
            Call(game,"SpawnLandingCoins",from,to,3);Expect(List(game,"_coins").Count==3,"Landing coin row is absent");
            Press(game,Keys.D);Press(game,Keys.Space);
            for(int i=0;i<300 && (int)Get(game,"coinsCollected")<3;i++)Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"coinsCollected")==3 && (int)Get(game,"deaths")==0,"Landing coins do not follow a real held jump and landing");
        }
        AppSettings.AutoRun=false;
    }
    static void TestTruncatedBonus()
    {
        int truncated=0;
        for(int seed=0;seed<12;seed++)
        using(var game=Seeded(seed))
        {
            Call(game,"CreateLevel");foreach(string list in WorldLists)List(game,list).Clear();
            var basis=new RectangleF(10000,340,500,20);
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));List(game,"_platforms").Add(basis);
            List(game,"_platforms").Add(new RectangleF(basis.Right+900,70,10000,180));
            Set(game,"_lastPlatform",basis);Set(game,"_nextTopRouteAtMeters",0f);
            Call(game,"TrySpawnTopRouteAddOn",basis,460f,0.5f,EnumValue("SectionKind","Normal"));
            if(List(game,"_topPlatforms").Count>1 && List(game,"_topPlatforms").Count<5)
            {truncated++;Expect(List(game,"_topBonuses").Count==0,"Blocked short bonus path grants a full final reward");}
        }
        Expect(truncated>0,"Blocked bonus fixture did not reach a partial route");
    }
    static void TestLandingPose(string output)
    {
        using(var game=Seeded(943))
        {
            FlatPacingScene(game);Release(game,Keys.D);Set(game,"velX",0f);Set(game,"onGround",false);Set(game,"playerY",339f);Set(game,"velY",600f);Set(game,"invulnTimer",0f);
            Call(game,"UpdateGame",1f/180f);
            Expect((bool)Get(game,"onGround") && (float)Get(game,"_landingPoseTimer")>0f,"Actual hard landing has no landing pose");
            float timer=(float)Get(game,"_landingPoseTimer");Call(game,"UpdateGame",1f/180f);Expect((float)Get(game,"_landingPoseTimer")<timer,"Landing pose restarts while standing");
            string geometry=Geometry(game);
            using(var sheet=new Bitmap(760,230))using(var graphics=Graphics.FromImage(sheet))using(var font=new Font("Segoe UI",12))
            {
                graphics.Clear(Color.FromArgb(8,12,22));
                string[] labels={"Stand","Absprung","Landung","Dash"};
                for(int i=0;i<4;i++)
                {
                    Set(game,"cameraX",0f);Set(game,"playerX",70f+i*190);Set(game,"playerY",110f);Set(game,"onGround",i!=1);Set(game,"velY",i==1?-600f:0f);
                    Set(game,"_takeoffPoseTimer",i==1?0.10f:0f);Set(game,"_landingPoseTimer",i==2?0.16f:0f);Set(game,"_landingPoseStrength",1f);Set(game,"_dashTimer",i==3?0.1f:0f);
                    graphics.DrawString(labels[i],font,Brushes.Cyan,16+i*190,24);graphics.DrawLine(Pens.DimGray,16+i*190,155,174+i*190,155);
                    Call(game,"DrawPlayerWithCosmetics",graphics);
                }
                Expect(Geometry(game)==geometry && graphics.Transform.IsIdentity,"Pose rendering changes game geometry or graphics transform");sheet.Save(Path.Combine(output,"runner-poses.png"));
            }
            Call(game,"ResetToSpawn");Expect((float)Get(game,"_landingPoseTimer")==0 && (float)Get(game,"_takeoffPoseTimer")==0,"Respawn retains old landing pose");
        }
        foreach(string name in new[]{"Jump","Dash","Coin","Landing","Success"})
        {
            var sound=Enum.Parse(GameType("GameSound"),name);byte[] wave=(byte[])Call(GameType("GameAudio"),"CreateWave",sound,40);
            File.WriteAllBytes(Path.Combine(output,"sound-"+name.ToLowerInvariant()+".wav"),wave);
        }
    }
}
