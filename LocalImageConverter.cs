using System.IO;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;
namespace VineReviewStudio;
public sealed class LocalImageConverter:IValueConverter {
 public object? Convert(object value,Type targetType,object parameter,CultureInfo culture){try{if(value is not string path||!File.Exists(path))return null;var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.UriSource=new Uri(path);image.DecodePixelWidth=360;image.EndInit();image.Freeze();return image;}catch{return null;}}
 public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>throw new NotSupportedException();
}