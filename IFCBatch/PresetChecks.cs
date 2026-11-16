using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using IFCBatch;
#if NET8
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#else
using System.Web.Script.Serialization;
#endif

// Tests the loader against both serializer contracts without loading native Revit DLLs.
class PresetChecks {
 static void Check(bool value,string message){if(!value)throw new Exception(message);Console.WriteLine("PASS: "+message);}
 static int Main(string[] args){
  try{
   string json=File.ReadAllText(args[0]);
   var config=(ProbeConfig)PresetLoader.Read(typeof(ProbeConfig),typeof(ProbeConverter),json);
   Check(config.Name=="STG_IFC2x3 export settings","sample preset name preserved");
   Check(config.IFCVersion==21&&config.IFCFileType==0,"IFC 2x3 Coordination View 2.0 and IFC file format preserved");
   Check(config.ActivePhaseId==3,"legacy ActivePhaseId.IntegerValue becomes Int64 3");
   Check(config.Values.Count==40,"all 40 sample properties reach native importer contract");
   foreach(string key in new[]{"ExportInternalRevitPropertySets","ExportPartsAsBuildingElements","IncludeSiteElevation","StoreIFCGUID","ExportRoomsInView","IncludeSteelElements","VisibleElementsOfCurrentView","UseActiveViewGeometry"})Check(Convert.ToBoolean(config.Values[key]),key+" remains true");
   foreach(string key in new[]{"ExportBaseQuantities","ExportIFCCommonPropertySets","ExportLinkedFiles","ExportUserDefinedPsets","ExportUserDefinedParameterMapping"})Check(!Convert.ToBoolean(config.Values[key]),key+" remains false");
   bool rejected=false;try{PresetLoader.Read(typeof(ProbeConfig),typeof(ProbeConverter),"[]");}catch{rejected=true;}Check(rejected,"non-object preset rejected");
   rejected=false;try{PresetLoader.PrepareJson("{\"ActivePhaseId\":{}}",typeof(long));}catch{rejected=true;}Check(rejected,"malformed legacy phase rejected instead of silently ignored");
   Check(PresetLoader.PrepareJson("{\"ActivePhaseId\":5000000000}",typeof(long)).Contains("5000000000"),"64-bit phase ID preserved");
   Check(Convert.ToInt32(config.Values["ActiveViewId"])==-1,"preset ActiveViewId retained for worker to replace with selected view");
   return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
public class ProbeConfig {
 public string Name {get;set;}
 public int IFCVersion {get;set;}
 public int IFCFileType {get;set;}
 public long ActivePhaseId {get;set;}
 public IDictionary<string,object> Values {get;set;}
 public static ProbeConfig CreateDefaultConfiguration(){return new ProbeConfig();}
#if !NET8
 public void DeserializeFromJson(IDictionary<string,object> values,JavaScriptSerializer serializer){
  Values=values;Name=serializer.ConvertToType<string>(values["Name"]);IFCVersion=serializer.ConvertToType<int>(values["IFCVersion"]);IFCFileType=serializer.ConvertToType<int>(values["IFCFileType"]);ActivePhaseId=serializer.ConvertToType<long>(values["ActivePhaseId"]);
 }
#endif
}
#if NET8
public class ProbeConverter : JsonConverter {
 public override bool CanConvert(Type type){return type==typeof(ProbeConfig);}
 public override object ReadJson(JsonReader reader,Type type,object existing,JsonSerializer serializer){
  var values=JObject.Load(reader);return new ProbeConfig{Name=(string)values["Name"],IFCVersion=(int)values["IFCVersion"],IFCFileType=(int)values["IFCFileType"],ActivePhaseId=(long)values["ActivePhaseId"],Values=values.ToObject<Dictionary<string,object>>()};
 }
 public override void WriteJson(JsonWriter writer,object value,JsonSerializer serializer){throw new NotSupportedException();}
}
#else
public class ProbeConverter : JavaScriptConverter {
 public override IEnumerable<Type> SupportedTypes {get{return new[]{typeof(ProbeConfig)};}}
 public override object Deserialize(IDictionary<string,object> values,Type type,JavaScriptSerializer serializer){throw new Exception("Legacy contract must call native DeserializeFromJson directly.");}
 public override IDictionary<string,object> Serialize(object value,JavaScriptSerializer serializer){throw new NotSupportedException();}
}
#endif
