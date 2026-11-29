using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace VineReviewStudio;
public static class PhotoProcessor {
 public static void SaveJpeg(byte[] bytes,string output){
 using var stream=new MemoryStream(bytes);
 var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
 BitmapSource source=frame;
 int orientation=1;
 try{if(frame.Metadata is BitmapMetadata meta && meta.GetQuery("/app1/ifd/{ushort=274}") is ushort value)orientation=value;}catch(NotSupportedException){}catch(ArgumentException){}
 var transform=orientation switch{2=>new ScaleTransform(-1,1) as Transform,3=>new RotateTransform(180),4=>new ScaleTransform(1,-1),5=>new MatrixTransform(0,1,1,0,0,0),6=>new RotateTransform(90),7=>new MatrixTransform(0,-1,-1,0,0,0),8=>new RotateTransform(270),_=>Transform.Identity};
 if(orientation>=2&&orientation<=8)source=new TransformedBitmap(source,transform);
 double scale=Math.Min(1,2400.0/Math.Max(source.PixelWidth,source.PixelHeight));
 if(scale<1)source=new TransformedBitmap(source,new ScaleTransform(scale,scale));
 source=new FormatConvertedBitmap(source,PixelFormats.Bgr24,null,0);
 int stride=source.PixelWidth*3;var pixels=new byte[stride*source.PixelHeight];source.CopyPixels(pixels,stride,0);
 // Conservative exposure correction, preserving relative color and visible defects.
 double mean=0;for(int i=0;i<pixels.Length;i+=3)mean+=.0722*pixels[i]+.7152*pixels[i+1]+.2126*pixels[i+2];
 mean/=pixels.Length/3;double gamma=mean<100?0.90:mean>190?1.08:1;
 var lut=Enumerable.Range(0,256).Select(v=>(byte)Math.Clamp(Math.Round(255*Math.Pow(v/255.0,gamma)),0,255)).ToArray();
 for(int i=0;i<pixels.Length;i++)pixels[i]=lut[pixels[i]];
 var cleaned=BitmapSource.Create(source.PixelWidth,source.PixelHeight,96,96,PixelFormats.Bgr24,null,pixels,stride);
 var encoder=new JpegBitmapEncoder{QualityLevel=92};encoder.Frames.Add(BitmapFrame.Create(cleaned));
 var temp=output+".tmp";try{using(var target=File.Create(temp))encoder.Save(target);File.Move(temp,output,true);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
}