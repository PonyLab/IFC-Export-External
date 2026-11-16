using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace IFCBatch {
public static class AppTheme {
 public static bool Dark {get;private set;}
 public static Color Background {get{return Dark?Color.FromArgb(24,26,31):Color.FromArgb(245,245,247);}}
 public static Color Surface {get{return Dark?Color.FromArgb(34,37,44):Color.White;}}
 public static Color Input {get{return Dark?Color.FromArgb(44,48,57):Color.FromArgb(230,234,241);}}
 public static Color Text {get{return Dark?Color.FromArgb(232,235,241):Color.FromArgb(35,36,43);}}
 public static Color Muted {get{return Dark?Color.FromArgb(167,174,188):Color.FromArgb(116,117,124);}}
 public static Color Border {get{return Dark?Color.FromArgb(63,69,81):Color.FromArgb(231,231,236);}}
 public static Color Selected {get{return Dark?Color.FromArgb(43,67,99):Color.FromArgb(232,240,252);}}
 public static Color Accent {get{return Dark?Color.FromArgb(99,169,255):Color.FromArgb(0,122,255);}}
 static string Settings {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IFCBatch","theme.txt");}}
 public static void Load(){Load(Settings);}
 public static void Load(string path){try{Set(File.Exists(path)&&File.ReadAllText(path).Trim()=="dark");}catch(IOException){}catch(UnauthorizedAccessException){}}
 public static void Save(string path){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,Dark?"dark":"light");}
 public static void Save(){Save(Settings);}
 public static void Set(bool dark){Dark=dark;foreach(Form form in Application.OpenForms)Apply(form);}
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
 public static void Apply(Control control){
  string role=control.Tag as string;
  if(control is Label&&role==null){var color=control.ForeColor;if(color.R>=75&&color.R<=180&&Math.Abs(color.R-color.G)<15&&Math.Abs(color.R-color.B)<20){role="muted";control.Tag=role;}}
  bool surface=control is TileLayoutPanel||role=="surface";
  bool input=control is TextBoxBase||control is ComboBox||role=="input";
  control.BackColor=input?Input:surface?Surface:control.Parent==null?Background:control.Parent.BackColor;
  control.ForeColor=role=="error"?Color.FromArgb(224,100,110):role=="muted"?Muted:Text;
  var scrollable=control as ScrollableControl;
  if(control is TextBoxBase||control is ScrollBar||(scrollable!=null&&scrollable.AutoScroll))NativeChrome.Apply(control);
  var grid=control as DataGridView;
  if(grid!=null){
   grid.BackgroundColor=Surface;grid.GridColor=Border;grid.DefaultCellStyle.BackColor=Surface;grid.DefaultCellStyle.ForeColor=Text;grid.DefaultCellStyle.SelectionBackColor=Selected;grid.DefaultCellStyle.SelectionForeColor=Text;
   foreach(var style in new[]{grid.RowsDefaultCellStyle,grid.AlternatingRowsDefaultCellStyle,grid.RowTemplate.DefaultCellStyle}){style.BackColor=Surface;style.ForeColor=Text;style.SelectionBackColor=Selected;style.SelectionForeColor=Text;}
   foreach(DataGridViewRow row in grid.Rows){row.DefaultCellStyle.BackColor=Surface;row.DefaultCellStyle.ForeColor=Text;}
   grid.ColumnHeadersDefaultCellStyle.BackColor=Input;grid.ColumnHeadersDefaultCellStyle.ForeColor=Muted;grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=Input;grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=Muted;
   foreach(Control child in grid.Controls)if(child is ScrollBar)NativeChrome.Apply(child);
   grid.Invalidate();return;
  }
  var form=control as Form;
  if(form!=null&&form.IsHandleCreated){int value=Dark?1:0;try{DwmSetWindowAttribute(form.Handle,20,ref value,4);if(form is ThemedWindow){int none=unchecked((int)0xfffffffe);DwmSetWindowAttribute(form.Handle,34,ref none,4);}}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}}
  foreach(Control child in control.Controls)Apply(child);
  control.Invalidate();
 }
}
internal sealed class ThemeComboBox : ComboBox {
 readonly PopupFrame popup=new PopupFrame();
 [StructLayout(LayoutKind.Sequential)]struct NativeRect {public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)]struct ComboInfo {public int Size;public NativeRect Item,Button;public int State;public IntPtr Combo,Edit,List;}
 [DllImport("user32.dll")]static extern bool GetComboBoxInfo(IntPtr window,ref ComboInfo info);
 [DllImport("user32.dll")]static extern IntPtr GetWindowDC(IntPtr window);
 [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr window,IntPtr dc);
 public ThemeComboBox(){FlatStyle=FlatStyle.Flat;DrawMode=DrawMode.OwnerDrawFixed;}
 protected override void OnDropDown(EventArgs e){base.OnDropDown(e);var info=new ComboInfo{Size=Marshal.SizeOf(typeof(ComboInfo))};if(GetComboBoxInfo(Handle,ref info))popup.Attach(info.List);}
 protected override void Dispose(bool disposing){if(disposing)popup.Release();base.Dispose(disposing);}
 sealed class PopupFrame : NativeWindow {
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out NativeRect bounds);
  [DllImport("user32.dll")]static extern IntPtr GetWindowDC(IntPtr window);
  [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr window,IntPtr dc);
  public void Attach(IntPtr handle){if(handle!=Handle){Release();if(handle!=IntPtr.Zero)AssignHandle(handle);}}
  public void Release(){if(Handle!=IntPtr.Zero)ReleaseHandle();}
  protected override void WndProc(ref Message message){
   base.WndProc(ref message);if(Handle==IntPtr.Zero)return;
   if(message.Msg==0x0085||message.Msg==0x000F){IntPtr dc=GetWindowDC(Handle);if(dc!=IntPtr.Zero)try{using(var graphics=Graphics.FromHdc(dc))PaintBorder(graphics);}finally{ReleaseDC(Handle,dc);}}
   else if((message.Msg==0x0317||message.Msg==0x0318)&&message.WParam!=IntPtr.Zero)using(var graphics=Graphics.FromHdc(message.WParam))PaintBorder(graphics);
  }
  void PaintBorder(Graphics graphics){NativeRect bounds;if(GetWindowRect(Handle,out bounds))using(var pen=new Pen(AppTheme.Border,2))graphics.DrawRectangle(pen,1,1,Math.Max(0,bounds.Right-bounds.Left-2),Math.Max(0,bounds.Bottom-bounds.Top-2));}
 }
 protected override void WndProc(ref Message message){
  base.WndProc(ref message);
  if(message.Msg==0x000F||message.Msg==0x0085||message.Msg==0x0007||message.Msg==0x0008){IntPtr dc=GetWindowDC(Handle);if(dc!=IntPtr.Zero)try{using(var graphics=Graphics.FromHdc(dc))PaintChrome(graphics);}finally{ReleaseDC(Handle,dc);}}
  else if((message.Msg==0x0317||message.Msg==0x0318)&&message.WParam!=IntPtr.Zero){using(var graphics=Graphics.FromHdc(message.WParam))PaintChrome(graphics);}
 }
 void PaintChrome(Graphics graphics){
  int arrowWidth=Math.Max(18,(int)Math.Round(20*DeviceDpi/96.0));
  var arrow=new Rectangle(Math.Max(0,Width-arrowWidth),0,arrowWidth,Height);
  using(var brush=new SolidBrush(AppTheme.Input))graphics.FillRectangle(brush,arrow);
  using(var pen=new Pen(Focused?AppTheme.Accent:AppTheme.Border,2))graphics.DrawRectangle(pen,1,1,Math.Max(0,Width-2),Math.Max(0,Height-2));
  NativeChrome.DrawArrow(graphics,new Point(arrow.X+arrow.Width/2,arrow.Height/2),true,1);
 }
 protected override void OnDrawItem(DrawItemEventArgs e){
  Color background=(e.State&DrawItemState.Selected)!=0?AppTheme.Selected:AppTheme.Input;
  using(var brush=new SolidBrush(background))e.Graphics.FillRectangle(brush,e.Bounds);
  string text=e.Index>=0?GetItemText(Items[e.Index]):Text;
  TextRenderer.DrawText(e.Graphics,text,Font,e.Bounds,AppTheme.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  if((e.State&DrawItemState.Focus)!=0)ControlPaint.DrawFocusRectangle(e.Graphics,e.Bounds,AppTheme.Text,background);
 }
}
}
