using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
namespace VineReviewStudio;
public sealed class PhotoLibrary {
 readonly string root,folder;
 public PhotoLibrary(string root){this.root=root;folder=Path.Combine(root,"photo-library");Directory.CreateDirectory(folder);}
 public sealed record Photo(string Hash,string Name,string Source,DateTimeOffset Imported,string Original,string Preview);
 public IEnumerable<Photo> Photos(){foreach(var path in Directory.GetFiles(folder,"*.json")){var p=JsonSerializer.Deserialize<Photo>(File.ReadAllText(path));if(p!=null&&File.Exists(Path.Combine(folder,p.Preview)))yield return p;}}
 public string Preview(Photo p)=>Path.Combine(folder,p.Preview);
 public Photo Add(byte[] bytes,string name,string source){
 var hash=Convert.ToHexString(SHA256.HashData(bytes));var manifest=Path.Combine(folder,hash+".json");
 if(File.Exists(manifest))return JsonSerializer.Deserialize<Photo>(File.ReadAllText(manifest))!;
 var ext=Path.GetExtension(name);if(ext.Length>10||ext.Any(c=>!char.IsLetterOrDigit(c)&&c!='.'))ext=".img";
 var p=new Photo(hash,Path.GetFileName(name),source,DateTimeOffset.UtcNow,hash+".original"+ext,hash+".jpg");
 File.WriteAllBytes(Path.Combine(folder,p.Original),bytes);PhotoProcessor.SaveJpeg(bytes,Preview(p));
 File.WriteAllText(manifest+".tmp",JsonSerializer.Serialize(p));File.Move(manifest+".tmp",manifest,true);return p;
 }
 public bool Assigned(Photo p,Order o)=>File.Exists(Path.Combine(root,o.Id.ToString(),p.Hash+".jpg"));
 public void Assign(Photo p,Order o){
 var dest=Path.Combine(root,o.Id.ToString());var originals=Path.Combine(dest,"originals");Directory.CreateDirectory(originals);
 var original=Path.Combine(originals,p.Hash+Path.GetExtension(p.Original));if(!File.Exists(original))File.Copy(Path.Combine(folder,p.Original),original);
 var output=Path.Combine(dest,p.Hash+".jpg");if(!File.Exists(output))File.Copy(Preview(p),output);
 }
 public void ImportExisting(IEnumerable<Order> orders){foreach(var o in orders){var originals=Path.Combine(root,o.Id.ToString(),"originals");if(!Directory.Exists(originals))continue;foreach(var path in Directory.GetFiles(originals)){var hash=Path.GetFileNameWithoutExtension(path);if(!File.Exists(Path.Combine(root,o.Id.ToString(),hash+".jpg")))continue;Add(File.ReadAllBytes(path),Path.GetFileName(path),"Existing product");}}}
}
