using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static partial class RegressionTests
{
    static void TestRunScoreRules()
    {
        using(var game=Seeded(609))
        {
            Call(game,"CreateLevel");
            foreach(int deaths in new[]{1,2,3,4,5,15,63,int.MaxValue})
                Expect((long)Call(game,"CalcDeathPenaltyThisDeath",deaths)==(deaths==1?100:deaths==2?200:deaths==3?400:800),"Death penalty does not match the capped progression");
            Set(game,"_activeCheckpointId",0); Call(game,"CaptureCheckpointSnapshot");
            int bank=JUMP_and_RUN.AppSettings.TotalCoins;
            Action die=()=>
            {
                int before=(int)Get(game,"deaths");
                Set(game,"invulnTimer",0f); Set(game,"_shieldActive",false);
                Set(game,"playerY",game.ClientSize.Height-40f-44f); Set(game,"onGround",false);
                Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"deaths")==before+1,"Score fixture did not die and respawn through gameplay");
                Near((float)Get(game,"playerX"),(float)Get(game,"spawnX"),"Score death did not return to checkpoint");
            };
            Set(game,"_bonusScore",50); Call(game,"RecomputeScoreNow"); die();
            Expect((int)Get(game,"score")==0 && (long)Get(game,"_deathPenaltyApplied")==50,"Death charged more points than available");
            Set(game,"_bonusScore",80); Call(game,"RecomputeScoreNow");
            Expect((int)Get(game,"score")==30,"New rewards pay an invisible debt after death"); die();
            Expect((int)Get(game,"score")==0 && (long)Get(game,"_deathPenaltyApplied")==80,"Second death applied an unavailable penalty");
            Set(game,"_bonusScore",1000); Call(game,"RecomputeScoreNow"); die();
            Expect((int)Get(game,"score")==520 && (long)Get(game,"_deathPenaltyApplied")==480,"Third death does not subtract 400 points");
            die(); Expect((int)Get(game,"score")==0 && (long)Get(game,"_deathPenaltyApplied")==1000,"Fourth death exceeds the available score");
            Set(game,"_bonusScore",2000); Call(game,"RecomputeScoreNow"); die();
            Expect((int)Get(game,"score")==200 && (long)Get(game,"_deathPenaltyApplied")==1800,"Penalty after fourth death is not capped at 800");
            die(); die();
            Expect((int)Get(game,"score")==0 && (long)Get(game,"_deathPenaltyApplied")==2000,"Deaths at zero create penalty debt");
            Set(game,"_bonusScore",2025); Call(game,"RecomputeScoreNow");
            Expect((int)Get(game,"score")==25,"Rewards after repeated deaths are not immediately available");
            Call(game,"CaptureRunSummary");
            Expect((long)Get(Get(game,"_lastSummary"),"DeathPenaltyTotal")==2000,"Summary reports nominal instead of applied penalties");
            Expect(JUMP_and_RUN.AppSettings.TotalCoins==bank,"Score penalty spent bank coins");
            Call(game,"CreateLevel");
            Expect((int)Get(game,"score")==0 && (long)Get(game,"_deathPenaltyApplied")==0 && (int)Get(game,"deaths")==0,"New run retained an old score penalty");
        }
        Console.WriteLine("PASS: capped death penalties, seven real checkpoint deaths, no negative scores or hidden debt, immediate rewards, bank unchanged and new-run reset");
    }

    static void TestStomperReadability(string output)
    {
        using(var game=Seeded(608))
        {
            MakeTraversalScene(game,"Stomper",1,false);
            Call(game,"ResetToSpawn"); Call(game,"ApplyCosmeticsFromSettings");
            object stomper=List(game,"_stompers")[0];
            foreach(string phase in new[]{"ready","warning","dropping","down","rising"})
            {
                Set(stomper,"State",EnumValue("StomperState",phase=="ready" || phase=="warning" ? "UpWait" : phase=="dropping" ? "Dropping" : phase=="down" ? "DownWait" : "Rising"));
                float timer=phase=="warning" ? (float)Get(stomper,"UpWait")-0.1f : phase=="dropping" ? (float)Get(stomper,"DropTime")*0.5f : phase=="rising" ? (float)Get(stomper,"RiseTime")*0.5f : 0f;
                Set(stomper,"Timer",timer); Call(game,"UpdateStompers",0f);
                string before=Geometry(game);
                using(var bitmap=new Bitmap(900,500))
                using(var g=Graphics.FromImage(bitmap))
                {
                    var state=g.CompositingMode;
                    Call(game,"DrawStomper",g,stomper);
                    Expect(g.CompositingMode==state,"Stomper indicator changed graphics state");
                }
                RenderPlaythrough(game,Path.Combine(output,"stomper-"+phase+".png"));
                Expect(Geometry(game)==before && (float)Get(stomper,"Timer")==timer,"Stomper rendering changed hazard phase or geometry");
            }
        }
        Console.WriteLine("PASS: five stomper indication phases render without changing hazard state or geometry");
    }

    static void BenchmarkStomperRendering(string output)
    {
        var rows=new List<string>{"width,height,scene,visible_stompers,offscreen_stompers,frames,paint_mean_ms,paint_p95_ms,paint_max_ms,present_mean_ms"};
        foreach(Size size in new[]{new Size(900,500),new Size(1920,1080)})
        using(var game=Seeded(610))
        {
            game.ClientSize=size; FlatPacingScene(game);
            Set(game,"cameraX",0f); Call(game,"ResetRenderInterpolation");
            Call(game,"PrepareBackgroundForRun");
            using(var target=game.CreateGraphics())
            using(var buffer=BufferedGraphicsManager.Current.Allocate(target,new Rectangle(Point.Empty,size)))
            {
                foreach(string scene in new[]{"city","factory","ruins","transition-factory","transition-ruins"})
                foreach(int count in scene=="city" ? new[]{0,6,306} : new[]{6})
                {
                    int theme=scene.Contains("factory")?1:scene.Contains("ruins")?2:0;
                    Set(game,"_bgTheme",theme);
                    Set(game,"farthestX",(float)Get(game,"runStartX")+(theme*300f+(scene.StartsWith("transition")?6f:20f))*50f);
                    List(game,"_stompers").Clear();
                    for(int i=0;i<count;i++)
                    {
                        float x=i<6 ? 40f+i*(size.Width-100f)/6f : size.Width+200f+(i-6)*100f;
                        float floor=size.Height-115f;
                        var up=new RectangleF(x,floor-220f,44,44);
                        var down=new RectangleF(x,floor-44f,44,44);
                        object s=Entity(game,"_stompers","Stomper",up);
                        Set(s,"UpRect",up); Set(s,"DownRect",down);
                        Set(s,"UpWait",0.8f); Set(s,"DropTime",0.25f); Set(s,"DownWait",0.4f); Set(s,"RiseTime",0.35f);
                        Set(s,"State",EnumValue("StomperState",i%3==0 ? "UpWait" : i%3==1 ? "Dropping" : "DownWait"));
                        Set(s,"Timer",i%3==0 ? 0.7f : i%3==1 ? 0.125f : 0f);
                    }
                    Call(game,"UpdateStompers",0f);
                    var paint=new List<double>(); var present=new List<double>();
                    for(int frame=0;frame<200;frame++)
                    {
                        var watch=Stopwatch.StartNew();
                        Call(game,"OnPaintBackground",new PaintEventArgs(buffer.Graphics,new Rectangle(Point.Empty,size)));
                        Call(game,"Form1_Paint",game,new PaintEventArgs(buffer.Graphics,new Rectangle(Point.Empty,size)));
                        double paintMs=watch.Elapsed.TotalMilliseconds;
                        watch.Restart(); buffer.Render(target);
                        if(frame>=20) {paint.Add(paintMs);present.Add(watch.Elapsed.TotalMilliseconds);}
                    }
                    paint.Sort();
                    int visible=Math.Min(count,6),offscreen=Math.Max(0,count-6);
                    rows.Add(size.Width+","+size.Height+","+scene+","+visible+","+offscreen+","+paint.Count+","+Milliseconds(paint.Average())+","+Milliseconds(paint[(int)(paint.Count*0.95)])+","+Milliseconds(paint.Last())+","+Milliseconds(present.Average()));
                    Console.WriteLine("STOMPER RENDER: "+size+" "+scene+" visible="+visible+" offscreen="+offscreen+" paint mean="+paint.Average().ToString("0.00")+"ms p95="+paint[(int)(paint.Count*0.95)].ToString("0.00")+"ms (hidden native buffer, no display FPS claim)");
                }
            }
        }
        File.WriteAllLines(Path.Combine(output,"stomper-render-times.csv"),rows);
    }
}
