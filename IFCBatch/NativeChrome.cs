using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace IFCBatch {
// Retain native scrolling, keyboard and mouse behavior; paint only the system chrome.
internal sealed class NativeChrome : NativeWindow {
 readonly Control control;
 static readonly ConditionalWeakTable<Control,NativeChrome> skins=new ConditionalWeakTable<Control,NativeChrome>();
 public static void Apply(Control control){skins.GetValue(control,c=>new NativeChrome(c));control.Invalidate();}
 NativeChrome(Control owner){control=owner;owner.HandleCreated+=(s,e)=>AssignHandle(owner.Handle);owner.HandleDestroyed+=(s,e)=>ReleaseHandle();if(owner.IsHandleCreated)AssignHandle(owner.Handle);}
 [StructLayout(LayoutKind.Sequential)]struct Rect {public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)]struct ScrollInfo {
  public int Size;public Rect Bounds;public int LineButton,ThumbTop,ThumbBottom,Reserved;
  [MarshalAs(UnmanagedType.ByValArray,SizeConst=6)]public int[] State;
 }
 [DllImport("user32.dll")]static extern bool GetScrollBarInfo(IntPtr window,int objectId,ref ScrollInfo info);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out Rect bounds);
 [DllImport("user32.dll")]static extern IntPtr GetWindowDC(IntPtr window);
 [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr window,IntPtr dc);
 protected override void WndProc(ref Message message){
  base.WndProc(ref message);
  if(Handle==IntPtr.Zero)return;
  switch(message.Msg){
   case 0x000F:case 0x0085:case 0x0114:case 0x0115:case 0x020A:case 0x0005:case 0x00A0:case 0x00A2:case 0x0200:case 0x0202:
    IntPtr dc=GetWindowDC(Handle);if(dc!=IntPtr.Zero){try{using(var graphics=Graphics.FromHdc(dc))PaintBars(graphics);}finally{ReleaseDC(Handle,dc);}}break;
   case 0x0317:case 0x0318:
    if(message.WParam!=IntPtr.Zero)using(var graphics=Graphics.FromHdc(message.WParam))PaintBars(graphics);break;
  }
 }
 void PaintBars(Graphics graphics){
  if(control is ScrollBar)PaintBar(graphics,-4,control is VScrollBar);
  else {PaintBar(graphics,-5,true);PaintBar(graphics,-6,false);}
 }
 void PaintBar(Graphics graphics,int id,bool vertical){
  var info=new ScrollInfo{Size=Marshal.SizeOf(typeof(ScrollInfo)),State=new int[6]};Rect window;
  if(!GetScrollBarInfo(Handle,id,ref info)||!GetWindowRect(Handle,out window)||(info.State[0]&0x8000)!=0)return;
  var bounds=new Rectangle(info.Bounds.Left-window.Left,info.Bounds.Top-window.Top,info.Bounds.Right-info.Bounds.Left,info.Bounds.Bottom-info.Bounds.Top);
  if(bounds.Width<=0||bounds.Height<=0)return;
  using(var brush=new SolidBrush(AppTheme.Input))graphics.FillRectangle(brush,bounds);
  int length=vertical?bounds.Height:bounds.Width;
  int button=Math.Min(info.LineButton,length/2);
  var thumb=vertical?new Rectangle(bounds.X+3,bounds.Y+info.ThumbTop,Math.Max(1,bounds.Width-6),Math.Max(0,info.ThumbBottom-info.ThumbTop)):new Rectangle(bounds.X+info.ThumbTop,bounds.Y+3,Math.Max(0,info.ThumbBottom-info.ThumbTop),Math.Max(1,bounds.Height-6));
  if(thumb.Width>0&&thumb.Height>0){using(var path=ModernButton.Round(thumb,4))using(var brush=new SolidBrush(AppTheme.Muted))graphics.FillPath(brush,path);}
  if(button>0){
   var first=vertical?new Point(bounds.X+bounds.Width/2,bounds.Y+button/2):new Point(bounds.X+button/2,bounds.Y+bounds.Height/2);
   var last=vertical?new Point(first.X,bounds.Bottom-button/2):new Point(bounds.Right-button/2,first.Y);
   DrawArrow(graphics,first,vertical,-1);DrawArrow(graphics,last,vertical,1);
  }
 }
 internal static void DrawArrow(Graphics graphics,Point center,bool vertical,int direction){
  using(var pen=new Pen(AppTheme.Muted,1.5f)){
   if(vertical)graphics.DrawLines(pen,new[]{new Point(center.X-3,center.Y-direction*2),new Point(center.X,center.Y+direction),new Point(center.X+3,center.Y-direction*2)});
   else graphics.DrawLines(pen,new[]{new Point(center.X-direction*2,center.Y-3),new Point(center.X+direction,center.Y),new Point(center.X-direction*2,center.Y+3)});
  }
 }
}
}
