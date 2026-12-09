using System;
using System.Drawing;
using System.IO;
using System.Linq;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void MakeEventPhaseScene(Form1 game,string kind)
    {
        Call(game,"CreateLevel");foreach(string list in WorldLists)List(game,list).Clear();
        List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
        List(game,"_platforms").Add(new RectangleF(-1000,350,400000,20));
        Set(game,"_lastPlatform",new RectangleF(1000000,350,300,20));
        Set(game,"_nextEventAtMeters",float.MaxValue);Set(game,"spawnX",80f);Set(game,"spawnY",306f);Call(game,"ResetToSpawn");
        foreach(float x in new[]{1000f,1900f})
        {
            if(kind=="LaserPhase")
            {object laser=Entity(game,"_lasers","LaserBeam",new RectangleF(x,320,44,10));Set(laser,"OnTime",1f);Set(laser,"OffTime",0.6f);}
            else if(kind=="StomperPhase")
            {
                object s=Entity(game,"_stompers","Stomper",new RectangleF(x,100,44,44));
                Set(s,"UpRect",new RectangleF(x,100,44,44));Set(s,"DownRect",new RectangleF(x,306,44,44));
                Set(s,"UpWait",0.8f);Set(s,"DropTime",0.25f);Set(s,"DownWait",0.4f);Set(s,"RiseTime",0.3f);
            }
        }
        Call(game,"PrepareRunEvent",EnumValue("RunEventKind",kind));
    }

    static void TestEventPhases(string output)
    {
        AppSettings.AutoRun=false;
        foreach(string kind in new[]{"LaserPhase","StomperPhase","Wind"})
        using(var game=Seeded(1001))
        {
            MakeEventPhaseScene(game,kind);Call(game,"ApplyCosmeticsFromSettings");
            if(kind!="Wind")
            {
                for(int frame=0;frame<1800;frame++)Call(game,"UpdateRunEvent",1f/60f);
                Expect(!(bool)Get(game,"EventIsVisible"),"Distant "+kind+" was announced while the player was still waiting");
                Expect((int)Get(game,"_eventsSurvivedThisRun")==0,"Preparing an event granted its reward");
                Set(game,"playerX",900f);
            }
            Call(game,"UpdateRunEvent",1f/180f);
            Expect((bool)Get(game,"EventIsVisible"),kind+" did not start at its actual approach");
            if(kind=="Wind")Expect(Math.Abs((float)Get(game,"_windVel"))>100f,"Wind banner appeared without actual wind");
            for(int frame=0;frame<1800;frame++)
                Expect(Call(game,"UpdateRunEvent",1f/60f).ToString()=="None","Event ended by wall time before its section was passed");
            int before=(int)Get(game,"_eventsSurvivedThisRun");
            var section=Get(game,"_eventSection");
            float end=kind=="Wind"?(float)Get(section,"GenerationEndX"):(float)Get(section,"LastHazardRight")+44;
            Set(game,"playerX",end-1);Call(game,"UpdateRunEvent",0f);
            Expect((bool)Get(game,"EventIsVisible"),"Event finished before clearing its last hazard");
            Set(game,"cameraX",end-240);RenderPlaythrough(game,Path.Combine(output,"event-"+kind+"-active.png"));
            Set(game,"playerX",end+1);Set(game,"invulnTimer",0f);
            Call(game,"UpdateGame",1f/180f);Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"_eventsSurvivedThisRun")==before+1,"Event reward missing or duplicated at actual exit");
            Expect(Get(game,"_activeEvent").ToString()=="None" && (float)Get(game,"_windVel")==0,"Event effects survived section exit");
            Expect((float)Get(game,"_eventCompleteTimer")>0 && List(game,"_achievementPopupQueue").Cast<object>().All(p=>Get(p,"Kind").ToString()!="EventComplete"),"Completion did not use the event banner");
            RenderPlaythrough(game,Path.Combine(output,"event-"+kind+"-complete.png"));
        }

        foreach(bool started in new[]{false,true})
        using(var game=Seeded(1002))
        {
            MakeEventPhaseScene(game,"LaserPhase");
            if(started){Set(game,"playerX",900f);Call(game,"UpdateRunEvent",0f);}
            Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            object original=Get(game,"_eventSection");
            Set(game,"deaths",1);Call(game,"RestoreCheckpointSnapshot");
            Expect(Get(game,"_eventSection")!=original,"Checkpoint reused a mutable event section");
            Expect((bool)Get(Get(game,"_eventSection"),"Started")==started,"Checkpoint lost the event's preparation/active stage");
            if(!started){Set(game,"playerX",900f);Call(game,"UpdateRunEvent",0f);}
            Set(game,"playerX",2100f);Set(game,"playerY",306f);Set(game,"onGround",true);
            Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"_eventsSurvivedThisRun")== (started?0:1),"Death within a phase granted a survival reward, or a fresh attempt was rejected");
        }

        using(var game=Seeded(1004))
        {
            MakeEventPhaseScene(game,"LaserPhase");
            Set(game,"_lastPlatform",new RectangleF(2200,350,300,20));
            Set(game,"playerX",900f);Call(game,"UpdateRunEvent",0f);
            Set(game,"playerX",2100f);
            Expect(Call(game,"UpdateRunEvent",0f).ToString()=="None","Event ended while future platforms were still being prepared");
            object later=Entity(game,"_lasers","LaserBeam",new RectangleF(4300,320,44,10));Set(later,"OnTime",1f);Set(later,"OffTime",0.6f);
            Call(game,"RegisterEventHazard",Get(later,"Rect"),EnumValue("RunEventKind","LaserPhase"));
            Set(game,"_lastPlatform",new RectangleF(1000000,350,300,20));
            Expect(Call(game,"UpdateRunEvent",0f).ToString()=="None","Event ignored the last newly prepared hazard");
            Set(game,"playerX",4400f);Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"_eventsSurvivedThisRun")==1,"Sealed event did not finish after its actual final hazard");
        }
        using(var game=Seeded(1005))
        {
            MakeEventPhaseScene(game,"LaserPhase");List(game,"_lasers").Clear();
            Call(game,"PrepareRunEvent",EnumValue("RunEventKind","LaserPhase"));Call(game,"UpdateRunEvent",0f);
            Expect(!(bool)Get(game,"EventBannerVisible") && Get(game,"_activeEvent").ToString()=="None","Empty event section was announced");
            Expect((int)Get(game,"_eventsSurvivedThisRun")==0,"Empty event granted a survival reward");
        }

        using(var game=Seeded(1003))
        {
            MakeEventPhaseScene(game,"Wind");Call(game,"UpdateRunEvent",0f);
            Set(game,"_activeCheckpointId",1);Call(game,"CaptureCheckpointSnapshot");
            float original=(float)Get(Get(game,"_eventSection"),"GenerationEndX");
            Set(game,"cameraX",230000f);Call(game,"RebaseIfNeeded");
            Near((float)Get(Get(game,"_eventSection"),"GenerationEndX"),original-110000f,"Live event did not move with world rebasing");
            Near((float)Get(Get(Get(game,"_checkpointSnapshot"),"Event"),"GenerationEndX"),original-110000f,"Checkpoint event did not move with world rebasing");
            Call(game,"CreateLevel");Expect(Get(game,"_eventSection")==null && !(bool)Get(game,"EventBannerVisible"),"New run retained an old event");
        }
        Console.WriteLine("PASS: event preparation/entry/exit, no time-only completion, real wind, single reward, checkpoint/death eligibility and rebasing");
    }
}
