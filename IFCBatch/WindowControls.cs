using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.Versioning;
using System.Runtime.InteropServices;
[assembly:TargetFramework(".NETFramework,Version=v4.8")]
namespace IFCBatch {
public class ThemedWindow : Form, IMessageFilter {
 bool resizing,resizeCursor,filterAdded;int resizeHit;Point resizeOrigin;Rectangle resizeBounds;
 readonly Timer resizeTimer=new Timer{Interval=16};Rectangle pendingBounds;bool resizePending;
 readonly TableLayoutPanel caption=new TableLayoutPanel();readonly Label captionText=new Label();
 readonly CaptionButton minimize=new CaptionButton(0),maximize=new CaptionButton(1),close=new CaptionButton(2);
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,IntPtr lParam);
 [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr handle,IntPtr rect,IntPtr region,uint flags);
 protected void RefreshWindowSurface(){
  if(!IsHandleCreated||IsDisposed)return;
  PerformLayout();caption.PerformLayout();Invalidate(true);
  // Refresh the real window and its descendants, including native caption button handles.
  RedrawWindow(Handle,IntPtr.Zero,IntPtr.Zero,0x0001|0x0004|0x0080|0x0100|0x0400);
 }
 public ThemedWindow(){
  FormBorderStyle=FormBorderStyle.None;Padding=new Padding(6);DoubleBuffered=true;
  SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  resizeTimer.Tick+=(s,e)=>ApplyResize();
  caption.Dock=DockStyle.Top;caption.Height=34;caption.Margin=Padding.Empty;caption.ColumnCount=4;caption.RowCount=1;
  caption.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<3;i++)caption.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,44));
  caption.RowStyles.Add(new RowStyle(SizeType.Percent,100));captionText.Dock=DockStyle.Fill;captionText.TextAlign=ContentAlignment.MiddleLeft;captionText.Padding=new Padding(12,0,0,0);captionText.Margin=Padding.Empty;captionText.AutoEllipsis=true;
  caption.Controls.Add(captionText,0,0);caption.Controls.Add(minimize,1,0);caption.Controls.Add(maximize,2,0);caption.Controls.Add(close,3,0);Controls.Add(caption);
  minimize.Click+=(s,e)=>WindowState=FormWindowState.Minimized;
  maximize.Click+=(s,e)=>ToggleMaximize();close.Click+=(s,e)=>Close();
  MouseEventHandler drag=(s,e)=>{if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0x00A1,(IntPtr)2,IntPtr.Zero);}};
  caption.MouseDown+=drag;captionText.MouseDown+=drag;captionText.DoubleClick+=(s,e)=>ToggleMaximize();caption.DoubleClick+=(s,e)=>ToggleMaximize();
 }
 void ToggleMaximize(){if(MaximizeBox)WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);if(!filterAdded){Application.AddMessageFilter(this);filterAdded=true;}}
 protected override void OnHandleDestroyed(EventArgs e){if(filterAdded){Application.RemoveMessageFilter(this);filterAdded=false;}EndResize(false);base.OnHandleDestroyed(e);}
 int ResizeHit(Point point){
  if(WindowState!=FormWindowState.Normal||!ClientRectangle.Contains(point))return 0;
  int edge=Math.Max(5,(int)Math.Round(6*DeviceDpi/96.0));bool left=point.X<edge,right=point.X>=ClientSize.Width-edge,top=point.Y<edge,bottom=point.Y>=ClientSize.Height-edge;
  return top?(left?13:right?14:12):bottom?(left?16:right?17:15):left?10:right?11:0;
 }
 static Cursor EdgeCursor(int hit){return hit==10||hit==11?Cursors.SizeWE:hit==12||hit==15?Cursors.SizeNS:hit==13||hit==17?Cursors.SizeNWSE:Cursors.SizeNESW;}
 static Point MessagePoint(IntPtr position){long value=position.ToInt64();return new Point(unchecked((short)(value&0xffff)),unchecked((short)((value>>16)&0xffff)));}
 void BeginResize(int hit,Point point){resizeHit=hit;resizeBounds=Bounds;resizeOrigin=point;resizePending=false;resizing=true;Capture=true;Cursor.Current=EdgeCursor(hit);resizeTimer.Start();Invalidate();OnResizeBegin(EventArgs.Empty);}
 void ResizeTo(Point point){
  int dx=point.X-resizeOrigin.X,dy=point.Y-resizeOrigin.Y;bool left=resizeHit==10||resizeHit==13||resizeHit==16,right=resizeHit==11||resizeHit==14||resizeHit==17,top=resizeHit==12||resizeHit==13||resizeHit==14,bottom=resizeHit==15||resizeHit==16||resizeHit==17;
  int width=resizeBounds.Width+(left?-dx:right?dx:0),height=resizeBounds.Height+(top?-dy:bottom?dy:0);
  width=Math.Max(Math.Max(1,MinimumSize.Width),Math.Min(MaximumSize.Width>0?MaximumSize.Width:int.MaxValue,width));height=Math.Max(Math.Max(1,MinimumSize.Height),Math.Min(MaximumSize.Height>0?MaximumSize.Height:int.MaxValue,height));
  pendingBounds=new Rectangle(left?resizeBounds.Right-width:resizeBounds.Left,top?resizeBounds.Bottom-height:resizeBounds.Top,width,height);resizePending=true;Cursor.Current=EdgeCursor(resizeHit);
 }
 void ApplyResize(){if(!resizePending)return;resizePending=false;if(Bounds!=pendingBounds)Bounds=pendingBounds;}
 void EndResize(bool apply=true){if(!resizing)return;resizeTimer.Stop();if(apply)ApplyResize();else resizePending=false;resizing=false;Capture=false;resizeCursor=false;Cursor.Current=Cursors.Default;Invalidate();OnResizeEnd(EventArgs.Empty);}
 protected override void Dispose(bool disposing){if(disposing){EndResize(false);resizeTimer.Dispose();}base.Dispose(disposing);}
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(resizing&&!Capture)EndResize();}
 protected override void OnDeactivate(EventArgs e){EndResize();base.OnDeactivate(e);}
 public bool PreFilterMessage(ref Message message){
  if(!IsHandleCreated||IsDisposed)return false;
  if(resizing){
   if(message.Msg==0x0200){ResizeTo(PointToScreen(MessagePoint(message.LParam)));return true;}
   if(message.Msg==0x0202){EndResize();return true;}
   if(message.Msg==0x0100&&message.WParam.ToInt32()==(int)Keys.Escape){EndResize(false);Bounds=resizeBounds;return true;}
  }
  if(message.Msg!=0x0200&&message.Msg!=0x0201)return false;
  var control=Control.FromHandle(message.HWnd);if(control==null||control.FindForm()!=this)return false;
  var screen=control.PointToScreen(MessagePoint(message.LParam));int hit=ResizeHit(PointToClient(screen));
  if(hit!=0){if(message.Msg==0x0201)BeginResize(hit,screen);else{Cursor.Current=EdgeCursor(hit);resizeCursor=true;}return true;}
  if(resizeCursor){resizeCursor=false;Cursor.Current=Cursors.Default;}return false;
 }
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);if(captionText!=null)captionText.Text=Text;}
 protected override void OnControlAdded(ControlEventArgs e){base.OnControlAdded(e);if(caption!=null&&Controls.Contains(caption))Controls.SetChildIndex(caption,Controls.Count-1);}
 protected override void OnResize(EventArgs e){base.OnResize(e);int width=WindowState==FormWindowState.Maximized?0:Math.Max(5,(int)Math.Round(6*DeviceDpi/96.0));if(Padding.Left!=width)Padding=new Padding(width);if(maximize!=null){maximize.Restore=WindowState==FormWindowState.Maximized;maximize.Invalidate();}Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(WindowState==FormWindowState.Maximized)return;
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var bounds=new Rectangle(1,1,Math.Max(1,ClientSize.Width-3),Math.Max(1,ClientSize.Height-3));
  using(var path=ModernButton.Round(bounds,8))using(var pen=new Pen(resizing?AppTheme.Accent:AppTheme.Border))e.Graphics.DrawPath(pen,path);
  int d=Math.Max(2,DeviceDpi/48);using(var pen=new Pen(AppTheme.Muted))for(int i=1;i<=2;i++)e.Graphics.DrawLine(pen,Width-3-i*d,Height-3,Width-3,Height-3-i*d);
 }
 protected override void OnDpiChanged(DpiChangedEventArgs e){base.OnDpiChanged(e);caption.Height=(int)Math.Round(34*DeviceDpi/96.0);foreach(ColumnStyle column in caption.ColumnStyles)if(column.SizeType==SizeType.Absolute)column.Width=(int)Math.Round(44*DeviceDpi/96.0);}
 protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.Style&=~0x00040000;cp.Style|=0x00080000|0x00020000|0x00010000;return cp;}}
 protected override void WndProc(ref Message m){
  // Keep system resizing and taskbar behavior, with no system caption or painted frame.
  if(m.Msg==0x0083){m.Result=IntPtr.Zero;return;}
  if(m.Msg==0x0084&&WindowState==FormWindowState.Normal){
   int hit=ResizeHit(PointToClient(MessagePoint(m.LParam)));if(hit!=0){m.Result=(IntPtr)hit;return;}
  }
  if(m.Msg==0x00A1&&m.WParam.ToInt32()>=10&&m.WParam.ToInt32()<=17&&WindowState==FormWindowState.Normal){BeginResize(m.WParam.ToInt32(),MessagePoint(m.LParam));m.Result=IntPtr.Zero;return;}
  if(resizing&&m.Msg==0x0200){ResizeTo(PointToScreen(MessagePoint(m.LParam)));m.Result=IntPtr.Zero;return;}
  if(resizing&&m.Msg==0x0202){EndResize();m.Result=IntPtr.Zero;return;}
  if(m.Msg==0x0024){
   base.WndProc(ref m);var info=(MinMaxInfo)Marshal.PtrToStructure(m.LParam,typeof(MinMaxInfo));var screen=Screen.FromHandle(Handle);
   info.MaxPosition=new Point(screen.WorkingArea.Left-screen.Bounds.Left,screen.WorkingArea.Top-screen.Bounds.Top);info.MaxSize=new Point(screen.WorkingArea.Width,screen.WorkingArea.Height);Marshal.StructureToPtr(info,m.LParam,false);return;
  }
  base.WndProc(ref m);
 }
 [StructLayout(LayoutKind.Sequential)]struct MinMaxInfo {public Point Reserved,MaxSize,MaxPosition,MinTrackSize,MaxTrackSize;}
 sealed class CaptionButton : Button {
  readonly int kind;bool hovered;public bool Restore;
  public CaptionButton(int kind){this.kind=kind;Dock=DockStyle.Fill;Margin=Padding.Empty;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;AccessibleName=kind==0?"Свернуть":kind==1?"Развернуть или восстановить":"Закрыть";SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
  protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var bg=hovered?(kind==2?Color.FromArgb(210,49,62):AppTheme.Input):AppTheme.Background;e.Graphics.Clear(bg);
   using(var pen=new Pen(hovered&&kind==2?Color.White:AppTheme.Text,Math.Max(1,DeviceDpi/96f))){
    int x=Width/2,y=Height/2,d=Math.Max(4,(int)Math.Round(5*DeviceDpi/96.0));
    if(kind==0)e.Graphics.DrawLine(pen,x-d,y+2,x+d,y+2);
    else if(kind==2){e.Graphics.DrawLine(pen,x-d,y-d,x+d,y+d);e.Graphics.DrawLine(pen,x+d,y-d,x-d,y+d);}
    else {if(Restore)e.Graphics.DrawRectangle(pen,x-d+3,y-d-2,2*d,2*d);using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,x-d,y-d+1,2*d,2*d);e.Graphics.DrawRectangle(pen,x-d,y-d+1,2*d,2*d);}
   }
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(5,5,Math.Max(1,Width-10),Math.Max(1,Height-10)),AppTheme.Text,bg);
  }
 }
}
internal sealed class PinToggle : CheckBox {
 bool hovered;
 public PinToggle(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.Clear(Parent==null?SystemColors.Control:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var bounds=new Rectangle(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));
  if(Checked||hovered)using(var path=ModernButton.Round(bounds,10))using(var fill=new SolidBrush(Checked?AppTheme.Selected:AppTheme.Input))e.Graphics.FillPath(fill,path);
  var state=e.Graphics.Save();float scale=Math.Min(Width,Height)/32f;
  e.Graphics.TranslateTransform(Width/2f,Height/2f);e.Graphics.ScaleTransform(scale,scale);
  if(!Checked)e.Graphics.RotateTransform(35);
  Color color=Checked?AppTheme.Accent:AppTheme.Muted;
  using(var pen=new Pen(color,1.8f)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   e.Graphics.DrawLine(pen,-5,-7,5,-7);e.Graphics.DrawLine(pen,-3,-7,-3,-1);e.Graphics.DrawLine(pen,3,-7,3,-1);
   e.Graphics.DrawLine(pen,-3,-1,-6,3);e.Graphics.DrawLine(pen,3,-1,6,3);e.Graphics.DrawLine(pen,-6,3,6,3);e.Graphics.DrawLine(pen,0,3,0,10);
  }
  e.Graphics.Restore(state);
  if(Focused&&ShowFocusCues){bounds.Inflate(-3,-3);ControlPaint.DrawFocusRectangle(e.Graphics,bounds);}
 }
}
}
