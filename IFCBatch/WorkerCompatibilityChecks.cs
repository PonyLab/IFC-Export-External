using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text.Json;

// Reads metadata without loading Autodesk assemblies or starting Revit.
class WorkerCompatibilityChecks {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS: "+message);}
 static string Attribute(MetadataReader reader,string name){
  foreach(var handle in reader.GetAssemblyDefinition().GetCustomAttributes()){
   var attribute=reader.GetCustomAttribute(handle);
   if(attribute.Constructor.Kind!=HandleKind.MemberReference)continue;
   var member=reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
   if(member.Parent.Kind!=HandleKind.TypeReference)continue;
   var type=reader.GetTypeReference((TypeReferenceHandle)member.Parent);
   if(reader.GetString(type.Name)!=name)continue;
   var blob=reader.GetBlobReader(attribute.Value);blob.ReadUInt16();return blob.ReadSerializedString();
  }
  return null;
 }
 static int Main(string[] args){
  try{
   foreach(int year in Enumerable.Range(2020,7)){
    string worker=Path.GetFullPath(Path.Combine(args[0],"bin",year.ToString(),"IFCBatch.Worker.dll"));
    using(var stream=File.OpenRead(worker))using(var pe=new PEReader(stream)){
     var reader=pe.GetMetadataReader();
     var references=reader.AssemblyReferences.Select(h=>reader.GetAssemblyReference(h)).ToArray();
     foreach(string name in new[]{"RevitAPI","RevitAPIUI"}){
      var reference=references.Single(r=>reader.GetString(r.Name)==name);
      string api=Path.Combine(args[1],"Revit "+year,name+".dll");
      Check(reference.Version==AssemblyName.GetAssemblyName(api).Version,year+" references its own "+name);
     }
     string expected=year>=2025?".NETCoreApp,Version=v8.0":".NETFramework,Version=v4.8";
     Check(Attribute(reader,"TargetFrameworkAttribute")==expected,year+" targets "+expected);
     Check(year<2025||!references.Any(r=>reader.GetString(r.Name)=="System.Web.Extensions"),year+" has compatible JSON dependencies");
     Check(pe.PEHeaders.CoffHeader.Machine==Machine.Amd64,year+" worker is x64");
    }
    string exporter=Directory.GetFiles(Path.Combine(args[1],"Revit "+year),"*.dll",SearchOption.AllDirectories)
     .FirstOrDefault(p=>Path.GetFileName(p)=="Autodesk.IFC.Export.UI.dll"||Path.GetFileName(p)=="IFCExportUI.dll");
    if(exporter!=null)using(var stream=File.OpenRead(exporter))using(var pe=new PEReader(stream)){
     var reader=pe.GetMetadataReader();
     var config=reader.TypeDefinitions.Select(h=>reader.GetTypeDefinition(h)).Single(t=>reader.GetString(t.Name)=="IFCExportConfiguration");
     var methods=config.GetMethods().Select(h=>reader.GetString(reader.GetMethodDefinition(h).Name)).ToArray();
     Check(methods.Contains("CreateDefaultConfiguration")&&methods.Contains("UpdateOptions"),year+" IFC exporter exposes configuration API");
     if(year>=2025)Check(reader.TypeDefinitions.Any(h=>reader.GetString(reader.GetTypeDefinition(h).Name)=="IFCExportConfigurationConverter"),year+" IFC exporter supplies native JSON converter");
     else if(!methods.Contains("DeserializeFromJson"))Console.WriteLine("NOTE: "+year+" bundled exporter has no legacy JSON import; default export remains available.");
    }
    if(year>=2025){
     var context=new AssemblyLoadContext("worker-"+year,true);
     try{
      var assembly=context.LoadFromAssemblyPath(worker);
      var journal=assembly.GetType("IFCBatch.Journal",true);
      string dir=Path.Combine(args[2],year.ToString());
      string message="Модель \"Корпус\"\nНовая строка";
      journal.GetMethod("Write").Invoke(null,new object[]{dir,"worker","INFO","compatibility",message,null,null,null,null,null});
      Check((string)journal.GetField("LastError").GetValue(null)=="",year+" journal writes successfully");
      using(var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"worker.jsonl")))){
       Check(json.RootElement.GetProperty("message").GetString()==message&&json.RootElement.GetProperty("row").ValueKind==JsonValueKind.Null,year+" JSON preserves Unicode, quotes, newlines and nulls");
      }
     }finally{context.Unload();}
    }
   }
   return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
