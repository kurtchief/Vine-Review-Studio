using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace VineReviewStudio;
internal static class SmartImageFeatures {
 public static float[] Get(PhotoLibrary library,byte[] bytes){
 var key="visual-v1:"+Convert.ToHexString(SHA256.HashData(bytes));var cached=library.MatchCache(key);if(cached!=null&&cached.Length==112*4){var f=new float[112];Buffer.BlockCopy(cached,0,f,0,cached.Length);return f;}
 using var stream=new MemoryStream(bytes);var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];var resized=new TransformedBitmap(frame,new ScaleTransform(64.0/frame.PixelWidth,64.0/frame.PixelHeight));var bitmap=new FormatConvertedBitmap(resized,PixelFormats.Bgra32,null,0);int w=bitmap.PixelWidth,h=bitmap.PixelHeight;var pixels=new byte[w*h*4];bitmap.CopyPixels(pixels,w*4,0);var result=new float[112];
 for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=(y*w+x)*4;int b=pixels[i],g=pixels[i+1],r=pixels[i+2];if(Math.Min(r,Math.Min(g,b))>235)continue;int cell=Math.Min(3,y*4/h)*4+Math.Min(3,x*4/w);result[(r/64)*16+(g/64)*4+b/64]++;result[64+cell*3]+=r/255f;result[65+cell*3]+=g/255f;result[66+cell*3]+=b/255f;}
 Normalize(result,0,64);Normalize(result,64,48);var data=new byte[result.Length*4];Buffer.BlockCopy(result,0,data,0,data.Length);library.SaveMatchCache(key,data);return result;
 }
 static void Normalize(float[] a,int start,int count){double n=0;for(int i=start;i<start+count;i++)n+=a[i]*a[i];if(n>0)for(int i=start;i<start+count;i++)a[i]/=(float)Math.Sqrt(n);}
 public static double Similarity(float[] a,float[] b){double score=0;for(int i=0;i<a.Length;i++)score+=a[i]*b[i]*(i<64?.7:.3);return Math.Clamp(score,0,1);}
}
