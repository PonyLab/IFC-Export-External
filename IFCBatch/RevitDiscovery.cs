using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using Microsoft.Win32;
namespace IFCBatch {
public static class RevitDiscovery {
 public static readonly string[] SupportedYears=Enumerable.Range(2020,7).Select(y=>y.ToString()).ToArray();
 public static string[] AvailableWorkers(string root){return SupportedYears.Where(y=>Directory.Exists(Path.Combine(root,"bin",y))&&Directory.GetFiles(Path.Combine(root,"bin",y),"IFCBatch.Worker.dll",SearchOption.AllDirectories).Length>0).ToArray();}
 public static void Add(IDictionary<string,string> found,string year,string folder){
  int number;if(!Int32.TryParse(year,out number)||number<2015||number>2099||String.IsNullOrWhiteSpace(folder))return;
  try{string path=Path.GetFullPath(folder.Trim().Trim('"'));if(!path.EndsWith("Revit.exe",StringComparison.OrdinalIgnoreCase))path=Path.Combine(path,"Revit.exe");if(File.Exists(path))found[year]=path;}catch(ArgumentException){}catch(NotSupportedException){}catch(PathTooLongException){}
 }
 public static SortedDictionary<string,string> Find(){
  var found=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  string parent=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Autodesk");
  if(Directory.Exists(parent))foreach(string folder in Directory.GetDirectories(parent,"Revit *"))Add(found,Path.GetFileName(folder).Replace("Revit ",""),folder);
  foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser}){
   try{using(var root=RegistryKey.OpenBaseKey(hive,view)){
    using(var revit=root.OpenSubKey(@"SOFTWARE\Autodesk\Revit"))if(revit!=null)foreach(string name in revit.GetSubKeyNames())using(var key=revit.OpenSubKey(name)){
     string year=new string(name.Where(Char.IsDigit).ToArray());if(key!=null)Add(found,year,Convert.ToString(key.GetValue("InstallationLocation",key.GetValue("InstallLocation",""))));
    }
    using(var uninstall=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))if(uninstall!=null)foreach(string name in uninstall.GetSubKeyNames())using(var key=uninstall.OpenSubKey(name)){
     if(key==null)continue;string display=Convert.ToString(key.GetValue("DisplayName",""));
     var match=System.Text.RegularExpressions.Regex.Match(display,@"^(?:Autodesk\s+)?Revit\s+(20\d{2})(?:\s|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
     if(match.Success)Add(found,match.Groups[1].Value,Convert.ToString(key.GetValue("InstallLocation","")));
    }
   }}catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
  }
  return found;
 }
 public static void Register(string year,string worker,string addinRoot){
  if(!File.Exists(worker))throw new FileNotFoundException("Отсутствует модуль IFC Batch для Revit "+year,worker);
  string dir=Path.Combine(addinRoot,year);Directory.CreateDirectory(dir);
  new XDocument(new XElement("RevitAddIns",new XElement("AddIn",new XAttribute("Type","Application"),new XElement("Name","IFC Export"),new XElement("Assembly",Path.GetFullPath(worker)),new XElement("AddInId","5A340CB0-9A53-4F99-BD9B-C8B392EC9F70"),new XElement("FullClassName","IFCBatch.Worker"),new XElement("VendorId","IFCB"),new XElement("VendorDescription","Local IFC batch exporter")))).Save(Path.Combine(dir,"IFCBatch.addin"));
 }
 public static string AddinRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Autodesk","Revit","Addins");}}
}
}

