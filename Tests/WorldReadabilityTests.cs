using System;
using System.Drawing;
using System.IO;
using System.Linq;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestLandingRunway()
    {
        foreach(float previousTop in new[]{335f,385f})
        foreach(float wind in new[]{-135f,0f,135f})
        foreach(bool auto in new[]{false,true})
        using(var game=Seeded(915))
        {
            AppSettings.AutoRun=auto;Call(game,"CreateLevel");
            foreach(string list in WorldLists)List(game,list).Clear();
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
            var previous=new RectangleF(800,previousTop,300,20);
            var landing=new RectangleF(1210,385,300,20);
            List(game,"_platforms").Add(previous);List(game,"_platforms").Add(landing);
            Set(game,"runStartX",-34900f);Set(game,"_difficultyTier",2);
            float clearance=(float)Call(game,"MainRouteLandingClearance",landing);
            landing.Width=Math.Max(landing.Width,clearance+44+60+8);List(game,"_platforms")[2]=landing;
            Call(game,"SpawnStomper",landing,0.5f,EnumValue("SectionKind","Normal"));
            Expect(List(game,"_stompers").Count==1,"Runway fixture did not place its hazard");
            object stomper=List(game,"_stompers")[0];
            Set(stomper,"State",EnumValue("StomperState","DownWait"));Set(stomper,"DownWait",1000f);Set(stomper,"Rect",Get(stomper,"DownRect"));
            Set(game,"spawnX",1044f);Set(game,"spawnY",previous.Top-44);Set(game,"_activeCheckpointId",0);
            Set(game,"_lastPlatform",new RectangleF(1000000,385,300,20));Set(game,"_nextEventAtMeters",float.MaxValue);
            Call(game,"CaptureCheckpointSnapshot");Call(game,"ResetToSpawn");
            Set(game,"velX",336f);Set(game,"_windVel",wind);Set(game,"invulnTimer",0f);
            Set(game,"farthestX",1044f);Press(game,System.Windows.Forms.Keys.D);Press(game,System.Windows.Forms.Keys.Space);
            int groundedFrames=0;
            for(int frame=0;frame<400 && groundedFrames<36;frame++)
            {
                Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"deaths")==0,"Landing leaves no reaction time before the stomper: wind="+wind+" previousTop="+previousTop+" auto="+auto);
                if((bool)Get(game,"onGround") && (float)Get(game,"playerX")+44>landing.Left)
                {groundedFrames++;Release(game,System.Windows.Forms.Keys.Space);}
            }
            Expect(groundedFrames==36,"Runway sequence did not land and run for 200ms");
        }
        AppSettings.AutoRun=false;
        Console.WriteLine("PASS: 12 real landing approaches with 200ms reaction runway, two heights, three winds and both modes");
    }

    static void TestHazardShapes()
    {
        foreach(string kind in new[]{"Saw","Spikes","CeilingSpikes","DropSpike","Pillar"})
        using(var game=Seeded(913))
        {
            Call(game,"CreateLevel");
            foreach(string list in WorldLists) List(game,list).Clear();
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
            List(game,"_platforms").Add(new RectangleF(-1000,420,100000,20));
            Set(game,"_lastPlatform",new RectangleF(1000000,420,300,20));
            Set(game,"_nextEventAtMeters",float.MaxValue);
            var rect=new RectangleF(200,260,40,40);
            object hazard=Entity(game,"_hazards","Hazard",rect);
            Set(hazard,"Kind",EnumValue("HazardKind",kind));
            Set(hazard,"MinX",rect.X);Set(hazard,"MaxX",rect.X);Set(hazard,"Delay",1000f);
            Set(game,"_activeCheckpointId",0);Call(game,"CaptureCheckpointSnapshot");
            RectangleF empty=kind=="CeilingSpikes" || kind=="DropSpike" ? new RectangleF(171,297,32,32) : new RectangleF(171,231,32,32);
            bool cornerHit=(bool)Call(game,"HazardHits",empty,hazard);
            Expect(cornerHit==(kind=="Pillar"),kind+" collision does not follow its visible corner");
            Expect((bool)Call(game,"HazardHits",new RectangleF(216,276,8,8),hazard),kind+" center no longer hits");
            if(kind!="Pillar")
            {
                Set(game,"playerX",empty.X-6);Set(game,"playerY",empty.Y-6);
                Set(game,"onGround",false);Set(game,"velX",0f);Set(game,"velY",0f);Set(game,"invulnTimer",0f);
                int deaths=(int)Get(game,"deaths");Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"deaths")==deaths,"Real movement through the empty "+kind+" corner killed the player");
            }
            Set(game,"playerX",198f);Set(game,"playerY",258f);
            Set(game,"onGround",false);Set(game,"velX",0f);Set(game,"velY",0f);Set(game,"invulnTimer",0f);Set(game,"_shieldActive",false);
            int before=(int)Get(game,"deaths");Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"deaths")==before+1,"Real contact with "+kind+" stopped causing death");
        }
        Console.WriteLine("PASS: visible saw/triangle collision shapes, four real empty-corner passes and five real hazard deaths");
    }

    static void TestWorldReadability(string output)
    {
        Type art=GameType("WorldArt");Call(art,"Prepare");
        var strips=(Bitmap[,])Get(art,"Strips");long bytes=0;
        for(int style=0;style<5;style++)for(int variant=0;variant<2;variant++)
        {
            var strip=strips[style,variant];
            Expect(strip!=null && strip.Height==(variant==0?20:18),"Prepared platform height differs from collision geometry");
            bytes+=(long)strip.Width*strip.Height*4;
        }
        Expect(bytes<256000,"Platform sprite cache is unexpectedly large");
        using(var game=Seeded(914))
        {
            Call(game,"CreateLevel");Call(game,"ApplyCosmeticsFromSettings");
            foreach(string list in WorldLists)List(game,list).Clear();
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
            List(game,"_platforms").Add(new RectangleF(10,350,240,20));
            var ice=new RectangleF(290,350,240,20);List(game,"_platforms").Add(ice);List(game,"_icePlatforms").Add(ice);Call(game,"RebuildIcePlatformSet");
            List(game,"_topPlatforms").Add(new RectangleF(60,230,260,18));
            object falling=Entity(game,"_fallingPlatforms","FallingPlatform",new RectangleF(570,350,250,20));Set(falling,"Delay",0.28f);
            Entity(game,"_movingPlatforms","MovingPlatform",new RectangleF(470,230,250,20));
            Set(game,"playerX",110f);Set(game,"playerY",306f);Set(game,"cameraX",0f);Set(game,"invulnTimer",0f);
            object laser=Entity(game,"_lasers","LaserBeam",new RectangleF(190,318,64,10));Set(laser,"OffTime",0.5f);Set(laser,"OnTime",1f);
            foreach(string phase in new[]{"safe","warning","active"})
            {
                Set(laser,"IsOn",phase=="active");Set(laser,"Timer",phase=="warning"?0.4f:0f);
                Set(falling,"Triggered",phase!="safe");Set(falling,"Timer",phase=="active"?0.24f:phase=="warning"?0.12f:0f);
                string before=Geometry(game);
                RenderPlaythrough(game,Path.Combine(output,"world-"+phase+".png"));
                Expect(Geometry(game)==before,"World artwork changed gameplay geometry");
            }
            using(var bitmap=new Bitmap(900,500))using(var g=Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);var mode=g.InterpolationMode;
                object style=Enum.Parse(GameType("PlatformStyle"),"Metal");
                Call(art,"DrawPlatform",g,new RectangleF(-100000,100,200000,20),style);
                Expect(g.InterpolationMode==mode,"Platform drawing leaked graphics settings");
                Expect(bitmap.GetPixel(450,110).A>200,"Long clipped platform has an unpainted seam");
                Expect(bitmap.GetPixel(450,98).A==0 && bitmap.GetPixel(450,122).A==0,"Platform art extends beyond collision height");
            }
            game.ClientSize=new Size(1920,1080);
            foreach(int theme in Enumerable.Range(0,8))
            {
                Set(game,"_bgTheme",theme);Set(game,"_difficultyTier",theme);
                Set(game,"farthestX",(float)Get(game,"runStartX")+(theme*300+20)*50f);
                RenderPlaythrough(game,Path.Combine(output,"world-fullhd-"+theme+".png"));
                Expect(List(game,"_hudLines").Count==3,"Full-HD HUD obscures the route with extended statistics");
            }
        }
        Console.WriteLine("PASS: ten bounded platform sprites, exact collision height, clipped long surfaces, three laser/fragile phases and unchanged geometry");
    }
}
