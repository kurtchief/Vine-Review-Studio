using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace VineReviewStudio;
public sealed class ListingQueue:Window {
 readonly WebView2 browser=new();
 readonly ListBox list=new(){MinWidth=250,DisplayMemberPath="Title",SelectionMode=SelectionMode.Extended};
 readonly TextBlock info=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8)};
 readonly Button open=new(){Content="Open next selected listing",Padding=new Thickness(10),IsEnabled=false};
 readonly Button import=new(){Content="Import current listing and continue",Padding=new Thickness(10),IsEnabled=false};
 readonly Button skip=new(){Content="Skip / next",Padding=new Thickness(10),IsEnabled=false};
 readonly string root;
 readonly Action<Order,AmazonPageItem> save;
 readonly List<Order> pending=new();
 Order? active;
 int total,done,skipped;
 bool busy,closed;
 public ListingQueue(string root,IEnumerable<Order> orders,Action<Order,AmazonPageItem> save){
 this.root=root;this.save=save;Title="Retrieve product details";Width=1350;Height=850;MinWidth=900;MinHeight=600;
 var items=orders.ToList();var missing=new CheckBox{Content="Only products missing listing details",IsChecked=true,Margin=new Thickness(8)};
 void Filter(){list.ItemsSource=items.Where(o=>missing.IsChecked!=true||string.IsNullOrWhiteSpace(o.Details)).ToList();list.SelectAll();}
 missing.Checked+=(_,_)=>Filter();missing.Unchecked+=(_,_)=>Filter();
 var all=new Button{Content="Select all"};all.Click+=(_,_)=>list.SelectAll();var none=new Button{Content="Clear selection"};none.Click+=(_,_)=>list.UnselectAll();
 var left=new DockPanel{Width=330,Margin=new Thickness(8)};var tools=new StackPanel();tools.Children.Add(missing);tools.Children.Add(all);tools.Children.Add(none);DockPanel.SetDock(tools,Dock.Top);left.Children.Add(tools);left.Children.Add(list);
 var panel=new DockPanel{Margin=new Thickness(12)};var bar=new WrapPanel();foreach(var b in new[]{open,import,skip}){b.Margin=new Thickness(4);bar.Children.Add(b);}var close=new Button{Content="Close / stop",Padding=new Thickness(10)};close.Click+=(_,_)=>Close();bar.Children.Add(close);DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);DockPanel.SetDock(info,Dock.Bottom);panel.Children.Add(info);DockPanel.SetDock(left,Dock.Left);panel.Children.Add(left);panel.Children.Add(browser);Content=panel;Filter();
 open.Click+=(_,_)=>{if(active!=null||busy)return;pending.Clear();pending.AddRange(list.SelectedItems.Cast<Order>());total=pending.Count;done=skipped=0;Next();};
 skip.Click+=(_,_)=>{if(busy)return;skipped++;Next();};
 import.Click+=async (_,_)=>await Import();
 Loaded+=async (_,_)=>{try{var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"AmazonBrowser"));if(closed)return;await browser.EnsureCoreWebView2Async(env);if(closed)return;browser.CoreWebView2.Settings.IsPasswordAutosaveEnabled=false;browser.CoreWebView2.Settings.IsGeneralAutofillEnabled=false;browser.CoreWebView2.NavigationStarting+=(_,_)=>import.IsEnabled=false;browser.CoreWebView2.NavigationCompleted+=(_,e)=>{if(!closed)import.IsEnabled=e.IsSuccess&&!busy&&Matches();};open.IsEnabled=true;info.Text="Select products, then open the queue. Confirm each listing before moving to the next.";}catch(Exception ex){if(!closed)info.Text=ex.Message;}};
 Closed+=(_,_)=>{closed=true;browser.Dispose();};
 }
 bool Matches()=>active!=null&&browser.Source is Uri u&&u.Scheme=="https"&&(u.Host=="www.amazon.com"||u.Host=="amazon.com")&&System.Text.RegularExpressions.Regex.IsMatch(u.AbsolutePath,@"/(?:dp|gp/product)/"+System.Text.RegularExpressions.Regex.Escape(active.Asin)+@"(?:/|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 void Next(){import.IsEnabled=false;active=null;if(pending.Count==0){open.IsEnabled=true;skip.IsEnabled=false;list.IsEnabled=true;info.Text=$"Queue complete: {done} imported, {skipped} skipped.";return;}active=pending[0];pending.RemoveAt(0);open.IsEnabled=false;skip.IsEnabled=true;list.IsEnabled=false;info.Text=$"{done+skipped+1} of {total} — {active.Title} | {done} imported, {skipped} skipped";browser.CoreWebView2.Navigate("https://www.amazon.com/dp/"+active.Asin);}
 async Task Import(){if(busy||!Matches()||active is null)return;var target=active;var uri=browser.Source;busy=true;import.IsEnabled=skip.IsEnabled=false;try{var config=AmazonParserSettings.Load(root);var json=await browser.ExecuteScriptAsync(AmazonBrowser.ProductScript.Replace("'#productTitle'",JsonSerializer.Serialize(config.TitleSelector)));if(closed)return;if(browser.Source!=uri||!Matches())throw new InvalidOperationException("Page changed; retry.");var item=JsonSerializer.Deserialize<List<AmazonPageItem>>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})?.FirstOrDefault();if(item is null||!item.Asin.Equals(target.Asin,StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(item.Details))throw new InvalidOperationException("No matching listing details found. Sign in, reload, or skip.");save(target,item);done++;Next();}catch(Exception ex){if(!closed)info.Text=ex.Message;}finally{busy=false;if(!closed){skip.IsEnabled=active!=null;import.IsEnabled=Matches();}}}
}
