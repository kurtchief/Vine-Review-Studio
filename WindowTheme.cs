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
 }
}