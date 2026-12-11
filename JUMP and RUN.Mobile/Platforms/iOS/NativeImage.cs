using UIKit;
using CoreGraphics;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;
using System.Runtime.InteropServices;
namespace JumpRun.Mobile;
internal static class NativeImage
{
    internal static (AssetImage Image,int[] Pixels) Decode(byte[] bytes)
    {
        using var data=Foundation.NSData.FromArray(bytes);var image=UIImage.LoadFromData(data)??throw new InvalidDataException("Cannot decode PNG");
        int width=(int)image.CGImage.Width,height=(int)image.CGImage.Height;byte[] rgba=Pixels(image);
        var argb=new int[width*height];for(int i=0;i<argb.Length;i++)argb[i]=(rgba[i*4+3]<<24)|(rgba[i*4]<<16)|(rgba[i*4+1]<<8)|rgba[i*4+2];
        return (new AssetImage {Image=new PlatformImage(image),Native=image,Width=width,Height=height},argb);
    }
    private static byte[] Pixels(UIImage image)
    {
        int w=(int)image.CGImage.Width,h=(int)image.CGImage.Height;var bytes=new byte[w*h*4];var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
        try{using var space=CGColorSpace.CreateDeviceRGB();using var context=new CGBitmapContext(pin.AddrOfPinnedObject(),w,h,8,w*4,space,CGImageAlphaInfo.PremultipliedLast);context.DrawImage(new CGRect(0,0,w,h),image.CGImage);}
        finally{pin.Free();}return bytes;
    }
    internal static IImage Tint(object source,int argb)
    {
        var original=(UIImage)source;var bytes=Pixels(original);var color=System.Drawing.Color.FromArgb(argb);
        for(int i=0;i<bytes.Length;i+=4){bytes[i]=(byte)(bytes[i]*(.4f+.6f*color.R/255));bytes[i+1]=(byte)(bytes[i+1]*(.4f+.6f*color.G/255));bytes[i+2]=(byte)(bytes[i+2]*(.4f+.6f*color.B/255));}
        var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
        try
        {
            using var space=CGColorSpace.CreateDeviceRGB();int w=(int)original.CGImage.Width,h=(int)original.CGImage.Height;
            using var context=new CGBitmapContext(pin.AddrOfPinnedObject(),w,h,8,w*4,space,CGImageAlphaInfo.PremultipliedLast);
            using var cg=context.ToImage();return new PlatformImage(UIImage.FromImage(cg));
        }
        finally{pin.Free();}
    }
}
