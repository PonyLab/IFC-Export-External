using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.Versioning;
[assembly:TargetFramework(".NETFramework,Version=v4.8")]
namespace IFCBatch {
internal sealed class PinToggle : CheckBox {
 bool hovered;
 public PinToggle(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.Clear(Parent==null?SystemColors.Control:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var bounds=new Rectangle(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));
  if(Checked||hovered)using(var path=ModernButton.Round(bounds,10))using(var fill=new SolidBrush(Checked?Color.FromArgb(225,237,255):Color.FromArgb(235,236,241)))e.Graphics.FillPath(fill,path);
  var state=e.Graphics.Save();float scale=Math.Min(Width,Height)/32f;
  e.Graphics.TranslateTransform(Width/2f,Height/2f);e.Graphics.ScaleTransform(scale,scale);
  if(!Checked)e.Graphics.RotateTransform(35);
  Color color=Checked?Color.FromArgb(0,122,255):Color.FromArgb(90,93,106);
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
