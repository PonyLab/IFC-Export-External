using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
#if NET8
using System.Text.Json;
#else
using System.Web.Script.Serialization;
#endif
using System.Globalization;
namespace IFCBatch {
public static class Journal {
 public static string LastError="";
 public static void Write(string dir,string stream,string level,string kind,string message,int? row=null,string source=null,string target=null,double? seconds=null,string detail=null){
  try{
   Directory.CreateDirectory(dir);DateTime utc=DateTime.UtcNow;
   var data=new Dictionary<string,object>{{"utc",utc.ToString("o")},{"local",new DateTimeOffset(utc).ToOffset(TimeSpan.FromHours(8)).ToString("o")},{"pid",Process.GetCurrentProcess().Id},{"level",level},{"event",kind},{"row",row},{"source",source},{"target",target},{"seconds",seconds},{"message",message},{"detail",detail}};
#if NET8
   string line=JsonSerializer.Serialize(data);
#else
   string line=new JavaScriptSerializer().Serialize(data);
#endif
   File.AppendAllText(Path.Combine(dir,stream+".jsonl"),line+Environment.NewLine,Encoding.UTF8);
   string text=new DateTimeOffset(utc).ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm:ss.fff zzz")+" ["+level+"] "+kind+(row.HasValue?" [строка "+row.Value+"]":"")+" — "+message;
   if(source!=null)text+=Environment.NewLine+"  RVT: "+source;
   if(target!=null)text+=Environment.NewLine+"  IFC: "+target;
   if(seconds.HasValue)text+=Environment.NewLine+"  Секунд: "+seconds.Value.ToString("F3",CultureInfo.InvariantCulture);
   if(!String.IsNullOrEmpty(detail))text+=Environment.NewLine+"  "+detail.Replace("\n","\n  ");
   File.AppendAllText(Path.Combine(dir,stream+".log"),text+Environment.NewLine,Encoding.UTF8);
  }catch(Exception ex){LastError=ex.Message;}
 }
 public static string Quote(string text){return "\""+(text??"").Replace("\"","\"\"")+"\"";}
}
}
