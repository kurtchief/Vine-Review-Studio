using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace VineReviewStudio;
public static class WindowTheme {
 public static bool Dark{get;set;}
 public static bool? Show(Window window){Apply(window);return window.ShowDialog();}
 public static void Apply(Window window){if(!Dark)return;var background=new SolidColorBrush(Color.FromRgb(16,24,39));var panel=new SolidColorBrush(Color.FromRgb(29,41,59));var ink=new SolidColorBrush(Color.FromRgb(232,238,248));window.Background=background;window.Foreground=ink;
 var outline=new SolidColorBrush(Color.FromRgb(54,70,93));
 var disabledSurface=new SolidColorBrush(Color.FromRgb(24,34,49));
 var disabledInk=new SolidColorBrush(Color.FromRgb(137,151,172));
 var buttonTemplate=new ControlTemplate(typeof(Button));
 var chrome=new FrameworkElementFactory(typeof(Border),"Chrome");
 chrome.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
 chrome.SetValue(Border.BorderThicknessProperty,new Thickness(1));
 chrome.SetValue(Border.BorderBrushProperty,outline);
 chrome.SetValue(Border.BackgroundProperty,panel);
 chrome.SetBinding(Border.PaddingProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
 var presenter=new FrameworkElementFactory(typeof(ContentPresenter),"Presenter");
 presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);
 presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
 presenter.SetValue(TextBlock.ForegroundProperty,ink);
 chrome.AppendChild(presenter);buttonTemplate.VisualTree=chrome;
 void State(DependencyProperty property,object value,Brush fill,Brush text){var trigger=new Trigger{Property=property,Value=value};trigger.Setters.Add(new Setter(Border.BackgroundProperty,fill,"Chrome"));trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty,text,"Presenter"));buttonTemplate.Triggers.Add(trigger);}
 State(UIElement.IsMouseOverProperty,true,new SolidColorBrush(Color.FromRgb(43,60,84)),ink);
 State(System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty,true,new SolidColorBrush(Color.FromRgb(49,91,160)),Brushes.White);
 State(UIElement.IsEnabledProperty,false,disabledSurface,disabledInk);
 void Visit(DependencyObject node){if(node is Button button){button.Template=buttonTemplate;}if(node is TextBlock text)text.Foreground=ink;if(node is Control control&&node is not Window){control.Foreground=ink;if(node is Button or TextBox or DataGrid or ListBox or ComboBox)control.Background=panel;}foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())Visit(child);}
 Visit(window);
 foreach(var pair in new[]{(SystemColors.WindowBrushKey,panel),(SystemColors.WindowTextBrushKey,ink),(SystemColors.ControlBrushKey,panel),(SystemColors.ControlTextBrushKey,ink),(SystemColors.HighlightBrushKey,new SolidColorBrush(Color.FromRgb(49,91,160))),(SystemColors.HighlightTextBrushKey,Brushes.White)})window.Resources[pair.Item1]=pair.Item2;
 void GridTheme(DependencyObject node){if(node is DataGrid grid){grid.RowBackground=panel;grid.AlternatingRowBackground=background;grid.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;grid.HorizontalGridLinesBrush=new SolidColorBrush(Color.FromRgb(54,70,93));var row=new Style(typeof(DataGridRow));row.Setters.Add(new Setter(Control.ForegroundProperty,ink));grid.RowStyle=row;var cell=new Style(typeof(DataGridCell));cell.Setters.Add(new Setter(Control.ForegroundProperty,ink));cell.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));var selected=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,new SolidColorBrush(Color.FromRgb(49,91,160))));selected.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));cell.Triggers.Add(selected);grid.CellStyle=cell;var header=new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));header.Setters.Add(new Setter(Control.BackgroundProperty,background));header.Setters.Add(new Setter(Control.ForegroundProperty,ink));header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8)));grid.ColumnHeaderStyle=header;}foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())GridTheme(child);}
 GridTheme(window);
 }
}