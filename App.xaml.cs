using System.IO;
using System.Windows;
namespace VineReviewStudio;
public partial class App : Application {
 protected override void OnStartup(StartupEventArgs e){
 DispatcherUnhandledException+=(_,args)=>{try{var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VineReviewStudio");Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"startup-errors.log"),DateTimeOffset.Now+" "+args.Exception+Environment.NewLine);}catch{} MessageBox.Show(args.Exception.ToString(),"Vine Review Studio error",MessageBoxButton.OK,MessageBoxImage.Error);args.Handled=true;Shutdown(1);};
 base.OnStartup(e);
 }
}