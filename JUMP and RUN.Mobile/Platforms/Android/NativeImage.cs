using Android.Graphics;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;
namespace JumpRun.Mobile;
internal static class NativeImage
{
    internal static (AssetImage Image,int[] Pixels) Decode(byte[] bytes)
    {
        var bitmap=BitmapFactory.DecodeByteArray(bytes,0,bytes.Length)??throw new InvalidDataException("Cannot decode PNG");
        var pixels=new int[bitmap.Width*bitmap.Height];bitmap.GetPixels(pixels,0,bitmap.Width,0,0,bitmap.Width,bitmap.Height);
        return (new AssetImage {Image=new PlatformImage(bitmap),Native=bitmap,Width=bitmap.Width,Height=bitmap.Height},pixels);
    }
    internal static IImage Tint(object source,int argb)
    {
        var original=(Bitmap)source;var bitmap=Bitmap.CreateBitmap(original.Width,original.Height,Bitmap.Config.Argb8888);
        var color=System.Drawing.Color.FromArgb(argb);
        using var canvas=new Canvas(bitmap);using var paint=new Android.Graphics.Paint {FilterBitmap=true};
        using var matrix=new ColorMatrix(new[]{.4f+.6f*color.R/255f,0,0,0,0,0,.4f+.6f*color.G/255f,0,0,0,0,0,.4f+.6f*color.B/255f,0,0,0,0,0,1,0});
        using var filter=new ColorMatrixColorFilter(matrix);paint.SetColorFilter(filter);canvas.DrawBitmap(original,0,0,paint);
        return new PlatformImage(bitmap);
    }
}
