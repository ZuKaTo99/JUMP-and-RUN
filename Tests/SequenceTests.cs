using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void CheckGeneratedCheckpointRoutes(string output)
    {
        foreach(var fixture in new[]{new{Seed=6,Auto=false,Meters=350f},new{Seed=17,Auto=false,Meters=1780f},new{Seed=17,Auto=true,Meters=1780f}})
        using(var game=Seeded(fixture.Seed))
        {
            AppSettings.UsePlayer("Checkpoint-"+fixture.Seed+"-"+fixture.Auto);AppSettings.AutoRun=fixture.Auto;Call(game,"CreateLevel");
            float cut=float.MaxValue,top=0;int priorDeaths=0,attempt=0;
            for(int frame=0;frame<80000 && attempt<8;frame++)
            {
                PlaythroughFrame(game,ref cut,ref top,attempt%7);
                int deaths=(int)Get(game,"deaths");if(deaths>priorDeaths){attempt++;cut=float.MaxValue;}priorDeaths=deaths;
            }
            Expect((float)Call(game,"CurrentRunMeters")>=fixture.Meters,"Checkpoint diagnostic did not reproduce its generated area");
            float spawn=(float)Get(game,"spawnX");
            var checkpoint=List(game,"_checkpoints").Cast<object>().Select(c=>(RectangleF)Get(c,"Rect")).Where(r=>r.Left>spawn+100).OrderBy(r=>r.Left).First();
            float goal=checkpoint.Right+20f;string tag=fixture.Seed+"-"+fixture.Auto;
            var rows=new List<string>{"approach,policy,success,frames,farthest_x"};bool found=false;
            foreach(int approach in new[]{0,2})
            {
                foreach(var policy in TraversalPolicies())
                {
                    Call(game,"RestoreCheckpointSnapshot");Call(game,"ResetToSpawn");cut=float.MaxValue;top=0;
                    int before=(int)Get(game,"deaths"),jumpFrame=-1;float lastDanger=float.NaN,farthest=spawn;bool dashed=false,doubled=false,success=false;
                    var trace=new List<string>{"frame,x,y,ground,action"};int frame=0;
                    for(;frame<5000;frame++)
                    {
                        float x=(float)Get(game,"playerX");farthest=Math.Max(farthest,x);
                        var stomper=List(game,"_stompers").Cast<object>().OrderBy(s=>((RectangleF)Get(s,"DownRect")).Left)
                            .FirstOrDefault(s=>((RectangleF)Get(s,"DownRect")).Right>x+6 && ((RectangleF)Get(s,"DownRect")).Left<x+280);
                        string action="";
                        if(stomper==null)action=PlaythroughFrame(game,ref cut,ref top,approach);
                        else
                        {
                            float danger=((RectangleF)Get(stomper,"DownRect")).Left;
                            if(danger!=lastDanger){lastDanger=danger;jumpFrame=-1;dashed=doubled=false;}
                            Press(game,Keys.D);
                            if(jumpFrame<0 && policy.JumpLead>=0 && x>=danger-policy.JumpLead)
                            {Release(game,Keys.Space);Press(game,Keys.Space);jumpFrame=frame;action="jump";}
                            if(jumpFrame>=0 && frame-jumpFrame==policy.Hold)Release(game,Keys.Space);
                            if(!doubled && jumpFrame>=0 && policy.DoubleAfter>=0 && frame-jumpFrame>=policy.DoubleAfter)
                            {Release(game,Keys.Space);Press(game,Keys.Space);doubled=true;action="double";}
                            if(!dashed && policy.DashLead>=0 && x>=danger-policy.DashLead)
                            {Press(game,Keys.LShiftKey);Release(game,Keys.LShiftKey);dashed=true;action="dash";}
                            Call(game,"UpdateGame",1f/180f);
                        }
                        if(frame%6==0 || action.Length>0)trace.Add(frame+","+Milliseconds((float)Get(game,"playerX"))+","+Milliseconds((float)Get(game,"playerY"))+","+Get(game,"onGround")+","+action.Replace(',',';'));
                        if((int)Get(game,"deaths")>before)break;
                        if((float)Get(game,"playerX")>=goal && (bool)Get(game,"onGround")){success=true;break;}
                    }
                    rows.Add(approach+","+policy+","+success+","+frame+","+Milliseconds(farthest));
                    if(success)
                    {
                        found=true;File.WriteAllLines(Path.Combine(output,"checkpoint-"+tag+"-passed.csv"),trace);
                        RenderPlaythrough(game,Path.Combine(output,"checkpoint-"+tag+"-passed.png"));
                        Console.WriteLine("CHECKPOINT: seed="+fixture.Seed+" hardcore="+fixture.Auto+" passed generated section with "+policy);break;
                    }
                }
                if(found)break;
            }
            File.WriteAllLines(Path.Combine(output,"checkpoint-"+tag+"-policies.csv"),rows);
            Expect(found,"No input-only checkpoint replay passed generated section: "+tag);
        }
        AppSettings.AutoRun=false;
    }

    static IEnumerable<TraversalPolicy> SequencePolicies()
    {
        foreach(int lead in new[]{220,200,240,180,260})
        foreach(int hold in new[]{12,9,16,24,36,200})
        foreach(int dash in new[]{30,20,40,-10,-25})
            yield return new TraversalPolicy{JumpLead=lead,Hold=hold,DashLead=dash};
        foreach(var policy in TraversalPolicies().Concat(ApproachPolicies())) yield return policy;
        for(int lead=140;lead<=280;lead+=5)
            foreach(int hold in new[]{3,6,9,12,16,20,28})
                yield return new TraversalPolicy{JumpLead=lead,Hold=hold};
    }
    static void DiagnoseCheckpointSequence(string output)
    {
        foreach(bool auto in new[]{false,true})
        using(var game=Seeded(3))
        {
            AppSettings.UsePlayer("Sequence-3-"+auto); AppSettings.AutoRun=auto;
            Call(game,"CreateLevel");
            float cut=float.MaxValue,top=0,lastMeters=0; int previousDeaths=0,attempt=0;
            for(int frame=0;frame<50000 && (float)Call(game,"CurrentRunMeters")<710f;frame++)
            {
                PlaythroughFrame(game,ref cut,ref top,attempt%5);
                int deaths=(int)Get(game,"deaths");
                float meters=(float)Call(game,"CurrentRunMeters");
                if(deaths>previousDeaths || meters<lastMeters-5){attempt++;cut=float.MaxValue;}
                lastMeters=meters;
                previousDeaths=deaths;
            }
            Expect((float)Call(game,"CurrentRunMeters")>=710f,"Sequence replay did not reach the checkpoint area");
            object stomper=List(game,"_stompers").Cast<object>().OrderBy(s=>((RectangleF)Get(s,"DownRect")).Left)
                .First(s=>((RectangleF)Get(s,"DownRect")).Left>(float)Get(game,"playerX"));
            RectangleF danger=(RectangleF)Get(stomper,"DownRect");
            File.WriteAllText(Path.Combine(output,"sequence-3-"+auto+"-fixture.txt"),"spawn="+Get(game,"spawnX")+" danger="+danger+Environment.NewLine+Geometry(game));
            var destination=LiveSurfaces(game).First(p=>!p.Upper && p.Rect.Left>danger.Right);
            var rows=new List<string>{"approach_variant,opening_dash,pillar_cut_frames,policy,success,frames,last_x,last_y,farthest_x"};
            bool found=false;
            float bestX=0;List<string> bestTrace=null;
            foreach(int approach in new[]{3,1,2,0})
            {
            foreach(bool openingDash in new[]{false,true})
            {
            foreach(int pillarCut in new[]{36,30,45,24,18,12,8,200})
            {
            foreach(var policy in SequencePolicies())
            {
                Call(game,"RestoreCheckpointSnapshot"); Call(game,"ResetToSpawn");
                int deaths=(int)Get(game,"deaths"),jumpFrame=-1; bool doubled=false,dashed=false,success=false;
                cut=float.MaxValue; top=0;
                if(openingDash){Press(game,Keys.D);Press(game,Keys.LShiftKey);Release(game,Keys.LShiftKey);}
                var trace=new List<string>{"frame,x,y,ground,action"};
                int frame=0,pillarJump=-1;
                float farthest=0;
                for(;frame<1800;frame++)
                {
                    float x=(float)Get(game,"playerX");farthest=Math.Max(farthest,x); string action="";
                    if(x<danger.Left-320f || x>danger.Right+8f)
                    {
                        action=PlaythroughFrame(game,ref cut,ref top,approach);
                        if(x>danger.Left-600f && x<danger.Left-320f && action.StartsWith("hazard") && pillarJump<0) pillarJump=frame;
                        if(pillarJump>=0 && frame-pillarJump==pillarCut) Release(game,Keys.Space);
                    }
                    else
                    {
                        Press(game,Keys.D);
                        if(jumpFrame<0 && policy.JumpLead>=0 && x>=danger.Left-policy.JumpLead)
                        {Release(game,Keys.Space);Press(game,Keys.Space);jumpFrame=frame;action="jump";}
                        if(jumpFrame>=0 && frame-jumpFrame==policy.Hold) Release(game,Keys.Space);
                        if(!doubled && jumpFrame>=0 && policy.DoubleAfter>=0 && frame-jumpFrame>=policy.DoubleAfter)
                        {Release(game,Keys.Space);Press(game,Keys.Space);doubled=true;action="double";}
                        if(!dashed && policy.DashLead!=-1 && x>=danger.Left-policy.DashLead)
                        {Press(game,Keys.LShiftKey);Release(game,Keys.LShiftKey);dashed=true;action="dash";}
                        Call(game,"UpdateGame",1f/180f);
                    }
                    trace.Add(frame+","+Milliseconds((float)Get(game,"playerX"))+","+Milliseconds((float)Get(game,"playerY"))+","+Get(game,"onGround")+","+action.Replace(',',';'));
                    if((int)Get(game,"deaths")>deaths)break;
                    if((float)Get(game,"playerX")>=destination.Rect.Left+60f && (bool)Get(game,"onGround")){success=true;break;}
                }
                if(farthest>bestX){bestX=farthest;bestTrace=trace;}
                rows.Add(approach+","+openingDash+","+pillarCut+","+policy+","+success+","+frame+","+Milliseconds((float)Get(game,"playerX"))+","+Milliseconds((float)Get(game,"playerY"))+","+Milliseconds(farthest));
                if(success)
                {
                    File.WriteAllLines(Path.Combine(output,"sequence-3-"+auto+"-trace.csv"),trace);
                    RenderPlaythrough(game,Path.Combine(output,"sequence-3-"+auto+"-passed.png"));
                    Console.WriteLine("SEQUENCE: hardcore="+auto+" approach="+approach+" opening dash="+openingDash+" pillar cut="+pillarCut+" passed "+policy);
                    found=true;
                    break;
                }
            }
            if(found)break;
            }
            if(found)break;
            }
            if(found)break;
            }
            if(!found && bestTrace!=null) File.WriteAllLines(Path.Combine(output,"sequence-3-"+auto+"-best-failed-trace.csv"),bestTrace);
            File.WriteAllLines(Path.Combine(output,"sequence-3-"+auto+"-policies.csv"),rows);
            Console.WriteLine("RECORDED: seed 3 checkpoint sequence, hardcore="+auto);
        }
        AppSettings.AutoRun=false;
    }
}
