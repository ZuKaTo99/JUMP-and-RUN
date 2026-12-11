using Microsoft.Maui.Graphics;
using Rect=System.Drawing.RectangleF;
namespace JumpRun.Mobile;
internal sealed class AssetImage
{
    internal IImage Image;
    internal object Native;
    internal int Width,Height;
    internal Rect[] Cells;
}
internal sealed class Assets : IDisposable
{
    internal static readonly string[] Environments={"neon-city-panorama-v1.png","maintenance-factory-panorama-v1.png","overgrown-ruins-panorama-v1.png","crystal-mine-panorama-v1.png","frozen-station-panorama-v1.png","storm-station-panorama-v1.png","volcanic-foundry-panorama-v1.png","orbital-hangar-panorama-v1.png"};
    private readonly Dictionary<string,AssetImage> images=new();
    private readonly Dictionary<int,IImage> skins=new();
    internal AssetImage this[string name]=>images[name];
    internal async Task Load()
    {
        foreach(string name in Environments.Concat(new[]{"runner-robot-v1.png","platform-kit-v1.png","pickup-kit-v1.png","hazard-kit-v1.png","mechanism-kit-v1.png"}))
        {
            using var stream=await FileSystem.OpenAppPackageFileAsync(name);
            using var buffer=new MemoryStream();await stream.CopyToAsync(buffer);
            var bytes=buffer.ToArray();var loaded=await Task.Run(()=>NativeImage.Decode(bytes));
            int columns=name.StartsWith("runner")?4:name.Contains("platform")||Environments.Contains(name)?1:2;
            int rows=name.Contains("platform")?4:columns==1?1:2;
            loaded.Image.Cells=new Rect[columns*rows];
            for(int i=0;i<loaded.Image.Cells.Length;i++)
                loaded.Image.Cells[i]=columns==1 && rows==1?new Rect(0,0,loaded.Image.Width,loaded.Image.Height):Bounds(loaded.Pixels,loaded.Image.Width,loaded.Image.Height,i%columns,i/columns,columns,rows,name.Contains("platform"));
            images.Add(name,loaded.Image);
        }
    }
    private static Rect Bounds(int[] pixels,int width,int height,int col,int row,int columns,int rows,bool rail)
    {
        int x0=col*width/columns,y0=row*height/rows,x1=(col+1)*width/columns,y1=(row+1)*height/rows;
        int left=x1,right=x0,top=y1,bottom=y0;
        for(int y=y0;y<y1;y++)
        {
            int opaque=0;
            for(int x=x0;x<x1;x++)if((uint)pixels[y*width+x]>>24>=(rail?220u:64u))opaque++;
            if(rail && opaque<width*.65f)continue;
            for(int x=x0;x<x1;x++)if((uint)pixels[y*width+x]>>24>=(rail?220u:64u))
            {left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
        }
        if(right<=left || bottom<=top)throw new InvalidDataException("Empty texture cell");
        return Rect.FromLTRB(left,top,right+1,bottom+1);
    }
    internal IImage Runner(int argb)
    {
        if(skins.TryGetValue(argb,out var cached))return cached;
        if(skins.Count>=3){int key=skins.Keys.First();skins[key].Dispose();skins.Remove(key);}
        var image=NativeImage.Tint(images["runner-robot-v1.png"].Native,argb);skins.Add(argb,image);return image;
    }
    internal void DrawCell(ICanvas canvas,string name,int cell,Rect dest,bool fit=false,bool flip=false,int? tint=null)
    {
        var asset=images[name];var source=asset.Cells[cell];
        if(fit)
        {
            float scale=Math.Min(dest.Width/source.Width,dest.Height/source.Height);
            float w=source.Width*scale,h=source.Height*scale;dest=new Rect(dest.X+(dest.Width-w)/2,dest.Bottom-h,w,h);
        }
        DrawRegion(canvas,tint.HasValue?Runner(tint.Value):asset.Image,source,dest,flip);
    }
    private static void DrawRegion(ICanvas canvas,IImage image,Rect source,Rect dest,bool flip=false)
    {
        canvas.SaveState();canvas.ClipRectangle(dest.X,dest.Y,dest.Width,dest.Height);
        if(flip){canvas.Translate(dest.Left+dest.Right,0);canvas.Scale(-1,1);}
        float sx=dest.Width/source.Width,sy=dest.Height/source.Height;
        canvas.DrawImage(image,dest.X-source.X*sx,dest.Y-source.Y*sy,image.Width*sx,image.Height*sy);
        canvas.RestoreState();
    }
    internal void Rail(ICanvas canvas,Rect dest,int row)
    {
        var asset=images["platform-kit-v1.png"];var source=asset.Cells[row];float cap=Math.Min(12,dest.Width/4),sc=source.Height*.7f;
        DrawRegion(canvas,asset.Image,new Rect(source.X,source.Y,sc,source.Height),new Rect(dest.X,dest.Y,cap,dest.Height));
        DrawRegion(canvas,asset.Image,new Rect(source.Right-sc,source.Y,sc,source.Height),new Rect(dest.Right-cap,dest.Y,cap,dest.Height));
        for(float x=dest.X+cap;x<dest.Right-cap;x+=96)
        {
            float w=Math.Min(96,dest.Right-cap-x);
            DrawRegion(canvas,asset.Image,new Rect(source.X+sc,source.Y,(source.Width-sc*2)*w/96,source.Height),new Rect(x,dest.Y,w,dest.Height));
        }
    }
    public void Dispose(){foreach(var image in skins.Values)image.Dispose();foreach(var image in images.Values)image.Image.Dispose();skins.Clear();images.Clear();}
}
