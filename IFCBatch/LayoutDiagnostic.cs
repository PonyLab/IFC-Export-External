
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace IFCBatch {
internal static class LayoutDiagnostic {
 [StructLayout(LayoutKind.Sequential)]struct NativeRect {public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)]struct ComboInfo {public int Size;public NativeRect Item,Button;public int State;public IntPtr Combo,Edit,List;}
 [DllImport("user32.dll")]static extern bool GetComboBoxInfo(IntPtr window,ref ComboInfo info);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out NativeRect bounds);
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
 static void CaptureDropDown(ComboBox combo,string dir,string name){
  combo.DroppedDown=true;Application.DoEvents();
  try{
   var info=new ComboInfo{Size=Marshal.SizeOf(typeof(ComboInfo))};NativeRect bounds;
   if(!GetComboBoxInfo(combo.Handle,ref info)||!GetWindowRect(info.List,out bounds))throw new Exception("Dropdown window missing.");
   using(var bitmap=new Bitmap(bounds.Right-bounds.Left,bounds.Bottom-bounds.Top))using(var graphics=Graphics.FromImage(bitmap)){
    IntPtr dc=graphics.GetHdc();try{SendMessage(info.List,0x0317,dc,(IntPtr)0x1E);}finally{graphics.ReleaseHdc(dc);}bitmap.Save(Path.Combine(dir,name+".png"));
   }
  }finally{combo.DroppedDown=false;}
 }
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Field(object form,string name){return form.GetType().GetField(name,flags).GetValue(form);}
 static void Capture(Form form,string dir,string name,StringBuilder report) {
  form.Refresh();Application.DoEvents();
  report.AppendLine(name+" DPI="+form.DeviceDpi+" Size="+form.Size+" Font="+form.Font.Size);
  Walk(form,report);
  if(report.ToString().Contains("OVERLAP "))throw new Exception("Overlapping controls detected.");
  using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(dir,name+".png"));}
 }
 static void Walk(Control parent,StringBuilder report){
  if(parent is DataGridView)return;
  var visible=parent.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
  foreach(var c in visible){
   report.AppendLine(c.GetType().Name+" "+c.Text.Replace("\n"," ")+" bounds="+c.Bounds+" font="+c.Font.Size+" pref="+c.PreferredSize);
   if(c is TableLayoutPanel){var p=(TableLayoutPanel)c;report.AppendLine("ROWS "+String.Join(",",p.RowStyles.Cast<RowStyle>().Select(r=>r.SizeType+":"+r.Height)));}
  }
  for(int i=0;i<visible.Length;i++)for(int j=i+1;j<visible.Length;j++){
   var area=Rectangle.Intersect(visible[i].Bounds,visible[j].Bounds);if(area.Width>1&&area.Height>1)report.AppendLine("OVERLAP "+visible[i].Text+" / "+visible[j].Text);
  }
  foreach(var c in visible)Walk(c,report);
 }
 public static void Run(string dir){
  Directory.CreateDirectory(dir);
  AppTheme.Set(false);
  using(var form=new Launcher()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);
   form.Shown+=(sender,e)=>form.BeginInvoke(new Action(()=>{
    var report=new StringBuilder();
    try{
     ((CheckBox)Field(form,"datedFolder")).Checked=true;
     Capture(form,dir,"full",report);float scale=form.DeviceDpi/96f;
     form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{true});Capture(form,dir,"full-dark",report);
     CaptureDropDown((ComboBox)Field(form,"version"),dir,"versions-dark");CaptureDropDown((ComboBox)Field(form,"restartMode"),dir,"restart-dark");
     form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{false});
     var shell=(TableLayoutPanel)Field(form,"shell");var grid=(DataGridView)Field(form,"grid");
     if(Math.Abs(shell.RowStyles[1].Height-188*scale)>2)throw new Exception("Footer DPI scaling mismatch.");
     if(Math.Abs(grid.RowTemplate.Height-64*scale)>2)throw new Exception("Grid DPI scaling mismatch.");
     if(((Button)Field(form,"start")).Text!="Запуск")throw new Exception("Launch label mismatch.");
     report.AppendLine("CHECK: Footer, table rows and launch label match actual DPI.");
     form.Size=new Size((int)(800*scale),(int)(470*scale));Application.DoEvents();Capture(form,dir,"narrow",report);
     form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{true});Capture(form,dir,"narrow-dark",report);form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{false});
     form.GetType().GetMethod("EnterExportMode",flags).Invoke(form,null);Capture(form,dir,"compact",report);
     form.Size=new Size((int)(540*scale),(int)(350*scale));Application.DoEvents();Capture(form,dir,"compact-min",report);
     form.GetType().GetMethod("AddPaths",flags).Invoke(form,new object[]{new[]{@"D:\Модели\КР\Корпус_КР.rvt"}});
     grid.Rows[0].Cells["progress"].Value="200 / 5 000 эл.";grid.Rows[0].Cells["time"].Value="00:02:37";grid.Rows[0].Tag=4;
     Application.DoEvents();
     if(grid.SelectedRows.Count!=0||grid.CurrentCell!=null)throw new Exception("Added row was automatically selected.");
     report.AppendLine("CHECK: Added row remains unselected at actual DPI.");
     form.Size=new Size((int)(680*scale),(int)(500*scale));Application.DoEvents();Capture(form,dir,"progress",report);
     form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{true});Capture(form,dir,"progress-dark",report);
     grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;foreach(DataGridViewColumn column in grid.Columns)column.Width=(int)(400*scale);
     Capture(form,dir,"horizontal-dark",report);grid.HorizontalScrollingOffset=(int)(180*scale);Capture(form,dir,"horizontal-scrolled-dark",report);
     form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{false});Capture(form,dir,"horizontal-light",report);
     File.WriteAllText(Path.Combine(dir,"probe.log"),"Тест отрисовки журнала при DPI "+form.DeviceDpi);
     using(var viewer=new LogViewer(dir)){
      viewer.ShowInTaskbar=false;viewer.StartPosition=FormStartPosition.Manual;viewer.Location=new Point(-20000,-20000);viewer.Show(form);Application.DoEvents();Capture(viewer,dir,"logs",report);viewer.Close();
     }
     form.GetType().GetMethod("ToggleCompact",flags).Invoke(form,null);Capture(form,dir,"restored-full",report);
     form.GetType().GetMethod("SetTheme",flags).Invoke(form,new object[]{true});Capture(form,dir,"restored-full-dark",report);
    }catch(Exception ex){Environment.ExitCode=1;report.AppendLine("ERROR "+ex);}
    finally{File.WriteAllText(Path.Combine(dir,"layout.txt"),report.ToString(),Encoding.UTF8);form.Close();}
   }));
   Application.Run(form);
  }
 }
 public static void CloseCheck(string dir){
  Directory.CreateDirectory(dir);
  using(var form=new Launcher()){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);
   form.Shown+=(sender,e)=>form.BeginInvoke(new Action(()=>{
    var viewer=new LogViewer(dir);viewer.ShowInTaskbar=false;viewer.StartPosition=FormStartPosition.Manual;viewer.Location=form.Location;viewer.Show(form);
    form.BeginInvoke(new Action(()=>form.Close()));
   }));
   Application.Run(form);
   if(Application.OpenForms.Count!=0)throw new Exception("Windows remain after closing the main form.");
   File.WriteAllText(Path.Combine(dir,"result.txt"),"PASS: main window and owned log viewer closed; message loop returned.");
  }
 }
}
}




