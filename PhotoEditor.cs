using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace VineReviewStudio;
public sealed class PhotoEditor:Window {
 readonly string path;readonly BitmapSource source;readonly Image preview=new(){Stretch=Stretch.Uniform};
 readonly Slider brightness=new(){Minimum=-60,Maximum=60},contrast=new(){Minimum=.5,Maximum=1.5,Value=1},warmth=new(){Minimum=-35,Maximum=35};
 readonly Slider crop=new(){Minimum=0,Maximum=20},sharpness=new(){Minimum=0,Maximum=1};
 readonly Slider denoise=new(){Minimum=0,Maximum=1};
 int angle;BitmapSource? rendered;
 public PhotoEditor(string path){this.path=path;Title="Photo editor";Width=1050;Height=750;WindowStartupLocation=WindowStartupLocation.CenterOwner;
 var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.UriSource=new Uri(path);bitmap.EndInit();source=new FormatConvertedBitmap(bitmap,PixelFormats.Bgr24,null,0);
 var layout=new DockPanel{Margin=new Thickness(18)};var tools=new StackPanel{Width=245,Margin=new Thickness(0,0,18,0)};DockPanel.SetDock(tools,Dock.Left);layout.Children.Add(tools);layout.Children.Add(preview);Content=layout;
 tools.Children.Add(new TextBlock{Text="Adjust photo",FontSize=24,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,20)});
 foreach(var pair in new[]{("Brightness",brightness),("Contrast",contrast),("Warmth",warmth),("Crop edges (%)",crop),("Sharpen",sharpness),("Noise reduction",denoise)}){tools.Children.Add(new TextBlock{Text=pair.Item1});tools.Children.Add(pair.Item2);pair.Item2.Margin=new Thickness(0,8,0,20);pair.Item2.ValueChanged+=(_,_)=>Render();}
 void Button(string label,Action action){var b=new Button{Content=label,Padding=new Thickness(12),Margin=new Thickness(0,0,0,8)};b.Click+=(_,_)=>action();tools.Children.Add(b);}
 Button("Rotate left",()=>{angle=(angle+270)%360;Render();});Button("Rotate right",()=>{angle=(angle+90)%360;Render();});Button("Reset",()=>{angle=0;brightness.Value=0;contrast.Value=1;warmth.Value=0;crop.Value=0;sharpness.Value=0;denoise.Value=0;Render();});Button("Save edited copy",SaveCopy);Button("Cancel",()=>Close());Render();}
 void Render(){int stride=source.PixelWidth*3;var pixels=new byte[stride*source.PixelHeight];source.CopyPixels(pixels,stride,0);byte Adjust(double v)=>(byte)Math.Clamp(Math.Round(v),0,255);for(int i=0;i<pixels.Length;i+=3){pixels[i]=Adjust((pixels[i]-128)*contrast.Value+128+brightness.Value-warmth.Value);pixels[i+1]=Adjust((pixels[i+1]-128)*contrast.Value+128+brightness.Value);pixels[i+2]=Adjust((pixels[i+2]-128)*contrast.Value+128+brightness.Value+warmth.Value);}if(denoise.Value>0){var original=(byte[])pixels.Clone();for(int y=1;y<source.PixelHeight-1;y++)for(int x=3;x<stride-3;x++){int i=y*stride+x;double sum=0;for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)sum+=original[i+dy*stride+dx*3];pixels[i]=Adjust(original[i]*(1-denoise.Value)+sum/9*denoise.Value);}}if(sharpness.Value>0){var original=(byte[])pixels.Clone();for(int y=1;y<source.PixelHeight-1;y++)for(int x=3;x<stride-3;x++){int i=y*stride+x;pixels[i]=Adjust(original[i]+sharpness.Value*(4*original[i]-original[i-3]-original[i+3]-original[i-stride]-original[i+stride]));}}BitmapSource adjusted=BitmapSource.Create(source.PixelWidth,source.PixelHeight,96,96,PixelFormats.Bgr24,null,pixels,stride);if(crop.Value>0){int x=(int)(adjusted.PixelWidth*crop.Value/100),y=(int)(adjusted.PixelHeight*crop.Value/100);adjusted=new CroppedBitmap(adjusted,new Int32Rect(x,y,adjusted.PixelWidth-2*x,adjusted.PixelHeight-2*y));}rendered=angle==0?adjusted:new TransformedBitmap(adjusted,new RotateTransform(angle));preview.Source=rendered;}
 public string? SavedPath{get;private set;}
 void SaveCopy(){try{if(rendered is null)return;var output=Path.Combine(Path.GetDirectoryName(path)!,Path.GetFileNameWithoutExtension(path)+"-edit-"+Guid.NewGuid().ToString("N")[..8]+".jpg");var encoder=new JpegBitmapEncoder{QualityLevel=92};encoder.Frames.Add(BitmapFrame.Create(rendered,null,null,null));using(var stream=File.Create(output))encoder.Save(stream);SavedPath=output;DialogResult=true;}catch(Exception ex){MessageBox.Show(ex.Message);}}
}