using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
#if NET8
using System.Text.Json.Nodes;
#else
using System.Web.Script.Serialization;
#endif

namespace IFCBatch {
public static class PresetLoader {
 // ElementId was serialized as { IntegerValue: n } by older Revit exporters.
 // New exporters store the phase as an Int64; their importer silently ignores the old object.
 public static string PrepareJson(string json,Type phaseType){
#if NET8
  var values=JsonNode.Parse(json) as JsonObject;
  if(values==null)throw new FormatException("IFC-пресет должен содержать JSON-объект.");
  var phase=values["ActivePhaseId"] as JsonObject;
  if(phase!=null&&(phaseType==typeof(long)||phaseType==typeof(int))){
   var value=phase["Value"]??phase["IntegerValue"];
   if(value==null)throw new FormatException("В ActivePhaseId отсутствует Value или IntegerValue.");
   long number=value.GetValue<long>();
   if(phaseType==typeof(int))checked{values["ActivePhaseId"]=(int)number;}else values["ActivePhaseId"]=number;
  }
  return values.ToJsonString();
#else
  var serializer=new JavaScriptSerializer();
  var values=serializer.DeserializeObject(json) as Dictionary<string,object>;
  if(values==null)throw new FormatException("IFC-пресет должен содержать JSON-объект.");
  object phaseValue;
  if(values.TryGetValue("ActivePhaseId",out phaseValue)&&(phaseType==typeof(long)||phaseType==typeof(int))){
   var phase=phaseValue as IDictionary<string,object>;
   if(phase!=null){
    object value;if(!phase.TryGetValue("Value",out value)&&!phase.TryGetValue("IntegerValue",out value))throw new FormatException("В ActivePhaseId отсутствует Value или IntegerValue.");
    values["ActivePhaseId"]=phaseType==typeof(int)?(object)Convert.ToInt32(value,CultureInfo.InvariantCulture):Convert.ToInt64(value,CultureInfo.InvariantCulture);
   }
  }
  return serializer.Serialize(values);
#endif
 }
 public static object Read(Type type,Type converterType,string json){
  var phase=type.GetProperty("ActivePhaseId");
  json=PrepareJson(json,phase==null?null:phase.PropertyType);
  Type converterBase=converterType;
  while(converterBase!=null&&converterBase.FullName!="Newtonsoft.Json.JsonConverter")converterBase=converterBase.BaseType;
  if(converterBase!=null){
   // Use the assembly that defines this converter's base, avoiding mismatched JSON versions.
   var converters=Array.CreateInstance(converterBase,1);
   converters.SetValue(Activator.CreateInstance(converterType),0);
   var deserializeNewtonsoft=converterBase.Assembly.GetType("Newtonsoft.Json.JsonConvert",true).GetMethod("DeserializeObject",new[]{typeof(string),typeof(Type),converterBase.MakeArrayType()});
   return deserializeNewtonsoft.Invoke(null,new object[]{json,type,converters});
  }
#if NET8
  throw new NotSupportedException("Экспортёр IFC не содержит совместимый JSON-конвертер для .NET 8.");
#else
  var serializer=new JavaScriptSerializer();
  var values=serializer.Deserialize<Dictionary<string,object>>(json);
  var deserialize=type.GetMethod("DeserializeFromJson",new[]{typeof(IDictionary<string,object>),typeof(JavaScriptSerializer)});
  if(deserialize==null)throw new NotSupportedException("Эта версия экспортёра IFC не поддерживает JSON-пресеты. Оставьте поле JSON пустым или обновите экспортёр для выбранного Revit.");
  object config=type.GetMethod("CreateDefaultConfiguration",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);
  deserialize.Invoke(config,new object[]{values,serializer});
  return config;
#endif
 }
}
}
