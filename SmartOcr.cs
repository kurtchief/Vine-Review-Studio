using System.IO;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
namespace VineReviewStudio;
internal static class SmartOcr {
 public static string Read(PhotoLibrary library,byte[] bytes,string executable,CancellationToken ct){
 executable=Path.GetFullPath(executable);if(!File.Exists(executable)||!Path.GetFileName(executable).Equals("tesseract.exe",StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException("Choose an installed tesseract.exe.",executable);
 var key="ocr-eng-v1:"+File.GetLastWriteTimeUtc(executable).Ticks+":"+Convert.ToHexString(SHA256.HashData(bytes));var cached=library.MatchCache(key);if(cached!=null)return Encoding.UTF8.GetString(cached);
 var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".jpg");try{File.WriteAllBytes(path,bytes);var start=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var arg in new[]{path,"stdout","-l","eng","--psm","11"})start.ArgumentList.Add(arg);using var process=Process.Start(start)??throw new InvalidOperationException("Cannot start OCR.");var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(60));try{process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){if(!process.HasExited)process.Kill(true);process.WaitForExit();ct.ThrowIfCancellationRequested();throw new TimeoutException("OCR exceeded 60 seconds.");}if(process.ExitCode!=0)throw new InvalidOperationException(error.GetAwaiter().GetResult());var result=output.GetAwaiter().GetResult();library.SaveMatchCache(key,Encoding.UTF8.GetBytes(result));return result;}finally{File.Delete(path);}
 }
}
