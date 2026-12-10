using System.IO;
namespace VineReviewStudio;
internal static class SmartMatcher {
 internal sealed record Candidate(Order Product,double Score);
 internal sealed record Match(PhotoLibrary.Photo Photo,Candidate[] Candidates,DateTime? Captured=null,string Description="");
 public static List<Match> Run(PhotoLibrary library,Order[] orders,IProgress<string> progress,CancellationToken ct,string? visionModel=null,string? ocrPath=null,string? onnxPath=null,bool gpu=false,bool benchmark=false){
 using var vision=string.IsNullOrWhiteSpace(visionModel)?null:new SmartLocalVision(visionModel);
 using var encoder=string.IsNullOrWhiteSpace(onnxPath)?null:new SmartOnnx(onnxPath,gpu);
 float[] Features(byte[] bytes)=>encoder?.Encode(library,bytes)??SmartImageFeatures.Get(library,bytes);
 double Similarity(float[] a,float[] b)=>encoder==null?SmartImageFeatures.Similarity(a,b):SmartOnnx.Similarity(a,b);
 var references=new List<(Order Product,float[] Features,string? Hash)>();
 foreach(var order in orders){ct.ThrowIfCancellationRequested();if(!File.Exists(order.ThumbnailPath))continue;try{references.Add((order,Features(File.ReadAllBytes(order.ThumbnailPath)),null));}catch(Exception ex) when(ex is not OperationCanceledException){progress.Report("Reference unavailable: "+order.Title);}}
 foreach(var order in orders){foreach(var assigned in library.ForOrder(order)){ct.ThrowIfCancellationRequested();try{references.Add((order,Features(library.Bytes(assigned.Hash)),assigned.Hash));}catch(Exception ex) when(ex is not OperationCanceledException){progress.Report("Assigned reference unavailable: "+assigned.Name);}}}
 var counts=library.AssignmentCounts();var photos=library.Photos().Where(p=>benchmark?counts.GetValueOrDefault(p.Hash)>0:counts.GetValueOrDefault(p.Hash)==0).ToArray();var results=new List<Match>();int done=0;
 foreach(var photo in photos){ct.ThrowIfCancellationRequested();try{var bytes=library.Bytes(photo.Hash);var features=Features(bytes);var description=vision?.Describe(library,bytes,ct)??"";if(!string.IsNullOrWhiteSpace(ocrPath))description+=" "+SmartOcr.Read(library,bytes,ocrPath,ct);var captured=SmartCapture.Read(library,photo);var visual=references.Where(r=>r.Hash!=photo.Hash).GroupBy(r=>r.Product.Id).ToDictionary(g=>g.Key,g=>g.Max(r=>Similarity(features,r.Features)));var candidates=orders.Where(o=>visual.ContainsKey(o.Id)||!string.IsNullOrWhiteSpace(description)).Select(o=>new Candidate(o,DateScore(string.IsNullOrWhiteSpace(description)?visual.GetValueOrDefault(o.Id):.45*visual.GetValueOrDefault(o.Id)+.55*SmartLocalVision.TextScore(description,o),captured,o.OrderDate))).Where(c=>c.Score>0).OrderByDescending(c=>c.Score).Take(5).ToArray();results.Add(new Match(photo,candidates,captured,description));}catch(Exception ex) when(ex is not OperationCanceledException){if(encoder!=null||vision!=null||!string.IsNullOrWhiteSpace(ocrPath))throw new InvalidOperationException("Local vision analysis failed: "+ex.Message,ex);results.Add(new Match(photo,Array.Empty<Candidate>()));}progress.Report($"Analyzed {++done}/{photos.Length} unassigned photos");}
 return results;
 }
 static double DateScore(double visual,DateTime? capture,string orderDate){if(capture==null||!DateTime.TryParse(orderDate,out var ordered))return visual;var days=(capture.Value.Date-ordered.Date).TotalDays;if(days<0)return visual*.65;return visual*(.9+.1*Math.Exp(-days/60));}
}
