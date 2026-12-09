using System.IO;
using System.Globalization;
using System.Text;
using System.Windows.Media.Imaging;
namespace VineReviewStudio;
internal static class SmartCapture {
 public static DateTime? Read(PhotoLibrary library,PhotoLibrary.Photo photo){
 var key="capture-v1:"+photo.Hash;var cached=library.MatchCache(key);if(cached!=null)return DateTime.TryParseExact(Encoding.UTF8.GetString(cached),"O",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out var d)?d:null;
 DateTime? result=null;try{using var stream=new MemoryStream(library.Bytes(photo.Hash,true));var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];if(frame.Metadata is BitmapMetadata meta){var value=meta.DateTaken;if(DateTime.TryParse(value,CultureInfo.CurrentCulture,DateTimeStyles.None,out var parsed)||DateTime.TryParseExact(value,"yyyy:MM:dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed))result=parsed;}}catch(Exception ex) when(ex is NotSupportedException or ArgumentException or IOException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
 library.SaveMatchCache(key,Encoding.UTF8.GetBytes(result?.ToString("O",CultureInfo.InvariantCulture)??""));return result;
 }
}
