using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using IFCBatch;
static class FeatureChecks {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetWindowText(IntPtr window,string text);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int extended,string className,string caption,int style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr window);
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS: "+message);}
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,IntPtr lParam);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr handle,int index);
 [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr handle,IntPtr dc,uint flags);
 static void CheckCaptionPixels(ThemedWindow form){
  var caption=(Control)typeof(ThemedWindow).GetField("caption",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
  using(var bitmap=new Bitmap(form.Width,form.Height)){
   using(var graphics=Graphics.FromImage(bitmap)){var dc=graphics.GetHdc();try{Check(PrintWindow(form.Handle,dc,0),"native whole-window capture succeeds after compact exit");}finally{graphics.ReleaseHdc(dc);}}
   foreach(var button in caption.Controls.OfType<Button>()){
    var origin=form.PointToClient(button.PointToScreen(Point.Empty));var bounds=new Rectangle(origin,button.Size);
    Check(button.Visible&&caption.ClientRectangle.Contains(button.Bounds)&&form.ClientRectangle.Contains(bounds),"caption button remains inside visible window: "+button.AccessibleName);
    int ink=0;var center=new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);int radius=Math.Max(7,(int)(8*form.DeviceDpi/96f));
    for(int y=center.Y-radius;y<=center.Y+radius;y++)for(int x=center.X-radius;x<=center.X+radius;x++){
     var pixel=bitmap.GetPixel(x,y);if(Math.Abs(pixel.R-AppTheme.Text.R)+Math.Abs(pixel.G-AppTheme.Text.G)+Math.Abs(pixel.B-AppTheme.Text.B)<90)ink++;
    }
    Check(ink>=8,"caption glyph is painted in native window capture: "+button.AccessibleName);
   }
   var background=bitmap.GetPixel(form.Width/2,form.Height-3);
   Check(background.ToArgb()==AppTheme.Background.ToArgb(),"restored window paints background beyond the compact surface");
  }
 }
 static IntPtr Position(Point point){return (IntPtr)unchecked((int)((uint)(ushort)point.X|((uint)(ushort)point.Y<<16)));}
 static void CompactReturnChecks(){
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  using(var form=new Launcher()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();Application.DoEvents();
   Func<string,Control> field=name=>(Control)typeof(Launcher).GetField(name,flags).GetValue(form);
   var viewport=(ThemeScrollPanel)field("viewport");var header=(TableLayoutPanel)field("header");
   foreach(bool dark in new[]{false,true})foreach(var size in new[]{new Size(800,470),new Size(1320,980)}){
    AppTheme.Set(dark);form.Size=size;Application.DoEvents();viewport.ScrollTo(100);Application.DoEvents();
    var bounds=form.Bounds;int scroll=viewport.ScrollOffset;float toolsWidth=header.ColumnStyles[1].Width;
    var controls=new[]{field("card"),field("settings"),field("buttons"),field("grid").Parent,field("footer"),header};
    var layout=controls.Select(c=>c.Bounds).ToArray();
    for(int cycle=0;cycle<3;cycle++){
     typeof(Launcher).GetMethod("ToggleCompact",flags).Invoke(form,null);form.Size=new Size(540,350);Application.DoEvents();
     typeof(Launcher).GetMethod("ToggleCompact",flags).Invoke(form,null);Application.DoEvents();
     Check(form.Bounds==bounds&&viewport.ScrollOffset==scroll&&header.ColumnStyles[1].Width==toolsWidth&&controls.Select(c=>c.Bounds).SequenceEqual(layout)&&controls.All(c=>c.Visible),"compact exit restores full window geometry and scroll: dark="+dark+", size="+size+", cycle="+cycle);
     CheckCaptionPixels(form);
    }
   }
   form.Hide();
   foreach(bool originallyMaximized in new[]{false,true}){
    form.WindowState=originallyMaximized?FormWindowState.Maximized:FormWindowState.Normal;
    typeof(Launcher).GetMethod("ToggleCompact",flags).Invoke(form,null);
    form.WindowState=FormWindowState.Maximized;
    typeof(Launcher).GetMethod("ToggleCompact",flags).Invoke(form,null);
    Check(form.WindowState==(originallyMaximized?FormWindowState.Maximized:FormWindowState.Normal),"exit from maximized compact mode restores original full-window state: maximized="+originallyMaximized);
   }
  }
 }
 static void ResizeChecks(ThemedWindow form){
  var original=form.Bounds;
  foreach(int hit in new[]{10,11,12,13,14,15,16,17}){
   form.Bounds=original;var origin=form.PointToScreen(new Point(form.Width/2,form.Height/2));
   SendMessage(form.Handle,0x00A1,(IntPtr)hit,Position(origin));
   SendMessage(form.Handle,0x0200,IntPtr.Zero,Position(form.PointToClient(new Point(origin.X+24,origin.Y+18))));
   SendMessage(form.Handle,0x0202,IntPtr.Zero,IntPtr.Zero);
   bool left=hit==10||hit==13||hit==16,right=hit==11||hit==14||hit==17,top=hit==12||hit==13||hit==14,bottom=hit==15||hit==16||hit==17;
   Check(form.Width==original.Width+(left?-24:right?24:0)&&form.Height==original.Height+(top?-18:bottom?18:0)&&form.Left==original.Left+(left?24:0)&&form.Top==original.Top+(top?18:0)&&!form.Capture,"frameless drag changes bounds and releases capture for edge/corner "+hit);
  }
  form.Bounds=original;
  var caption=(Control)typeof(ThemedWindow).GetField("caption",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
  var start=caption.PointToClient(form.PointToScreen(new Point(2,2)));
  var message=Message.Create(caption.Handle,0x0201,(IntPtr)1,Position(start));
  Check(form.PreFilterMessage(ref message)&&form.Capture,"child controls at the perimeter do not swallow resize presses");
  message=Message.Create(form.Handle,0x0200,IntPtr.Zero,Position(new Point(30000,30000)));form.PreFilterMessage(ref message);
  message=Message.Create(form.Handle,0x0202,IntPtr.Zero,IntPtr.Zero);form.PreFilterMessage(ref message);
  Check(form.Size==form.MinimumSize,"dragging inward respects the minimum window dimensions");
  message=Message.Create(form.Handle,0x0202,IntPtr.Zero,IntPtr.Zero);form.PreFilterMessage(ref message);form.Bounds=original;
  var screenStart=form.PointToScreen(new Point(form.Width-2,form.Height/2));
  SendMessage(form.Handle,0x00A1,(IntPtr)11,Position(screenStart));int changes=0;EventHandler resized=(s,e)=>changes++;form.SizeChanged+=resized;
  try{
   for(int i=1;i<=120;i++)SendMessage(form.Handle,0x0200,IntPtr.Zero,Position(form.PointToClient(new Point(screenStart.X+i,screenStart.Y))));
   Check(form.Bounds==original,"burst of mouse input does not trigger a layout per message");
   var deadline=Stopwatch.StartNew();while(changes==0&&deadline.ElapsedMilliseconds<250){Application.DoEvents();Thread.Sleep(1);}
   Check(changes==1&&form.Width==original.Width+120,"resize frame applies the latest mouse position in one layout");
   SendMessage(form.Handle,0x0200,IntPtr.Zero,Position(form.PointToClient(new Point(screenStart.X+140,screenStart.Y))));
   SendMessage(form.Handle,0x0202,IntPtr.Zero,IntPtr.Zero);
   Check(form.Width==original.Width+140&&!form.Capture,"mouse release flushes the final size without waiting for a frame");
  }finally{form.SizeChanged-=resized;}
  form.Bounds=original;SendMessage(form.Handle,0x00A1,(IntPtr)11,Position(screenStart));
  SendMessage(form.Handle,0x0200,IntPtr.Zero,Position(form.PointToClient(new Point(screenStart.X+100,screenStart.Y))));
  message=Message.Create(form.Handle,0x0100,(IntPtr)Keys.Escape,IntPtr.Zero);form.PreFilterMessage(ref message);
  Check(form.Bounds==original&&!form.Capture,"Escape cancels pending resize without a delayed jump");
 }
 static void HorizontalChecks(){
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  using(var form=new Launcher()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();Application.DoEvents();
   var grid=(DataGridView)typeof(Launcher).GetField("grid",flags).GetValue(form);
   grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;foreach(DataGridViewColumn column in grid.Columns)column.Width=600;
   var bar=grid.Parent.Controls.Cast<Control>().Single(c=>c!=grid);Application.DoEvents();
   Check(grid.ScrollBars==ScrollBars.Vertical&&bar.Visible&&!grid.Controls.OfType<HScrollBar>().Any(c=>c.Visible),"wide table uses custom horizontal scrollbar and hides native horizontal control");
   var type=bar.GetType();type.GetProperty("Value").SetValue(bar,400,null);
   Check(grid.HorizontalScrollingOffset==400,"custom horizontal scrollbar moves table columns");
   grid.HorizontalScrollingOffset=200;Check((int)type.GetProperty("Value").GetValue(bar,null)==200,"keyboard/programmatic table scrolling updates custom thumb");
   var thumb=(Rectangle)type.GetProperty("Thumb",flags).GetValue(bar,null);int grab=thumb.Left+thumb.Width/2;
   type.GetMethod("OnMouseDown",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,grab,bar.Height/2,0)});
   type.GetMethod("OnMouseMove",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,0,grab+100,bar.Height/2,0)});
   type.GetMethod("OnMouseUp",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,grab+100,bar.Height/2,0)});
   Check(grid.HorizontalScrollingOffset>200,"dragging horizontal thumb moves table columns");
   foreach(bool dark in new[]{true,false,true}){
    AppTheme.Set(dark);using(var bitmap=new Bitmap(bar.Width,bar.Height)){bar.DrawToBitmap(bitmap,bar.ClientRectangle);Check(bitmap.GetPixel(bar.Width/2,0).ToArgb()==AppTheme.Input.ToArgb(),"horizontal track keeps theme after interaction: dark="+dark);}
   }
  }
 }
 static void FrameChecks(){
  using(var form=new Launcher()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();Application.DoEvents();
   Check(form.FormBorderStyle==FormBorderStyle.None,"main window has no system caption or painted frame");
   Check((GetWindowLong(form.Handle,-16)&0x00040000)==0&&form.Padding.Left>=5,"window uses a custom themed resize frame without native thick frame");
   Check((GetWindowLong(form.Handle,-20)&0x02000000)==0,"window avoids global compositing that can retain the old compact surface");
   ResizeChecks(form);
   var caption=(Control)typeof(ThemedWindow).GetField("caption",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
   Check(caption.Top==form.Padding.Top&&caption.Visible,"custom caption occupies the top of the client area");
   var point=form.PointToScreen(new Point(0,0));int packed=unchecked((int)((uint)(ushort)point.X|((uint)(ushort)point.Y<<16)));
   Check(SendMessage(form.Handle,0x0084,IntPtr.Zero,(IntPtr)packed).ToInt32()==13,"top-left border retains system diagonal resizing hit test");
   foreach(bool dark in new[]{true,false}){AppTheme.Set(dark);Check(caption.BackColor==AppTheme.Background,"custom caption follows theme: dark="+dark);}
   var close=(Button)caption.Controls.Cast<Control>().Single(c=>c.AccessibleName=="Закрыть");close.PerformClick();Application.DoEvents();Check(!form.Visible,"custom close button closes the main window");
  }
 }
 static void ScrollChecks(){
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  using(var form=new Form())using(var viewport=new ThemeScrollPanel()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);
   viewport.Size=new Size(300,200);form.Controls.Add(viewport);
   var content=new Panel{Size=new Size(300,1000)};viewport.Controls.Add(content);form.Show();Application.DoEvents();
   var bar=viewport.Controls.Cast<Control>().Single(c=>c!=content);
   Check(!viewport.AutoScroll&&bar.Visible&&viewport.ContentWidth==viewport.Width-bar.Width,"main viewport uses its own scrollbar without native AutoScroll chrome");
   viewport.ScrollTo(10000);Check(viewport.ScrollOffset==800&&content.Top==-800,"scroll position clamps to content and exposes its bottom");
   typeof(Control).GetMethod("OnMouseWheel",flags).Invoke(viewport,new object[]{new HandledMouseEventArgs(MouseButtons.None,0,0,0,120)});
   Check(viewport.ScrollOffset<800&&content.Top==-viewport.ScrollOffset,"mouse wheel moves the viewport content");
   var type=bar.GetType();type.GetMethod("OnKeyDown",flags).Invoke(bar,new object[]{new KeyEventArgs(Keys.Home)});
   Check(viewport.ScrollOffset==0,"Home key returns to the top");
   var thumb=(Rectangle)type.GetProperty("Thumb",flags).GetValue(bar,null);
   int grab=thumb.Top+thumb.Height/2;
   type.GetMethod("OnMouseDown",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,bar.Width/2,grab,0)});
   type.GetMethod("OnMouseMove",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,0,bar.Width/2,grab+50,0)});
   Check(viewport.ScrollOffset>0&&content.Top==-viewport.ScrollOffset,"dragging the thumb scrolls content");
   type.GetMethod("OnMouseUp",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,bar.Width/2,grab+50,0)});
   foreach(bool dark in new[]{true,false,true}){
    AppTheme.Set(dark);AppTheme.Apply(form);
    using(var bitmap=new Bitmap(bar.Width,bar.Height)){
     bar.DrawToBitmap(bitmap,bar.ClientRectangle);
     Check(bitmap.GetPixel(0,bar.Height/2).ToArgb()==AppTheme.Input.ToArgb(),"scrollbar track follows theme after interaction: dark="+dark);
    }
   }
   viewport.Height=1100;Check(!bar.Visible&&viewport.ScrollOffset==0&&content.Top==0,"enlarging viewport removes scrollbar and resets offset");
  }
 }
 public static int StatusHelper(string output){
  using(var form=new Form())using(var status=new StatusBar()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Controls.Add(status);
   form.Shown+=(s,e)=>{
    IntPtr handle=IntPtr.Zero;
    try{
     var init=status.Handle;
     handle=CreateWindowEx(0,"msctls_statusbar32","",0x50000000,0,0,300,25,form.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
     using(var bridge=new StatusProgressBridge(form.Handle,p=>{File.WriteAllText(output+".tmp",p.Processed+"|"+p.Total+"|"+p.Percent);File.Move(output+".tmp",output);})){
      if(!bridge.Attached)throw new Exception("Native status bridge did not attach.");
      SetWindowText(handle,"IFC Export: Processing Non Spatial Elements: 200 of 5000 (Element ID: 12345)");
      if(!String.IsNullOrEmpty(bridge.LastError))throw new Exception(bridge.LastError);
      // No message pumping: simulate the synchronous export keeping Revit busy.
      Thread.Sleep(1500);
     }
     SetWindowText(handle,"IFC Export: Processing Non Spatial Elements: 5000 of 5000 (Element ID: 12345)");
    }catch(Exception ex){File.WriteAllText(output,ex.ToString());}
    finally{if(handle!=IntPtr.Zero)DestroyWindow(handle);form.Close();}
   };
   Application.Run(form);
  }
  return 0;
 }
 public static void Run(){
  CompactReturnChecks();
  HorizontalChecks();
  FrameChecks();
  ScrollChecks();
  var sample=RevitProgress.Parse("IFC Export: Processing Non Spatial Elements: 200 of 5000 (Element ID: 12345)");
  Check(sample!=null&&sample.Processed==200&&sample.Total==5000&&sample.Percent==4,"actual Autodesk status format produces 200/5000 and 4 percent");
  sample=RevitProgress.Parse("Экспорт IFC: обработка элементов 1 234 из 5 000 (ID: 888)");
  Check(sample!=null&&sample.Processed==1234&&sample.Total==5000&&sample.Percent==24,"Russian counters with grouping spaces are parsed");
  Check(RevitProgress.Parse("IFC Export: 1 of 0")==null&&RevitProgress.Parse("IFC Export: 5001 of 5000")==null&&RevitProgress.Parse("Load 200 of 5000")==null,"invalid ranges and unrelated operations do not become IFC progress");
  Check(RevitProgress.Parse("IFC Export: 0 of 5000").Percent==0&&RevitProgress.Parse("IFC Export: 5000 of 5000").Percent==100,"zero and complete stage boundaries are preserved");
  string root=Path.Combine(Path.GetTempPath(),"IFCBatch-features-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try{
   string settings=Path.Combine(root,"theme.txt");
   using(var form=new Launcher()){
    var grid=(DataGridView)typeof(Launcher).GetField("grid",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
    typeof(Launcher).GetMethod("AddPaths",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{new[]{@"C:\Models\Theme.rvt"}});
    AppTheme.Set(true);AppTheme.Apply(form);
    Check(form.BackColor==AppTheme.Background&&grid.Rows[0].Cells[0].InheritedStyle.BackColor==AppTheme.Surface&&grid.Rows[0].Cells[0].InheritedStyle.ForeColor==AppTheme.Text,"dark theme covers existing rows and readable text");
    AppTheme.Save(settings);AppTheme.Set(false);AppTheme.Load(settings);Check(AppTheme.Dark,"theme preference survives reload");
    AppTheme.Set(false);AppTheme.Apply(form);Check(form.BackColor==AppTheme.Background&&grid.Rows[0].Cells[0].InheritedStyle.BackColor==Color.White,"switching back restores light rows");
   }
   using(var form=new Launcher()){
    var flags=BindingFlags.NonPublic|BindingFlags.Instance;
    var grid=(DataGridView)typeof(Launcher).GetField("grid",flags).GetValue(form);
    var output=(TextBox)typeof(Launcher).GetField("output",flags).GetValue(form);output.Text=Path.Combine(root,"exports");
    Directory.CreateDirectory(Path.Combine(root,"A"));Directory.CreateDirectory(Path.Combine(root,"B"));
    string first=Path.Combine(root,"A","Model.rvt"),second=Path.Combine(root,"B","Model.RVT"),other=Path.Combine(root,"notes.txt");
    File.WriteAllText(first,"test");File.WriteAllText(second,"test");File.WriteAllText(other,"test");
    var data=new DataObject(DataFormats.FileDrop,new[]{first,second,first,other,Path.Combine(root,"missing.rvt")});
    var drag=new DragEventArgs(data,0,0,0,DragDropEffects.Copy,DragDropEffects.None);
    typeof(Control).GetMethod("OnDragEnter",flags).Invoke(grid,new object[]{drag});Check(grid.AllowDrop&&drag.Effect==DragDropEffects.Copy,"table accepts Explorer RVT file-drop data");
    typeof(Control).GetMethod("OnDragDrop",flags).Invoke(grid,new object[]{drag});
    Check(grid.Rows.Count==2,"drop adds existing RVT files, ignores duplicates, other formats and missing files");
    Check(!String.Equals((string)grid.Rows[0].Cells[2].Value,(string)grid.Rows[1].Cells[2].Value,StringComparison.OrdinalIgnoreCase),"dropped models with equal names keep unique IFC destinations");
    Check(grid.SelectedRows.Count==0&&grid.CurrentCell==null,"dropped rows remain unselected");
    typeof(Launcher).GetField("busy",flags).SetValue(form,true);
    try{drag.Effect=DragDropEffects.Copy;typeof(Control).GetMethod("OnDragOver",flags).Invoke(grid,new object[]{drag});Check(drag.Effect==DragDropEffects.None,"active export refuses queue changes from drag-and-drop");}
    finally{typeof(Launcher).GetField("busy",flags).SetValue(form,false);}
   }
   string ready=Path.Combine(root,"status-window.txt");
   using(var helper=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--status-helper \""+ready+"\""){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
    try{
     var deadline=Stopwatch.StartNew();while(!File.Exists(ready)&&!helper.HasExited&&deadline.Elapsed.TotalSeconds<5)Thread.Sleep(10);
     string received=File.Exists(ready)?File.ReadAllText(ready):"no status";
     Check(received=="200|5000|4","in-process bridge forwards 200/5000 at 4 percent while exporter UI thread is busy; received="+received);
     Check(!helper.HasExited,"counter reaches launcher before synchronous export returns");
    }finally{if(!helper.WaitForExit(3000)){helper.Kill();helper.WaitForExit(2000);}}
    Check(File.ReadAllText(ready)=="200|5000|4","disposing status bridge releases native subscription");
   }
  }finally{AppTheme.Set(false);Directory.Delete(root,true);}
 }
}
