using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using Microsoft.Win32;
namespace IFCBatchSetup {
internal sealed class Installation { public string Key,Root; }
internal static class Upgrade {
 internal const string RegistryRoot=@"Software\Microsoft\Windows\CurrentVersion\Uninstall";
 public static bool KnownId(string id){return id==Package.Id||id=="IFCBatch.Stable.1.0.2"||id=="IFCBatch.Stable.1.0.3"||id=="IFCBatch.Stable.1.0.4";}
 public static XElement Read(string root){
  var xml=XElement.Load(Path.Combine(root,Package.Marker));string id=(string)xml.Attribute("id"),version=(string)xml.Attribute("version");System.Version parsed;
  if(!KnownId(id)||!System.Version.TryParse(version,out parsed)||(id!=Package.Id&&id!="IFCBatch.Stable."+version))throw new Exception("Папка не принадлежит установленному IFC Export.");
  if(parsed>new System.Version(Package.Version))throw new Exception("Установлена более новая версия IFC Export.");
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in xml.Elements("File")){
   string relative=(string)file.Attribute("path");
   if(relative==null||!seen.Add(relative)||!Allowed(relative))throw new Exception("Неизвестный файл в составе установленного приложения.");Package.Within(root,relative);
  }
  if(!seen.Contains(id==Package.Id?Package.Exe:"IFC Batch.exe"))throw new Exception("Повреждён состав установленного приложения.");
  return xml;
 }
 static bool Allowed(string relative){return new[]{Package.Exe,Package.Exe+".config","IFC Batch.exe","IFC Batch.exe.config","README.txt"}.Concat(IFCBatch.RevitDiscovery.SupportedYears.Select(y=>@"bin\"+y+@"\IFCBatch.Worker.dll")).Contains(relative,StringComparer.OrdinalIgnoreCase);}
 public static List<Installation> Find(RegistryKey hive,string registryRoot){
  var list=new List<Installation>();using(var parent=hive.OpenSubKey(registryRoot))if(parent!=null)foreach(string name in parent.GetSubKeyNames().Where(KnownId))using(var key=parent.OpenSubKey(name)){
   string path=Convert.ToString(key.GetValue("InstallLocation",""));if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))throw new Exception("Неверный путь предыдущей установки: "+name);
   path=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
   if(Directory.Exists(path)){var xml=Read(path);if((string)xml.Attribute("id")!=name)throw new Exception("Путь предыдущей установки не совпадает с её пакетом: "+name);Package.CheckUnlocked(path,xml);}
   list.Add(new Installation{Key=name,Root=path});
  }return list;
 }
 public static void RemoveOld(IEnumerable<Installation> old,string installed,RegistryKey hive,string registryRoot,string desktop,string menu,string addins){
  foreach(var item in old){
   string exe=item.Key==Package.Id?Package.Exe:"IFC Batch.exe",target=Path.Combine(item.Root,exe);
   string label=item.Key==Package.Id?"IFC Export":"IFC Batch "+item.Key.Substring("IFCBatch.Stable.".Length);
   foreach(string folder in new[]{desktop,menu}){string link=Path.Combine(folder,label+".lnk");if(File.Exists(link))Package.Shortcut(link,target,true);}
   if(!String.Equals(Path.GetFullPath(item.Root),Path.GetFullPath(installed),StringComparison.OrdinalIgnoreCase)&&Directory.Exists(item.Root)){
    RemoveAddins(item.Root,addins);Package.RemoveFiles(item.Root);
   }
   if(item.Key!=Package.Id)hive.DeleteSubKeyTree(registryRoot+"\\"+item.Key,false);
  }
 }
 public static void RemoveAddins(string root,string addins){
  if(!Directory.Exists(addins))return;
  foreach(string dir in Directory.GetDirectories(addins)){
   string file=Path.Combine(dir,"IFCBatch.addin");if(!File.Exists(file))continue;
   var assembly=XDocument.Load(file).Descendants("Assembly").FirstOrDefault();
   if(assembly!=null&&String.Equals(Path.GetFullPath(assembly.Value),Package.Within(root,@"bin\"+Path.GetFileName(dir)+@"\IFCBatch.Worker.dll"),StringComparison.OrdinalIgnoreCase))File.Delete(file);
  }
 }
 public static void Copy(string source,string dest){
  Package.Validate(source);var incoming=XElement.Load(Path.Combine(source,Package.Marker));XElement previous=null;
  if(Directory.Exists(dest)&&Directory.EnumerateFileSystemEntries(dest).Any()){previous=Read(dest);Package.CheckUnlocked(dest,previous);}
  var old=new HashSet<string>(previous==null?new string[0]:previous.Elements("File").Select(f=>(string)f.Attribute("path")),StringComparer.OrdinalIgnoreCase);
  foreach(var file in incoming.Elements("File")){string relative=(string)file.Attribute("path");if(File.Exists(Package.Within(dest,relative))&&!old.Contains(relative))throw new Exception("В папке установки уже есть посторонний файл: "+relative);}
  string backup=Path.Combine(Path.GetTempPath(),"IFCExport-rollback-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(backup);
  if(previous!=null){foreach(string relative in old){string path=Package.Within(dest,relative);if(File.Exists(path)){string saved=Package.Within(backup,relative);Directory.CreateDirectory(Path.GetDirectoryName(saved));File.Copy(path,saved);}}File.Copy(Path.Combine(dest,Package.Marker),Path.Combine(backup,Package.Marker));}
  Directory.CreateDirectory(dest);
  try{
   foreach(var file in incoming.Elements("File")){string relative=(string)file.Attribute("path"),target=Package.Within(dest,relative);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(Package.Within(source,relative),target,true);}
   File.Copy(Path.Combine(source,Package.Marker),Path.Combine(dest,Package.Marker),true);Package.Validate(dest);
   foreach(string relative in old)if(!incoming.Elements("File").Any(f=>String.Equals((string)f.Attribute("path"),relative,StringComparison.OrdinalIgnoreCase))){string path=Package.Within(dest,relative);if(File.Exists(path))File.Delete(path);}
  }catch{
   foreach(var file in incoming.Elements("File")){string relative=(string)file.Attribute("path");if(!old.Contains(relative)&&File.Exists(Package.Within(dest,relative)))File.Delete(Package.Within(dest,relative));}
   foreach(string relative in old){string saved=Package.Within(backup,relative);if(File.Exists(saved))File.Copy(saved,Package.Within(dest,relative),true);}
   if(previous!=null)File.Copy(Path.Combine(backup,Package.Marker),Path.Combine(dest,Package.Marker),true);else if(File.Exists(Path.Combine(dest,Package.Marker)))File.Delete(Path.Combine(dest,Package.Marker));throw;
  }
 }
}
}
