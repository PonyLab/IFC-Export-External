
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Xml.Linq;
namespace IFCBatch {
public sealed class ExportJob {
 public int Id;public string Source,Target;
 public ExportJob(int id,string source,string target){Id=id;Source=source;Target=target;}
}
public sealed class JobStatus {
 public ElementProgress Elements;
 public string State,Text,Detail;public int Percent;public DateTime Started;public double? Elapsed;
 public bool Terminal {get{return State=="done"||State=="error"||State=="cancelled";}}
}
public sealed class BatchSession : IDisposable {
 readonly List<ExportJob> jobs;readonly string executable,preset,arguments;readonly int batchSize;
 int next,batchNumber;DateTime closingAt;bool closing,stopRequested,emergency;DateTime sessionStarted;
 readonly Dictionary<int,string> logged=new Dictionary<int,string>();
 public string Root {get;private set;} public string CurrentDirectory {get;private set;}
 public Process OwnedProcess {get;private set;} public bool Complete {get;private set;}
 public bool Failed {get;private set;}public string Message {get;private set;}
 public Dictionary<int,JobStatus> Results=new Dictionary<int,JobStatus>();
 public BatchSession(string root,string exe,string config,IEnumerable<ExportJob> items,int restartEvery,string args=""){
  Root=root;executable=exe;preset=config;arguments=args;jobs=items.ToList();
  batchSize=restartEvery<=0?jobs.Count:restartEvery;
  if(jobs.Count==0)throw new ArgumentException("Очередь пуста.");
 }
 public void Start(){
  Directory.CreateDirectory(Root);sessionStarted=DateTime.UtcNow;
  Journal.Write(Root,"session","INFO","session.start","Начало очереди: "+jobs.Count+" моделей; пакет "+batchSize,detail:"Revit: "+executable+"; preset: "+preset+"; OS: "+Environment.OSVersion+"; CLR: "+Environment.Version+"; CPU: "+Environment.ProcessorCount);
  if(!String.IsNullOrEmpty(preset)&&File.Exists(preset)){
   try{File.Copy(preset,Path.Combine(Root,"preset.snapshot.json"),true);Journal.Write(Root,"session","INFO","preset.snapshot","Сохранена копия исходного пресета",detail:preset);}
   catch(Exception ex){Journal.Write(Root,"session","WARN","preset.snapshot.failed",ex.Message,detail:ex.ToString());}
  }
  foreach(var j in jobs)Journal.Write(Root,"session","INFO","model.queued","Добавлена в очередь",j.Id,j.Source,j.Target,detail:File.Exists(j.Source)?"Размер RVT: "+new FileInfo(j.Source).Length+" байт":"RVT отсутствует (тестовая или недоступная модель)");
  LaunchNext();
 }
 void LaunchNext(){
  CurrentDirectory=Path.Combine(Root,"batch-"+(++batchNumber).ToString("000"));Directory.CreateDirectory(CurrentDirectory);
  var xml=new XElement("Jobs",new XAttribute("preset",preset??""));
  foreach(var j in jobs.Skip(next).Take(batchSize))xml.Add(new XElement("Job",new XAttribute("id",j.Id),new XAttribute("source",j.Source),new XAttribute("target",j.Target)));
  next=Math.Min(jobs.Count,next+batchSize);xml.Save(Path.Combine(CurrentDirectory,"job.xml"));
  var psi=new ProcessStartInfo(executable,arguments){UseShellExecute=false};
  psi.EnvironmentVariables["IFCBATCH_JOB"]=CurrentDirectory;
  Journal.Write(Root,"session","INFO","process.start.request","Запуск Revit; пакет "+batchNumber,detail:CurrentDirectory);
  try {OwnedProcess=Process.Start(psi);}catch(Exception ex){Journal.Write(Root,"session","ERROR","process.start.failed",ex.Message,detail:ex.ToString());Finish(true,"Не удалось запустить Revit: "+ex.Message);return;}
  if(OwnedProcess==null)throw new Exception("Не удалось запустить Revit.");
  // Hold the OS process handle; emergency stop never searches processes by name.
  var handle=OwnedProcess.Handle;
  Journal.Write(Root,"session","INFO","process.started","Revit запущен",detail:"PID="+OwnedProcess.Id+"; пакет="+batchNumber);
  closing=false;Message="Запуск Revit · пакет "+batchNumber;
 }
 public void RequestStop(){
  if(Complete)return;
  Journal.Write(Root,"session","WARN","stop.graceful","Запрошена остановка после текущей модели");
  stopRequested=true;
  if(!closing)File.WriteAllText(Path.Combine(CurrentDirectory,"stop"),"stop");
  Message="Остановка после текущей модели";
 }
 public void Detach(){
  if(Complete)return;
  RequestStop();SaveSummary();Journal.Write(Root,"session","WARN","session.detached","Окно IFC Export закрыто. Текущий файл завершится в Revit; следующие пакеты не запускаются.");
 }
 public void Dispose(){if(OwnedProcess!=null){OwnedProcess.Dispose();OwnedProcess=null;}}
 public void EmergencyStop(){
  if(Complete)return;
  ReadResults();Journal.Write(Root,"session","WARN","stop.emergency","Запрошено немедленное завершение собственного процесса Revit",detail:OwnedProcess==null?"Нет процесса":"PID="+OwnedProcess.Id);stopRequested=true;emergency=true;
  // The caller explicitly requested an immediate stop. Only this owned process is terminated.
  if(OwnedProcess!=null&&!OwnedProcess.HasExited)OwnedProcess.Kill();
  Message="Экстренная остановка Revit…";
 }
 void ReadResults(){
  foreach(var j in jobs.Take(next)){
   string path=Path.Combine(CurrentDirectory,j.Id+".xml");if(!File.Exists(path))continue;
   try{
    var x=XElement.Load(path);DateTime began;
    DateTime.TryParse((string)x.Attribute("started"),null,DateTimeStyles.RoundtripKind,out began);
    long? processed=(long?)x.Attribute("processed"),total=(long?)x.Attribute("total");
    var elements=processed.HasValue&&total.HasValue&&total>0&&processed>=0&&processed<=total?new ElementProgress{Processed=processed.Value,Total=total.Value,Caption=(string)x.Attribute("caption")}:null;
    Results[j.Id]=new JobStatus{Elements=elements,State=(string)x.Attribute("state"),Text=(string)x.Attribute("text"),Detail=(string)x.Attribute("detail"),Percent=(int)x.Attribute("percent"),Started=began.ToUniversalTime(),Elapsed=(double?)x.Attribute("elapsed")};
    RecordStatus(j,Results[j.Id]);
   }catch(IOException){}catch(System.Xml.XmlException){}
  }
 }
 void RecordStatus(ExportJob job,JobStatus status){
  string key=status.State+"|"+status.Percent+"|"+status.Text;
  string previous;if(logged.TryGetValue(job.Id,out previous)&&previous==key)return;
  logged[job.Id]=key;
  Journal.Write(Root,"session",status.State=="error"?"ERROR":status.State=="cancelled"?"WARN":"INFO","model."+status.State,status.Text,job.Id,job.Source,job.Target,status.Elapsed,status.Detail);
 }
 void SaveSummary(){
  try{
   var lines=new List<string>{"row_id,source,target,state,stage,elapsed_seconds,output_bytes,detail"};
   foreach(var job in jobs){JobStatus state;Results.TryGetValue(job.Id,out state);
    long bytes=state!=null&&state.State=="done"&&File.Exists(job.Target)?new FileInfo(job.Target).Length:0;
    lines.Add(String.Join(",",new[]{job.Id.ToString(CultureInfo.InvariantCulture),Journal.Quote(job.Source),Journal.Quote(job.Target),Journal.Quote(state==null?"queued":state.State),Journal.Quote(state==null?"":state.Text),state!=null&&state.Elapsed.HasValue?state.Elapsed.Value.ToString("F3",CultureInfo.InvariantCulture):"",bytes.ToString(CultureInfo.InvariantCulture),Journal.Quote(state==null?"":state.Detail)}));
   }
   string path=Path.Combine(Root,"summary.csv"),temp=path+".tmp";File.WriteAllLines(temp,lines,System.Text.Encoding.UTF8);
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }catch(Exception ex){Journal.Write(Root,"session","ERROR","summary.write.failed",ex.Message,detail:ex.ToString());}
 }
 public void Tick(){
  if(Complete)return;
  ReadResults();
  if(emergency){if(OwnedProcess==null||OwnedProcess.HasExited)Finish(false,"Экстренная остановка. Текущий экспорт прерван.");return;}
  if(closing){
   if(OwnedProcess.HasExited){
    Journal.Write(Root,"session","INFO","process.exited","Revit закрыт перед следующим пакетом",detail:"PID="+OwnedProcess.Id+"; exit="+OwnedProcess.ExitCode);
    OwnedProcess.Dispose();OwnedProcess=null;
    if(stopRequested){Finish(false,"Очередь остановлена");return;}
    LaunchNext();return;
   }
   Message=(DateTime.UtcNow-closingAt).TotalSeconds>30?"Revit ожидает закрытия. Проверьте его диалоги.":"Закрытие Revit перед следующим пакетом…";
   return;
  }
  string fatal=Path.Combine(CurrentDirectory,"fatal.txt");
  if(File.Exists(fatal)){Finish(true,File.ReadAllText(fatal));return;}
  // Observe process exit before checking the marker: a running process may finish between these reads.
  bool exited=OwnedProcess.HasExited;
  bool finished=File.Exists(Path.Combine(CurrentDirectory,"finished"));
  if(finished){
   // The marker guarantees final statuses were written; refresh after observing it.
   ReadResults();
   // A completion marker without all row statuses is a protocol failure, not a safe restart.
   if(jobs.Take(next).Any(j=>!Results.ContainsKey(j.Id)||!Results[j.Id].Terminal)){
    Finish(true,"Revit завершил пакет без статуса некоторых моделей.");return;
   }
   if(stopRequested||next>=jobs.Count){Finish(false,stopRequested?"Очередь остановлена":"Очередь завершена");return;}
   SaveSummary();Journal.Write(Root,"session","INFO","batch.finished","Пакет завершён: "+batchNumber);
   closing=true;closingAt=DateTime.UtcNow;
   Journal.Write(Root,"session","INFO","process.close.request","Запрошено обычное закрытие Revit для перезапуска",detail:"PID="+OwnedProcess.Id);
   if(!OwnedProcess.HasExited)OwnedProcess.CloseMainWindow();
   Message="Перезапуск Revit между пакетами…";return;
  }
  if(exited){Journal.Write(Root,"session","ERROR","process.unexpected.exit","Неожиданное завершение Revit",detail:"PID="+OwnedProcess.Id+"; exit="+OwnedProcess.ExitCode);Finish(true,"Revit закрылся до завершения пакета. Проверьте журнал.");return;}
  Message="Обработка · пакет "+batchNumber;
 }
 void Finish(bool failed,string message){
  Failed=failed;Complete=true;Message=message;
  foreach(var j in jobs)if(!Results.ContainsKey(j.Id)||!Results[j.Id].Terminal)
   Results[j.Id]=new JobStatus{State=failed?"error":"cancelled",Text=failed?"Ошибка: Revit завершился":"Остановлено",Detail=message,Started=DateTime.UtcNow,Elapsed=0};
  foreach(var job in jobs)RecordStatus(job,Results[job.Id]);
  SaveSummary();Journal.Write(Root,"session",failed?"ERROR":"INFO","session.finished",message,seconds:(DateTime.UtcNow-sessionStarted).TotalSeconds,detail:"Готово="+Results.Values.Count(v=>v.State=="done")+"; ошибок="+Results.Values.Count(v=>v.State=="error")+"; остановлено="+Results.Values.Count(v=>v.State=="cancelled"));
  File.WriteAllText(Path.Combine(Root,"session-result.txt"),message);
 }
}
public sealed class ResourceSample {
 public DateTime At;public int Pid;public double CpuPercent,WorkingGB,PrivateGB,FreeGB,TotalGB,IoMBps;public bool CpuReady;
 public string Warning="";
}
public sealed class ResourceProbe {
 [StructLayout(LayoutKind.Sequential)] class MemoryStatus {
  public uint Length=(uint)Marshal.SizeOf(typeof(MemoryStatus)),Load;
  public ulong TotalPhys,AvailPhys,TotalPageFile,AvailPageFile,TotalVirtual,AvailVirtual,AvailExtendedVirtual;
 }
 [StructLayout(LayoutKind.Sequential)] struct IoCounters {public ulong ReadOperations,WriteOperations,OtherOperations,ReadBytes,WriteBytes,OtherBytes;}
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GlobalMemoryStatusEx([In,Out]MemoryStatus status);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetProcessIoCounters(IntPtr process,out IoCounters counters);
 int pid=-1;long cpuTicks;ulong ioBytes;DateTime previous,quietSince;
 public ResourceSample Sample(Process process){
  var now=DateTime.UtcNow;var s=new ResourceSample{At=now};
  var mem=new MemoryStatus();if(GlobalMemoryStatusEx(mem)){s.FreeGB=mem.AvailPhys/1073741824.0;s.TotalGB=mem.TotalPhys/1073741824.0;}
  if(process!=null&&!process.HasExited){
   process.Refresh();s.Pid=process.Id;s.WorkingGB=process.WorkingSet64/1073741824.0;s.PrivateGB=process.PrivateMemorySize64/1073741824.0;
   long current=process.TotalProcessorTime.Ticks;IoCounters io;ulong bytes=GetProcessIoCounters(process.Handle,out io)?io.ReadBytes+io.WriteBytes:0;
   if(pid==s.Pid&&previous!=default(DateTime)){
    double seconds=(now-previous).TotalSeconds;
    if(seconds>0){s.CpuReady=true;s.CpuPercent=Math.Max(0,Math.Min(100,(current-cpuTicks)/(double)TimeSpan.TicksPerSecond/seconds/Environment.ProcessorCount*100));s.IoMBps=bytes>=ioBytes?(bytes-ioBytes)/1048576.0/seconds:0;}
   }else quietSince=now;
   if(!s.CpuReady||s.CpuPercent>=0.1||s.IoMBps>=0.004)quietSince=now;
   if((now-quietSince).TotalMinutes>=5)s.Warning="Низкая активность > 5 мин: проверьте диалоги Revit. Это не доказательство зависания.";
   pid=s.Pid;cpuTicks=current;ioBytes=bytes;previous=now;
  }else {pid=-1;previous=default(DateTime);}
  if(s.TotalGB>0&&s.FreeGB<Math.Max(1,s.TotalGB*0.1))s.Warning="Мало свободной RAM. Следующий пакет можно запускать в новом Revit.";
  return s;
 }
 public static string CsvHeader="utc,pid,row_id,stage,cpu_percent,working_set_gb,private_gb,free_ram_gb,total_ram_gb,io_mb_s";
 static string Quote(string value){return "\""+(value??"").Replace("\"","\"\"")+"\"";}
 public static string Csv(ResourceSample s,string row,string stage){
  return String.Join(",",new[]{s.At.ToString("o"),s.Pid.ToString(CultureInfo.InvariantCulture),Quote(row),Quote(stage),
   s.CpuReady?s.CpuPercent.ToString("F2",CultureInfo.InvariantCulture):"",s.WorkingGB.ToString("F3",CultureInfo.InvariantCulture),s.PrivateGB.ToString("F3",CultureInfo.InvariantCulture),
   s.FreeGB.ToString("F3",CultureInfo.InvariantCulture),s.TotalGB.ToString("F3",CultureInfo.InvariantCulture),s.IoMBps.ToString("F3",CultureInfo.InvariantCulture)});
 }
}
}


