using System.IO;
using Xunit;
namespace VineReviewStudio.Tests;
public sealed class ReviewExportTests
{
 [Fact] public void Export_contains_only_current_assignments_and_latest_edits()
 {
  TestSupport.OnSta(()=>{
   var root=Path.Combine(Path.GetTempPath(),"VineTests",Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(root);
   try {
    var lib=new PhotoLibrary(root);var a=new Order{Title="Phone / case"};var b=new Order{Title="Lamp"};
    var first=lib.Add(TestSupport.Png(System.Windows.Media.Colors.Blue),"one.png","test");
    var second=lib.Add(TestSupport.Png(System.Windows.Media.Colors.Red),"two.png","test");
    lib.Assign(first,a);lib.Assign(second,b);
    var edit=TestSupport.Png(System.Windows.Media.Colors.Green);
    lib.SaveEdit(first.Hash,a,"edit-1",edit);
    var folder=lib.ExportReviewPhotos(a);
    Assert.Equal(edit,File.ReadAllBytes(Assert.Single(Directory.GetFiles(folder))));
    Assert.Throws<InvalidOperationException>(()=>lib.ExportReviewPhotos(a,new[]{second.Hash}));
    lib.Unlink(first.Hash,a);
    Assert.Throws<InvalidOperationException>(()=>lib.ExportReviewPhotos(a));
    Assert.Equal(lib.Bytes(second.Hash),File.ReadAllBytes(Assert.Single(Directory.GetFiles(lib.ExportReviewPhotos(b)))));
    Assert.Equal(2,lib.Photos().Count());
   }finally{TestSupport.DeleteTempDirectory(root);}return true;
  });
 }
}
