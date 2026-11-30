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
 string? accessToken,refreshToken,clientId; DateTimeOffset expires;
 readonly string tokenPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VineReviewStudio","google-token.bin");
 sealed record TokenState(string? Access,string? Refresh,string? Client,DateTimeOffset Expires);
 public GooglePhotoPicker(){try{if(File.Exists(tokenPath)){var t=JsonSerializer.Deserialize<TokenState>(ProtectedData.Unprotect(File.ReadAllBytes(tokenPath),null,DataProtectionScope.CurrentUser));if(t!=null){accessToken=t.Access;refreshToken=t.Refresh;clientId=t.Client;expires=t.Expires;}}}catch(CryptographicException){}catch(JsonException){}catch(IOException){}}
 void SaveToken(){Directory.CreateDirectory(Path.GetDirectoryName(tokenPath)!);var data=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(new TokenState(accessToken,refreshToken,clientId,expires)),null,DataProtectionScope.CurrentUser);File.WriteAllBytes(tokenPath+".tmp",data);File.Move(tokenPath+".tmp",tokenPath,true);}
 void AcceptToken(JsonElement t,string client){accessToken=t.GetProperty("access_token").GetString();if(t.TryGetProperty("refresh_token",out var refresh))refreshToken=refresh.GetString();clientId=client;expires=DateTimeOffset.UtcNow.AddSeconds(t.TryGetProperty("expires_in",out var seconds)?seconds.GetInt32():3600);SaveToken();}
 public bool HasSavedAuthorization=>Connected||!string.IsNullOrEmpty(refreshToken);
 async Task<bool> RefreshAsync(string clientFile,CancellationToken ct){using var config=JsonDocument.Parse(File.ReadAllText(clientFile));var installed=config.RootElement.GetProperty("installed");var client=installed.GetProperty("client_id").GetString()!;if(client!=clientId){Disconnect();return false;}if(Connected)return true;if(string.IsNullOrEmpty(refreshToken))return false;using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(30)};using var response=await http.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",client},{"client_secret",installed.GetProperty("client_secret").GetString()!},{"refresh_token",refreshToken},{"grant_type","refresh_token"}}),ct);using var t=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));if(!response.IsSuccessStatusCode){if(t.RootElement.TryGetProperty("error",out var error)&&error.GetString()=="invalid_grant"){Disconnect();return false;}response.EnsureSuccessStatusCode();}AcceptToken(t.RootElement,client);return true;}

 public bool Connected=>!string.IsNullOrEmpty(accessToken)&&expires>DateTimeOffset.UtcNow.AddMinutes(2);
 public void Disconnect(){if(File.Exists(tokenPath))File.Delete(tokenPath);accessToken=refreshToken=clientId=null;expires=default;}
 public async Task ConnectAsync(string clientFile,CancellationToken ct){
 using var config=JsonDocument.Parse(File.ReadAllText(clientFile));var installed=config.RootElement.GetProperty("installed");
 var client=installed.GetProperty("client_id").GetString()!;var secret=installed.GetProperty("client_secret").GetString()!;
 if(clientId!=client)Disconnect();
 var verifier=B64(RandomNumberGenerator.GetBytes(48));var state=B64(RandomNumberGenerator.GetBytes(32));
 var probe=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);probe.Start();var port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
 var redirect=$"http://127.0.0.1:{port}/";using var listener=new HttpListener();listener.Prefixes.Add(redirect);listener.Start();
 string Q(string v)=>Uri.EscapeDataString(v);
 Browse("https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent&client_id="+Q(client)+"&redirect_uri="+Q(redirect)+"&scope="+Q("https://www.googleapis.com/auth/photospicker.mediaitems.readonly")+"&state="+Q(state)+"&code_challenge_method=S256&code_challenge="+Q(B64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))));
 var callback=await listener.GetContextAsync().WaitAsync(ct);var code=callback.Request.QueryString["code"];var valid=callback.Request.QueryString["state"]==state&&!string.IsNullOrEmpty(code);
 var body=Encoding.UTF8.GetBytes(valid?"Authorization received. Return to Vine Review Studio.":"Authorization failed.");callback.Response.StatusCode=valid?200:400;await callback.Response.OutputStream.WriteAsync(body,ct);callback.Response.Close();listener.Stop();if(!valid)throw new InvalidOperationException("Google authorization failed or was cancelled.");
 using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(2)};
 using var tokenResponse=await http.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",client},{"client_secret",secret},{"code",code!},{"code_verifier",verifier},{"redirect_uri",redirect},{"grant_type","authorization_code"}}),ct);tokenResponse.EnsureSuccessStatusCode();using var token=JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(ct));AcceptToken(token.RootElement,client);
 }
 public async Task EnsureConnectedAsync(string clientFile,CancellationToken ct){if(!await RefreshAsync(clientFile,ct))await ConnectAsync(clientFile,ct);}
 public async Task ImportAsync(string clientFile,Action<byte[],string> accept,Action<string> progress,CancellationToken ct){
 string Q(string v)=>Uri.EscapeDataString(v);
 if(!await RefreshAsync(clientFile,ct)){progress("Sign in with Google in your browser.");await ConnectAsync(clientFile,ct);}
 using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(2)};http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",accessToken);
 async Task<JsonDocument> Read(string url){using var response=await http.GetAsync(url,ct);response.EnsureSuccessStatusCode();return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));}
 using var created=await http.PostAsJsonAsync(Api+"sessions",new {},ct);created.EnsureSuccessStatusCode();using var session=JsonDocument.Parse(await created.Content.ReadAsStringAsync(ct));var id=session.RootElement.GetProperty("id").GetString()!;var picker=session.RootElement.GetProperty("pickerUri").GetString()!;
 try{
 Browse(picker);progress("Select photos in Google Photos, then click Done.");
 while(true){using var poll=await Read(Api+"sessions/"+Q(id));if(poll.RootElement.TryGetProperty("mediaItemsSet",out var ready)&&ready.GetBoolean())break;double seconds=5;if(poll.RootElement.TryGetProperty("pollingConfig",out var pc)&&pc.TryGetProperty("pollInterval",out var interval)&&double.TryParse(interval.GetString()?.TrimEnd('s'),System.Globalization.CultureInfo.InvariantCulture,out var n))seconds=Math.Max(1,n);await Task.Delay(TimeSpan.FromSeconds(seconds),ct);}
 string? page=null;int count=0,failed=0;
 do{using var items=await Read(Api+"mediaItems?sessionId="+Q(id)+(page is null?"":"&pageToken="+Q(page)));if(items.RootElement.TryGetProperty("mediaItems",out var media))foreach(var item in media.EnumerateArray()){
 if(item.GetProperty("type").GetString()!="PHOTO")continue;var file=item.GetProperty("mediaFile");var url=file.GetProperty("baseUrl").GetString()!;var uri=new Uri(url);if(uri.Scheme!="https"||!(uri.Host=="googleusercontent.com"||uri.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Unexpected Google media host.");
 try{var bytes=await http.GetByteArrayAsync(url+"=d",ct);accept(bytes,file.GetProperty("filename").GetString()??"photo.jpg");count++;}catch(Exception) when(!ct.IsCancellationRequested){failed++;}progress($"Processed {count} photos; {failed} failed.");}
 page=items.RootElement.TryGetProperty("nextPageToken",out var next)?next.GetString():null;}while(!string.IsNullOrEmpty(page));
 progress($"Google Photos import finished: {count} processed, {failed} failed.");
 }finally{try{using var deleted=await http.DeleteAsync(Api+"sessions/"+Q(id),CancellationToken.None);}catch(HttpRequestException){}catch(TaskCanceledException){}}
 }
}