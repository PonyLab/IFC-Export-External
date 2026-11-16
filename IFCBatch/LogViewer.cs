
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
namespace IFCBatch {
internal sealed class LogViewer : ThemedWindow {
 readonly string root;ComboBox files=new ThemeComboBox();TextBox content=new TextBox();Label info=new Label();
 public LogViewer(string path){
  SuspendLayout();AutoScaleMode=AutoScaleMode.None;
  root=path;Text="Журнал выгрузки";Size=new Size(1040,720);MinimumSize=new Size(600,380);StartPosition=FormStartPosition.CenterParent;
  Font=new Font("Segoe UI",10);
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=3};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var toolbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};toolbar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
  files.Dock=DockStyle.Fill;files.DropDownStyle=ComboBoxStyle.DropDownList;files.SelectedIndexChanged+=(s,e)=>Read();
  var refresh=new ModernButton{Text="Обновить",Dock=DockStyle.Fill};refresh.Click+=(s,e)=>RefreshFiles();
  var folder=new ModernButton{Text="Открыть папку",Dock=DockStyle.Fill};folder.Click+=(s,e)=>{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(root){UseShellExecute=true});}catch(Exception ex){info.Text=ex.Message;}};
  toolbar.Controls.Add(files,0,0);toolbar.Controls.Add(refresh,1,0);toolbar.Controls.Add(folder,2,0);layout.Controls.Add(toolbar,0,0);
  info.Dock=DockStyle.Fill;info.AutoEllipsis=true;layout.Controls.Add(info,0,1);
  content.Dock=DockStyle.Fill;content.Multiline=true;content.ReadOnly=true;content.WordWrap=false;content.ScrollBars=ScrollBars.Both;content.Font=new Font("Consolas",10);
  layout.Controls.Add(content,0,2);Controls.Add(layout);RefreshFiles();AppTheme.Apply(this);
  AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);PerformAutoScale();ResumeLayout(false);
 }
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AppTheme.Apply(this);}
 void RefreshFiles(){
  string selected=files.SelectedItem as string;files.Items.Clear();
  if(!Directory.Exists(root)){info.Text="Журнал ещё не создан";return;}
  foreach(var path in Directory.GetFiles(root,"*",SearchOption.AllDirectories).Where(p=>new[]{".log",".csv",".txt",".jsonl"}.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderBy(p=>Path.GetFileName(p)=="session.log"?0:1).ThenBy(p=>p))
   files.Items.Add(path.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length+1));
  if(selected!=null&&files.Items.Contains(selected))files.SelectedItem=selected;else if(files.Items.Count>0)files.SelectedIndex=0;
 }
 void Read(){
  if(files.SelectedItem==null)return;
  try{
   string path=Path.Combine(root,(string)files.SelectedItem);
   using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    bool tail=stream.Length>512*1024;if(tail)stream.Seek(-512*1024,SeekOrigin.End);
    using(var reader=new StreamReader(stream,System.Text.Encoding.UTF8,true)){if(tail)reader.ReadLine();content.Text=reader.ReadToEnd();}
    info.Text=tail?"Показан конец файла (до 512 КБ). Полный журнал доступен в папке.":path;
   }
   content.SelectionStart=content.TextLength;content.ScrollToCaret();
  }catch(Exception ex){info.Text=ex.Message;}
 }
}
}


