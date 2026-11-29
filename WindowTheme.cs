using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace VineReviewStudio;
public static class WindowTheme {
 public static bool Dark{get;set;}
 public static bool? Show(Window window){Apply(window);return window.ShowDialog();}
 public static void Apply(Window window){if(!Dark)return;var background=new SolidColorBrush(Color.FromRgb(16,24,39));var panel=new SolidColorBrush(Color.FromRgb(29,41,59));var ink=new SolidColorBrush(Color.FromRgb(232,238,248));window.Background=background;window.Foreground=ink;
 void Visit(DependencyObject node){if(node is TextBlock text)text.Foreground=ink;if(node is Control control&&node is not Window){control.Foreground=ink;if(node is Button or TextBox or DataGrid or ListBox or ComboBox)control.Background=panel;}foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())Visit(child);}
 Visit(window);
 foreach(var pair in new[]{(SystemColors.WindowBrushKey,panel),(SystemColors.WindowTextBrushKey,ink),(SystemColors.ControlBrushKey,panel),(SystemColors.ControlTextBrushKey,ink),(SystemColors.HighlightBrushKey,new SolidColorBrush(Color.FromRgb(49,91,160))),(SystemColors.HighlightTextBrushKey,Brushes.White)})window.Resources[pair.Item1]=pair.Item2;
 void GridTheme(DependencyObject node){if(node is DataGrid grid){grid.RowBackground=panel;grid.AlternatingRowBackground=background;grid.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;grid.HorizontalGridLinesBrush=new SolidColorBrush(Color.FromRgb(54,70,93));var row=new Style(typeof(DataGridRow));row.Setters.Add(new Setter(Control.ForegroundProperty,ink));grid.RowStyle=row;var cell=new Style(typeof(DataGridCell));cell.Setters.Add(new Setter(Control.ForegroundProperty,ink));cell.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));var selected=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,new SolidColorBrush(Color.FromRgb(49,91,160))));selected.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));cell.Triggers.Add(selected);grid.CellStyle=cell;var header=new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));header.Setters.Add(new Setter(Control.BackgroundProperty,background));header.Setters.Add(new Setter(Control.ForegroundProperty,ink));header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8)));grid.ColumnHeaderStyle=header;}foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())GridTheme(child);}
 GridTheme(window);
 }
}