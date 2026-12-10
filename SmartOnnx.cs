using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
namespace VineReviewStudio;
internal sealed class SmartOnnx:IDisposable {
 readonly InferenceSession session;readonly string fingerprint,input,output;readonly int size;
 public string Provider {get;}
 public string? ProviderNotice {get;}
 internal sealed record SessionChoice<T>(T Session,string Provider,string? Notice);
 public SmartOnnx(string path,bool gpu){
 using(var stream=File.OpenRead(path))fingerprint=Convert.ToHexString(SHA256.HashData(stream));
 var selected=CreateSession(gpu,
  ()=>{using var options=new SessionOptions{EnableMemoryPattern=false,ExecutionMode=ExecutionMode.ORT_SEQUENTIAL};options.AppendExecutionProvider_DML(0);return new InferenceSession(path,options);},
  ()=>new InferenceSession(path));
 session=selected.Session;Provider=selected.Provider;ProviderNotice=selected.Notice;
 try{if(session.InputMetadata.Count!=1)throw new InvalidDataException("Use a standalone CLIP image encoder with one pixel_values input.");var item=session.InputMetadata.First();input=item.Key;var dims=item.Value.Dimensions;if(item.Value.ElementType!=typeof(float)||dims.Length!=4||dims[1]!=3||dims[2]!=dims[3]||dims[2]<32||dims[2]>1024)throw new InvalidDataException("Expected float NCHW image input with fixed square dimensions.");size=dims[2];output=session.OutputMetadata.ContainsKey("image_embeds")?"image_embeds":session.OutputMetadata.Count==1?session.OutputMetadata.First().Key:throw new InvalidDataException("Expected image_embeds output.");}catch{session.Dispose();throw;}
 }
 internal static SessionChoice<T> CreateSession<T>(bool useDirectMl,Func<T> directMl,Func<T> cpu){
  if(!useDirectMl)return new SessionChoice<T>(cpu(),"CPU",null);
  try{return new SessionChoice<T>(directMl(),"DirectML",null);}
  catch(Exception error)when(IsProviderInitializationFailure(error)){
   return new SessionChoice<T>(cpu(),"CPU","DirectML unavailable; using CPU fallback. "+error.Message);
  }
 }
 static bool IsProviderInitializationFailure(Exception error){
  for(Exception? current=error;current is not null;current=current.InnerException)
   if(current is OnnxRuntimeException or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or TypeLoadException)return true;
  return false;
 }
 public float[] Encode(PhotoLibrary library,byte[] bytes){
 var key="clip-nchw-v2:"+fingerprint+":"+Convert.ToHexString(SHA256.HashData(bytes));var cached=library.MatchCache(key);if(cached!=null&&cached.Length>=4&&cached.Length%4==0){var a=new float[cached.Length/4];Buffer.BlockCopy(cached,0,a,0,cached.Length);if(Valid(a))return a;}
 using var stream=new MemoryStream(bytes);var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];if(frame.PixelWidth<=0||frame.PixelHeight<=0)throw new InvalidDataException("Image has invalid dimensions.");int side=Math.Min(frame.PixelWidth,frame.PixelHeight);var crop=new CroppedBitmap(frame,new System.Windows.Int32Rect((frame.PixelWidth-side)/2,(frame.PixelHeight-side)/2,side,side));var scaled=new TransformedBitmap(crop,new ScaleTransform((double)size/side,(double)size/side));var bitmap=new FormatConvertedBitmap(scaled,PixelFormats.Rgb24,null,0);if(bitmap.PixelWidth!=size||bitmap.PixelHeight!=size)throw new InvalidDataException("Unexpected resized dimensions.");var pixels=new byte[size*size*3];bitmap.CopyPixels(pixels,size*3,0);var tensor=new DenseTensor<float>(new[]{1,3,size,size});float[] mean={.48145466f,.4578275f,.40821073f},std={.26862954f,.26130258f,.27577711f};for(int y=0;y<size;y++)for(int x=0;x<size;x++)for(int c=0;c<3;c++)tensor[0,c,y,x]=(pixels[(y*size+x)*3+c]/255f-mean[c])/std[c];using var result=session.Run(new[]{NamedOnnxValue.CreateFromTensor(input,tensor)});var embedding=result.First(x=>x.Name==output).AsTensor<float>();if(embedding.Rank!=2||embedding.Dimensions[0]!=1||embedding.Dimensions[1]<=0)throw new InvalidDataException("Expected one pooled [1,D] image embedding.");var values=embedding.ToArray();if(!Valid(values))throw new InvalidDataException("Model returned an empty or non-finite image embedding.");double norm=Math.Sqrt(values.Sum(x=>(double)x*x));for(int i=0;i<values.Length;i++)values[i]/=(float)norm;var data=new byte[values.Length*sizeof(float)];Buffer.BlockCopy(values,0,data,0,data.Length);library.SaveMatchCache(key,data);return values;
 }
 static bool Valid(float[] values){if(values.Length==0||values.Any(x=>!float.IsFinite(x)))return false;var norm=Math.Sqrt(values.Sum(x=>(double)x*x));return double.IsFinite(norm)&&norm>0;}
 public static double Similarity(float[] a,float[] b){if(a.Length!=b.Length)return 0;double sum=0;for(int i=0;i<a.Length;i++)sum+=(double)a[i]*b[i];return Math.Clamp(sum,0,1);}
 public void Dispose()=>session.Dispose();
}
