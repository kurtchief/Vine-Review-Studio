using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
namespace VineReviewStudio;
public static class LibraryRecovery {
 public static void Restore(string root,string archive){
 var parent=Path.GetDirectoryName(root)!;var stage=Path.Combine(parent,"VineRestore-"+Guid.NewGuid().ToString("N"));var recovery=Path.Combine(parent,"VineRecovery-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);Directory.CreateDirectory(recovery);
 var moved=new List<string>();var installed=new List<string>();
 try{using(var zip=ZipFile.OpenRead(archive)){long total=0;foreach(var entry in zip.Entries){var name=entry.FullName.Replace('\\','/');var parts=name.Split('/',StringSplitOptions.RemoveEmptyEntries);if(parts.Length==0||parts.Any(p=>p==".."||p=="."||p.Contains(':'))||name.StartsWith('/'))throw new InvalidDataException("Unsafe archive path.");if(parts.Length==1&&parts[0] is not ("vine.db" or "preferences.json" or "amazon-import-history.jsonl" or "photo-library")&&!Guid.TryParse(parts[0],out _))throw new InvalidDataException("Unexpected backup entry.");if(parts.Length>1&&parts[0]!="photo-library"&&!Guid.TryParse(parts[0],out _))throw new InvalidDataException("Unexpected backup folder.");total=checked(total+entry.Length);if(total>20L*1024*1024*1024)throw new InvalidDataException("Backup exceeds 20 GB.");var dest=Path.Combine(stage,Path.Combine(parts));if(name.EndsWith('/')){Directory.CreateDirectory(dest);continue;}Directory.CreateDirectory(Path.GetDirectoryName(dest)!);entry.ExtractToFile(dest);}}
 if(!File.Exists(Path.Combine(stage,"vine.db")))throw new InvalidDataException("Backup database missing.");using(var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(stage,"vine.db"),Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString())){c.Open();using var cmd=c.CreateCommand();cmd.CommandText="PRAGMA integrity_check";if((string?)cmd.ExecuteScalar()!="ok")throw new InvalidDataException("Database integrity check failed.");cmd.CommandText="SELECT count(*) FROM orders";cmd.ExecuteScalar();}
 SqliteConnection.ClearAllPools();
 foreach(var path in Directory.GetFileSystemEntries(root)){var name=Path.GetFileName(path);if(!Guid.TryParse(name,out _)&&name is not ("vine.db" or "vine.db-wal" or "vine.db-shm" or "preferences.json" or "amazon-import-history.jsonl" or "orders.json" or "photo-library"))continue;Move(path,Path.Combine(recovery,name));moved.Add(name);}
 foreach(var path in Directory.GetFileSystemEntries(stage)){var name=Path.GetFileName(path);Move(path,Path.Combine(root,name));installed.Add(name);}
 }catch{foreach(var name in installed.AsEnumerable().Reverse())Move(Path.Combine(root,name),Path.Combine(stage,name));foreach(var name in moved.AsEnumerable().Reverse())Move(Path.Combine(recovery,name),Path.Combine(root,name));throw;}finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
 static void Move(string from,string to){if(Directory.Exists(from))Directory.Move(from,to);else File.Move(from,to);}
}