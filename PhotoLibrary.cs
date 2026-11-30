using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace VineReviewStudio;
public sealed class PhotoLibrary {
 readonly string root,folder;
 public PhotoLibrary(string root){this.root=root;folder=Path.Combine(root,"photo-library");Directory.CreateDirectory(folder);using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="CREATE TABLE IF NOT EXISTS library_photos(hash TEXT PRIMARY KEY,name TEXT NOT NULL,source TEXT NOT NULL,imported TEXT NOT NULL,original TEXT NOT NULL,preview TEXT NOT NULL); CREATE TABLE IF NOT EXISTS library_photo_assignments(hash TEXT NOT NULL,order_id TEXT NOT NULL,PRIMARY KEY(hash,order_id),FOREIGN KEY(hash) REFERENCES library_photos(hash) ON DELETE CASCADE);";cmd.ExecuteNonQuery();
 foreach(var path in Directory.GetFiles(folder,"*.json")){var p=JsonSerializer.Deserialize<Photo>(File.ReadAllText(path));if(p!=null&&File.Exists(Preview(p))&&File.Exists(Path.Combine(folder,p.Original))){Insert(c,p);File.Move(path,path+".migrated",true);}}
 }
 SqliteConnection Open(){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(root,"vine.db"),ForeignKeys=true}.ToString());c.Open();return c;}
 public sealed record Photo(string Hash,string Name,string Source,DateTimeOffset Imported,string Original,string Preview);
 static Photo Read(SqliteDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),DateTimeOffset.Parse(r.GetString(3),System.Globalization.CultureInfo.InvariantCulture),r.GetString(4),r.GetString(5));
 static void Insert(SqliteConnection c,Photo p){using var cmd=c.CreateCommand();cmd.CommandText="INSERT OR IGNORE INTO library_photos(hash,name,source,imported,original,preview) VALUES($h,$n,$s,$i,$o,$p)";cmd.Parameters.AddWithValue("$h",p.Hash);cmd.Parameters.AddWithValue("$n",p.Name);cmd.Parameters.AddWithValue("$s",p.Source);cmd.Parameters.AddWithValue("$i",p.Imported.ToString("O"));cmd.Parameters.AddWithValue("$o",p.Original);cmd.Parameters.AddWithValue("$p",p.Preview);cmd.ExecuteNonQuery();}
 public IEnumerable<Photo> Photos(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT hash,name,source,imported,original,preview FROM library_photos";using var reader=cmd.ExecuteReader();var items=new List<Photo>();while(reader.Read())items.Add(Read(reader));return items;}
 public string Preview(Photo p)=>Path.Combine(folder,p.Preview);
 public Photo Add(byte[] bytes,string name,string source){
 var hash=Convert.ToHexString(SHA256.HashData(bytes));using var c=Open();using(var cmd=c.CreateCommand()){cmd.CommandText="SELECT hash,name,source,imported,original,preview FROM library_photos WHERE hash=$h";cmd.Parameters.AddWithValue("$h",hash);using var reader=cmd.ExecuteReader();if(reader.Read())return Read(reader);}
 var ext=Path.GetExtension(name);if(ext.Length>10||ext.Any(c=>!char.IsLetterOrDigit(c)&&c!='.'))ext=".img";
 var p=new Photo(hash,Path.GetFileName(name),source,DateTimeOffset.UtcNow,hash+".original"+ext,hash+".jpg");
 File.WriteAllBytes(Path.Combine(folder,p.Original),bytes);PhotoProcessor.SaveJpeg(bytes,Preview(p));Insert(c,p);return p;
 }
 public bool Assigned(Photo p,Order o){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT count(*) FROM library_photo_assignments WHERE hash=$h AND order_id=$o";cmd.Parameters.AddWithValue("$h",p.Hash);cmd.Parameters.AddWithValue("$o",o.Id.ToString());return (long)cmd.ExecuteScalar()!>0;}
 void Link(Photo p,Order o){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT OR IGNORE INTO library_photo_assignments(hash,order_id) VALUES($h,$o)";cmd.Parameters.AddWithValue("$h",p.Hash);cmd.Parameters.AddWithValue("$o",o.Id.ToString());cmd.ExecuteNonQuery();}
 public void Unlink(string hash,Order o){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="DELETE FROM library_photo_assignments WHERE hash=$h AND order_id=$o";cmd.Parameters.AddWithValue("$h",hash);cmd.Parameters.AddWithValue("$o",o.Id.ToString());cmd.ExecuteNonQuery();}
 public void Assign(Photo p,Order o){
 var dest=Path.Combine(root,o.Id.ToString());var originals=Path.Combine(dest,"originals");Directory.CreateDirectory(originals);
 var original=Path.Combine(originals,p.Hash+Path.GetExtension(p.Original));if(!File.Exists(original))File.Copy(Path.Combine(folder,p.Original),original);
 var output=Path.Combine(dest,p.Hash+".jpg");if(!File.Exists(output))File.Copy(Preview(p),output);Link(p,o);
 }
 public void ImportExisting(IEnumerable<Order> orders){foreach(var o in orders){var originals=Path.Combine(root,o.Id.ToString(),"originals");if(!Directory.Exists(originals))continue;foreach(var path in Directory.GetFiles(originals)){var hash=Path.GetFileNameWithoutExtension(path);if(!File.Exists(Path.Combine(root,o.Id.ToString(),hash+".jpg")))continue;var p=Add(File.ReadAllBytes(path),Path.GetFileName(path),"Existing product");Link(p,o);}}}
}
