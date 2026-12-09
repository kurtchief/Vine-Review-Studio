using System.IO;
namespace VineReviewStudio;
internal static class SmartMatcher {
 internal sealed record Candidate(Order Product,double Score);
 internal sealed record Match(PhotoLibrary.Photo Photo,Candidate[] Candidates,DateTime? Captured=null);
 public static List<Match> Run(PhotoLibrary library,Order[] orders,IProgress<string> progress,CancellationToken ct){
 var references=new List<(Order Product,float[] Features)>();
 foreach(var order in orders){ct.ThrowIfCancellationRequested();if(!File.Exists(order.ThumbnailPath))continue;try{references.Add((order,SmartImageFeatures.Get(library,File.ReadAllBytes(order.ThumbnailPath))));}catch(Exception ex) when(ex is not OperationCanceledException){progress.Report("Reference unavailable: "+order.Title);}}
 foreach(var order in orders){foreach(var assigned in library.ForOrder(order)){ct.ThrowIfCancellationRequested();try{references.Add((order,SmartImageFeatures.Get(library,library.Bytes(assigned.Hash))));}catch(Exception ex) when(ex is not OperationCanceledException){progress.Report("Assigned reference unavailable: "+assigned.Name);}}}
 var counts=library.AssignmentCounts();var photos=library.Photos().Where(p=>counts.GetValueOrDefault(p.Hash)==0).ToArray();var results=new List<Match>();int done=0;
 foreach(var photo in photos){ct.ThrowIfCancellationRequested();try{var features=SmartImageFeatures.Get(library,library.Bytes(photo.Hash));var captured=SmartCapture.Read(library,photo);var candidates=references.Select(r=>new Candidate(r.Product,DateScore(SmartImageFeatures.Similarity(features,r.Features),captured,r.Product.OrderDate))).GroupBy(c=>c.Product.Id).Select(g=>g.OrderByDescending(c=>c.Score).First()).OrderByDescending(c=>c.Score).Take(5).ToArray();results.Add(new Match(photo,candidates,captured));}catch(Exception ex) when(ex is not OperationCanceledException){results.Add(new Match(photo,Array.Empty<Candidate>()));}progress.Report($"Analyzed {++done}/{photos.Length} unassigned photos");}
 return results;
 }
 static double DateScore(double visual,DateTime? capture,string orderDate){if(capture==null||!DateTime.TryParse(orderDate,out var ordered))return visual;var days=(capture.Value.Date-ordered.Date).TotalDays;if(days<0)return visual*.65;return visual*(.9+.1*Math.Exp(-days/60));}
}
