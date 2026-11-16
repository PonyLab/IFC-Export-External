
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Xml.Linq;
using System.Reflection;
using System.Linq;
using System.Windows.Forms;
using IFCBatch;
class QueueChecks {
 static object Field(object o,string n){return o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);}
 static void Invoke(object o,string n,params object[] a){o.GetType().GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(o,a);}
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS: "+message);}
 [STAThread] static int Main(string[] args){
  if(args.Length>0&&args[0]=="--fake")return FakeWorker(args.Length>1?args[1]:"normal");
  if(args.Length>0&&args[0]=="--sleeper"){Thread.Sleep(30000);return 0;}
  if(args.Length>1&&args[0]=="--status-helper")return FeatureChecks.StatusHelper(args[1]);
  try{using(var form=new Launcher()){
   var grid=(DataGridView)Field(form,"grid");var output=(TextBox)Field(form,"output");
   output.Text=@"C:\IFC-output";
   Invoke(form,"AddPaths",new object[]{new[]{@"C:\models-A\Building.rvt",@"C:\models-B\Building.rvt",@"C:\models-A\BUILDING.rvt"}});
   Check(grid.Rows.Count==2,"Source paths deduplicated ignoring case");
   Check(grid.SelectedRows.Count==0&&grid.CurrentCell==null,"Added rows are not automatically selected");
   grid.Rows[0].Selected=true;Invoke(form,"AddPaths",new object[]{new[]{@"C:\models-C\Later.rvt"}});
   Check(grid.Rows[0].Selected&&!grid.Rows[2].Selected,"Appending files preserves manual selection and leaves new rows unselected");
   grid.Rows.RemoveAt(2);grid.ClearSelection();
   Check((string)grid.Rows[0].Cells[2].Value==@"C:\IFC-output\Building.ifc","First target retains model name");
   Check((string)grid.Rows[1].Cells[2].Value==@"C:\IFC-output\Building (2).ifc","Equal names get unique targets");
   output.Text=@"D:\Results";
   Check(grid.Rows.Cast<DataGridViewRow>().All(r=>((string)r.Cells[2].Value).StartsWith(@"D:\Results\")),"Output change updates all targets");
   Check(grid.Columns["progress"].DisplayIndex==1,"Progress is the second displayed column");
   grid.Columns["progress"].DisplayIndex=0;
   Check(grid.Columns["progress"].Index==3,"Reordering preserves underlying job column identity");
   grid.Columns["progress"].DisplayIndex=1;
   grid.ClearSelection();grid.Rows[0].Selected=true;Invoke(form,"RemoveSelected");
   Check(grid.Rows.Count==1&&(string)grid.Rows[0].Cells[1].Value==@"C:\models-B\Building.rvt","Selected file removed");
   Check((string)grid.Rows[0].Cells[2].Value==@"D:\Results\Building.ifc","Target recomputed after removal");

   var dated=(CheckBox)Field(form,"datedFolder");var mask=(TextBox)Field(form,"nameMask");
   dated.Checked=true;mask.Text="{date}_КР";
   var date=(DateTime)Field(form,"exportDate");
   Check((string)grid.Rows[0].Cells[2].Value==Path.Combine(@"D:\Results",date.ToString("yyyy-MM-dd")+"_КР","Building.ifc"),"Mask changes date folder and preserves original model filename");
   mask.Text="АР";
   Check((string)grid.Rows[0].Cells[2].Value==Path.Combine(@"D:\Results",date.ToString("yyyy-MM-dd")+"_АР","Building.ifc"),"Plain folder suffix automatically retains date");
   mask.Text="";
   Check((string)grid.Rows[0].Cells[2].Value==Path.Combine(@"D:\Results",date.ToString("yyyy-MM-dd"),"Building.ifc"),"Empty folder mask uses date only");
   mask.Text="../escape";
   Check((string)grid.Rows[0].Cells[2].Value=="","Folder mask cannot escape destination");
   mask.Text="{model}";
   Check((string)grid.Rows[0].Cells[2].Value=="","Filename placeholders are rejected in folder mask");
   mask.Text="{date}";
   string testRoot=Path.Combine(Path.GetTempPath(),"IFCBatch-check-"+Guid.NewGuid().ToString("N"));
   string dateDir=Path.Combine(testRoot,date.ToString("yyyy-MM-dd"));
   Directory.CreateDirectory(dateDir);string existing=Path.Combine(dateDir,"Building.ifc");
   try{
    File.WriteAllText(existing,"existing IFC");
    output.Text=testRoot;
    Check((string)grid.Rows[0].Cells[2].Value==Path.Combine(dateDir,"Building (2).ifc"),"Existing IFC receives a numbered alternative");
    Check(File.ReadAllText(existing)=="existing IFC","Existing output contents preserved");
   }finally{File.Delete(existing);Directory.Delete(dateDir);Directory.Delete(testRoot);}
   dated.Checked=false;output.Text=@"D:\Results";
   Check((string)grid.Rows[0].Cells[2].Value==@"D:\Results\Building.ifc","Turning off date folder restores direct export");
   for(int i=0;i<3;i++){
    Invoke(form,"ToggleCompact");
    Check(!(bool)grid.Columns["source"].Visible && form.Width<=700,"Compact mode hides paths and shrinks window");
    Invoke(form,"ToggleCompact");
    Check(grid.Columns["source"].Visible&&grid.Columns["target"].Visible,"Full mode restores path columns");
   }
   Invoke(form,"EnterExportMode");
   Check((bool)Field(form,"compact"),"Export startup enters compact mode");
   Invoke(form,"EnterExportMode");
   Check((bool)Field(form,"compact"),"Export startup preserves already compact mode");
   var pin=(CheckBox)Field(form,"pin");pin.Checked=true;
   Check(form.TopMost,"Pin checkbox enables topmost");pin.Checked=false;
   Check(!form.TopMost,"Pin checkbox disables topmost");
   grid.Rows.Clear();Check(grid.Rows.Count==0,"Queue cleared");
  }LayoutChecks();RuntimeChecks();FeatureChecks.Run();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }

 static int FakeWorker(string mode){
  string dir=Environment.GetEnvironmentVariable("IFCBATCH_JOB");
  if(mode=="crash")return 7;
  if(mode=="hang"){Thread.Sleep(30000);return 0;}
  var jobs=XElement.Load(Path.Combine(dir,"job.xml")).Elements("Job").ToArray();
  if(mode=="progress"){
   var first=jobs[0];new XElement("Status",new XAttribute("percent",4),new XAttribute("text","200 / 5000"),new XAttribute("state","running"),new XAttribute("started",DateTime.UtcNow.ToString("o")),new XAttribute("processed",200),new XAttribute("total",5000),new XAttribute("caption","IFC Export: 200 of 5000")).Save(Path.Combine(dir,(string)first.Attribute("id")+".xml"));
   while(!File.Exists(Path.Combine(dir,"stop")))Thread.Sleep(10);
  }
  if(mode=="wait")while(!File.Exists(Path.Combine(dir,"stop")))Thread.Sleep(10);
  foreach(var job in jobs){
   bool cancel=File.Exists(Path.Combine(dir,"stop"));
   new XElement("Status",new XAttribute("percent",cancel?0:100),new XAttribute("text",cancel?"Остановлено":"Готово"),
    new XAttribute("state",cancel?"cancelled":"done"),new XAttribute("started",DateTime.UtcNow.ToString("o")),new XAttribute("elapsed",0.01),new XAttribute("detail","test"))
    .Save(Path.Combine(dir,(string)job.Attribute("id")+".xml"));
  }
  File.WriteAllText(Path.Combine(dir,"finished"),"test");
  return 0;
 }
 static void Pump(BatchSession session){
  var timeout=Stopwatch.StartNew();
  while(!session.Complete&&timeout.Elapsed.TotalSeconds<10){session.Tick();Thread.Sleep(15);}
  Check(session.Complete,"Session reaches terminal state within test deadline");
 }
 static void RuntimeChecks(){
  string temp=Path.GetFullPath(Path.GetTempPath());
  string root=Path.Combine(temp,"IFCBatch-runtime-"+Guid.NewGuid().ToString("N"));
  string exe=Assembly.GetExecutingAssembly().Location;
  var owned=new System.Collections.Generic.List<Process>();
  try{
   var jobs=Enumerable.Range(0,7).Select(i=>new ExportJob(i,"source-"+i+".rvt","target-"+i+".ifc")).ToArray();
   var session=new BatchSession(Path.Combine(root,"batches"),exe,"",jobs,3,"--fake normal");session.Start();owned.Add(session.OwnedProcess);
   Pump(session);
   Check(!session.Failed&&session.Results.Count==7&&session.Results.Values.All(v=>v.State=="done"),"All seven rows survive three-process batching");
   Check(Directory.GetDirectories(session.Root).Length==3,"Restart-every-three produces exactly three batches");
   var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
   var events=File.ReadAllLines(Path.Combine(session.Root,"session.jsonl")).Where(line=>!String.IsNullOrWhiteSpace(line)).Select(line=>serializer.Deserialize<System.Collections.Generic.Dictionary<string,object>>(line)).ToArray();
   Check(events.Count(e=>Convert.ToString(e["event"])=="model.queued")==7,"Audit records every planned model");
   Check(events.Count(e=>Convert.ToString(e["event"])=="model.done")==7,"Audit records all successful models");
   Check(events.Count(e=>Convert.ToString(e["event"])=="process.started")==3&&events.Any(e=>Convert.ToString(e["event"])=="session.finished"),"Audit records process launches and session completion");
   Check(File.ReadAllLines(Path.Combine(session.Root,"summary.csv")).Length==8,"CSV summary contains every successful result");
   Journal.Write(session.Root,"unicode","INFO","test","Успех, \"модель\"\nвторая строка",0,"КР.rvt","КР.ifc",1.25,"details");
   var encoded=serializer.Deserialize<System.Collections.Generic.Dictionary<string,object>>(File.ReadAllText(Path.Combine(session.Root,"unicode.jsonl")));
   Check(Convert.ToString(encoded["message"])=="Успех, \"модель\"\nвторая строка","Structured audit preserves Unicode, quotes and multiline text");
   var stop=new BatchSession(Path.Combine(root,"stop"),exe,"",jobs,1,"--fake wait");stop.Start();owned.Add(stop.OwnedProcess);stop.RequestStop();Pump(stop);
   Check(stop.Results.Values.All(v=>v.State=="cancelled")&&Directory.GetDirectories(stop.Root).Length==1,"Graceful stop never launches a following batch");
   var detach=new BatchSession(Path.Combine(root,"detach"),exe,"",jobs,1,"--fake wait");detach.Start();
   using(var detached=Process.GetProcessById(detach.OwnedProcess.Id)){
    detach.Detach();Check(File.Exists(Path.Combine(detach.CurrentDirectory,"stop")),"closing during export writes stop-after-current-model marker");detach.Dispose();
    Check(detached.WaitForExit(3000)&&Directory.GetDirectories(detach.Root).Length==1,"disposing closed launcher session does not launch more batches or wait in background");
   }
   var progress=new BatchSession(Path.Combine(root,"progress"),exe,"",jobs,1,"--fake progress");progress.Start();owned.Add(progress.OwnedProcess);
   var progressWait=Stopwatch.StartNew();while(!progress.Results.ContainsKey(0)&&progressWait.Elapsed.TotalSeconds<5){progress.Tick();Thread.Sleep(10);}
   Check(progress.Results.ContainsKey(0)&&progress.Results[0].Elements!=null&&progress.Results[0].Elements.Processed==200&&progress.Results[0].Elements.Total==5000&&progress.Results[0].Elements.Percent==4,"worker XML transports element counts and ratio into launcher session");
   progress.RequestStop();Pump(progress);Check(progress.Results[0].Elements==null,"terminal status clears stale element counts");
   var crash=new BatchSession(Path.Combine(root,"crash"),exe,"",jobs,1,"--fake crash");crash.Start();owned.Add(crash.OwnedProcess);Pump(crash);
   Check(crash.Failed&&Directory.GetDirectories(crash.Root).Length==1,"Unexpected exit stops queue without automatic retry");
   var unrelated=Process.Start(new ProcessStartInfo(exe,"--sleeper"){UseShellExecute=false});owned.Add(unrelated);
   var abort=new BatchSession(Path.Combine(root,"abort"),exe,"",jobs,1,"--fake hang");abort.Start();owned.Add(abort.OwnedProcess);
   abort.EmergencyStop();Pump(abort);
   Check(abort.OwnedProcess.HasExited&&!unrelated.HasExited,"Emergency stop terminates only the session-owned helper process");
   Check(abort.Results.Values.All(v=>v.State=="cancelled"),"Emergency stop marks unfinished rows as interrupted");
   var probe=new ResourceProbe();var sample=probe.Sample(Process.GetCurrentProcess());
   Check(sample.TotalGB>0&&sample.FreeGB>=0&&sample.WorkingGB>0,"Telemetry reads real Windows and process memory");
   string csv=ResourceProbe.Csv(sample,"1","Export, \"test\"");
   Check(csv.Contains("\"Export, \"\"test\"\"\""),"Telemetry CSV quotes stage text");
   Console.WriteLine("PASS: Runtime process tests use helper processes; no Revit launched.");
  }finally{
   foreach(var process in owned)try{if(process!=null&&!process.HasExited){process.Kill();process.WaitForExit(2000);}}catch{}
   // Remove only the unique temporary test directory verified inside Windows TEMP.
   string resolved=Path.GetFullPath(root);
   if(!resolved.StartsWith(Path.Combine(temp,"IFCBatch-runtime-"),StringComparison.OrdinalIgnoreCase))throw new Exception("Unexpected test cleanup path");
   if(Directory.Exists(resolved))Directory.Delete(resolved,true);
  }
 }


 static void NoOverlap(Control parent){
  if(parent is DataGridView)return;
  var visible=parent.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
  for(int i=0;i<visible.Length;i++)for(int j=i+1;j<visible.Length;j++){
   var area=System.Drawing.Rectangle.Intersect(visible[i].Bounds,visible[j].Bounds);
   if(area.Width>1&&area.Height>1)throw new Exception("Overlapping controls: "+parent.GetType().Name+" / "+visible[i].Text+" / "+visible[j].Text);
  }
  foreach(var child in visible)NoOverlap(child);
 }
 static void LayoutChecks(){
  using(var form=new Launcher()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-20000,-20000);form.Show();Application.DoEvents();
   ((CheckBox)Field(form,"datedFolder")).Checked=true;
   var grid=(DataGridView)Field(form,"grid");Invoke(form,"AddPaths",new object[]{new[]{@"C:\Models\Example.rvt"}});Application.DoEvents();
   Check(grid.SelectedRows.Count==0&&grid.CurrentCell==null,"Rows remain unselected after shown form processes events");
   foreach(var size in new[]{new System.Drawing.Size(800,470),new System.Drawing.Size(1100,750),new System.Drawing.Size(1320,980)}){
    form.Size=size;Application.DoEvents();NoOverlap(form);
    var footer=(Control)Field(form,"footer");int height=footer.Height;
    foreach(var name in new[]{"start","stop","emergency","logs"})Check(footer.ClientRectangle.Contains(((Control)Field(form,name)).Bounds),"Fixed footer contains "+name+" at "+size.Width+"x"+size.Height);
    var viewport=(ThemeScrollPanel)Field(form,"viewport");viewport.ScrollTo(10000);Application.DoEvents();
    Check(footer.Height==height&&form.PointToClient(footer.PointToScreen(System.Drawing.Point.Empty)).Y+footer.Height<=form.ClientSize.Height,"Footer remains on screen while scrolling");
   }
   Invoke(form,"EnterExportMode");
   foreach(var size in new[]{new System.Drawing.Size(540,350),new System.Drawing.Size(680,500)}){
    form.Size=size;Application.DoEvents();NoOverlap(form);
    var footer=(Control)Field(form,"footer");
    Check(form.PointToClient(footer.PointToScreen(System.Drawing.Point.Empty)).Y+footer.Height<=form.ClientSize.Height,"Compact footer remains visible at "+size.Width+"x"+size.Height);
   }
   form.Close();Console.WriteLine("PASS: Visible control rectangles do not overlap in full/narrow/compact layouts.");
  }
 }

}


