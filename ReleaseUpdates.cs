using System.Net.Http;
using System.Text.Json;
namespace VineReviewStudio;
public static class ReleaseUpdates {
 public static async Task<(Version Version,string Url)?> CheckAsync(CancellationToken ct){
 using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(20)};http.DefaultRequestHeaders.UserAgent.ParseAdd("VineReviewStudio/0.1");
 using var response=await http.GetAsync("https://api.github.com/repos/kurtchief/Vine-Review-Studio/releases/latest",ct);if(response.StatusCode==System.Net.HttpStatusCode.NotFound)return null;response.EnsureSuccessStatusCode();
 using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));var tag=json.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v');if(!Version.TryParse(tag,out var version))return null;
 var current=typeof(ReleaseUpdates).Assembly.GetName().Version??new Version(0,1,0);if(version<=new Version(current.Major,current.Minor,current.Build))return null;
 return (version,"https://github.com/kurtchief/Vine-Review-Studio/releases/latest");
 }
}