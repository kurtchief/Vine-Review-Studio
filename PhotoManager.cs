using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace VineReviewStudio;
public sealed class PhotoManager:Window {
 readonly PhotoLibrary library;
 readonly List<Order> orders;
 readonly ListBox photos=new(){SelectionMode=SelectionMode.Extended};
 readonly ListBox products=new();
 readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
 readonly TextBox search=new();
 readonly ComboBox filter=new(){ItemsSource=new[]{"All photos","Unassigned","Assigned"},SelectedIndex=0};
 public PhotoManager(PhotoLibrary library,IEnumerable<Order> orders,Order? selected,Func<Action<byte[],string>,Action<string>,CancellationToken,Task> google){
 this.library=library;this.orders=orders.ToList();Title="Manage review photos";Width=1200;Height=800;
 var panel=new DockPanel{Margin=new Thickness(12)};var bar=new WrapPanel();DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
 var cloud=new Button{Content="Import Google Photos",Margin=new Thickness(4)};var local=new Button{Content="Import local files",Margin=new Thickness(4)};var assign=new Button{Content="Assign selected photos",Margin=new Thickness(4)};var cancel=new Button{Content="Cancel import",IsEnabled=false,Margin=new Thickness(4)};
 foreach(var b in new[]{cloud,local,assign,cancel})bar.Children.Add(b);bar.Children.Add(filter);
 DockPanel.SetDock(status,Dock.Bottom);panel.Children.Add(status);
 var right=new DockPanel{Width=340,Margin=new Thickness(8)};DockPanel.SetDock(right,Dock.Right);panel.Children.Add(right);var label=new TextBlock{Text="Assign to product"};DockPanel.SetDock(label,Dock.Top);right.Children.Add(label);DockPanel.SetDock(search,Dock.Top);right.Children.Add(search);right.Children.Add(products);
 products.DisplayMemberPath="Title";products.ItemsSource=this.orders;products.SelectedItem=selected;search.TextChanged+=(_,_)=>products.ItemsSource=this.orders.Where(o=>o.Title.Contains(search.Text,StringComparison.OrdinalIgnoreCase)||o.Asin.Contains(search.Text,StringComparison.OrdinalIgnoreCase)).ToList();
 var wrap=new FrameworkElementFactory(typeof(WrapPanel));photos.ItemsPanel=new ItemsPanelTemplate(wrap);ScrollViewer.SetHorizontalScrollBarVisibility(photos,ScrollBarVisibility.Disabled);
 var stack=new FrameworkElementFactory(typeof(StackPanel));stack.SetValue(FrameworkElement.WidthProperty,170.0);stack.SetValue(FrameworkElement.MarginProperty,new Thickness(5));var img=new FrameworkElementFactory(typeof(Image));img.SetValue(FrameworkElement.HeightProperty,125.0);img.SetBinding(Image.SourceProperty,new Binding("Path"){Converter=new LocalImageConverter()});stack.AppendChild(img);var txt=new FrameworkElementFactory(typeof(TextBlock));txt.SetBinding(TextBlock.TextProperty,new Binding("Label"));txt.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);stack.AppendChild(txt);photos.ItemTemplate=new DataTemplate{VisualTree=stack};panel.Children.Add(photos);Content=panel;
 filter.SelectionChanged+=(_,_)=>Refresh();assign.Click+=(_,_)=>{try{if(products.SelectedItem is not Order o){status.Text="Select a product.";return;}var items=photos.SelectedItems.Cast<Row>().ToArray();foreach(var row in items)library.Assign(row.Photo,o);Refresh();status.Text=$"Assigned {items.Length} photos to {o.Title}.";}catch(Exception ex){status.Text=ex.Message;}};
 local.Click+=(_,_)=>{var d=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="Images|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff"};if(d.ShowDialog()!=true)return;int count=0,failed=0;foreach(var path in d.FileNames){try{library.Add(File.ReadAllBytes(path),Path.GetFileName(path),"Local");count++;}catch{failed++;}}Refresh();status.Text=$"Processed {count}; failed {failed}.";};
 CancellationTokenSource? running=null;cancel.Click+=(_,_)=>running?.Cancel();Closing+=(_,e)=>{if(running!=null){running.Cancel();e.Cancel=true;status.Text="Cancelling import; close again when finished.";}};cloud.Click+=async (_,_)=>{using var c=new CancellationTokenSource(TimeSpan.FromMinutes(15));running=c;cloud.IsEnabled=local.IsEnabled=assign.IsEnabled=false;cancel.IsEnabled=true;try{await google((bytes,name)=>library.Add(bytes,name,"Google Photos"),m=>status.Text=m,c.Token);}catch(Exception ex){status.Text=ex.Message;}finally{running=null;cloud.IsEnabled=local.IsEnabled=assign.IsEnabled=true;cancel.IsEnabled=false;Refresh();}};Refresh();
 }
 sealed record Row(PhotoLibrary.Photo Photo,string Path,string Label);
 void Refresh(){photos.ItemsSource=library.Photos().Select(p=>new{p,n=orders.Count(o=>library.Assigned(p,o))}).Where(x=>filter.SelectedIndex==0||filter.SelectedIndex==1&&x.n==0||filter.SelectedIndex==2&&x.n>0).OrderByDescending(x=>x.p.Imported).Select(x=>new Row(x.p,library.Materialize(x.p),x.p.Name+" — "+(x.n==0?"Unassigned":$"{x.n} product(s)"))).ToList();}
}
