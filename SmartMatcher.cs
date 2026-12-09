using System.IO;
namespace VineReviewStudio;
internal static class SmartMatcher {
 internal sealed record Candidate(Order Product,double Score);
 internal sealed record Match(PhotoLibrary.Photo Photo,Candidate[] Candidates,DateTime? Captured=null);
 public static List<Match> Run(PhotoLibrary library,Order[] orders,IProgress<string> progress,CancellationToken ct){
 var references=new List<(Order Product,float[] Features)>();
 foreach(var order in orders){ct.ThrowIfCancellationRequested();if(!File.Exists(order.ThumbnailPath))continue;try{references.Add((order,SmartImageFeatures.Get(library,File.ReadAllBytes(order.ThumbnailPath))));}catch(Exception ex) when(ex is not OperationCanceledException){progress.Report("Reference unavailable: "+order.Title);}}
 var counts=library.AssignmentCounts();var photos=library.Photos().Where(p=>counts.GetValueOrDefault(p.Hash)==0).ToArray();var results=new List<Match>();int done=0;
 foreach(var photo in photos){ct.ThrowIfCancellationRequested();try{var features=SmartImageFeatures.Get(library,library.Bytes(photo.Hash));var candidates=references.Select(r=>new Candidate(r.Product,SmartImageFeatures.Similarity(features,r.Features))).OrderByDescending(c=>c.Score).Take(5).ToArray();results.Add(new Match(photo,candidates,SmartCapture.Read(library,photo)));}catch(Exception ex) when(ex is not OperationCanceledException){results.Add(new Match(photo,Array.Empty<Candidate>()));}progress.Report($"Analyzed {++done}/{photos.Length} unassigned photos");}
 return results;
 }
}
