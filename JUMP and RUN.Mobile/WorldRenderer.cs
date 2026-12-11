using JUMP_and_RUN;
using Microsoft.Maui.Graphics;
using Rect=System.Drawing.RectangleF;
namespace JumpRun.Mobile;
internal sealed class WorldRenderer : IWorldRenderer
{
    private readonly Assets assets;
    private ICanvas canvas;
    private float camera,width,time;
    private readonly Dictionary<int,Color> colors=new();
    internal WorldRenderer(Assets assets){this.assets=assets;}
    internal void Attach(ICanvas canvas,float width){this.canvas=canvas;this.width=width;}
    private Color ColorOf(int argb)
    {
        if(colors.TryGetValue(argb,out var color))return color;
        var value=System.Drawing.Color.FromArgb(argb);color=Color.FromRgba(value.R,value.G,value.B,value.A);
        if(colors.Count<128)colors.Add(argb,color);return color;
    }
    public void Begin(float camera,int theme,int nextTheme,float blend,float time)
    {
        this.camera=camera;this.time=time;
        canvas.FillColor=Color.FromArgb("#10152C");canvas.FillRectangle(0,0,width,500);
        Background(theme,1);if(blend>0)Background(nextTheme,blend);
        canvas.Alpha=1;canvas.FillColor=Color.FromArgb("#FF5A14");canvas.FillRectangle(0,463,width,37);
        canvas.StrokeColor=Color.FromArgb("#FFD35C");canvas.StrokeSize=3;
        for(int i=0;i<width;i+=20)canvas.DrawLine(i,461+(float)Math.Sin(time*4+i*.06)*2,i+20,461+(float)Math.Sin(time*4+(i+20)*.06)*2);
        canvas.Translate(-camera,0);
    }
    private void Background(int theme,float opacity)
    {
        var image=assets[Assets.Environments[theme]].Image;float h=380,w=h*image.Width/image.Height;
        float offset=-(camera*.18f%w);canvas.Alpha=opacity*.85f;
        for(float x=offset;x<width;x+=w)canvas.DrawImage(image,x,82,w,h);
        canvas.Alpha=1;
    }
    public void Sprite(WorldSprite kind,Rect rect,int frame,int color,float amount,bool active)
    {
        if(rect.Right<camera-60 || rect.Left>camera+width+60 || rect.Bottom< -120 || rect.Top>540)return;
        switch(kind)
        {
            case WorldSprite.Platform:case WorldSprite.BonusPlatform:case WorldSprite.Fragile:case WorldSprite.Moving:case WorldSprite.Ice:
                assets.Rail(canvas,rect,kind==WorldSprite.BonusPlatform?1:kind==WorldSprite.Fragile?2:kind==WorldSprite.Moving?3:0);
                if(kind==WorldSprite.Ice || kind==WorldSprite.Fragile&&amount>0){canvas.StrokeSize=2;canvas.StrokeColor=kind==WorldSprite.Ice?Colors.LightCyan:Colors.OrangeRed;canvas.DrawLine(rect.Left,rect.Top,rect.Right,rect.Top);}break;
            case WorldSprite.Coin:
                float cw=rect.Width*Math.Max(.2f,Math.Abs((float)Math.Cos(frame*Math.PI/8)));var coin=new Rect(rect.X+(rect.Width-cw)/2,rect.Y,cw,rect.Height);
                assets.DrawCell(canvas,"pickup-kit-v1.png",0,coin);break;
            case WorldSprite.Magnet:case WorldSprite.Shield:case WorldSprite.Multiplier:
                assets.DrawCell(canvas,"pickup-kit-v1.png",kind==WorldSprite.Shield?1:kind==WorldSprite.Magnet?2:3,rect,true);break;
            case WorldSprite.BonusPrize:
                canvas.StrokeColor=Colors.Violet;canvas.StrokeSize=2;canvas.DrawEllipse(rect.X-3,rect.Y-3,rect.Width+6,rect.Height+6);assets.DrawCell(canvas,"pickup-kit-v1.png",0,rect,true);break;
            case WorldSprite.Runner:
                if(!active)return;
                var runner=new Rect(rect.X-5,rect.Y-8,rect.Width+10,rect.Height+8);
                assets.DrawCell(canvas,"runner-robot-v1.png",frame,runner,true,amount<0,color);break;
            case WorldSprite.Saw:
                canvas.SaveState();canvas.Rotate(time*170,rect.X+rect.Width/2,rect.Y+rect.Height/2);assets.DrawCell(canvas,"hazard-kit-v1.png",0,rect);canvas.RestoreState();break;
            case WorldSprite.Spikes:case WorldSprite.CeilingSpikes:
                canvas.SaveState();if(kind==WorldSprite.CeilingSpikes)canvas.Rotate(180,rect.X+rect.Width/2,rect.Y+rect.Height/2);
                assets.DrawCell(canvas,"hazard-kit-v1.png",1,rect);canvas.RestoreState();break;
            case WorldSprite.Pillar:case WorldSprite.Stomper:assets.DrawCell(canvas,"hazard-kit-v1.png",kind==WorldSprite.Pillar?2:3,rect);break;
            case WorldSprite.Pad:assets.DrawCell(canvas,"mechanism-kit-v1.png",2,rect);break;
            case WorldSprite.Checkpoint:assets.DrawCell(canvas,"mechanism-kit-v1.png",active?1:0,rect);break;
            case WorldSprite.Laser:
                canvas.FillColor=active?Colors.Red:Color.FromArgb("#602233");canvas.Alpha=active?.85f:.3f;canvas.FillRectangle(rect.X,rect.Y,rect.Width,rect.Height);canvas.Alpha=1;
                assets.DrawCell(canvas,"mechanism-kit-v1.png",3,new Rect(rect.X-3,rect.Y-4,9,rect.Height+8));break;
            case WorldSprite.Fireball:
                canvas.Alpha=amount;canvas.FillColor=Colors.OrangeRed;canvas.FillEllipse(rect.X,rect.Y,rect.Width,rect.Height);canvas.FillColor=Colors.Gold;canvas.FillEllipse(rect.X+rect.Width*.2f,rect.Y+rect.Height*.2f,rect.Width*.6f,rect.Height*.6f);canvas.Alpha=1;break;
        }
    }
    public void Particle(float x,float y,float size,int color,float opacity)
    {
        if(x<camera-20 || x>camera+width+20)return;
        canvas.Alpha=opacity;canvas.FillColor=ColorOf(color);canvas.FillEllipse(x-size/2,y-size/2,size,size);canvas.Alpha=1;
    }
}
