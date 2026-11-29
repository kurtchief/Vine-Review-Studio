using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
namespace VineReviewStudio;
public sealed class AmazonPageItem {
 public string Asin {get;set;}="";
 public string Title {get;set;}="";
 public string Details {get;set;}="";
 public string OrderDate {get;set;}="";
 public string AmazonOrderId {get;set;}="";
 public string Etv {get;set;}="";
 public string ReviewStatus {get;set;}="";
 public string ImageUrl {get;set;}="";
 public string Evidence {get;set;}="";
 public bool Include {get;set;}=true;
}
public partial class AmazonBrowser:Window {
 readonly string root,asin;
 readonly bool startProduct;
 readonly Action<List<AmazonPageItem>> save;
 public AmazonBrowser(string root,string asin,Action<List<AmazonPageItem>> save,bool startProduct=false){this.startProduct=startProduct;this.root=root;this.asin=asin;this.save=save;InitializeComponent();Loaded+=Initialize;Closed+=(_,_)=>Browser.Dispose();}
 async void Initialize(object sender,RoutedEventArgs e){try{var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"AmazonBrowser"));await Browser.EnsureCoreWebView2Async(env);Browser.CoreWebView2.Settings.AreDevToolsEnabled=false;Browser.CoreWebView2.Settings.IsPasswordAutosaveEnabled=false;Browser.CoreWebView2.Settings.IsGeneralAutofillEnabled=false;Browser.CoreWebView2.NewWindowRequested+=(_,args)=>{args.Handled=true;if(Uri.TryCreate(args.Uri,UriKind.Absolute,out var u)&&Allowed(u))Browser.CoreWebView2.Navigate(u.AbsoluteUri);};Browser.CoreWebView2.NavigationStarting+=(_,_)=>ImportButton.IsEnabled=false;Browser.CoreWebView2.NavigationCompleted+=(_,_)=>{Address.Text=Browser.Source?.ToString()??"";ImportButton.IsEnabled=Browser.Source is Uri u&&Allowed(u);};if(startProduct)Product(this,new RoutedEventArgs());else Navigate("https://www.amazon.com/vine/orders",0);}catch(Exception ex){Info.Text="Browser initialization failed: "+ex.Message;}}
 static bool Allowed(Uri u)=>u.Scheme=="https"&&(u.Host=="www.amazon.com"||u.Host=="amazon.com");
 void Navigate(string url,int mode){Mode.SelectedIndex=mode;Browser.CoreWebView2?.Navigate(url);}
 void Orders(object s,RoutedEventArgs e)=>Navigate("https://www.amazon.com/vine/orders",0);
 void Awaiting(object s,RoutedEventArgs e)=>Navigate("https://www.amazon.com/vine/vine-reviews?review-type=awaiting_review",1);
 void Reviewed(object s,RoutedEventArgs e)=>Navigate("https://www.amazon.com/vine/vine-reviews?review-type=reviewed",2);
 void Product(object s,RoutedEventArgs e){if(System.Text.RegularExpressions.Regex.IsMatch(asin,"^[A-Za-z0-9]{10}$"))Navigate("https://www.amazon.com/dp/"+asin,3);else Info.Text="Select a product with a valid ASIN first.";}
 void Back(object s,RoutedEventArgs e){if(Browser.CanGoBack)Browser.GoBack();}
 void Forward(object s,RoutedEventArgs e){if(Browser.CanGoForward)Browser.GoForward();}
 void Reload(object s,RoutedEventArgs e)=>Browser.CoreWebView2?.Reload();
 async void ClearSession(object s,RoutedEventArgs e){if(Browser.CoreWebView2 is null||MessageBox.Show("Clear Amazon browser cookies and sign-in data?","Amazon",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;try{await Browser.CoreWebView2.Profile.ClearBrowsingDataAsync();Navigate("https://www.amazon.com/vine/orders",0);}catch(Exception ex){Info.Text=ex.Message;}}
 async void Import(object s,RoutedEventArgs e){if(Browser.Source is not Uri uri||!Allowed(uri))return;var mode=Mode.SelectedIndex;if(mode<3&&!(mode==0?uri.AbsolutePath.TrimEnd('/').Equals("/vine/orders",StringComparison.OrdinalIgnoreCase)||uri.AbsolutePath.TrimEnd('/').Equals("/vine/vine-orders",StringComparison.OrdinalIgnoreCase):uri.AbsolutePath.TrimEnd('/').Equals("/vine/vine-reviews",StringComparison.OrdinalIgnoreCase))){Info.Text="Navigate to the Vine orders or reviews page first.";return;}if(mode==3&&!System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath,@"/(?:dp|gp/product)/[A-Za-z0-9]{10}")){Info.Text="Navigate to a product listing first.";return;}ImportButton.IsEnabled=false;try{
 var config=AmazonParserSettings.Load(root);var script=mode==3?ProductScript.Replace("'#productTitle'",JsonSerializer.Serialize(config.TitleSelector)):RowsScript.Replace("'tr,[role=row],.vvp-orders-table--row,.vvp-reviews-table--row'",JsonSerializer.Serialize(config.RowSelector));var json=await Browser.ExecuteScriptAsync(script);if(Browser.Source!=uri){Info.Text="Page changed during import. Retry on the intended page.";return;}var items=JsonSerializer.Deserialize<List<AmazonPageItem>>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new();Preview(items,mode);
 }catch(Exception ex){Info.Text="Import failed: "+ex.Message;}finally{ImportButton.IsEnabled=Browser.Source is Uri current&&Allowed(current);}}
 void Preview(List<AmazonPageItem> items,int mode){if(mode==1||mode==2)foreach(var item in items)item.ReviewStatus=mode==1?"Awaiting review":"Submitted";
 if(items.Count==0){Info.Text="No recognizable products found. Check the page and sign-in status.";return;}
 var table=new DataGrid{ItemsSource=items,AutoGenerateColumns=false,CanUserAddRows=false,Margin=new Thickness(12),RowHeight=52,HeadersVisibility=DataGridHeadersVisibility.Column,SelectionMode=DataGridSelectionMode.Single};table.Columns.Add(new DataGridCheckBoxColumn{Header="Import",Binding=new System.Windows.Data.Binding("Include")});foreach(var field in new[]{"Asin","Title","OrderDate","AmazonOrderId","Etv","ReviewStatus","ImageUrl","Details"})table.Columns.Add(new DataGridTextColumn{Header=field,Binding=new System.Windows.Data.Binding(field),Width=field=="Title"?new DataGridLength(2,DataGridLengthUnitType.Star):new DataGridLength(field=="Details"||field=="ImageUrl"?160:110)});
 var panel=new DockPanel();var hint=new TextBlock{Text="Verify extracted fields and review status. Edit values or uncheck rows before importing.",Margin=new Thickness(12),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(hint,Dock.Top);panel.Children.Add(hint);var button=new Button{Content="Confirm selected imports",Margin=new Thickness(12),Padding=new Thickness(12)};DockPanel.SetDock(button,Dock.Bottom);panel.Children.Add(button);panel.Children.Add(table);var preview=new Window{Title="Amazon import preview",Owner=this,Width=1250,Height=680,Content=panel};button.Click+=(_,_)=>{table.CommitEdit(DataGridEditingUnit.Cell,true);table.CommitEdit(DataGridEditingUnit.Row,true);preview.DialogResult=true;};if(WindowTheme.Show(preview)==true){save(items.Where(i=>i.Include).ToList());File.AppendAllText(Path.Combine(root,"amazon-import-history.jsonl"),JsonSerializer.Serialize(new {utc=DateTimeOffset.UtcNow,mode,detected=items.Count,selected=items.Count(i=>i.Include)})+Environment.NewLine);Info.Text="Selected records sent to library.";}
 }
 async void ImportHtml(object s,RoutedEventArgs e){var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Saved HTML|*.html;*.htm"};if(dialog.ShowDialog()!=true)return;try{var items=await AmazonParserSettings.ParseHtml(dialog.FileName,AmazonParserSettings.Load(root),Mode.SelectedIndex);Preview(items,Mode.SelectedIndex);}catch(Exception ex){Info.Text=ex.Message;}}
 void ConfigureParser(object s,RoutedEventArgs e){var config=AmazonParserSettings.Load(root);var rows=new TextBox{Text=config.RowSelector,Margin=new Thickness(0,8,0,16)};var title=new TextBox{Text=config.TitleSelector,Margin=new Thickness(0,8,0,16)};var panel=new StackPanel{Margin=new Thickness(20)};panel.Children.Add(new TextBlock{Text="Row CSS selector"});panel.Children.Add(rows);panel.Children.Add(new TextBlock{Text="Product title CSS selector"});panel.Children.Add(title);var button=new Button{Content="Save selectors"};panel.Children.Add(button);var window=new Window{Owner=this,Title="Amazon parser settings",Width=650,Height=260,Content=panel};button.Click+=(_,_)=>{try{new AmazonParserSettings(rows.Text,title.Text).Save(root);window.DialogResult=true;}catch(Exception ex){MessageBox.Show(ex.Message);}};WindowTheme.Show(window);}
 const string RowsScript="""
 (()=>{const result=[];for(const row of document.querySelectorAll('tr,[role=row],.vvp-orders-table--row,.vvp-reviews-table--row')){const links=[...row.querySelectorAll('a[href]')];const a=links.find(x=>/\/(?:dp|gp\/product)\/[A-Z0-9]{10}(?![A-Z0-9])/i.test(x.href));if(!a)continue;const m=a.href.match(/\/(?:dp|gp\/product)\/([A-Z0-9]{10})(?![A-Z0-9])/i);const title=(a.title||a.querySelector('img')?.alt||a.innerText.split(/\n+/).map(x=>x.trim()).filter(Boolean)[0]||'').trim();if(!title)continue;const evidence=row.innerText.trim();const order=evidence.match(/\b\d{3}-\d{7}-\d{7}\b/);const date=evidence.match(/\b\d{1,2}\/\d{1,2}\/\d{4}\b/)||evidence.match(/\b(?:Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|Jun(?:e)?|Jul(?:y)?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?)\s+\d{1,2},?\s+\d{4}\b/i);const etv=evidence.match(/(?:estimated tax(?:able)? value|ETV)\s*:?\s*\$([\d,]+\.\d{2})/i);const img=a.querySelector('img')||row.querySelector('img[src*="media-amazon"]');result.push({asin:m[1].toUpperCase(),title,amazonOrderId:order?.[0]||'',orderDate:date?.[0]||'',etv:etv?.[1]?.replaceAll(',','')||'',imageUrl:img?.currentSrc||'',evidence});}return result;})()
 """;
 internal const string ProductScript="""
 (()=>{const m=location.pathname.match(/\/(?:dp|gp\/product)\/([A-Z0-9]{10})/i);const title=document.querySelector('#productTitle')?.innerText.trim();if(!m||!title)return [];const details=['#feature-bullets','#productDescription','#productDetails_techSpec_section_1','#productDetails_detailBullets_sections1','#detailBullets_feature_div'].map(s=>document.querySelector(s)?.innerText.trim()).filter(Boolean).join('\n\n');return [{asin:m[1].toUpperCase(),title,details,imageUrl:document.querySelector("#landingImage")?.currentSrc||""}];})()
 """;
}