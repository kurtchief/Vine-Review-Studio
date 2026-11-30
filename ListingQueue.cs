using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace VineReviewStudio;
public sealed class ListingQueue:Window {
 readonly WebView2 browser=new();
 readonly ListBox list=new(){MinWidth=250,SelectionMode=SelectionMode.Extended};
 readonly TextBlock info=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8)};
 readonly Button open=new(){Content="Open next selected listing",Padding=new Thickness(10),IsEnabled=false};
 readonly Button import=new(){Content="Import current listing and continue",Padding=new Thickness(10),IsEnabled=false};
 readonly Button skip=new(){Content="Skip / next",Padding=new Thickness(10),IsEnabled=false};
 readonly string root;
 readonly Action<Order,AmazonPageItem> save;
 readonly List<Order> pending=new();
 Order? active;
 int total,done,skipped;
 bool busy,closed,automatic,resumeAfterError;
 int generation;
 readonly DispatcherTimer timeout=new(){Interval=TimeSpan.FromSeconds(45)};
 readonly DispatcherTimer readiness=new(){Interval=TimeSpan.FromSeconds(2)};
 bool probing;
 readonly CheckBox missing=new(){Content="Only products missing listing details",IsChecked=true,Margin=new Thickness(8)};
 readonly CheckBox auto=new(){Content="Automatically import selected listings",Margin=new Thickness(8)};
 readonly Button pause=new(){Content="Pause automatic retrieval",Padding=new Thickness(10),IsEnabled=false};
 readonly ProgressBar progress=new(){Height=8,Margin=new Thickness(8)};
 public ListingQueue(string root,IEnumerable<Order> orders,Action<Order,AmazonPageItem> save){
 this.root=root;this.save=save;Title="Retrieve product details";Width=1350;Height=850;MinWidth=900;MinHeight=600;
 var items=orders.ToList();
 var ink=new SolidColorBrush((Color)ColorConverter.ConvertFromString(WindowTheme.Dark?"#E8EEF8":"#17243A"));var surface=new SolidColorBrush((Color)ColorConverter.ConvertFromString(WindowTheme.Dark?"#1D293B":"#FFFFFF"));var selected=new SolidColorBrush((Color)ColorConverter.ConvertFromString(WindowTheme.Dark?"#36465D":"#DCE7FF"));list.Foreground=ink;list.Background=surface;ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);list.HorizontalContentAlignment=HorizontalAlignment.Stretch;var factory=new FrameworkElementFactory(typeof(TextBlock));factory.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Title"));factory.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);factory.SetValue(TextBlock.MarginProperty,new Thickness(6));list.ItemTemplate=new DataTemplate{VisualTree=factory};var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.ForegroundProperty,ink));style.Setters.Add(new Setter(Control.BackgroundProperty,surface));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));var border=new FrameworkElementFactory(typeof(Border));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});var presenter=new FrameworkElementFactory(typeof(ContentPresenter));border.AppendChild(presenter);style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=border}));var trigger=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};trigger.Setters.Add(new Setter(Control.BackgroundProperty,selected));style.Triggers.Add(trigger);list.ItemContainerStyle=style;
 void Filter(){list.ItemsSource=items.Where(o=>missing.IsChecked!=true||string.IsNullOrWhiteSpace(o.Details)).ToList();list.SelectAll();}
 missing.Checked+=(_,_)=>Filter();missing.Unchecked+=(_,_)=>Filter();
 var all=new Button{Content="Select all"};all.Click+=(_,_)=>list.SelectAll();var none=new Button{Content="Clear selection"};none.Click+=(_,_)=>list.UnselectAll();
 var left=new DockPanel{Width=330,Margin=new Thickness(8)};var tools=new StackPanel();tools.Children.Add(missing);tools.Children.Add(auto);tools.Children.Add(progress);tools.Children.Add(all);tools.Children.Add(none);DockPanel.SetDock(tools,Dock.Top);left.Children.Add(tools);left.Children.Add(list);
 var panel=new DockPanel{Margin=new Thickness(12)};var bar=new WrapPanel();foreach(var b in new[]{open,import,skip,pause}){b.Margin=new Thickness(4);bar.Children.Add(b);}var close=new Button{Content="Close / stop",Padding=new Thickness(10)};close.Click+=(_,_)=>Close();bar.Children.Add(close);DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);DockPanel.SetDock(info,Dock.Bottom);panel.Children.Add(info);DockPanel.SetDock(left,Dock.Left);panel.Children.Add(left);panel.Children.Add(browser);Content=panel;Filter();
 open.Click+=(_,_)=>{if(active!=null||busy)return;pending.Clear();pending.AddRange(list.SelectedItems.Cast<Order>());total=pending.Count;done=skipped=0;automatic=auto.IsChecked==true;resumeAfterError=false;pause.Content="Pause automatic retrieval";pause.IsEnabled=automatic;auto.IsEnabled=false;missing.IsEnabled=false;progress.Maximum=Math.Max(1,total);progress.Value=0;Next();};
 skip.Click+=(_,_)=>{if(active is null)return;RestoreAutomatic();skipped++;Next();};
 pause.Click+=(_,_)=>{if(automatic){Pause("Paused. Resume, import manually or skip.",true);return;}if(active is null)return;automatic=true;resumeAfterError=false;generation++;busy=probing=false;pause.Content="Pause automatic retrieval";timeout.Start();readiness.Start();info.Text="Resuming "+active.Asin;};
 timeout.Tick+=(_,_)=>{timeout.Stop();Pause("Timed out waiting for complete listing "+active?.Asin+". Check for sign-in, verification or unavailable details. Import manually, resume or skip.");};
 readiness.Tick+=async (_,_)=>{
 if(closed||busy||probing||active is null||!automatic)return;
 probing=true;var token=generation;var target=active;
 try{
 if(!Matches())return;
 var config=AmazonParserSettings.Load(root);
 var json=await browser.ExecuteScriptAsync(AmazonBrowser.ProductScript.Replace("'#productTitle'",JsonSerializer.Serialize(config.TitleSelector))).WaitAsync(TimeSpan.FromSeconds(12));
 if(closed||token!=generation||!automatic||busy||!Matches())return;
 var item=JsonSerializer.Deserialize<List<AmazonPageItem>>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})?.FirstOrDefault();
 if(item is null||!item.Asin.Equals(target.Asin,StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(item.Title)||string.IsNullOrWhiteSpace(item.Details))return;
 busy=true;import.IsEnabled=skip.IsEnabled=false;
 try{save(target,item);done++;}finally{busy=false;}
 Next();
 }catch(Exception ex){if(!closed&&token==generation)Pause("Automatic import failed: "+ex.Message);}
 finally{if(token==generation){probing=false;if(!closed&&active!=null&&!busy){import.IsEnabled=true;skip.IsEnabled=true;}}}
 };
 import.Click+=async (_,_)=>await Import();
 Loaded+=async (_,_)=>{try{var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"AmazonBrowser"));if(closed)return;await browser.EnsureCoreWebView2Async(env);if(closed)return;browser.CoreWebView2.Settings.IsPasswordAutosaveEnabled=false;browser.CoreWebView2.Settings.IsGeneralAutofillEnabled=false;browser.CoreWebView2.NavigationStarting+=(_,_)=>{if(active!=null)info.Text=$"Loading {active.Asin}…";};browser.CoreWebView2.NavigationCompleted+=(_,e)=>{if(closed||active is null)return;import.IsEnabled=!busy;if(Matches()&&automatic)info.Text=$"{done+skipped+1} of {total} — checking {active.Asin} | {done} imported, {skipped} skipped";};open.IsEnabled=true;info.Text="Select products, then open the queue. Confirm each listing before moving to the next.";}catch(Exception ex){if(!closed)info.Text=ex.Message;}};
 Closed+=(_,_)=>{closed=true;automatic=false;generation++;timeout.Stop();readiness.Stop();browser.Dispose();};
 }
 bool Matches()=>active!=null&&Uri.TryCreate(browser.CoreWebView2?.Source,UriKind.Absolute,out var u)&&u.Scheme=="https"&&(u.Host=="www.amazon.com"||u.Host=="amazon.com")&&System.Text.RegularExpressions.Regex.IsMatch(u.AbsolutePath,@"/(?:dp|gp/product)/"+System.Text.RegularExpressions.Regex.Escape(active.Asin)+@"(?:/|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 void RestoreAutomatic(){if(!resumeAfterError)return;automatic=true;resumeAfterError=false;pause.Content="Pause automatic retrieval";pause.IsEnabled=true;}
 void Pause(string message,bool intentional=false){resumeAfterError=!intentional&&(automatic||resumeAfterError);automatic=false;generation++;busy=probing=false;timeout.Stop();readiness.Stop();pause.Content="Resume automatic retrieval";pause.IsEnabled=active!=null;import.IsEnabled=skip.IsEnabled=active!=null;info.Text=message;}
 void Next(){generation++;busy=probing=false;timeout.Stop();readiness.Stop();progress.Value=done+skipped;import.IsEnabled=false;active=null;if(pending.Count==0){open.IsEnabled=true;skip.IsEnabled=false;list.IsEnabled=true;auto.IsEnabled=true;missing.IsEnabled=true;pause.IsEnabled=false;automatic=resumeAfterError=false;info.Text=$"Queue complete: {done} imported, {skipped} skipped.";return;}active=pending[0];pending.RemoveAt(0);open.IsEnabled=false;skip.IsEnabled=true;list.IsEnabled=false;list.SelectedItems.Clear();list.SelectedItems.Add(active);list.ScrollIntoView(active);info.Text=$"{done+skipped+1} of {total} — {active.Title} | {done} imported, {skipped} skipped";import.IsEnabled=true;if(automatic){timeout.Start();readiness.Start();}browser.CoreWebView2.Navigate("https://www.amazon.com/dp/"+active.Asin);}
 async Task Import(){if(busy){info.Text="Extraction in progress. Skip to abandon it or wait up to 12 seconds.";return;}if(active is null){info.Text="No active product. Start the queue first.";return;}if(!Matches()){Pause("Cannot import: expected ASIN "+active.Asin+"; current page: "+browser.CoreWebView2?.Source);return;}var target=active;var uri=browser.CoreWebView2.Source;info.Text="Extracting listing details for "+target.Asin+"…";var token=generation;generation++;probing=false;token=generation;busy=true;import.IsEnabled=false;skip.IsEnabled=true;try{var config=AmazonParserSettings.Load(root);var json=await browser.ExecuteScriptAsync(AmazonBrowser.ProductScript.Replace("'#productTitle'",JsonSerializer.Serialize(config.TitleSelector))).WaitAsync(TimeSpan.FromSeconds(12));if(closed||token!=generation)return;if(browser.CoreWebView2.Source!=uri||!Matches())throw new InvalidOperationException("Page changed; retry.");var item=JsonSerializer.Deserialize<List<AmazonPageItem>>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})?.FirstOrDefault();if(item is null)throw new InvalidOperationException("No product title found for "+target.Asin+". Check page or parser selector.");if(!item.Asin.Equals(target.Asin,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("ASIN mismatch: expected "+target.Asin+", received "+item.Asin);if(string.IsNullOrWhiteSpace(item.Details))throw new InvalidOperationException("Product title found, but no listing details detected for "+target.Asin+". Reload or skip.");save(target,item);done++;busy=false;RestoreAutomatic();Next();}catch(Exception ex){if(!closed&&token==generation)Pause("Manual import failed: "+ex.Message);}finally{if(token==generation){busy=false;if(!closed){skip.IsEnabled=active!=null;import.IsEnabled=active!=null;}}}}
}
