using System.Text.RegularExpressions;
namespace VineReviewStudio;
public static class AmazonClipboard {
 public static List<Order> Parse(string text){
 var result=new List<Order>();foreach(var line in text.Split('\n')){
 var match=Regex.Match(line,@"https?://(?:www\.)?amazon\.com/(?:[^\s/]+/)?(?:dp|gp/product)/([A-Z0-9]{10})(?![A-Z0-9])",RegexOptions.IgnoreCase);
 if(!match.Success)continue;var asin=match.Groups[1].Value.ToUpperInvariant();if(result.Any(o=>o.Asin==asin))continue;var title=line[..match.Index].Trim(' ','\t','-','|');result.Add(new Order{Asin=asin,Title=string.IsNullOrWhiteSpace(title)?"Amazon product "+asin:title});
 }return result;
 }
}