using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace VineReviewStudio;
public sealed class OrderStore {
 readonly string root;
 public OrderStore(string root){this.root=root;Directory.CreateDirectory(root);}
 SqliteConnection Open(){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(root,"vine.db"),DefaultTimeout=10}.ToString());c.Open();return c;}
 public List<Order> Load(){
 using var c=Open();using var t=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=t;
 cmd.CommandText="CREATE TABLE IF NOT EXISTS orders(id TEXT PRIMARY KEY,title TEXT NOT NULL,asin TEXT NOT NULL,details TEXT NOT NULL,notes TEXT NOT NULL,rating TEXT NOT NULL,draft TEXT NOT NULL); CREATE TABLE IF NOT EXISTS metadata(key TEXT PRIMARY KEY,value TEXT NOT NULL);";cmd.ExecuteNonQuery();
 cmd.CommandText="PRAGMA table_info(orders)";bool hasStatus=false;using(var columns=cmd.ExecuteReader()){while(columns.Read())if(columns.GetString(1)=="status")hasStatus=true;}if(!hasStatus){cmd.CommandText="ALTER TABLE orders ADD COLUMN status TEXT NOT NULL DEFAULT 'Awaiting review'";cmd.ExecuteNonQuery();}
 foreach(var name in new[]{"order_date","etv","amazon_order_id","image_url"}){cmd.CommandText="PRAGMA table_info(orders)";bool found=false;using(var schemaReader=cmd.ExecuteReader()){while(schemaReader.Read())if(schemaReader.GetString(1)==name)found=true;}if(!found){cmd.CommandText="ALTER TABLE orders ADD COLUMN "+name+" TEXT NOT NULL DEFAULT ''";cmd.ExecuteNonQuery();}}
 cmd.CommandText="SELECT COUNT(*) FROM metadata WHERE key='legacy_import_v1'";
 if(Convert.ToInt64(cmd.ExecuteScalar())==0){
 var legacy=Path.Combine(root,"orders.json");
 if(File.Exists(legacy)){foreach(var order in JsonSerializer.Deserialize<List<Order>>(File.ReadAllText(legacy))??throw new InvalidDataException("Invalid legacy records")) Write(c,t,order,true);}
 cmd.CommandText="INSERT INTO metadata VALUES('legacy_import_v1','complete')";cmd.ExecuteNonQuery();}
 t.Commit();
 cmd.Transaction=null;cmd.CommandText="SELECT id,title,asin,details,notes,rating,draft,status,order_date,etv,amazon_order_id,image_url FROM orders ORDER BY rowid";
 using var reader=cmd.ExecuteReader();var list=new List<Order>();while(reader.Read())list.Add(new Order{Id=Guid.Parse(reader.GetString(0)),Title=reader.GetString(1),Asin=reader.GetString(2),Details=reader.GetString(3),Notes=reader.GetString(4),Rating=reader.GetString(5),Draft=reader.GetString(6),ReviewStatus=reader.GetString(7),OrderDate=reader.GetString(8),Etv=reader.GetString(9),AmazonOrderId=reader.GetString(10),ImageUrl=reader.GetString(11)});return list;
 }
 public void Delete(Guid id){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="DELETE FROM orders WHERE id=$id";cmd.Parameters.AddWithValue("$id",id.ToString());cmd.ExecuteNonQuery();}
 public void Backup(string destination){using var source=Open();using var target=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=destination,Pooling=false}.ToString());target.Open();source.BackupDatabase(target);using var cmd=target.CreateCommand();cmd.CommandText="PRAGMA integrity_check";if((string?)cmd.ExecuteScalar()!="ok")throw new InvalidDataException("Backup database integrity check failed.");}
 public void Save(IEnumerable<Order> orders){using var c=Open();using var t=c.BeginTransaction();foreach(var order in orders)Write(c,t,order,false);t.Commit();}
 static void Write(SqliteConnection c,SqliteTransaction t,Order o,bool migration){
 using var cmd=c.CreateCommand();cmd.Transaction=t;
 cmd.CommandText="INSERT INTO orders(id,title,asin,details,notes,rating,draft,status,order_date,etv,amazon_order_id,image_url) VALUES($id,$title,$asin,$details,$notes,$rating,$draft,$status,$date,$etv,$amazonid,$imageurl) ON CONFLICT(id) "+(migration?"DO NOTHING":"DO UPDATE SET title=excluded.title,asin=excluded.asin,details=excluded.details,notes=excluded.notes,rating=excluded.rating,draft=excluded.draft,status=excluded.status,order_date=excluded.order_date,etv=excluded.etv,amazon_order_id=excluded.amazon_order_id,image_url=excluded.image_url");
 cmd.Parameters.AddWithValue("$id",o.Id.ToString());cmd.Parameters.AddWithValue("$title",o.Title);cmd.Parameters.AddWithValue("$asin",o.Asin);cmd.Parameters.AddWithValue("$details",o.Details);cmd.Parameters.AddWithValue("$notes",o.Notes);cmd.Parameters.AddWithValue("$rating",o.Rating);cmd.Parameters.AddWithValue("$draft",o.Draft);cmd.Parameters.AddWithValue("$status",o.ReviewStatus);cmd.Parameters.AddWithValue("$date",o.OrderDate);cmd.Parameters.AddWithValue("$etv",o.Etv);cmd.Parameters.AddWithValue("$amazonid",o.AmazonOrderId);cmd.Parameters.AddWithValue("$imageurl",o.ImageUrl);cmd.ExecuteNonQuery();
 }
}