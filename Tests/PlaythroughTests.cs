using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    sealed class RouteSurface
    {
        internal RectangleF Rect;
        internal object Brown;
        internal bool Upper;
    }
    static List<RouteSurface> LiveSurfaces(Form1 game)
    {
        var all = List(game,"_platforms").Cast<RectangleF>().Skip(1).Select(rect => new RouteSurface {Rect=rect}).ToList();
        all.AddRange(List(game,"_topPlatforms").Cast<RectangleF>().Select(rect => new RouteSurface {Rect=rect,Upper=true}));
        foreach (object p in List(game,"_movingPlatforms")) all.Add(new RouteSurface {Rect=(RectangleF)Get(p,"Rect")});
        foreach (object p in List(game,"_fallingPlatforms")) all.Add(new RouteSurface {Rect=(RectangleF)Get(p,"Rect"),Brown=p});
        return all.OrderBy(p=>p.Rect.Left).ToList();
    }
    static RectangleF? NearThreat(Form1 game, RectangleF player, float lead)
    {
        var threats = new List<RectangleF>();
        foreach (object h in List(game,"_hazards"))
        {
            if (Get(h,"Kind").ToString()=="CeilingSpikes") continue;
            RectangleF r=(RectangleF)Get(h,"Rect");
            if (Get(h,"Kind").ToString()=="Saw") r=new RectangleF((float)Get(h,"MinX"),r.Y,(float)Get(h,"MaxX")-(float)Get(h,"MinX")+r.Width,r.Height);
            if (r.Bottom>=player.Top-30 && r.Top<=player.Bottom+15) threats.Add(r);
        }
        threats.AddRange(List(game,"_lasers").Cast<object>().Select(l=>(RectangleF)Get(l,"Rect")));
        foreach(object s in List(game,"_stompers"))
        {
            // Der Fahrweg ist sichtbar, auch solange der Stampfer noch oben wartet.
            threats.Add((RectangleF)Get(s,"DownRect"));
        }
        var ahead=threats.Where(r=>r.Right>player.Left+3 && r.Left<player.Left+lead).OrderBy(r=>r.Left).ToList();
        return ahead.Count==0 ? (RectangleF?)null : ahead[0];
    }
    static string PlaythroughFrame(Form1 game, ref float cutAt, ref float targetTop, int variant,bool advance=true)
    {
        string action = "";
        Press(game,Keys.D);
        RectangleF actor=(RectangleF)Call(game,"PlayerRect");
        var surfaces=LiveSurfaces(game);
        bool grounded=(bool)Get(game,"onGround");
        if(variant>=2 && grounded && cutAt==float.MaxValue
            && Math.Abs(actor.Left-(float)Get(game,"spawnX"))<5f && (float)Get(game,"_dashCooldown")<=0)
        {
            // Eine weitere reguläre Eingabefolge verändert die Ankunftsphase
            // nach dem Checkpoint, ohne Figur oder Hindernisse zu versetzen.
            Press(game,Keys.LShiftKey); Release(game,Keys.LShiftKey); action="opening-dash";
        }
        // Kurz vor der Landung ist die Figur schon nahe an der Oberfläche, aber noch in der Luft.
        // Diesen Moment nicht als Stand auf der Plattform und Anlass zum Doppelsprung werten.
        var current=grounded ? surfaces.Where(p=>Math.Abs(actor.Bottom-p.Rect.Top)<2 && actor.Right>p.Rect.Left && actor.Left<p.Rect.Right).OrderBy(p=>p.Rect.Top).FirstOrDefault() : null;
        // Der lange Hauptstrecken-Lauf nimmt den optionalen Doppelsprung-Einstieg
        // nicht automatisch als nächste Pflichtplattform. Bonus-Einstiege haben eigene Durchläufe.
        var choices=current!=null && current.Upper ? surfaces : surfaces.Where(p=>!p.Upper).ToList();
        var next=current==null ? choices.FirstOrDefault(p=>p.Rect.Right>actor.Right) : choices.FirstOrDefault(p=>p.Rect.Left>current.Rect.Left+10);
        float vx=Math.Max(30,Math.Abs((float)Get(game,"velX")+(float)Get(game,"_windVel")));
        if(variant==3 && grounded && current!=null && current.Brown==null
            && current.Rect.Right-actor.Right>100f && (float)Get(game,"_dashCooldown")<=0
            && !NearThreat(game,actor,320f).HasValue)
        {Press(game,Keys.LShiftKey);Release(game,Keys.LShiftKey);action="clear-runway-dash";}
        if (grounded)
        {
            Release(game,Keys.Space);
            float lead=Math.Max(76,vx*0.24f+36)*(variant==1?1.2f:variant==2?0.85f:1f);
            RectangleF? threat=NearThreat(game,actor,lead);
            if(variant==6)
            {
                var early=NearThreat(game,actor,Math.Max(lead,vx*0.68f));
                if(early.HasValue && List(game,"_stompers").Cast<object>().Any(s=>(RectangleF)Get(s,"DownRect")==early.Value)) threat=early;
            }
            bool edge=current!=null && next!=null && !(next.Rect.Left<current.Rect.Right && next.Rect.Top>current.Rect.Top+44)
                && actor.Left>=current.Rect.Right-44-Math.Max(16,vx*0.07f);
            bool crumble=current!=null && current.Brown!=null && (bool)Get(current.Brown,"Triggered") && (float)Get(current.Brown,"Timer")>=Math.Min(0.16f,(float)Get(current.Brown,"Delay")-0.045f);
            if (threat.HasValue || edge || crumble)
            {
                action=(threat.HasValue?"hazard":edge?"edge":"crumble")+" from="+(current==null?"none":current.Rect.ToString())+" to="+(next==null?"none":next.Rect.ToString());
                cutAt=threat.HasValue ? threat.Value.Right+6-(variant==1?actor.Width:0) : next!=null ? next.Rect.Left-28 : actor.Left+100;
                targetTop=threat.HasValue && current!=null ? current.Rect.Top : next!=null ? next.Rect.Top : actor.Bottom;
                bool stomp=threat.HasValue && List(game,"_stompers").Cast<object>().Any(s=>(RectangleF)Get(s,"DownRect")==threat.Value);
                bool loweredStomper=stomp && List(game,"_stompers").Cast<object>().Any(s=>(RectangleF)Get(s,"DownRect")==threat.Value && Get(s,"State").ToString()!="UpWait");
                if (stomp && (variant==0 || variant==6 || variant>=5 && loweredStomper)) Press(game,Keys.Space);
                else if (stomp && (float)Get(game,"_dashCooldown")<=0)
                {
                    // Der Dash muss den gesamten Stampfer passieren können.
                    // Ein Start bei der allgemeinen Hindernis-Vorschau war dafür zu früh.
                    float dashLead=variant==1 || variant>=5 ? 50f : 75f;
                    if(actor.Left>=threat.Value.Left-dashLead)
                    {Press(game,Keys.LShiftKey);Release(game,Keys.LShiftKey);action="stomper-dash lead="+dashLead;}
                    else action="";
                }
                else if (!stomp) Press(game,Keys.Space);
            }
        }
        else
        {
            if (variant<2 && actor.Left>=cutAt && actor.Bottom<targetTop-6) Release(game,Keys.Space);
            // Auch nach einem Lückensprung bleibt der reguläre Air-Dash verfügbar.
            // Nur im Stand zu reagieren ließ den Testspieler hier blind weiterfallen.
            float dashLead=variant==1 || variant>=5 ? 50f : 75f;
            bool airDash=variant>0 && variant!=6 && (float)Get(game,"_dashCooldown")<=0
                && List(game,"_stompers").Cast<object>().Any(s=>
                {
                    var r=(RectangleF)Get(s,"DownRect");
                    return r.Right>actor.Left && r.Left>=actor.Left && r.Left<=actor.Left+dashLead
                        && (variant<5 || ((RectangleF)Get(s,"Rect")).Bottom<actor.Top+6);
                });
            var incomingStomper=variant>=4 ? List(game,"_stompers").Cast<object>()
                .FirstOrDefault(s=>{var r=(RectangleF)Get(s,"DownRect");return r.Left>actor.Left && r.Left<actor.Left+(variant>=5?160:240);}) : null;
            if(airDash)
            {Press(game,Keys.LShiftKey);Release(game,Keys.LShiftKey);action="stomper-airdash lead="+dashLead;}
            else if(incomingStomper!=null && (int)Get(game,"airJumpsLeft")>0 && (float)Get(game,"velY")>=-95f)
            {
                Release(game,Keys.Space);Press(game,Keys.Space);action="stomper-approach-airjump";
                cutAt=((RectangleF)Get(incomingStomper,"DownRect")).Right+50;
            }
            else if (next!=null && actor.Bottom>next.Rect.Top+12 && (float)Get(game,"velY")>80 && (int)Get(game,"airJumpsLeft")>0)
            {
                action="airjump to="+next.Rect;
                Release(game,Keys.Space); Press(game,Keys.Space); cutAt=next.Rect.Left-28; targetTop=next.Rect.Top;
            }
        }
        if(advance)Call(game,"UpdateGame",1f/180f);
        return action.Replace(',',';');
    }
    static void RenderPlaythrough(Form1 game,string file)
    {
        using(var bitmap=new Bitmap(game.ClientSize.Width,game.ClientSize.Height))
        using(Graphics g=Graphics.FromImage(bitmap)) CallAndSave(game,g,bitmap,file);
    }
    static void CallAndSave(Form1 game,Graphics g,Bitmap bitmap,string file)
    {
        Call(game,"Form1_Paint",game,new PaintEventArgs(g,new Rectangle(Point.Empty,game.ClientSize)));
        bitmap.Save(file);
    }
    static void TestLandingSequence()
    {
        foreach(bool hardcore in new[]{false,true})
        using(var game=Seeded(607))
        {
            AppSettings.UsePlayer("Landing-607"); AppSettings.AutoRun=hardcore;
            Call(game,"CreateLevel");
            float cutAt=float.MaxValue, targetTop=0; bool reached=false;
            var pickedIds=new HashSet<int>();
            for(int frame=0;frame<4000;frame++)
            {
                var available=List(game,"_coins").Cast<object>().ToDictionary(c=>(int)Get(c,"Id"),c=>(RectangleF)Get(c,"Rect"));
                int priorCoins=(int)Get(game,"coinsCollected");
                float priorX=(float)Get(game,"playerX");
                PlaythroughFrame(game,ref cutAt,ref targetTop,0);
                Expect((int)Get(game,"deaths")==0,"Normal two-jump sequence lands too close to the next hazard");
                int collected=(int)Get(game,"coinsCollected")-priorCoins;
                if(collected>0)
                {
                    var remaining=new HashSet<int>(List(game,"_coins").Cast<object>().Select(c=>(int)Get(c,"Id")));
                    foreach(var coin in available.Where(c=>!remaining.Contains(c.Key)).OrderBy(c=>Math.Abs(c.Value.Left-priorX)).Take(collected)) pickedIds.Add(coin.Key);
                }
                if((float)Call(game,"CurrentRunMeters")>=100f){reached=true;break;}
            }
            Expect(reached,"Linked landing/laser sequence did not reach the next section");
            Expect((int)Get(game,"checkpointsReached")>=1,"Continuous run did not activate its checkpoint");
            int coins=(int)Get(game,"coinsCollected");
            Expect(coins>=1,"Continuous run did not collect the reachable coin row");
            Expect(pickedIds.Count==coins,"Continuous run did not record the actual collected coin identities");
            int before=(int)Get(game,"deaths"),carried=coins;
            for(int frame=0;frame<1800 && (int)Get(game,"deaths")==before;frame++)
            {
                Press(game,Keys.D); Release(game,Keys.Space);
                carried=(int)Get(game,"coinsCollected");
                Call(game,"UpdateGame",1f/180f);
            }
            Expect((int)Get(game,"deaths")==before+1,"Deliberate missed jump did not trigger a real respawn");
            Near((float)Get(game,"playerX"),(float)Get(game,"spawnX"),"Checkpoint respawn X differs from saved spawn");
            Near((float)Get(game,"playerY"),(float)Get(game,"spawnY"),"Checkpoint respawn Y differs from saved spawn");
            Expect((int)Get(game,"coinsCollected")==carried,"Checkpoint death changed collected coin count");
            Expect(!List(game,"_coins").Cast<object>().Any(c=>pickedIds.Contains((int)Get(c,"Id"))),"Collected checkpoint coins reappeared");
        }
        AppSettings.AutoRun=false;
        Console.WriteLine("PASS: 100m continuous runs, landing/laser sequence, actual collected coin IDs, deliberate death and checkpoint respawn in both modes");
    }
    static void TestUpperRouteExits()
    {
        foreach(int seed in new[]{7,607})
        foreach(bool fast in new[]{false,true})
        foreach(bool auto in new[]{false,true})
        foreach(float wind in new[]{-135f,0f,135f})
        using(var game=Seeded(seed))
        {
            AppSettings.AutoRun=auto; Call(game,"CreateLevel");
            foreach(string list in WorldLists) List(game,list).Clear();
            Call(game,"RebuildIcePlatformSet");
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
            var lower=new RectangleF(1000,350,500,20);
            var upper=new RectangleF(1000,272,120,18);
            List(game,"_platforms").Add(lower); List(game,"_topPlatforms").Add(upper);
            Set(game,"runStartX",fast?-250000f:1000f);
            var blocked=new RectangleF(upper.Right+80,lower.Top-30,44,30);
            Expect(!(bool)Call(game,"ObstacleSpaceClear",blocked),"Hazard accepted in the drop from the upper route");
            Expect((bool)Call(game,"ObstacleSpaceClear",new RectangleF(upper.Left-100,320,30,30)),"Exit protection blocked an unrelated obstacle");
            List(game,"_topPlatforms").Clear();
            object saw=Entity(game,"_hazards","Hazard",blocked);
            Set(saw,"Kind",EnumValue("HazardKind","Saw")); Set(saw,"MinX",blocked.X); Set(saw,"MaxX",blocked.X+14);
            Expect((bool)Call(game,"UpperPlatformBlocked",upper),"Upper route accepted above an existing unsafe return path");
            List(game,"_hazards").Clear(); List(game,"_topPlatforms").Add(upper);
            Call(game,"SpawnSaw",lower,1f,EnumValue("SectionKind","Hard"));
            Set(game,"_lastPlatform",new RectangleF(1000000,350,300,20));
            Set(game,"_nextEventAtMeters",float.MaxValue);
            Set(game,"spawnX",1056f); Set(game,"spawnY",upper.Top-44f); Call(game,"ResetToSpawn");
            Set(game,"velX",(float)Call(game,"SpeedAtMeters",((float)Get(game,"playerX")-(float)Get(game,"runStartX"))/50));
            Set(game,"invulnTimer",0f); Set(game,"_windVel",wind);
            bool landed=false;
            for(int frame=0;frame<600;frame++)
            {
                Press(game,Keys.D); Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"deaths")==0,"Walking down from the upper route hits a generated hazard");
                if((float)Get(game,"playerX")>=1280f && (bool)Get(game,"onGround")) {landed=true;break;}
            }
            Expect(landed,"Upper route did not reconnect to the lower platform");
            Near((float)Get(game,"playerY")+44f,lower.Top,"Upper route returned to the wrong surface");
        }
        AppSettings.AutoRun=false;
        Console.WriteLine("PASS: 24 upper-route returns with generated saws, both modes, two speeds and three winds; both spawn orders protected");
        using(var game=Seeded(7))
        {
            Call(game,"CreateLevel");
            foreach(string list in WorldLists) List(game,list).Clear();
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));
            var from=new RectangleF(800,310,160,20);
            List(game,"_platforms").Add(from);
            object moving=Entity(game,"_movingPlatforms","MovingPlatform",new RectangleF(1000,310,120,20));
            Set(moving,"OriginalRect",Get(moving,"Rect"));
            Set(moving,"MinX",1000f); Set(moving,"MaxX",1000f); Set(moving,"MinY",250f); Set(moving,"MaxY",310f);
            var candidate=new RectangleF(1000,250,120,18);
            Expect(!candidate.IntersectsWith((RectangleF)Get(moving,"Rect")),"Motion regression fixture already overlaps at rest");
            object[] args={from,candidate,RectangleF.Empty};
            Expect(!(bool)Call(game,"TryAddUpperPlatform",args),"Upper platform placed inside a moving platform's future range");
            Expect(List(game,"_topPlatforms").Count==0,"Blocked upper platform was added despite future collision");
        }
        Console.WriteLine("PASS: upper-route placement reserves the complete moving-platform travel range");
    }
    static void TestContinuousPlaythrough(string output, float goalMeters=900f)
    {
        bool endurance=goalMeters>900f;
        int frameLimit=endurance?180000:60000, deathLimit=endurance?24:18;
        var summary=new List<string>{"seed,hardcore,reached_goal,best_meters,deaths,frames,events,checkpoints,stop_reason,goal_meters,banked_coins,picked_coins,bonus_finishes,missions"};
        foreach(int seed in endurance?new[]{0,6,17,607}:new[]{0,1,2,3,4,5,6,7,17,42,607,1234})
        foreach(bool hardcore in new[]{false,true})
        using(var game=Seeded(seed))
        {
            AppSettings.UsePlayer("Run-"+seed+"-"+hardcore); AppSettings.AutoRun=hardcore;
            int beforeBank=AppSettings.TotalCoins;
            Call(game,"CreateLevel"); Call(game,"ApplyCosmeticsFromSettings");
            string tag=seed+"-"+hardcore;
            float cutAt=float.MaxValue,targetTop=0,best=0,lastMeters=0;
            int deaths=0,previousDeaths=0,frames=0,lastCapture=-1; bool reached=false;
            var trace=new List<string>{"frame,meters,x,y,vx,vy,ground,coins,cp,deaths,event,cut_at,target_top,action"};
            for(;frames<frameLimit;frames++)
            {
                // Siebte reguläre Steuerfolge: früher ansetzen und den Stampfer
                // mit gehaltenem Doppelsprung überqueren, statt blind hineinzudashen.
                string action=PlaythroughFrame(game,ref cutAt,ref targetTop,deaths%7);
                float meters=(float)Call(game,"CurrentRunMeters"),x=(float)Get(game,"playerX"); int d=(int)Get(game,"deaths");
                if (d>previousDeaths || meters<lastMeters-5)
                {
                    deaths++; cutAt=float.MaxValue;
                    if(deaths<=3) RenderPlaythrough(game,Path.Combine(output,"run-"+tag+"-respawn-"+deaths+".png"));
                    if(deaths==1)
                    {
                        var geometry = new List<string>();
                        foreach(string list in WorldLists) foreach(object item in List(game,list))
                        {
                            if(item is RectangleF) geometry.Add(list+" "+item);
                            else geometry.Add(list+" "+string.Join(" ",item.GetType().GetFields(Flags).Where(f=>!f.IsStatic).Select(f=>f.Name+"="+f.GetValue(item))));
                        }
                        File.WriteAllLines(Path.Combine(output,"run-"+tag+"-geometry.txt"),geometry);
                    }
                }
                previousDeaths=d; lastMeters=meters; best=Math.Max(best,meters);
                if(frames%30==0 || deaths==0 || action.Length>0) trace.Add(frames+","+meters.ToString(CultureInfo.InvariantCulture)+","+x.ToString(CultureInfo.InvariantCulture)+","+((float)Get(game,"playerY")).ToString(CultureInfo.InvariantCulture)+","+((float)Get(game,"velX")).ToString(CultureInfo.InvariantCulture)+","+((float)Get(game,"velY")).ToString(CultureInfo.InvariantCulture)+","+Get(game,"onGround")+","+Get(game,"coinsCollected")+","+Get(game,"checkpointsReached")+","+deaths+","+Get(game,"_activeEvent")+","+cutAt.ToString(CultureInfo.InvariantCulture)+","+targetTop.ToString(CultureInfo.InvariantCulture)+","+action);
                int mark=(int)(meters/100);
                if(mark>lastCapture){lastCapture=mark;RenderPlaythrough(game,Path.Combine(output,"run-"+tag+"-"+mark+"00m.png"));}
                if(meters>=goalMeters){reached=true;break;}
                if(deaths>=deathLimit)break;
            }
            File.WriteAllLines(Path.Combine(output,"run-"+tag+".csv"),trace);
            RenderPlaythrough(game,Path.Combine(output,"run-"+tag+"-final.png"));
            var finalGeometry=new List<string>();
            foreach(string list in WorldLists) foreach(object item in List(game,list))
                finalGeometry.Add(list+" "+(item is RectangleF ? item.ToString() : string.Join(" ",item.GetType().GetFields(Flags).Where(f=>!f.IsStatic).Select(f=>f.Name+"="+f.GetValue(item)))));
            File.WriteAllLines(Path.Combine(output,"run-"+tag+"-final-geometry.txt"),finalGeometry);
            summary.Add(seed+","+hardcore+","+reached+","+best.ToString(CultureInfo.InvariantCulture)+","+deaths+","+frames+","+Get(game,"_eventsSurvivedThisRun")+","+Get(game,"checkpointsReached")+","+(reached?"goal":deaths>=deathLimit?"death_limit":"frame_budget")+","+goalMeters.ToString(CultureInfo.InvariantCulture)+","+(AppSettings.TotalCoins-beforeBank)+","+Get(game,"_coinsPickedUpThisRun")+","+Get(game,"_bonusRoutesFinished")+","+Get(game,"_runMissionsCompletedThisRun"));
            Console.WriteLine("Playthrough seed="+seed+" hardcore="+hardcore+" goal="+reached+" best="+best.ToString("0.0")+"m deaths="+deaths);
        }
        AppSettings.AutoRun=false;
        File.WriteAllLines(Path.Combine(output,"playthroughs.csv"),summary);
    }
}
