
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using RApplication=Autodesk.Revit.ApplicationServices.Application;

namespace IFCBatch {
public class Worker : IExternalApplication {
 string dir; XElement[] jobs; int index; bool running; string preset;
 public Result OnStartup(UIControlledApplication app) {
  dir=Environment.GetEnvironmentVariable("IFCBATCH_JOB");
  if(String.IsNullOrEmpty(dir)||!File.Exists(Path.Combine(dir,"job.xml")))return Result.Succeeded;
  // Remove the marker so child processes cannot inadvertently execute this queue.
  Environment.SetEnvironmentVariable("IFCBATCH_JOB",null);
  try {
   var xml=XElement.Load(Path.Combine(dir,"job.xml"));jobs=xml.Elements("Job").ToArray();preset=(string)xml.Attribute("preset");
   Journal.Write(dir,"worker","INFO","worker.start","Надстройка запущена",detail:"Revit "+app.ControlledApplication.VersionNumber+"; build "+app.ControlledApplication.VersionBuild+"; preset="+preset);
   app.Idling+=Tick;
  }catch(Exception ex){Journal.Write(dir,"worker","ERROR","worker.start.failed",ex.Message,detail:ex.ToString());File.WriteAllText(Path.Combine(dir,"fatal.txt"),ex.ToString());}
  return Result.Succeeded;
 }
 public Result OnShutdown(UIControlledApplication app){if(!String.IsNullOrEmpty(dir))Journal.Write(dir,"worker","INFO","worker.shutdown","Завершение Revit");app.Idling-=Tick;return Result.Succeeded;}
 void Tick(object sender,IdlingEventArgs args) {
  if(running||jobs==null)return;running=true;
  try {
   if(index>=jobs.Length||File.Exists(Path.Combine(dir,"stop"))) {
    while(index<jobs.Length) {Status(jobs[index++],0,"Остановлено","cancelled",DateTime.UtcNow,0,"Остановка пользователем");}
    Journal.Write(dir,"worker","INFO","batch.finished","Пакет завершён");
    File.WriteAllText(Path.Combine(dir,"finished"),"finished");
    ((UIApplication)sender).Idling-=Tick; return;
   }
   ProcessOne(((UIApplication)sender).Application,jobs[index++]);
  }finally{running=false;}
 }
 void Status(XElement job,int percent,string text,string state,DateTime started,double? elapsed,string detail) {
  Journal.Write(dir,"worker",state=="error"?"ERROR":state=="cancelled"?"WARN":"INFO","model."+state,text,(int)job.Attribute("id"),(string)job.Attribute("source"),(string)job.Attribute("target"),elapsed??(DateTime.UtcNow-started).TotalSeconds,detail);
  string path=Path.Combine(dir,(string)job.Attribute("id")+".xml");
  var xml=new XElement("Status",new XAttribute("percent",percent),new XAttribute("text",text),
   new XAttribute("state",state),new XAttribute("started",started.ToString("o")),new XAttribute("detail",detail??""));
  if(elapsed.HasValue)xml.Add(new XAttribute("elapsed",elapsed.Value.ToString(CultureInfo.InvariantCulture)));
  string temp=path+".tmp";xml.Save(temp);
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
 void ProcessOne(RApplication app,XElement job) {
  DateTime start=DateTime.UtcNow;Document doc=null;string source=(string)job.Attribute("source"),target=(string)job.Attribute("target");
  string detail="";string tempDir=null;
  try {
   Status(job,5,"Проверка модели","running",start,null,"");
   using(var info=BasicFileInfo.Extract(source)) {
    Journal.Write(dir,"worker","INFO","model.metadata","Формат RVT: "+info.Format+"; совместная модель: "+info.IsWorkshared,(int)job.Attribute("id"),source,target,detail:"Размер: "+new FileInfo(source).Length+" байт; открепление с сохранением рабочих наборов; OpenAllWorksets");
    int modelYear; string format=info.Format;
    if(Int32.TryParse(format,out modelYear)&&modelYear>Int32.Parse(app.VersionNumber))
     throw new Exception("Модель Revit "+modelYear+" нельзя открыть в Revit "+app.VersionNumber+". Выберите подходящую версию.");
    using(var options=new OpenOptions()) {
     if(info.IsWorkshared)options.DetachFromCentralOption=DetachFromCentralOption.DetachAndPreserveWorksets;
     options.SetOpenWorksetsConfiguration(new WorksetConfiguration(WorksetConfigurationOption.OpenAllWorksets));
     Status(job,10,"Открытие / открепление","running",start,null,"");
     doc=app.OpenDocumentFile(ModelPathUtils.ConvertUserVisiblePathToModelPath(source),options);
    }
   }
   Status(job,35,"Поиск вида Navisworks","running",start,null,"");
   var views=new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>()
    .Where(v=>!v.IsTemplate&&!v.IsPerspective&&(v.Name.IndexOf("navisworks",StringComparison.OrdinalIgnoreCase)>=0||v.Name.IndexOf("nevisworks",StringComparison.OrdinalIgnoreCase)>=0))
    .OrderBy(v=>v.Name).ToArray();
   Journal.Write(dir,"worker","INFO","view.candidates","Подходящих видов: "+views.Length,(int)job.Attribute("id"),source,target,detail:String.Join("; ",views.Select(v=>v.Name+" [ID "+v.Id+"]")));
   if(views.Length==0)throw new Exception("Не найден неперспективный 3D-вид с Navisworks или Nevisworks в имени.");
   View3D view;
   if(views.Length==1)view=views[0];
   else {
    Status(job,40,"Ожидание выбора вида","running",start,null,"Несколько подходящих видов.");
    using(var choice=new ViewChoice(Path.GetFileName(source),views.Select(v=>v.Name).ToArray())) {
     if(choice.ShowDialog()!=DialogResult.OK)throw new OperationCanceledException("Выбор вида отменён; модель пропущена.");
     view=views[choice.Selected];
    }
   }
   Journal.Write(dir,"worker","INFO","view.selected","Выбран вид: "+view.Name,(int)job.Attribute("id"),source,target,detail:"ID="+view.Id);
   using(var options=new IFCExportOptions()) {
    detail=ApplyPreset(doc,options,view.Id,app);
    Journal.Write(dir,"worker","INFO","preset.applied",detail,(int)job.Attribute("id"),source,target);
    options.FilterViewId=view.Id;
    options.AddOption("VisibleElementsOfCurrentView","true");
    options.AddOption("UseActiveViewGeometry","true");
    options.AddOption("ActiveViewId",view.Id.ToString());
    // Export to a unique staging folder; publish only a completed IFC.
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    if(File.Exists(target))throw new Exception("IFC уже существует: "+target);
    tempDir=Path.Combine(Path.GetDirectoryName(target),".ifcbatch-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempDir);
    Journal.Write(dir,"worker","INFO","export.begin","Начало IFC-экспорта",(int)job.Attribute("id"),source,target,detail:"Временная папка: "+tempDir);
    Status(job,55,"Экспорт IFC…","running",start,null,detail+"; вид: "+view.Name);
    using(var transaction=new Transaction(doc,"IFC Batch export")) {
     transaction.Start();
     try {
      if(!doc.Export(tempDir,Path.GetFileName(target),options))throw new Exception("Revit сообщил об ошибке экспорта IFC.");
     }finally{if(transaction.GetStatus()==TransactionStatus.Started)transaction.RollBack();}
    }
    string exported=Path.Combine(tempDir,Path.GetFileName(target));
    if(!File.Exists(exported)||new FileInfo(exported).Length==0)throw new Exception("Экспортёр не создал ожидаемый IFC. Пресет должен использовать формат IFC, а не IFCZIP/IFCXML.");
    Status(job,95,"Сохранение результата","running",start,null,detail);
    File.Move(exported,target);
    Journal.Write(dir,"worker","INFO","export.published","IFC перемещён на итоговый путь",(int)job.Attribute("id"),source,target,(DateTime.UtcNow-start).TotalSeconds,"Размер IFC: "+new FileInfo(target).Length+" байт");
    foreach(var extra in Directory.GetFiles(tempDir)) {
     // Sidecars are preserved without replacing existing files.
     string dest=Path.Combine(Path.GetDirectoryName(target),Path.GetFileName(extra));
     if(!File.Exists(dest))File.Move(extra,dest);
    }
    if(!Directory.EnumerateFileSystemEntries(tempDir).Any())Directory.Delete(tempDir);
   }
   Journal.Write(dir,"worker","INFO","model.close","Закрытие RVT без сохранения",(int)job.Attribute("id"),source,target);
   doc.Close(false);doc=null;
   Status(job,100,"Готово","done",start,(DateTime.UtcNow-start).TotalSeconds,detail);
  }catch(Exception ex) {
   var actual=ex is TargetInvocationException&&ex.InnerException!=null?ex.InnerException:ex;
   string text=actual is OperationCanceledException?"Пропущено":"Ошибка: "+actual.Message;
   Status(job,0,text,actual is OperationCanceledException?"cancelled":"error",start,(DateTime.UtcNow-start).TotalSeconds,actual.ToString());
   File.AppendAllText(Path.Combine(dir,"errors.log"),DateTime.Now.ToString("s")+" "+source+Environment.NewLine+actual+Environment.NewLine);
  }finally {
   if(doc!=null)try{doc.Close(false);}catch(Exception ex){Journal.Write(dir,"worker","ERROR","model.close.failed",ex.Message,(int)job.Attribute("id"),source,target,detail:ex.ToString());File.AppendAllText(Path.Combine(dir,"errors.log"),"Ошибка закрытия модели: "+ex+Environment.NewLine);}
   // Do not delete staged output automatically: failed exports remain available for diagnosis.
  }
 }
 string ApplyPreset(Document doc,IFCExportOptions options,ElementId view,RApplication app) {
  bool custom=!String.IsNullOrWhiteSpace(preset)&&File.Exists(preset);
  var asm=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="Autodesk.IFC.Export.UI"||a.GetName().Name=="IFCExportUI");
  if(asm==null) {
   string root=Path.GetDirectoryName(typeof(Document).Assembly.Location);
   string candidate=Directory.EnumerateFiles(root,"Autodesk.IFC.Export.UI.dll",SearchOption.AllDirectories).FirstOrDefault();
   if(candidate!=null)asm=Assembly.LoadFrom(candidate);
  }
  if(asm==null) {
   if(custom)throw new Exception("Для JSON-пресетов требуется штатная библиотека IFC Export UI соответствующей версии Revit.");
   return "Стандартные настройки IFC Revit";
  }
  var type=asm.GetType("BIM.IFC.Export.UI.IFCExportConfiguration");
  if(type==null)throw new Exception("Не найдена IFCExportConfiguration в "+asm.Location);
  // Native configuration may need the current document for phases, CRS and saved settings.
  foreach(var name in new[]{"BIM.IFC.Export.UI.IFCCommandOverrideApplication","BIM.IFC.Export.UI.IFCExport"}) {
   var owner=asm.GetType(name);if(owner==null)continue;
   var prop=owner.GetProperty("TheDocument",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
   if(prop!=null&&prop.CanWrite)prop.SetValue(null,doc,null);
   var field=owner.GetField("TheDocument",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
   if(field!=null)field.SetValue(null,doc);
  }
  object config=type.GetMethod("CreateDefaultConfiguration",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);
  if(custom) {
   string json=File.ReadAllText(preset);
   // Use the exporter's own JSON converter when present (same format as Revit UI).
   var converterType=asm.GetType("BIM.IFC.Export.UI.IFCExportConfigurationConverter");
   if(converterType!=null) {
    var newton=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name.Equals("Newtonsoft.Json",StringComparison.OrdinalIgnoreCase));
    if(newton==null)newton=Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(typeof(Document).Assembly.Location),"Newtonsoft.Json.dll"));
    var converterBase=newton.GetType("Newtonsoft.Json.JsonConverter");
    var converters=Array.CreateInstance(converterBase,1);converters.SetValue(Activator.CreateInstance(converterType),0);
    var deserialize=newton.GetType("Newtonsoft.Json.JsonConvert").GetMethod("DeserializeObject",new[]{typeof(string),typeof(Type),converterBase.MakeArrayType()});
    config=deserialize.Invoke(null,new object[]{json,type,converters});
   } else {
    var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
    var values=serializer.Deserialize<Dictionary<string,object>>(json);
    var deserialize=type.GetMethod("DeserializeFromJson",new[]{typeof(IDictionary<string,object>),typeof(System.Web.Script.Serialization.JavaScriptSerializer)});
    if(deserialize==null)throw new Exception("Эта версия экспортёра не поддерживает загрузку JSON-пресетов через известный API.");
    deserialize.Invoke(config,new object[]{values,serializer});
   }
   if(config==null)throw new Exception("Пустой IFC-пресет.");
   var format=type.GetProperty("IFCFileType");
   if(format!=null && !String.Equals(Convert.ToString(format.GetValue(config,null)),"Ifc",StringComparison.OrdinalIgnoreCase))
    throw new Exception("Выберите в пресете формат IFC. IFCZIP и IFCXML не поддерживаются этой очередью.");
  }
  var visible=type.GetProperty("VisibleElementsOfCurrentView");if(visible!=null)visible.SetValue(config,true,null);
  var active=type.GetProperty("UseActiveViewGeometry");if(active!=null)active.SetValue(config,true,null);
  type.GetMethod("UpdateOptions",new[]{typeof(IFCExportOptions),typeof(ElementId)}).Invoke(config,new object[]{options,view});
  try{
   var serialize=type.GetMethod("SerializeConfigToJson",Type.EmptyTypes);
   Journal.Write(dir,"worker","INFO","preset.effective","Эффективная конфигурация IFC; ограничение выбранным видом включено",detail:serialize==null?"Сериализация недоступна":Convert.ToString(serialize.Invoke(config,null)));
  }catch(Exception ex){Journal.Write(dir,"worker","WARN","preset.serialize.failed",ex.Message);}
  return custom?"Пресет: "+preset:"Стандартный пресет Revit";
 }
}
public class ViewChoice : System.Windows.Forms.Form {
 ListBox list=new ListBox();public int Selected {get{return list.SelectedIndex;}}
 public ViewChoice(string filename,string[] names) {
  Text="Выберите вид — "+filename;Width=650;Height=380;StartPosition=FormStartPosition.CenterScreen;
  TopMost=true;MinimizeBox=false;MaximizeBox=false;
  var panel=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(12),RowCount=3,ColumnCount=1};
  panel.RowStyles.Add(new RowStyle(SizeType.Absolute,45));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
  panel.Controls.Add(new Label{Text="Найдено несколько видов Navisworks / Nevisworks. Выберите вид для IFC:",Dock=DockStyle.Fill},0,0);
  list.Dock=DockStyle.Fill;list.Items.AddRange(names);list.SelectedIndex=0;panel.Controls.Add(list,0,1);
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill};
  var ok=new Button{Text="Выгрузить",DialogResult=DialogResult.OK,AutoSize=true};
  var cancel=new Button{Text="Пропустить файл",DialogResult=DialogResult.Cancel,AutoSize=true};
  buttons.Controls.Add(ok);buttons.Controls.Add(cancel);panel.Controls.Add(buttons,0,2);
  Controls.Add(panel);AcceptButton=ok;CancelButton=cancel;
 }
}
}


