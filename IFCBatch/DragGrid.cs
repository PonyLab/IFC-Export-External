using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
namespace IFCBatch {
internal class QueueGrid : DataGridView {
 bool dropActive;public bool DropActive {get{return dropActive;}set{if(dropActive!=value){dropActive=value;Invalidate();}}}
 int grabbed=-1,target=-1;Point origin,mouse;PointF tile;bool moved;
 Timer animation=new Timer();int dragWidth;
 readonly Font emptyTitle=new Font("Segoe UI",13,FontStyle.Bold);
 public QueueGrid(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);animation.Interval=16;animation.Tick+=(s,e)=>{tile.X+=(mouse.X-tile.X)*0.4f;tile.Y+=(mouse.Y-tile.Y)*0.4f;Invalidate();};}
 protected override void OnMouseDown(MouseEventArgs e) {
  var hit=HitTest(e.X,e.Y);
  if(e.Button==MouseButtons.Left&&hit.Type==DataGridViewHitTestType.ColumnHeader) {
   var rect=GetColumnDisplayRectangle(hit.ColumnIndex,true);
   // Keep the native column resize handles available.
   if(e.X>rect.Left+6&&e.X<rect.Right-6) {
    Focus();grabbed=hit.ColumnIndex;target=grabbed;origin=mouse=e.Location;tile=e.Location;
    dragWidth=rect.Width;moved=false;Capture=true;Cursor=Cursors.SizeAll;animation.Start();Invalidate();return;
   }
  }
  base.OnMouseDown(e);
 }
 protected override void OnMouseMove(MouseEventArgs e) {
  if(grabbed>=0) {
   mouse=new Point(Math.Max(0,Math.Min(ClientSize.Width,e.X)),Math.Max(10,Math.Min(ColumnHeadersHeight+36,e.Y)));
   if(Math.Abs(e.X-origin.X)>SystemInformation.DragSize.Width/2||Math.Abs(e.Y-origin.Y)>SystemInformation.DragSize.Height/2)moved=true;
   var visible=Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible).OrderBy(c=>c.DisplayIndex).ToArray();
   var under=visible.FirstOrDefault(c=>{var r=GetColumnDisplayRectangle(c.Index,true);return e.X>=r.Left&&e.X<r.Right;});
   if(under!=null)target=under.Index;
   Invalidate();return;
  }
  var hit=HitTest(e.X,e.Y);
  if(hit.Type==DataGridViewHitTestType.ColumnHeader) {
   var r=GetColumnDisplayRectangle(hit.ColumnIndex,true);
   Cursor=e.X>r.Left+6&&e.X<r.Right-6?Cursors.Hand:Cursors.SizeWE;
  } else Cursor=Cursors.Default;
  base.OnMouseMove(e);
 }
 protected override void OnMouseUp(MouseEventArgs e) {
  if(grabbed>=0) {
   if(moved&&target>=0&&target!=grabbed)Columns[grabbed].DisplayIndex=Columns[target].DisplayIndex;
   ReleaseTile();return;
  }
  base.OnMouseUp(e);
 }
 void ReleaseTile(){grabbed=target=-1;animation.Stop();Capture=false;Cursor=Cursors.Default;Invalidate();}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture&&grabbed>=0)ReleaseTile();base.OnMouseCaptureChanged(e);}
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==Keys.Escape&&grabbed>=0){ReleaseTile();return true;}return base.ProcessCmdKey(ref msg,keyData);}
 protected override void Dispose(bool disposing){if(disposing){animation.Dispose();emptyTitle.Dispose();}base.Dispose(disposing);}
 protected override void OnResize(EventArgs e){base.OnResize(e);Invalidate();}
 protected override void OnRowsAdded(DataGridViewRowsAddedEventArgs e){base.OnRowsAdded(e);Invalidate();}
 protected override void OnRowsRemoved(DataGridViewRowsRemovedEventArgs e){base.OnRowsRemoved(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e) {
  base.OnPaint(e);
  using(var pen=new Pen(AppTheme.Border)) {
   foreach(DataGridViewColumn column in Columns)if(column.Visible) {
    var r=GetColumnDisplayRectangle(column.Index,true);if(r.Width<=0)continue;
    e.Graphics.DrawLine(pen,r.Right-1,0,r.Right-1,Rows.Count==0?ColumnHeadersHeight:ClientSize.Height);
    using(var brush=new SolidBrush(AppTheme.Muted))
     for(int dot=0;dot<3;dot++){e.Graphics.FillEllipse(brush,r.Right-12,ColumnHeadersHeight/2-6+dot*4,2,2);e.Graphics.FillEllipse(brush,r.Right-8,ColumnHeadersHeight/2-6+dot*4,2,2);}
   }
  }
  if(Rows.Count==0)DrawEmptyState(e.Graphics);
  if(dropActive){using(var pen=new Pen(AppTheme.Accent,2))e.Graphics.DrawRectangle(pen,1,1,Math.Max(0,ClientSize.Width-3),Math.Max(0,ClientSize.Height-3));}
  if(grabbed<0)return;
  var smooth=e.Graphics.SmoothingMode;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var source=GetColumnDisplayRectangle(grabbed,true);
  using(var shade=new SolidBrush(Color.FromArgb(65,0,122,255)))e.Graphics.FillRectangle(shade,source.X,0,source.Width,ClientSize.Height);
  if(target>=0) {
   var dest=GetColumnDisplayRectangle(target,true);
   using(var fill=new SolidBrush(Color.FromArgb(24,0,122,255)))e.Graphics.FillRectangle(fill,dest.X,ColumnHeadersHeight,dest.Width,Math.Max(0,ClientSize.Height-ColumnHeadersHeight));
   int edge=Columns[target].DisplayIndex>=Columns[grabbed].DisplayIndex?dest.Right-2:dest.Left;
   using(var line=new Pen(Color.FromArgb(0,122,255),3))e.Graphics.DrawLine(line,edge,0,edge,ClientSize.Height);
  }
  int width=Math.Min(dragWidth,Math.Max(80,ClientSize.Width-16));
  int x=Math.Max(4,Math.Min(ClientSize.Width-width-6,(int)tile.X-width/2));
  int y=Math.Max(5,(int)tile.Y-ColumnHeadersHeight/2+8);
  var lifted=new Rectangle(x,y,width,ColumnHeadersHeight-4);
  var shadow=lifted;shadow.Offset(4,6);
  using(var path=ModernButton.Round(shadow,9))using(var brush=new SolidBrush(Color.FromArgb(52,34,54,73)))e.Graphics.FillPath(brush,path);
  using(var path=ModernButton.Round(lifted,9))using(var brush=new SolidBrush(Color.FromArgb(0,122,255)))e.Graphics.FillPath(brush,path);
  TextRenderer.DrawText(e.Graphics,"↔  "+Columns[grabbed].HeaderText,ColumnHeadersDefaultCellStyle.Font,lifted,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  e.Graphics.SmoothingMode=smooth;
 }
 int D(int value){return (int)Math.Round(value*DeviceDpi/96f);}
 void DrawEmptyState(Graphics g) {
  int scrollHeight=Controls.OfType<HScrollBar>().Where(c=>c.Visible).Select(c=>c.Height).FirstOrDefault();
  var body=new Rectangle(1,ColumnHeadersHeight+1,Math.Max(0,ClientSize.Width-2),Math.Max(0,ClientSize.Height-ColumnHeadersHeight-scrollHeight-2));
  if(body.Width<=0||body.Height<=0)return;
  var state=g.Save();
  try {
   g.SetClip(body,CombineMode.Intersect);
   using(var background=new SolidBrush(BackgroundColor))g.FillRectangle(background,body);
   if(body.Height<D(40)||body.Width<D(160))return;
   int width=Math.Min(D(430),body.Width-D(28));
   int height=body.Height>=D(154)?D(126):Math.Min(D(56),body.Height-D(12));
   var tile=new Rectangle(body.X+(body.Width-width)/2,body.Y+(body.Height-height)/2,width,height);
   if(height>=D(100)) {
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var path=ModernButton.Round(tile,D(16)))using(var fill=new SolidBrush(AppTheme.Input))g.FillPath(fill,path);
    var heading=new Rectangle(tile.X+D(12),tile.Y+D(25),tile.Width-D(24),D(30));
    TextRenderer.DrawText(g,"Добавьте RVT-файлы",emptyTitle,heading,AppTheme.Text,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);
    var help=new Rectangle(tile.X+D(12),tile.Y+D(62),tile.Width-D(24),D(24));
    TextRenderer.DrawText(g,"Перетащите RVT сюда или добавьте кнопками",Font,help,AppTheme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);
   } else {
    TextRenderer.DrawText(g,"Нет RVT-файлов в очереди",Font,tile,AppTheme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);
   }
  } finally {g.Restore(state);}
 }

}
}

