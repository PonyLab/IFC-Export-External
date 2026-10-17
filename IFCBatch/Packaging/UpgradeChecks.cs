using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Win32;
namespace IFCBatchSetup {
internal static class UpgradeChecks {
 static void Check(bool value,string text){if(!value)throw new Exception("Upgrade test: "+text);}
 static void Legacy(string payload,string root,string version){
  Package.CopyFiles(payload,root);File.Move(Path.Combine(root,Package.Exe),Path.Combine(root,"IFC Batch.exe"));File.Move(Path.Combine(root,Package.Exe+".config"),Path.Combine(root,"IFC Batch.exe.config"));
  var xml=XElement.Load(Path.Combine(root,Package.Marker));xml.SetAttributeValue("id","IFCBatch.Stable."+version);xml.SetAttributeValue("version",version);
  foreach(var file in xml.Elements("File")){string path=(string)file.Attribute("path");if(path.StartsWith(Package.Exe,StringComparison.OrdinalIgnoreCase))file.SetAttributeValue("path",path.Replace(Package.Exe,"IFC Batch.exe"));}xml.Save(Path.Combine(root,Package.Marker));
 }
 public static void Run(string root,string payload){
  string registry=@"Software\IFCExport\InstallerTests\"+Guid.NewGuid().ToString("N"),desktop=Package.Within(root,"test-desktop"),menu=Package.Within(root,"test-menu"),addins=Package.Within(root,"test-addins"),dest=Package.Within(root,"upgrade-destination");Directory.CreateDirectory(desktop);Directory.CreateDirectory(menu);
  try{
   foreach(string version in new[]{"1.0.3","1.0.4"}){
    string old=Package.Within(root,"legacy-"+version);Legacy(payload,old,version);File.WriteAllText(Path.Combine(old,"my-model.rvt"),"preserve");
    using(var key=Registry.CurrentUser.CreateSubKey(registry+@"\IFCBatch.Stable."+version))key.SetValue("InstallLocation",old);
    foreach(string folder in new[]{desktop,menu})Package.Shortcut(Path.Combine(folder,"IFC Batch "+version+".lnk"),Path.Combine(old,"IFC Batch.exe"),false);
    Package.RegisterAddins(old,new[]{"2021","2024"},addins);
   }
   string locked=Package.Within(root,@"legacy-1.0.3\IFC Batch.exe");bool blocked=false;using(var hold=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.None)){try{Upgrade.Find(Registry.CurrentUser,registry);}catch(IOException){blocked=true;}}Check(blocked,"locked old application must block preflight");Check(File.Exists(locked),"locked preflight must preserve app");
   var oldInstalls=Upgrade.Find(Registry.CurrentUser,registry);Check(oldInstalls.Count==2,"discover both old registrations");
   Package.CopyFiles(payload,dest);Package.RegisterAddins(dest,new[]{"2021","2024"},addins);
   Upgrade.RemoveOld(oldInstalls,dest,Registry.CurrentUser,registry,desktop,menu,addins);
   foreach(string version in new[]{"1.0.3","1.0.4"}){string old=Package.Within(root,"legacy-"+version);Check(!File.Exists(Path.Combine(old,"IFC Batch.exe")),"old EXE removed");Check(File.Exists(Path.Combine(old,"my-model.rvt")),"user model preserved");Check(!File.Exists(Path.Combine(desktop,"IFC Batch "+version+".lnk")),"old desktop shortcut removed");Check(!File.Exists(Path.Combine(menu,"IFC Batch "+version+".lnk")),"old menu shortcut removed");}
   Check(Upgrade.Find(Registry.CurrentUser,registry).Count==0,"old uninstall registrations removed");
   Check(File.Exists(Path.Combine(addins,"2024","IFCBatch.addin")),"new addin preserved");
   File.WriteAllText(Path.Combine(dest,"keep.ifc"),"keep");File.WriteAllText(Path.Combine(dest,Package.Exe),"corrupted");Package.CopyFiles(payload,dest);Package.Validate(dest);Check(File.Exists(Path.Combine(dest,"keep.ifc")),"repair preserves outputs");
   Package.CopyFiles(payload,dest);Package.Validate(dest);
   string same=Package.Within(root,"same-path");Legacy(payload,same,"1.0.4");Package.CopyFiles(payload,same);Check(!File.Exists(Path.Combine(same,"IFC Batch.exe")),"same-path upgrade removes obsolete EXE");Package.Validate(same);
   string unrelated=Package.Within(root,"unrelated");Directory.CreateDirectory(unrelated);File.WriteAllText(Path.Combine(unrelated,Package.Exe),"unrelated");bool rejected=false;try{Package.CopyFiles(payload,unrelated);}catch{rejected=true;}Check(rejected&&File.ReadAllText(Path.Combine(unrelated,Package.Exe))=="unrelated","unowned folder protected");
  }finally{Registry.CurrentUser.DeleteSubKeyTree(registry,false);}
 }
}
}
