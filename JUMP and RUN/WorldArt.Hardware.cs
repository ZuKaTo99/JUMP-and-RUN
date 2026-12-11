using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace JUMP_and_RUN
{
    internal enum HardwareStyle { Saw, SpikeUp, SpikeDown, DropSpike, Pillar, Stomper, Pad, LaserEmitter, CheckpointOff, CheckpointOn }

    internal static partial class WorldArt
    {
        private static readonly Bitmap[] HardwareSprites = new Bitmap[10];
        private static readonly Bitmap[] SawFrames = new Bitmap[16];

        private static Rectangle HardwareCell(Bitmap atlas, int cell)
        {
            int x0=cell%2*atlas.Width/2, y0=cell/2*atlas.Height/2;
            int left=x0+atlas.Width/2, top=y0+atlas.Height/2, right=x0, bottom=y0;
            var data=atlas.LockBits(new Rectangle(x0,y0,atlas.Width/2,atlas.Height/2),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try
            {
                int rowBytes=data.Width*4;var pixels=new byte[rowBytes*data.Height];
                for(int row=0;row<data.Height;row++)
                    System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0,row*data.Stride),pixels,row*rowBytes,rowBytes);
                for(int y=0;y<data.Height;y++)
                for(int x=0;x<data.Width;x++)
                    if(pixels[y*rowBytes+x*4+3]>=64)
                    {left=Math.Min(left,x0+x);top=Math.Min(top,y0+y);right=Math.Max(right,x0+x);bottom=Math.Max(bottom,y0+y);}
            }
            finally {atlas.UnlockBits(data);}
            if(right<=left || bottom<=top)throw new InvalidDataException("Empty hardware cell "+cell);
            return Rectangle.FromLTRB(left,top,right+1,bottom+1);
        }

        private static Bitmap HardwareSprite(Bitmap atlas, Rectangle source, int width, int height, int shape=0, bool blue=false)
        {
            var sprite=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(sprite))
            using(var path=new GraphicsPath())
            using(var tint=new ImageAttributes())
            {
                if(shape==1)path.AddEllipse(0,0,width,height);
                else if(shape==2)path.AddPolygon(new[]{new PointF(0,height),new PointF(width/2f,0),new PointF(width,height)});
                else path.AddRectangle(new Rectangle(0,0,width,height));
                g.SetClip(path);
                if(shape==1)g.FillEllipse(Brushes.DarkSlateGray,2,2,width-4,height-4);
                else if(shape==2)g.FillPath(Brushes.SlateGray,path);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                if(blue)tint.SetColorMatrix(new ColorMatrix { Matrix00=0.55f,Matrix11=0.9f,Matrix22=1.5f,Matrix33=1,Matrix44=1 });
                g.DrawImage(atlas,new Rectangle(0,0,width,height),source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,tint);
            }
            return sprite;
        }

        private static void PrepareHardware()
        {
            if(HardwareSprites[0]!=null)return;
            try
            {
                using(var stream=typeof(WorldArt).Assembly.GetManifestResourceStream("JUMP_and_RUN.hazard-kit-v1.png"))
                using(var atlas=new Bitmap(stream ?? throw new InvalidDataException("Hazard atlas missing")))
                {
                    HardwareSprites[0]=HardwareSprite(atlas,HardwareCell(atlas,0),30,30,1);
                    var spike=HardwareCell(atlas,1);
                    HardwareSprites[1]=HardwareSprite(atlas,spike,24,22,2);
                    HardwareSprites[2]=HardwareSprite(atlas,spike,24,22,2);HardwareSprites[2].RotateFlip(RotateFlipType.Rotate180FlipNone);
                    HardwareSprites[3]=HardwareSprite(atlas,spike,26,26,2,true);HardwareSprites[3].RotateFlip(RotateFlipType.Rotate180FlipNone);
                    HardwareSprites[4]=HardwareSprite(atlas,HardwareCell(atlas,2),28,44);
                    HardwareSprites[5]=HardwareSprite(atlas,HardwareCell(atlas,3),44,44);
                }
                using(var stream=typeof(WorldArt).Assembly.GetManifestResourceStream("JUMP_and_RUN.mechanism-kit-v1.png"))
                using(var atlas=new Bitmap(stream ?? throw new InvalidDataException("Mechanism atlas missing")))
                {
                    HardwareSprites[8]=HardwareSprite(atlas,HardwareCell(atlas,0),26,90);
                    HardwareSprites[9]=HardwareSprite(atlas,HardwareCell(atlas,1),26,90);
                    HardwareSprites[6]=HardwareSprite(atlas,HardwareCell(atlas,2),38,12);
                    HardwareSprites[7]=HardwareSprite(atlas,HardwareCell(atlas,3),8,18);
                }
                for(int frame=0;frame<SawFrames.Length;frame++)
                {
                    var sprite=new Bitmap(30,30,PixelFormat.Format32bppPArgb);SawFrames[frame]=sprite;
                    using(var g=Graphics.FromImage(sprite))
                    using(var shape=new GraphicsPath())
                    {
                        shape.AddEllipse(0,0,30,30);g.SetClip(shape);
                        g.FillEllipse(Brushes.DarkSlateGray,2,2,26,26);
                        g.TranslateTransform(15,15);g.RotateTransform(frame*360f/SawFrames.Length);
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.DrawImage(HardwareSprites[0],new Rectangle(-15,-15,30,30));
                    }
                }
            }
            catch {DisposeHardware();throw;}
        }

        internal static void DrawHardware(Graphics g, RectangleF rect, HardwareStyle style, int frame=0)
        {
            if(!rect.IntersectsWith(g.VisibleClipBounds))return;
            PrepareHardware();
            Bitmap sprite=style==HardwareStyle.Saw?SawFrames[(frame%SawFrames.Length+SawFrames.Length)%SawFrames.Length]:HardwareSprites[(int)style];
            if(Math.Abs(rect.Width-sprite.Width)<0.01f && Math.Abs(rect.Height-sprite.Height)<0.01f)
                g.DrawImageUnscaled(sprite,(int)Math.Round(rect.Left),(int)Math.Round(rect.Top));
            else g.DrawImage(sprite,rect,new RectangleF(0,0,sprite.Width,sprite.Height),GraphicsUnit.Pixel);
        }

        private static void DisposeHardware()
        {
            for(int i=0;i<HardwareSprites.Length;i++){HardwareSprites[i]?.Dispose();HardwareSprites[i]=null;}
            for(int i=0;i<SawFrames.Length;i++){SawFrames[i]?.Dispose();SawFrames[i]=null;}
        }
    }
}
