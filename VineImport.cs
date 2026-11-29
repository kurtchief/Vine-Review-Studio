using System.Text.Json;
using System.Text.RegularExpressions;
namespace VineReviewStudio;
public static class VineImport {
 // Explicit user-supplied export; no automated Amazon requests.
 public static List<Order> Parse(string json){
 using var doc=JsonDocument.Parse(json);if(doc.RootElement.ValueKind!=JsonValueKind.Array)throw new FormatException("Expected a JSON array of products.");
 var result=new List<Order>();foreach(var item in doc.RootElement.EnumerateArray()){
 string Read(string key)=>item.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
 var asin=Read("asin").Trim().ToUpperInvariant();var title=Read("title").Trim();
 if(!Regex.IsMatch(asin,"^[A-Z0-9]{10}$")||title.Length==0)throw new FormatException("Each product requires a title and valid ASIN.");
 result.Add(new Order{Asin=asin,Title=title,Details=Read("details")});}return result;
 }
}