using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace IFCBatch {
// No native non-client scrollbar: Windows cannot repaint a light track over this control.
public sealed class ThemeScrollPanel : Panel {
 readonly ThemeScrollBar bar=new ThemeScrollBar();Control content;bool layingOut;int wheel,updates;
 public void BeginContentUpdate(){updates++;}
 public void EndContentUpdate(){if(updates>0)updates--;if(updates==0)LayoutContent();}
 public ThemeScrollPanel(){
  base.AutoScroll=false;DoubleBuffered=true;Controls.Add(bar);bar.Visible=false;
  bar.ValueChanged+=(s,e)=>{if(content!=null)content.Top=-bar.Value;};
 }
 public int ScrollOffset {get{return bar.Value;}}
 public int ContentWidth {get{return Math.Max(0,ClientSize.Width-(bar.Visible?bar.Width:0));}}
 public void ScrollTo(int value){bar.Value=value;}
 protected override void OnControlAdded(ControlEventArgs e){
  base.OnControlAdded(e);if(e.Control==bar)return;
  content=e.Control;content.Dock=DockStyle.None;content.SizeChanged+=(s,args)=>LayoutContent();LayoutContent();
 }
 protected override void OnResize(EventArgs e){base.OnResize(e);LayoutContent();}
 void LayoutContent(){
  if(updates>0||layingOut||content==null||bar==null)return;layingOut=true;
  try{
   bar.Width=Math.Max(14,(int)Math.Round(18*DeviceDpi/96.0));bar.Visible=content.Height>ClientSize.Height;
   bar.Bounds=new Rectangle(Math.Max(0,ClientSize.Width-bar.Width),0,bar.Width,ClientSize.Height);
   bar.SetRange(content.Height,ClientSize.Height);
   content.Bounds=new Rectangle(0,-bar.Value,ContentWidth,content.Height);bar.BringToFront();
  }finally{layingOut=false;}
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  wheel+=e.Delta;int ticks=wheel/SystemInformation.MouseWheelScrollDelta;wheel%=SystemInformation.MouseWheelScrollDelta;
  int lines=SystemInformation.MouseWheelScrollLines;
  bar.Value-=ticks*(lines<0?ClientSize.Height:Math.Max(1,lines)*Font.Height);
  var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;
  base.OnMouseWheel(e);
 }
}
internal sealed class ThemeGridPanel : Panel {
 readonly DataGridView grid;readonly ThemeScrollBar horizontal=new ThemeScrollBar(true);bool updating;
 public ThemeGridPanel(DataGridView grid){
  this.grid=grid;Dock=DockStyle.Fill;Margin=Padding.Empty;DoubleBuffered=true;
  grid.ScrollBars=ScrollBars.Vertical;grid.Dock=DockStyle.None;horizontal.AccessibleName="Горизонтальная прокрутка таблицы";
  Controls.Add(grid);Controls.Add(horizontal);
  horizontal.ValueChanged+=(s,e)=>{if(!updating&&grid.IsHandleCreated)grid.HorizontalScrollingOffset=horizontal.Value;};
  grid.ColumnWidthChanged+=(s,e)=>UpdateScroll();grid.ColumnStateChanged+=(s,e)=>UpdateScroll();grid.ColumnAdded+=(s,e)=>UpdateScroll();grid.ColumnRemoved+=(s,e)=>UpdateScroll();
  grid.Scroll+=(s,e)=>{if(e.ScrollOrientation==ScrollOrientation.HorizontalScroll)horizontal.Value=grid.HorizontalScrollingOffset;};
  grid.Layout+=(s,e)=>UpdateScroll();
 }
 protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);UpdateScroll();}
 void UpdateScroll(){
  if(updating||grid==null)return;updating=true;
  try{
   int width=Math.Max(0,ClientSize.Width);int total=grid.Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible).Sum(c=>c.Width);
   int vertical=grid.Controls.OfType<VScrollBar>().Where(c=>c.Visible).Select(c=>c.Width).FirstOrDefault();
   horizontal.Height=Math.Max(14,(int)Math.Round(18*DeviceDpi/96.0));horizontal.Visible=total>Math.Max(0,width-vertical);
   grid.Bounds=new Rectangle(0,0,width,Math.Max(0,ClientSize.Height-(horizontal.Visible?horizontal.Height:0)));
   horizontal.Bounds=new Rectangle(0,grid.Bottom,Math.Max(0,width-vertical),horizontal.Height);
   horizontal.SetRange(total,Math.Max(0,width-vertical));horizontal.Value=grid.HorizontalScrollingOffset;
  }finally{updating=false;}
 }
}
internal sealed class ThemeScrollBar : Control {
 readonly bool horizontal;
 int Length {get{return horizontal?Width:Height;}} int Thickness {get{return horizontal?Height:Width;}}
 int Coordinate(Point point){return horizontal?point.X:point.Y;}
 int value,maximum,page=1,extent=1,grab,origin,repeatDirection;bool dragging,hovered;
 readonly Timer repeat=new Timer();
 public event EventHandler ValueChanged;
 public ThemeScrollBar():this(false){}
 public ThemeScrollBar(bool horizontal){
  this.horizontal=horizontal;
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  TabStop=true;AccessibleRole=AccessibleRole.ScrollBar;AccessibleName="Вертикальная прокрутка";
  repeat.Tick+=(s,e)=>{repeat.Interval=65;MoveBy(repeatDirection);};
 }
 public int Value {get{return value;}set{int next=Math.Max(0,Math.Min(maximum,value));if(this.value==next)return;this.value=next;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
 public void SetRange(int content,int viewport){extent=Math.Max(1,content);page=Math.Max(1,viewport);maximum=Math.Max(0,content-viewport);Value=value;Invalidate();}
 int Arrow {get{return Math.Min(Thickness,Length/2);}}
 Rectangle Track {get{return horizontal?new Rectangle(Arrow,0,Math.Max(0,Length-2*Arrow),Thickness):new Rectangle(0,Arrow,Thickness,Math.Max(0,Length-2*Arrow));}}
 Rectangle Thumb {get{
  int trackLength=Math.Max(0,Length-2*Arrow);int length=Math.Min(trackLength,Math.Max(Thickness,(int)((long)trackLength*page/extent)));
  int top=Arrow+(maximum==0?0:(int)((long)(trackLength-length)*value/maximum));
  int pad=Math.Max(2,Thickness/6);return horizontal?new Rectangle(top,pad,length,Math.Max(1,Thickness-2*pad)):new Rectangle(pad,top,Math.Max(1,Thickness-2*pad),length);
 }}
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.Clear(AppTheme.Input);e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  var thumb=Thumb;if(thumb.Height>0&&thumb.Width>0)using(var path=ModernButton.Round(thumb,Math.Max(3,Thickness/4)))using(var brush=new SolidBrush(dragging||hovered?AppTheme.Accent:AppTheme.Muted))e.Graphics.FillPath(brush,path);
  NativeChrome.DrawArrow(e.Graphics,horizontal?new Point(Arrow/2,Height/2):new Point(Width/2,Arrow/2),!horizontal,-1);NativeChrome.DrawArrow(e.Graphics,horizontal?new Point(Width-Arrow/2,Height/2):new Point(Width/2,Height-Arrow/2),!horizontal,1);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle,AppTheme.Muted,AppTheme.Input);
 }
 void MoveBy(int direction){Value+=direction*Math.Max(1,Font.Height*3);}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();Capture=true;
  int coordinate=Coordinate(e.Location);
  if(Thumb.Contains(e.Location)){dragging=true;grab=coordinate;origin=value;}
  else if(coordinate<Arrow||coordinate>=Length-Arrow){repeatDirection=coordinate<Arrow?-1:1;MoveBy(repeatDirection);repeat.Interval=400;repeat.Start();}
  else Value+=coordinate<(horizontal?Thumb.Left:Thumb.Top)?-page:page;
  Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);hovered=ClientRectangle.Contains(e.Location);
  if(dragging){int travel=horizontal?Track.Width-Thumb.Width:Track.Height-Thumb.Height;if(travel>0)Value=origin+(int)Math.Round((Coordinate(e.Location)-grab)*(double)maximum/travel);}
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;repeat.Stop();Capture=false;Invalidate();}
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){dragging=false;repeat.Stop();Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
 protected override bool IsInputKey(Keys key){return key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||key==Keys.PageUp||key==Keys.PageDown||key==Keys.Home||key==Keys.End||base.IsInputKey(key);}
 protected override void OnKeyDown(KeyEventArgs e){
  base.OnKeyDown(e);switch(e.KeyCode){case Keys.Left:case Keys.Up:MoveBy(-1);break;case Keys.Right:case Keys.Down:MoveBy(1);break;case Keys.PageUp:Value-=page;break;case Keys.PageDown:Value+=page;break;case Keys.Home:Value=0;break;case Keys.End:Value=maximum;break;default:return;}e.Handled=true;
 }
 protected override void OnMouseWheel(MouseEventArgs e){Value-=e.Delta/120*Math.Max(1,Font.Height*3);var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;base.OnMouseWheel(e);}
 protected override void Dispose(bool disposing){if(disposing)repeat.Dispose();base.Dispose(disposing);}
}
}
