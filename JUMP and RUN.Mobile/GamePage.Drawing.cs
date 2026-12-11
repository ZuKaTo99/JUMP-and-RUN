using JUMP_and_RUN;
using Microsoft.Maui.Graphics;
using Rect=System.Drawing.RectangleF;
namespace JumpRun.Mobile;
internal sealed partial class GamePage
{
    private static readonly string[] ResultLabels={"Checkpoints","Events","Missionen","Münzserie","Tode"};
    private void DrawLabel(ICanvas c,string text,float x,float y,float width,float height,float size,Color color,HorizontalAlignment align=HorizontalAlignment.Left)
    {c.FontColor=color;c.FontSize=size;c.DrawString(text,x,y,width,height,align,VerticalAlignment.Center,TextFlow.ClipBounds);}
    public void Draw(ICanvas c,RectF dirtyRect)
    {
        float w=(float)surface.Width,h=(float)surface.Height;if(w<1||h<1)return;
        c.FillColor=Ink;c.FillRectangle(0,0,w,h);if(!ready)return;
        if(Running && world!=null)
        {
            c.SaveState();c.ClipRectangle(0,0,w,500*scale);c.Scale(scale,scale);renderer.Attach(c,logicalWidth);world.DrawWorld(renderer);c.RestoreState();
            c.FillColor=Ink.WithAlpha(.8f);c.FillRoundedRectangle(8,4,Math.Min(w-80,350),31,7);
            DrawLabel(c,hud,16,6,w-90,26,15,Colors.White);
            if(world.EventName.Length>0)DrawLabel(c,world.EventName,w/2-120,36,240,23,12,Accent,HorizontalAlignment.Center);
            c.FillColor=Ink;c.FillRectangle(0,500*scale,w,h-500*scale);
            TouchButton(c,touch.LeftArea,touch.Left,0);TouchButton(c,touch.RightArea,touch.Right,1);TouchButton(c,touch.DashArea,false,2);TouchButton(c,touch.JumpArea,touch.Jump,3);TouchButton(c,touch.PauseArea,false,4);
            c.StrokeColor=Accent;c.StrokeSize=3;c.DrawLine(touch.DashArea.Left+10,touch.DashArea.Bottom-6,touch.DashArea.Left+10+(touch.DashArea.Width-20)*world.DashReady,touch.DashArea.Bottom-6);
            if(world.NotificationTime>0)DrawLabel(c,world.Notification,touch.RightArea.Right+12,h-50,Math.Max(1,touch.DashArea.Left-touch.RightArea.Right-24),32,11,Gold,HorizontalAlignment.Center);
            return;
        }
        var backgroundImage=assets[Assets.Environments[result?.Theme??0]].Image;
        c.Alpha=.38f;c.DrawImage(backgroundImage,0,0,w,h);c.Alpha=1;
        if(screen==GameScreen.Result&&result!=null){DrawResult(c,w,h);return;}
        if(screen==GameScreen.Main)
        {
            float space=Math.Max(120,w-340);DrawLabel(c,"JUMP AND RUN",18,12,space-20,48,Math.Min(31,space/11),Accent);
            int skin=(ShopCatalog.Get(AppSettings.EquippedSkinId)??ShopCatalog.Get("skin_default")).Primary.ToArgb();
            Portrait(c,new Rect(24,65,Math.Max(100,space-35),Math.Max(80,h-82)),skin);
        }
    }
    private void Portrait(ICanvas c,Rect area,int skin)
    {
        float height=Math.Min(250,area.Height-18),center=area.X+area.Width/2,foot=area.Y+(area.Height-height)/2+height;
        float diameter=Math.Min(area.Width-12,height);
        c.StrokeSize=1;c.StrokeColor=Accent.WithAlpha(.3f);c.DrawEllipse(center-diameter/2,foot-height,diameter,diameter);
        c.FillColor=Card;c.FillEllipse(center-diameter*.46f,foot-3,diameter*.92f,14);c.StrokeColor=Accent;c.DrawEllipse(center-diameter*.46f,foot-3,diameter*.92f,14);
        assets.DrawCell(c,"runner-robot-v1.png",4,new Rect(center-area.Width/2,foot-height,area.Width,height),true,false,skin);
    }
    private void DrawResult(ICanvas c,float w,float h)
    {
        float width=w-270;if(width<200)width=w*.62f;
        DrawLabel(c,"RUN ABGESCHLOSSEN",16,7,width-16,35,Math.Min(24,width/18),Accent);
        float heroHeight=Math.Max(80,h-152),robotWidth=Math.Min(155,width*.34f);
        Portrait(c,new Rect(width-robotWidth-4,38,robotWidth,heroHeight),result.SkinArgb);
        DrawLabel(c,"RUN-SCORE",20,48,width-robotWidth-22,20,11,Muted);
        DrawLabel(c,resultScore,16,72,width-robotWidth-16,65,resultScore.Length>10?28:43,Colors.White);
        if(record?.NewScoreRecord==true)DrawLabel(c,record.HasPreviousRun?"★ NEUER REKORD":"★ ERSTE BESTLEISTUNG",20,132,width-robotWidth-20,22,11,Accent);
        DrawLabel(c,$"{result.Meters:N1} m     {resultCoins} Münzen",20,h-107,width-24,28,19,Gold);
        float tile=(width-22)/5;
        for(int i=0;i<5;i++)
        {
            c.FillColor=Card;c.FillRoundedRectangle(12+i*tile,h-71,tile-5,57,6);
            DrawLabel(c,resultStats[i],12+i*tile,h-68,tile-5,28,18,Colors.White,HorizontalAlignment.Center);
            DrawLabel(c,ResultLabels[i],12+i*tile,h-40,tile-5,18,10,Muted,HorizontalAlignment.Center);
        }
    }
    private void TouchButton(ICanvas c,Rect r,bool held,int icon)
    {
        c.FillColor=held?Color.FromArgb("#157F91"):Card;c.FillRoundedRectangle(r.X,r.Y,r.Width,r.Height,11);
        c.StrokeColor=held?Colors.White:Accent;c.StrokeSize=1.5f;c.DrawRoundedRectangle(r.X,r.Y,r.Width,r.Height,11);
        c.StrokeSize=3;float x=r.X+r.Width/2,y=r.Y+r.Height/2;
        if(icon==0||icon==1){float sign=icon==0?-1:1;c.DrawLine(x-sign*13,y,x+sign*13,y);c.DrawLine(x+sign*13,y,x,y-12);c.DrawLine(x+sign*13,y,x,y+12);}
        else if(icon==2){c.DrawLine(x+7,y-17,x-8,y+1);c.DrawLine(x-8,y+1,x+6,y+1);c.DrawLine(x+6,y+1,x-7,y+16);}
        else if(icon==3){c.DrawLine(x,y+15,x,y-10);c.DrawLine(x,y-10,x-12,y+2);c.DrawLine(x,y-10,x+12,y+2);c.DrawLine(x-10,y-9,x,y-19);c.DrawLine(x,y-19,x+10,y-9);}
        else{c.DrawLine(x-5,y-8,x-5,y+8);c.DrawLine(x+5,y-8,x+5,y+8);}
    }
}
