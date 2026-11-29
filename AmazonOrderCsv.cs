using System.IO;
using System.Globalization;
using Microsoft.VisualBasic.FileIO;
namespace VineReviewStudio;
public static class AmazonOrderCsv {
 public static List<Order> Read(string path){
 using var parser=new TextFieldParser(path);parser.SetDelimiters(",");parser.HasFieldsEnclosedInQuotes=true;
 var headers=parser.ReadFields()??throw new FormatException("Missing CSV headers.");
 string Normalize(string x)=>new string(x.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
 int Index(params string[] names)=>Array.FindIndex(headers,h=>names.Contains(Normalize(h)));
 int asin=Index("asin","productasin"),title=Index("productname","producttitle","title","itemname"),date=Index("orderdate","dateordered"),etv=Index("estimatedtaxvalue","estimatedtaxablevalue","etv"),id=Index("orderid","ordernumber");
 if(asin<0||title<0)throw new FormatException("CSV must contain ASIN and product name columns.");
 var result=new List<Order>();
 while(!parser.EndOfData){var row=parser.ReadFields()??Array.Empty<string>();string Cell(int i)=>i>=0&&i<row.Length?row[i].Trim():"";
 var a=Cell(asin).ToUpperInvariant();if(!System.Text.RegularExpressions.Regex.IsMatch(a,"^[A-Z0-9]{10}$")||Cell(title).Length==0)continue;
 var d=DateTimeOffset.TryParse(Cell(date),CultureInfo.GetCultureInfo("en-US"),DateTimeStyles.None,out var parsed)?parsed.ToString("yyyy-MM-dd"):"";
 var value=decimal.TryParse(Cell(etv),NumberStyles.Currency,CultureInfo.GetCultureInfo("en-US"),out var amount)?amount.ToString(CultureInfo.InvariantCulture):"";
 result.Add(new Order{Asin=a,Title=Cell(title),OrderDate=d,Etv=value,AmazonOrderId=Cell(id)});
 }return result;
 }
}