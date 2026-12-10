using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace VineReviewStudio;
public sealed class GooglePhotoPicker {
 const string Api="https://photospicker.googleapis.com/v1/";
 static string B64(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
 static void Browse(string url)=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
 string? accessToken,refreshToken,clientId,accountId; DateTimeOffset expires;
 readonly string tokenPath;
 sealed record TokenState(string? Access,string? Refresh,string? Client,DateTimeOffset Expires,string? AccountId=null);
 public GooglePhotoPicker():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VineReviewStudio")){}
 internal GooglePhotoPicker(string root){tokenPath=Path.Combine(root,"google-token.bin");try{if(File.Exists(tokenPath)){var t=JsonSerializer.Deserialize<TokenState>(ProtectedData.Unprotect(File.ReadAllBytes(tokenPath),null,DataProtectionScope.CurrentUser));if(t!=null){accessToken=t.Access;refreshToken=t.Refresh;clientId=t.Client;expires=t.Expires;accountId=t.AccountId;}}}catch(CryptographicException){}catch(JsonException){}catch(IOException){}
 if(!string.IsNullOrWhiteSpace(clientId)&&string.IsNullOrWhiteSpace(accountId)){accountId=Guid.NewGuid().ToString("N");SaveToken();}}
 void SaveToken(){Directory.CreateDirectory(Path.GetDirectoryName(tokenPath)!);var data=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(new TokenState(accessToken,refreshToken,clientId,expires,accountId)),null,DataProtectionScope.CurrentUser);File.WriteAllBytes(tokenPath+".tmp",data);File.Move(tokenPath+".tmp",tokenPath,true);}
 void AcceptToken(JsonElement t,string client,bool newAuthorization=false){accessToken=t.GetProperty("access_token").GetString();if(t.TryGetProperty("refresh_token",out var refresh))refreshToken=refresh.GetString();if(newAuthorization||string.IsNullOrWhiteSpace(accountId))accountId=Guid.NewGuid().ToString("N");clientId=client;expires=DateTimeOffset.UtcNow.AddSeconds(t.TryGetProperty("expires_in",out var seconds)?seconds.GetInt32():3600);SaveToken();}
 public string AccountKey=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(accountId??throw new InvalidOperationException("Connect to Google Photos first."))));
 public bool HasSavedAuthorization=>Connected||!string.IsNullOrEmpty(refreshToken);
 async Task<bool> RefreshAsync(string clientFile,CancellationToken ct){using var config=JsonDocument.Parse(ProtectedGoogleClient.Read(clientFile));var installed=config.RootElement.GetProperty("installed");var client=installed.GetProperty("client_id").GetString()!;if(client!=clientId){Disconnect();return false;}if(Connected)return true;if(string.IsNullOrEmpty(refreshToken))return false;using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30)};using var response=await http.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",client},{"client_secret",installed.GetProperty("client_secret").GetString()!},{"refresh_token",refreshToken},{"grant_type","refresh_token"}}),ct);using var t=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));if(!response.IsSuccessStatusCode){if(t.RootElement.TryGetProperty("error",out var error)&&error.GetString()=="invalid_grant"){Disconnect();return false;}response.EnsureSuccessStatusCode();}AcceptToken(t.RootElement,client);return true;}

 public bool Connected=>!string.IsNullOrEmpty(accessToken)&&expires>DateTimeOffset.UtcNow.AddMinutes(2);
 public void Disconnect(){if(File.Exists(tokenPath))File.Delete(tokenPath);accessToken=refreshToken=clientId=accountId=null;expires=default;}
 public async Task ConnectAsync(string clientFile,CancellationToken ct){
 using var config=JsonDocument.Parse(ProtectedGoogleClient.Read(clientFile));var installed=config.RootElement.GetProperty("installed");
 var client=installed.GetProperty("client_id").GetString()!;var secret=installed.GetProperty("client_secret").GetString()!;
 if(clientId!=client)Disconnect();
 var verifier=B64(RandomNumberGenerator.GetBytes(48));var state=B64(RandomNumberGenerator.GetBytes(32));
 var probe=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);probe.Start();var port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
 var redirect=$"http://127.0.0.1:{port}/";using var listener=new HttpListener();listener.Prefixes.Add(redirect);listener.Start();
 string Q(string v)=>Uri.EscapeDataString(v);
 Browse("https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent&client_id="+Q(client)+"&redirect_uri="+Q(redirect)+"&scope="+Q("https://www.googleapis.com/auth/photospicker.mediaitems.readonly")+"&state="+Q(state)+"&code_challenge_method=S256&code_challenge="+Q(B64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))));
 var callback=await listener.GetContextAsync().WaitAsync(ct);var code=callback.Request.QueryString["code"];var valid=callback.Request.QueryString["state"]==state&&!string.IsNullOrEmpty(code);
 var body=Encoding.UTF8.GetBytes(valid?"Authorization received. Return to Vine Review Studio.":"Authorization failed.");callback.Response.StatusCode=valid?200:400;await callback.Response.OutputStream.WriteAsync(body,ct);callback.Response.Close();listener.Stop();if(!valid)throw new InvalidOperationException("Google authorization failed or was cancelled.");
 using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(2)};
 using var tokenResponse=await http.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",client},{"client_secret",secret},{"code",code!},{"code_verifier",verifier},{"redirect_uri",redirect},{"grant_type","authorization_code"}}),ct);tokenResponse.EnsureSuccessStatusCode();using var token=JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(ct));AcceptToken(token.RootElement,client,newAuthorization:true);
 }
 public async Task EnsureConnectedAsync(string clientFile,CancellationToken ct){if(!await RefreshAsync(clientFile,ct))await ConnectAsync(clientFile,ct);}
 sealed record ImportState(string Session,string Picker,string Client,HashSet<string> Done,HashSet<string>? Existing=null);
 public async Task ImportAsync(string clientFile,Func<string,string,byte[]?,string,bool?> accept,Action<string> progress,CancellationToken ct,string scope="library"){
 string Q(string v)=>Uri.EscapeDataString(v);
 await EnsureConnectedAsync(clientFile,ct);
 var account=AccountKey;
 var queuePath=Path.Combine(Path.GetDirectoryName(tokenPath)!,"google-import-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account+"|"+scope)))+".bin");
 ImportState? state=null;
 if(File.Exists(queuePath)){state=JsonSerializer.Deserialize<ImportState>(ProtectedData.Unprotect(File.ReadAllBytes(queuePath),null,DataProtectionScope.CurrentUser));if(state?.Client!=account)throw new InvalidOperationException("Pending import belongs to a different Google account.");}
 void Save(){File.WriteAllBytes(queuePath+".tmp",ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(state),null,DataProtectionScope.CurrentUser));File.Move(queuePath+".tmp",queuePath,true);}
 using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(2)};
 async Task Authorize(){await EnsureConnectedAsync(clientFile,ct);http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",accessToken);}
 async Task<HttpResponseMessage> Send(Func<Task<HttpResponseMessage>> request){for(var attempt=0;attempt<2;attempt++){await Authorize();var response=await request();if(response.StatusCode==HttpStatusCode.Unauthorized&&attempt==0){response.Dispose();accessToken=null;expires=default;continue;}return response;}throw new HttpRequestException("Google Photos authorization expired.");}
 async Task<JsonDocument> Read(string url){using var response=await Send(()=>http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct));response.EnsureSuccessStatusCode();return JsonDocument.Parse(await ReadLimitedAsync(response.Content,8*1024*1024,ct));}
 async Task Create(){using var created=await Send(()=>http.PostAsJsonAsync(Api+"sessions",new {},ct));created.EnsureSuccessStatusCode();using var session=JsonDocument.Parse(await ReadLimitedAsync(created.Content,128*1024,ct));state=new ImportState(session.RootElement.GetProperty("id").GetString()!,session.RootElement.GetProperty("pickerUri").GetString()!,account,new());Save();}
 async Task Replace(){if(state!=null){using var deleted=await Send(()=>http.DeleteAsync(Api+"sessions/"+Q(state.Session),ct));if(!deleted.IsSuccessStatusCode&&deleted.StatusCode!=HttpStatusCode.NotFound&&deleted.StatusCode!=HttpStatusCode.Forbidden&&deleted.StatusCode!=HttpStatusCode.Gone)deleted.EnsureSuccessStatusCode();}await Create();}
 try{
 bool opened=false;DateTimeOffset? deadline=null;
 if(state!=null){
 bool resume=false;
 try{using var previous=await Read(Api+"sessions/"+Q(state.Session));resume=previous.RootElement.TryGetProperty("mediaItemsSet",out var ready)&&ready.GetBoolean()&&(!previous.RootElement.TryGetProperty("expireTime",out var exp)||!DateTimeOffset.TryParse(exp.GetString(),out var expiry)||expiry>DateTimeOffset.UtcNow);}
 catch(HttpRequestException ex) when(ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.Forbidden){}
 if(!resume){progress("Starting a fresh Google Photos selection; saved photos are retained.");await Replace();}
 }else await Create();
 while(true){
 using var poll=await Read(Api+"sessions/"+Q(state!.Session));
 if(poll.RootElement.TryGetProperty("mediaItemsSet",out var ready)&&ready.GetBoolean()){progress("Selection complete. Retrieving photos…");break;}
 if(!opened){var uri=new Uri(state!.Picker);if(uri.Scheme!="https"||uri.Host!="photos.google.com")throw new InvalidDataException("Unexpected Google picker URL.");Browse(state.Picker);opened=true;progress("Select photos in the browser using the same Google account authorized in Vine Review Studio, then click Done. If the page fails, pause and retry for a fresh selection.");}
 double seconds=5;if(poll.RootElement.TryGetProperty("pollingConfig",out var pc)){if(pc.TryGetProperty("pollInterval",out var interval)&&double.TryParse(interval.GetString()?.TrimEnd('s'),System.Globalization.CultureInfo.InvariantCulture,out var n))seconds=Math.Max(1,n);if(pc.TryGetProperty("timeoutIn",out var timeout)&&double.TryParse(timeout.GetString()?.TrimEnd('s'),System.Globalization.CultureInfo.InvariantCulture,out var t)){var candidate=DateTimeOffset.UtcNow.AddSeconds(Math.Max(0,t));if(deadline==null||candidate<deadline)deadline=candidate;}}
 if(deadline!=null&&DateTimeOffset.UtcNow.AddSeconds(seconds)>=deadline){progress("Google selection timed out. Click Import / resume to start a fresh selection.");return;}
 await Task.Delay(TimeSpan.FromSeconds(seconds),ct);
 }
 var all=new List<(string Id,string Url,string Name)>();string? page=null;
 do{using var items=await Read(Api+"mediaItems?sessionId="+Q(state.Session)+(page is null?"":"&pageToken="+Q(page)));if(items.RootElement.TryGetProperty("mediaItems",out var media))foreach(var item in media.EnumerateArray()){if(item.GetProperty("type").GetString()!="PHOTO")continue;var file=item.GetProperty("mediaFile");var url=file.GetProperty("baseUrl").GetString()!;var uri=new Uri(url);if(uri.Scheme!="https"||!(uri.Host=="googleusercontent.com"||uri.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Unexpected Google media host.");all.Add((item.GetProperty("id").GetString()!,url,file.GetProperty("filename").GetString()??"photo.jpg"));}page=items.RootElement.TryGetProperty("nextPageToken",out var next)?next.GetString():null;}while(!string.IsNullOrEmpty(page));
 var existing=state.Existing??new HashSet<string>();state=state with{Existing=existing};int failed=0;string Summary()=>$"Selected: {all.Count} | New: {state.Done.Count-existing.Count} | Existing: {existing.Count} | Failed: {failed} | Remaining: {Math.Max(0,all.Count-state.Done.Count-failed)}";foreach(var item in all){ct.ThrowIfCancellationRequested();if(state.Done.Contains(item.Id))continue;bool success=false;for(int attempt=0;attempt<3;attempt++){try{var result=accept(account,item.Id,null,item.Name);if(result==null){var bytes=await DownloadMediaAsync(http,item.Url+"=d",ct,authorizedSend:Send);result=accept(account,item.Id,bytes,item.Name);}if(result==null)throw new InvalidOperationException("Photo was not saved.");if(result.Value)existing.Add(item.Id);state.Done.Add(item.Id);Save();success=true;break;}catch(Exception) when(!ct.IsCancellationRequested){if(attempt<2)await Task.Delay(TimeSpan.FromSeconds(2*(attempt+1)),ct);}}if(!success)failed++;progress(Summary()+" — "+item.Name);}
 if(failed>0){progress(Summary()+". Click Import / resume Google Photos to retry failed photos.");return;}
 File.Delete(queuePath);try{using var deleted=await Send(()=>http.DeleteAsync(Api+"sessions/"+Q(state.Session),ct));}catch(HttpRequestException){}catch(OperationCanceledException){}progress("Import complete. "+Summary());
 }catch(OperationCanceledException){progress($"Import paused after {state?.Done.Count??0} photos. Click Import Google Photos again to resume.");}
 }

 internal static async Task<byte[]> DownloadMediaAsync(HttpClient http,string url,CancellationToken ct,long maxBytes=50L*1024*1024,Func<Func<Task<HttpResponseMessage>>,Task<HttpResponseMessage>>? authorizedSend=null)
 {
  if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!(uri.Host.Equals("googleusercontent.com",StringComparison.OrdinalIgnoreCase)||uri.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Unexpected Google media host.");
  using var response=authorizedSend is null?await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct):await authorizedSend(()=>http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct));
  if((int)response.StatusCode is >=300 and <400)throw new InvalidOperationException("Google media redirected. Redirects are blocked to protect the signed media URL.");
  response.EnsureSuccessStatusCode();
  return await ReadLimitedAsync(response.Content,maxBytes,ct);
 }

 static async Task<byte[]> ReadLimitedAsync(HttpContent content,long limit,CancellationToken ct)
 {
  if(content.Headers.ContentLength is long length&&length>limit)throw new InvalidDataException($"Google response exceeded the {limit/(1024*1024)} MB safety limit.");
  await using var input=await content.ReadAsStreamAsync(ct);using var output=new MemoryStream();var buffer=new byte[64*1024];int read;
  while((read=await input.ReadAsync(buffer,ct))>0){if(output.Length+read>limit)throw new InvalidDataException($"Google response exceeded the {limit/(1024*1024)} MB safety limit.");output.Write(buffer,0,read);}
  return output.ToArray();
 }
}
