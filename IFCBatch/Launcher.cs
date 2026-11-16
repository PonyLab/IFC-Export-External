
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Xml.Linq;

namespace IFCBatch {
public class Launcher : ThemedWindow {
 TextBox output=new TextBox(), preset=new TextBox(), nameMask=new TextBox();
 CheckBox datedFolder=new PillCheckBox();Label pathHint=new Label();
 TableLayoutPanel main,header;Control card,settings,buttons,tableFooter;
 CheckBox pin=new PinToggle();Button compactButton=new ModernButton();Label title,subtitle;
 bool compact,modeChanging;Rectangle normalBounds;float[] fullHeights;bool sourceVisible,targetVisible;FormWindowState normalState;float fullScale,fullToolsWidth;int fullScroll;
 DateTime exportDate;
 ComboBox version=new ThemeComboBox(); CheckBox recursive=new PillCheckBox();
 DataGridView grid=new QueueGrid(); Label summary=new Label(), countLabel=new Label();
 ToolTip tips=new ToolTip(); string lastFolder="";
 List<Control> locked=new List<Control>(); Button start=new ModernButton(), stop=new ModernButton();
 Timer timer=new Timer(); string jobDir; DateTime started;
 BatchSession session;ResourceProbe probe=new ResourceProbe();DateTime lastResourceLog;
 Label resources=new Label();ThemeScrollPanel viewport;TableLayoutPanel shell,footer;Button logs=new ModernButton();ComboBox restartMode=new ThemeComboBox();
 Button emergency=new ModernButton();bool viewportReady;
 bool busy;
 Button themeButton=new ModernButton();
 string root=AppDomain.CurrentDomain.BaseDirectory;
 [STAThread] public static void Main(string[] args) {
  Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
  AppTheme.Load();
  if(args.Length==2&&args[0]=="--layout-check"){LayoutDiagnostic.Run(args[1]);return;}
  if(args.Length==2&&args[0]=="--close-check"){LayoutDiagnostic.CloseCheck(args[1]);return;}
  using(var form=new Launcher())Application.Run(form);
 }
 public Launcher() {
  Icon=Icon.ExtractAssociatedIcon(typeof(Launcher).Assembly.Location);
  SuspendLayout();AutoScaleMode=AutoScaleMode.None;
  Text="IFC Export — пакетная выгрузка Revit";Size=new Size(1320,980);MinimumSize=new Size(780,460);
  Font=new Font("Segoe UI",11);
  DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);BackColor=Color.FromArgb(245,245,247);ForeColor=Color.FromArgb(35,36,43);StartPosition=FormStartPosition.CenterScreen;
  shell=new BufferedLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
  shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,188));Controls.Add(shell);
  viewport=new ThemeScrollPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=BackColor};shell.Controls.Add(viewport,0,0);
  main=new BufferedLayoutPanel{Dock=DockStyle.Top,Padding=new Padding(24,18,24,0),ColumnCount=1,RowCount=6,Margin=Padding.Empty};
  main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  foreach(float h in new[]{76f,262f,100f,98f})main.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
  main.RowStyles.Add(new RowStyle(SizeType.Percent,100));main.RowStyles.Add(new RowStyle(SizeType.Absolute,30));viewport.Controls.Add(main);
  viewport.ClientSizeChanged+=(sender,e)=>LayoutViewport();
  header=new BufferedLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty};
  header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));
  header.RowStyles.Add(new RowStyle(SizeType.Absolute,42));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  title=new Label{Text="IFC Export",Font=new Font("Segoe UI",25,FontStyle.Bold),AutoSize=false,Dock=DockStyle.Fill,Margin=Padding.Empty,AutoEllipsis=true};header.Controls.Add(title,0,0);
  subtitle=new Label{Text="Пакетная выгрузка моделей Revit в IFC",Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Color.FromArgb(116,117,124),Margin=new Padding(2,4,0,0)};header.Controls.Add(subtitle,0,1);
  var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,FlowDirection=FlowDirection.RightToLeft,Margin=Padding.Empty};
  pin.AccessibleName="Закрепить поверх окон";pin.Size=new Size(40,38);pin.CheckedChanged+=(sender,e)=>TopMost=pin.Checked;
  compactButton.Text="Компактно";compactButton.Size=new Size(126,38);compactButton.Click+=(sender,e)=>ToggleCompact();
  tools.Controls.Add(pin);tools.Controls.Add(compactButton);header.Controls.Add(tools,1,0);header.SetRowSpan(tools,2);main.Controls.Add(header,0,0);
  tips.InitialDelay=800;tips.AutoPopDelay=12000;tips.ReshowDelay=200;tips.SetToolTip(pin,"Закрепить окно поверх остальных. Повторное нажатие открепляет.");
  var config=new TileLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(16,12,16,12),Margin=new Padding(0,0,0,12),ColumnCount=1,RowCount=5};
  config.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  foreach(float h in new[]{52f,52f,30f,48f})config.RowStyles.Add(new RowStyle(SizeType.Absolute,h));config.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  config.Controls.Add(PathRow("Папка для IFC",output,()=>PickFolder(output)),0,0);config.Controls.Add(PathRow("Пресет IFC · JSON",preset,PickPreset),0,1);
  config.Controls.Add(new Label{Text="Без JSON используются стандартные настройки Revit.",Dock=DockStyle.Fill,AutoEllipsis=true,Margin=new Padding(174,0,0,0),ForeColor=Color.FromArgb(116,117,124),Font=new Font("Segoe UI",10)},0,2);
  var dateRow=new BufferedLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=3,RowCount=1};
  dateRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));dateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));dateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));dateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  datedFolder.Text="Папка с датой";datedFolder.Dock=DockStyle.Fill;datedFolder.Margin=Padding.Empty;dateRow.Controls.Add(datedFolder,0,0);locked.Add(datedFolder);
  var maskLabel=new Label{Text="Маска папки",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Visible=false,Margin=Padding.Empty};dateRow.Controls.Add(maskLabel,1,0);
  nameMask.Text="{date}";nameMask.Dock=DockStyle.Fill;nameMask.Margin=new Padding(0,10,0,0);nameMask.Visible=false;dateRow.Controls.Add(nameMask,2,0);locked.Add(nameMask);
  config.Controls.Add(dateRow,0,3);pathHint.Dock=DockStyle.Fill;pathHint.AutoEllipsis=true;pathHint.ForeColor=Color.FromArgb(116,117,124);pathHint.Font=new Font("Segoe UI",10);config.Controls.Add(pathHint,0,4);
  datedFolder.CheckedChanged+=(sender,e)=>{maskLabel.Visible=nameMask.Visible=datedFolder.Checked;UpdateTargets();};nameMask.TextChanged+=(sender,e)=>UpdateTargets();
  tips.SetToolTip(nameMask,"Имя папки с датой. Пример: {date}_КР → 2026-10-17_КР. Можно просто написать КР: дата добавится автоматически. Имена IFC не меняются.");
  tips.SetToolTip(datedFolder,"Создать подпапку ГГГГ-ММ-ДД по дате Иркутска.");card=config;main.Controls.Add(card,0,1);
  var options=new BufferedLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=3,RowCount=2};
  options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,174));options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,230));options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  options.RowStyles.Add(new RowStyle(SizeType.Percent,50));options.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  options.Controls.Add(new Label{Text="Версия Revit",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
  version.DropDownStyle=ComboBoxStyle.DropDownList;version.Dock=DockStyle.Fill;version.Margin=new Padding(0,10,20,0);
  foreach(var year in RevitDiscovery.Find().Keys)version.Items.Add(year);if(version.Items.Count>0){version.SelectedIndex=version.Items.Count-1;for(int i=version.Items.Count-1;i>=0;i--)if(WorkerPath((string)version.Items[i])!=null){version.SelectedIndex=i;break;}}
  options.Controls.Add(version,1,0);locked.Add(version);
  recursive.Text="Вложенные папки";recursive.Dock=DockStyle.Fill;recursive.Margin=Padding.Empty;options.Controls.Add(recursive,2,0);locked.Add(recursive);
  tips.SetToolTip(recursive,"Добавлять RVT из всех вложенных папок при использовании «Добавить папку».");
  options.Controls.Add(new Label{Text="Перезапуск Revit",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
  restartMode.DropDownStyle=ComboBoxStyle.DropDownList;restartMode.Dock=DockStyle.Fill;restartMode.Margin=new Padding(0,10,20,0);
  restartMode.Items.AddRange(new object[]{"Вся очередь в одном Revit","Каждый файл","Каждые 3 файла","Каждые 5 файлов"});restartMode.SelectedIndex=2;
  options.Controls.Add(restartMode,1,1);locked.Add(restartMode);settings=options;main.Controls.Add(settings,0,2);
  var queueTools=new BufferedLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty};
  queueTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));queueTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));queueTools.RowStyles.Add(new RowStyle(SizeType.Percent,50));queueTools.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  AddButton(queueTools,"+ Добавить папку",AddFolder);AddButton(queueTools,"+ Добавить файлы",AddFiles);
  AddButton(queueTools,"Удалить выбранные",RemoveSelected);AddButton(queueTools,"Очистить список",()=>{grid.Rows.Clear();RefreshCount();});
  buttons=queueTools;main.Controls.Add(buttons,0,3);
  grid.Dock=DockStyle.Fill;grid.Margin=Padding.Empty;grid.ReadOnly=true;grid.MultiSelect=true;grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.AllowUserToResizeRows=false;grid.AllowUserToOrderColumns=false;
  grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.RowHeadersVisible=false;grid.BackgroundColor=Color.White;grid.BorderStyle=BorderStyle.None;grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
  grid.EnableHeadersVisualStyles=false;grid.ColumnHeadersHeight=44;grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
  grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(247,247,249),ForeColor=Color.FromArgb(111,112,120),Font=new Font("Segoe UI",10),Padding=new Padding(10,0,0,0)};
  grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=grid.ColumnHeadersDefaultCellStyle.BackColor;
  grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=grid.ColumnHeadersDefaultCellStyle.ForeColor;
  grid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.White,ForeColor=ForeColor,SelectionBackColor=Color.FromArgb(232,240,252),SelectionForeColor=ForeColor,Padding=new Padding(10,0,6,0),Font=new Font("Segoe UI",10)};
  grid.GridColor=Color.FromArgb(235,235,239);grid.CellBorderStyle=DataGridViewCellBorderStyle.Single;grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;grid.RowTemplate.Height=64;
  grid.Columns.Add("name","Имя файла");grid.Columns.Add("source","Исходный файл");grid.Columns.Add("target","Путь к IFC");grid.Columns.Add("progress","Прогресс");grid.Columns.Add("time","Время");
  int[] weights={110,170,170,180,75},minimums={130,160,160,190,85};
  for(int i=0;i<grid.Columns.Count;i++){grid.Columns[i].FillWeight=weights[i];grid.Columns[i].MinimumWidth=minimums[i];grid.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;}
  grid.Columns["progress"].DisplayIndex=1;grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;grid.Columns["time"].DefaultCellStyle.Font=new Font("Consolas",10);
  grid.CellPainting+=PaintProgress;grid.RowsAdded+=(sender,e)=>RefreshCount();grid.RowsRemoved+=(sender,e)=>RefreshCount();main.Controls.Add(new ThemeGridPanel(grid),0,4);
  grid.AllowDrop=true;grid.DragEnter+=FileDragOver;grid.DragOver+=FileDragOver;grid.DragLeave+=(sender,e)=>{((QueueGrid)grid).DropActive=false;};
  grid.DragDrop+=(sender,e)=>{((QueueGrid)grid).DropActive=false;try{if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))DropFiles((string[])e.Data.GetData(DataFormats.FileDrop));}catch(Exception ex){Error(ex);}};
  countLabel.Text="Файлов в очереди: 0";countLabel.Dock=DockStyle.Fill;countLabel.TextAlign=ContentAlignment.MiddleLeft;countLabel.ForeColor=Color.FromArgb(116,117,124);countLabel.Font=new Font("Segoe UI",10);
  tableFooter=countLabel;main.Controls.Add(tableFooter,0,5);
  footer=new BufferedLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20,10,20,10),Margin=Padding.Empty,ColumnCount=4,RowCount=4,BackColor=Color.White};
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,68));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,78));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94));
  footer.Tag="surface";footer.RowStyles.Add(new RowStyle(SizeType.Absolute,44));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,50));footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
  start.Text="Запуск";start.Dock=DockStyle.Fill;start.Margin=new Padding(0,0,8,0);((ModernButton)start).Primary=true;((ModernButton)start).Success=true;start.Click+=(sender,e)=>Run();footer.Controls.Add(start,0,0);
  stop.Text="Стоп после файла";stop.Dock=DockStyle.Fill;stop.Margin=new Padding(0,0,8,0);stop.Enabled=false;stop.Click+=(sender,e)=>{try{if(session!=null)session.RequestStop();stop.Enabled=false;}catch(Exception ex){Error(ex);}};footer.Controls.Add(stop,1,0);
  emergency.Text="Стоп";emergency.Dock=DockStyle.Fill;emergency.Margin=new Padding(0,0,8,0);((ModernButton)emergency).Danger=true;emergency.Enabled=false;emergency.Click+=(sender,e)=>{try{if(session!=null)session.EmergencyStop();}catch(Exception ex){Error(ex);}};footer.Controls.Add(emergency,2,0);
  logs.Text="Журнал";logs.Dock=DockStyle.Fill;logs.Margin=Padding.Empty;logs.Click+=(sender,e)=>OpenLogs();footer.Controls.Add(logs,3,0);
  resources.Text="CPU Revit —  ·  Память —\nСвободная RAM —  ·  I/O —";resources.Dock=DockStyle.Fill;resources.Font=new Font("Segoe UI",10);resources.ForeColor=Color.FromArgb(85,87,98);resources.TextAlign=ContentAlignment.MiddleLeft;resources.AutoEllipsis=true;footer.Controls.Add(resources,0,1);footer.SetColumnSpan(resources,4);
  summary.Text="Добавьте модели для выгрузки";summary.Dock=DockStyle.Fill;summary.Font=new Font("Segoe UI",10);summary.ForeColor=Color.FromArgb(116,117,124);summary.AutoEllipsis=true;summary.Margin=Padding.Empty;footer.Controls.Add(summary,0,2);footer.SetColumnSpan(summary,4);
  var versionStamp=new Label{Text="v"+BuildInfo.Version+" · "+BuildInfo.Channel+" · Powered by PonyLab",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",9),ForeColor=Color.FromArgb(139,141,151),Margin=Padding.Empty,AutoEllipsis=true};
  footer.Controls.Add(versionStamp,0,3);footer.SetColumnSpan(versionStamp,2);
  themeButton.Dock=DockStyle.Fill;themeButton.Margin=Padding.Empty;themeButton.Font=new Font("Segoe UI",9);themeButton.AccessibleName="Переключить светлую и тёмную тему";
  themeButton.Click+=(sender,e)=>{SetTheme(!AppTheme.Dark);try{AppTheme.Save();}catch(Exception ex){Error(new Exception("Не удалось сохранить тему: "+ex.Message));}};
  footer.Controls.Add(themeButton,2,3);footer.SetColumnSpan(themeButton,2);
  shell.Controls.Add(footer,0,1);
  tips.SetToolTip(emergency,"ЭКСТРЕННЫЙ СТОП: завершает только Revit этой очереди. Текущая выгрузка прервётся.");
  tips.SetToolTip(stop,"Завершить текущую модель и остановить очередь.");
  tips.SetToolTip(logs,"Открыть журнал текущей или последней выгрузки.");
  output.TextChanged+=(sender,e)=>UpdateTargets();exportDate=TodayAtClient();UpdateTargets();
  timer.Interval=1000;timer.Tick+=(sender,e)=>Poll();
  AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);PerformAutoScale();ResumeLayout(false);
  SetTheme(AppTheme.Dark);
  FormClosing+=OnClosing;
 }
 void SetTheme(bool dark){
  AppTheme.Set(dark);AppTheme.Apply(this);themeButton.Text=dark?"Светлая тема":"Тёмная тема";
  foreach(Form window in OwnedForms)AppTheme.Apply(window);
 }
 void OnClosing(object sender,FormClosingEventArgs e){
  if(!busy)return;
  if(e.CloseReason==CloseReason.UserClosing&&MessageBox.Show(this,"Закрыть IFC Export?\n\nТекущая модель завершит выгрузку, следующие файлы запускаться не будут. Revit останется открытым.","Закрытие IFC Export",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes){e.Cancel=true;return;}
  try{session.Detach();busy=false;timer.Stop();}catch(Exception ex){e.Cancel=true;Error(ex);}
 }
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AppTheme.Apply(this);}
 protected override void OnLoad(EventArgs e){
  base.OnLoad(e);viewportReady=true;ApplyGridDpi();LayoutViewport();
 }
 protected override void OnDpiChanged(DpiChangedEventArgs e){
  base.OnDpiChanged(e);
  if(IsHandleCreated)BeginInvoke(new Action(()=>{ApplyGridDpi();LayoutViewport();grid.Invalidate();}));
 }
 void ApplyGridDpi(){
  grid.ColumnHeadersHeight=Px(44);grid.RowTemplate.Height=Px(64);
  foreach(DataGridViewRow row in grid.Rows)row.Height=Px(64);
 }
 int Px(int value){return (int)Math.Round(value*DeviceScale);}
 void OpenLogs(){
  string path=jobDir;
  if(String.IsNullOrEmpty(path)){
   string jobs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IFCBatch","jobs");
   if(Directory.Exists(jobs))path=Directory.GetDirectories(jobs).OrderByDescending(Directory.GetCreationTimeUtc).FirstOrDefault();
  }
  if(String.IsNullOrEmpty(path)||!Directory.Exists(path)){MessageBox.Show("Выгрузок ещё нет. Журнал появится при запуске очереди.");return;}
  var viewer=new LogViewer(path);viewer.Show(this);
 }
 string WorkerPath(string year){
  string folder=Path.Combine(root,"bin",year);
  if(!Directory.Exists(folder))return null;
  return Directory.GetFiles(folder,"IFCBatch.Worker.dll",SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
 }
 void LayoutViewport(){
  if(modeChanging||!viewportReady||main==null||viewport==null)return;
  if(!compact&&buttons!=null){
   var tools=buttons as TableLayoutPanel;int columns=viewport.ContentWidth<1000*DeviceScale?2:4;
   if(tools!=null&&tools.ColumnCount!=columns){
    tools.SuspendLayout();tools.ColumnCount=columns;tools.ColumnStyles.Clear();tools.RowStyles.Clear();
    for(int i=0;i<columns;i++)tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/columns));
    for(int i=0;i<4/columns;i++)tools.RowStyles.Add(new RowStyle(SizeType.Percent,100f/(4/columns)));
    for(int i=0;i<tools.Controls.Count;i++)tools.SetCellPosition(tools.Controls[i],new TableLayoutPanelCellPosition(i%columns,i/columns));
    tools.RowCount=4/columns;tools.ResumeLayout(true);
   }
   main.RowStyles[3].Height=(columns==2?98:50)*DeviceScale;
  }
  main.Height=Math.Max(viewport.ClientSize.Height,(int)((compact?180:760)*DeviceScale));
 }
 float DeviceScale {get{return IsHandleCreated?DeviceDpi/96f:1f;}}
 void RefreshCount(){countLabel.Text="Файлов в очереди: "+grid.Rows.Count;if(!busy)summary.Text=grid.Rows.Count==0?"Добавьте модели для выгрузки":"Очередь готова к выгрузке";}
 void SetTitleFont(float size){var previous=title.Font;title.Font=new Font("Segoe UI",size,FontStyle.Bold);previous.Dispose();}
 void EnterExportMode(){if(!compact)ToggleCompact();}
 void ToggleCompact() {
  modeChanging=true;viewport.BeginContentUpdate();SuspendLayout();main.SuspendLayout();header.SuspendLayout();grid.SuspendLayout();
  try {
  if(!compact) {
   normalState=WindowState==FormWindowState.Maximized?FormWindowState.Maximized:FormWindowState.Normal;
   normalBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;fullScroll=viewport.ScrollOffset;fullScale=DeviceScale;fullToolsWidth=header.ColumnStyles[1].Width;
   WindowState=FormWindowState.Normal;viewport.ScrollTo(0);
   fullHeights=main.RowStyles.Cast<RowStyle>().Select(r=>r.Height).ToArray();
   sourceVisible=grid.Columns["source"].Visible;targetVisible=grid.Columns["target"].Visible;
   compact=true;card.Visible=settings.Visible=buttons.Visible=tableFooter.Visible=subtitle.Visible=false;
   for(int i=1;i<=3;i++)main.RowStyles[i].Height=0;
   main.RowStyles[5].Height=0;main.RowStyles[0].Height=Px(52);
   main.Padding=new Padding(Px(12));header.ColumnStyles[1].Width=190*DeviceScale;
   SetTitleFont(17);
   grid.Columns["source"].Visible=grid.Columns["target"].Visible=false;
   grid.Columns["name"].MinimumWidth=Px(115);grid.Columns["progress"].MinimumWidth=Px(170);
   MinimumSize=new Size((int)(520*DeviceScale),(int)(340*DeviceScale));Size=new Size((int)(680*DeviceScale),(int)(500*DeviceScale));
   compactButton.Text="Развернуть";
  } else {
   WindowState=FormWindowState.Normal;
   compact=false;card.Visible=settings.Visible=buttons.Visible=tableFooter.Visible=subtitle.Visible=true;
   for(int i=0;i<fullHeights.Length;i++)main.RowStyles[i].Height=main.RowStyles[i].SizeType==SizeType.Absolute?fullHeights[i]*DeviceScale/fullScale:fullHeights[i];
   main.Padding=new Padding(Px(24),Px(18),Px(24),0);header.ColumnStyles[1].Width=fullToolsWidth*DeviceScale/fullScale;
   SetTitleFont(25);
   grid.Columns["source"].Visible=sourceVisible;grid.Columns["target"].Visible=targetVisible;
   grid.Columns["name"].MinimumWidth=Px(130);grid.Columns["progress"].MinimumWidth=Px(190);
   MinimumSize=new Size((int)(780*DeviceScale),(int)(460*DeviceScale));Bounds=normalBounds;WindowState=normalState;compactButton.Text="Компактно";
  }
  } finally {
   grid.ResumeLayout();header.ResumeLayout();main.ResumeLayout(true);ResumeLayout(true);modeChanging=false;
   try{LayoutViewport();}finally{viewport.EndContentUpdate();}
  }
  if(!compact)viewport.ScrollTo(fullScroll);main.PerformLayout();grid.Parent.PerformLayout();RefreshWindowSurface();
  if(IsHandleCreated)BeginInvoke(new Action(()=>{if(!IsDisposed&&!Disposing)RefreshWindowSurface();}));
 }
 static DateTime TodayAtClient(){return DateTime.UtcNow.AddHours(8).Date;}
 static string RenderFolderName(string mask,DateTime date) {
  string stamp=date.ToString("yyyy-MM-dd");
  string pattern=(mask??"").Trim();
  string value=String.IsNullOrEmpty(pattern)?stamp:pattern.Contains("{date}")?pattern.Replace("{date}",stamp):stamp+"_"+pattern;
  if(value.IndexOfAny(Path.GetInvalidFileNameChars())>=0||value.Contains("{")||value.Contains("}")||value.EndsWith(".")||value.EndsWith(" "))
   throw new Exception("Маска папки: укажите дополнение (КР) или {date}_КР. Пути и символы \\/:*?\"<>| запрещены. Имена IFC не изменяются.");
  return value;
 }
 protected override void Dispose(bool disposing){if(disposing){timer.Stop();timer.Dispose();tips.Dispose();if(session!=null)session.Dispose();foreach(Form window in OwnedForms)window.Dispose();}base.Dispose(disposing);}
 Control PathRow(string label,TextBox field,Action browse) {
  var panel=new BufferedLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
  panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,175));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
  panel.Controls.Add(new Label {Text=label,AutoSize=true,Margin=new Padding(0,10,0,0)},0,0);
  var frame=new Panel {Dock=DockStyle.Fill,Tag="input",BackColor=Color.FromArgb(245,247,251),Padding=new Padding(10,9,8,8),Margin=new Padding(0,2,10,10)};
  field.BorderStyle=BorderStyle.None;field.BackColor=frame.BackColor;field.ForeColor=ForeColor;field.Dock=DockStyle.Fill;
  frame.Controls.Add(field);panel.Controls.Add(frame,1,0);locked.Add(field);
  var button=new ModernButton {Text="Обзор…",Dock=DockStyle.Fill,Margin=new Padding(0,2,0,10)};
  button.Click+=(s,e)=>browse();panel.Controls.Add(button,2,0);locked.Add(button);
  return panel;
 }
 void AddButton(Control panel,string text,Action action) {
  var button=new ModernButton {Text=text,Dock=DockStyle.Fill,Margin=new Padding(0,0,10,8)};
  button.Click+=(s,e)=>{try{action();}catch(Exception ex){Error(ex);}};panel.Controls.Add(button);locked.Add(button);
 }
 static void PickFolder(TextBox field) {
  using(var d=new FolderBrowserDialog {SelectedPath=field.Text}) if(d.ShowDialog()==DialogResult.OK) field.Text=d.SelectedPath;
 }
 void PickPreset() {using(var d=new OpenFileDialog {Filter="Пресет IFC Revit (*.json)|*.json"}) if(d.ShowDialog()==DialogResult.OK) preset.Text=d.FileName;}
 void AddFolder() {
  using(var dialog=new FolderBrowserDialog {Description="Выберите папку с моделями RVT",SelectedPath=lastFolder,ShowNewFolderButton=false}) {
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   lastFolder=dialog.SelectedPath;
   AddPaths(Directory.EnumerateFiles(lastFolder,"*.rvt",recursive.Checked?SearchOption.AllDirectories:SearchOption.TopDirectoryOnly)
    .Where(p=>!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"\.\d{4}\.rvt$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)));
  }
 }
 void AddFiles() {using(var d=new OpenFileDialog {Filter="Модели Revit (*.rvt)|*.rvt",Multiselect=true}) if(d.ShowDialog()==DialogResult.OK) AddPaths(d.FileNames);}
 void FileDragOver(object sender,DragEventArgs e){
  bool supported=!busy&&(e.AllowedEffect&DragDropEffects.Copy)!=0&&e.Data!=null&&e.Data.GetDataPresent(DataFormats.FileDrop)&&((string[])e.Data.GetData(DataFormats.FileDrop)).Any(p=>String.Equals(Path.GetExtension(p),".rvt",StringComparison.OrdinalIgnoreCase));
  e.Effect=supported?DragDropEffects.Copy:DragDropEffects.None;((QueueGrid)grid).DropActive=supported;
 }
 void DropFiles(string[] files){
  if(busy||files==null)return;
  string[] models=files.Where(p=>String.Equals(Path.GetExtension(p),".rvt",StringComparison.OrdinalIgnoreCase)&&File.Exists(p)).ToArray();
  int before=grid.Rows.Count;AddPaths(models);
  summary.Text="Добавлено перетаскиванием: "+(grid.Rows.Count-before)+". Файлов в очереди: "+grid.Rows.Count+".";
  if(models.Length<files.Length)summary.Text+=" Пропущены папки, недоступные файлы и файлы другого формата.";
 }
 void AddPaths(IEnumerable<string> paths) {
  var selected=new HashSet<string>(grid.SelectedRows.Cast<DataGridViewRow>().Select(row=>(string)row.Cells[1].Value),StringComparer.OrdinalIgnoreCase);
  string current=grid.CurrentCell==null?null:(string)grid.Rows[grid.CurrentCell.RowIndex].Cells[1].Value;
  int currentColumn=grid.CurrentCell==null?0:grid.CurrentCell.ColumnIndex;
  foreach(var file in paths) {
   string p=Path.GetFullPath(file);
   if(grid.Rows.Cast<DataGridViewRow>().Any(r=>String.Equals((string)r.Cells[1].Value,p,StringComparison.OrdinalIgnoreCase))) continue;
   int i=grid.Rows.Add(Path.GetFileName(p),p,"","В очереди","—"); grid.Rows[i].Tag=0;
  } UpdateTargets(); RefreshCount();
  grid.CurrentCell=null;
  if(current!=null){var row=grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>String.Equals((string)r.Cells[1].Value,current,StringComparison.OrdinalIgnoreCase));if(row!=null)grid.CurrentCell=row.Cells[currentColumn];}
  grid.ClearSelection();foreach(DataGridViewRow row in grid.Rows)row.Selected=selected.Contains((string)row.Cells[1].Value);
 }
 void UpdateTargets() {
  if(busy)return;
  try {
   DateTime date=exportDate==default(DateTime)?TodayAtClient():exportDate;
   string folder=output.Text.Trim();
   if(datedFolder.Checked)folder=Path.Combine(folder,RenderFolderName(nameMask.Text,date));
   var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var targets=new List<string>();
   foreach(DataGridViewRow row in grid.Rows) {
    string stem=Path.GetFileNameWithoutExtension((string)row.Cells[1].Value),name=stem+".ifc";int n=2;
    while(used.Contains(name)||File.Exists(Path.Combine(folder,name)))name=stem+" ("+(n++)+").ifc";
    used.Add(name);targets.Add(Path.Combine(folder,name));
   }
   for(int i=0;i<targets.Count;i++)grid.Rows[i].Cells[2].Value=targets[i];
   pathHint.Text=String.IsNullOrWhiteSpace(folder)?"Укажите папку назначения":"Назначение: "+folder;
   pathHint.Tag="muted";pathHint.ForeColor=AppTheme.Muted;tips.SetToolTip(pathHint,pathHint.Text);
  } catch(Exception ex) {
   pathHint.Text=ex.Message;pathHint.Tag="error";pathHint.ForeColor=Color.FromArgb(224,100,110);
   foreach(DataGridViewRow row in grid.Rows)row.Cells[2].Value="";
  }
 }
 void RemoveSelected() {foreach(var r in grid.SelectedRows.Cast<DataGridViewRow>().ToArray()) grid.Rows.Remove(r); UpdateTargets();RefreshCount();}
 string RevitExe(string year) {string path;return RevitDiscovery.Find().TryGetValue(year,out path)?path:null;}
 void Run() {
  try {
   if(busy)return;
   if(grid.Rows.Count==0)throw new Exception("Добавьте модели в очередь.");
   if(version.SelectedItem==null)throw new Exception("Установленный Revit не найден.");
   if(WorkerPath((string)version.SelectedItem)==null)throw new Exception("Для Revit "+version.SelectedItem+" нет совместимого модуля экспорта в этой поставке. Доступные модули: "+String.Join(", ",RevitDiscovery.AvailableWorkers(root))+".");
   if(!Path.IsPathRooted(output.Text))throw new Exception("Укажите полный путь папки для IFC.");
   exportDate=TodayAtClient();UpdateTargets();
   var jobs=new List<ExportJob>();
   foreach(DataGridViewRow row in grid.Rows) {
    string source=(string)row.Cells[1].Value,target=(string)row.Cells[2].Value;
    if(String.IsNullOrWhiteSpace(target))throw new Exception(pathHint.Text);
    if(!File.Exists(source))throw new Exception("Файл не найден: "+source);
    jobs.Add(new ExportJob(row.Index,source,target));
   }
   foreach(string folder in jobs.Select(j=>Path.GetDirectoryName(j.Target)).Distinct())Directory.CreateDirectory(folder);
   bool fallback=!String.IsNullOrWhiteSpace(preset.Text)&&!File.Exists(preset.Text);
   if(fallback)MessageBox.Show("Пресет отсутствует. Будут использованы стандартные настройки Revit.","Пресет IFC");
   string year=(string)version.SelectedItem;
   RevitDiscovery.Register(year,WorkerPath(year),RevitDiscovery.AddinRoot);
   jobDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IFCBatch","jobs",Guid.NewGuid().ToString("N"));
   int[] limits={0,1,3,5};
   if(session!=null)session.Dispose();session=new BatchSession(jobDir,RevitExe(year),fallback?"":preset.Text,jobs,limits[Math.Max(0,restartMode.SelectedIndex)]);
   session.Start();started=DateTime.UtcNow;busy=true;probe=new ResourceProbe();lastResourceLog=default(DateTime);
   foreach(DataGridViewRow row in grid.Rows){row.Tag=0;row.Cells[3].Value="Ожидание Revit";row.Cells[4].Value="—";}
   foreach(var control in locked)control.Enabled=false;
   start.Enabled=false;stop.Enabled=emergency.Enabled=true;EnterExportMode();
   summary.Text=session.Message;timer.Start();
  }catch(Exception ex){
   string path=jobDir??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IFCBatch");
   Journal.Write(path,"session","ERROR","session.start.failed",ex.Message,detail:ex.ToString());Error(ex);
  }
 }
 void Poll() {
  if(session==null)return;
  try {
   session.Tick();int done=0,failed=0;string activeId="",activeStage=session.Message;ElementProgress elements=null;
   foreach(DataGridViewRow row in grid.Rows){
    JobStatus state;if(!session.Results.TryGetValue(row.Index,out state))continue;
    row.Tag=state.Percent;row.Cells[3].Value=state.Text;row.Cells[3].ToolTipText=state.Detail??"";
    double seconds=state.Elapsed??(DateTime.UtcNow-state.Started).TotalSeconds;
    row.Cells[4].Value=TimeSpan.FromSeconds(Math.Max(0,seconds)).ToString(@"hh\:mm\:ss");
    if(state.State=="done")done++;else if(state.State=="error"||state.State=="cancelled")failed++;
    else {
     activeId=row.Index.ToString();activeStage=state.Text;
     if(state.Elements!=null||state.Percent==55){
      elements=state.Elements;
      row.Tag=elements==null?-1:elements.Percent;
      if(elements!=null){row.Cells[3].Value=elements.Label;row.Cells[3].ToolTipText=elements.Caption+"\nПроцент текущего этапа Revit; счётчик может сбрасываться между группами элементов.";}
     }
    }
   }
   grid.Invalidate();
   string warning=ReadTelemetry(activeId,activeStage);
   var elapsed=DateTime.UtcNow-started;
   summary.Text=String.Format("{0} · {1}/{2} готово · ошибок/пропусков {3}\nВремя {4}",session.Message,done,grid.Rows.Count,failed,elapsed.ToString(@"hh\:mm\:ss"));
   if(done>0&&done+failed<grid.Rows.Count)summary.Text+=" · осталось ≈ "+TimeSpan.FromSeconds(elapsed.TotalSeconds/(done+failed)*(grid.Rows.Count-done-failed)).ToString(@"hh\:mm\:ss");
   if(!String.IsNullOrEmpty(warning))summary.Text=warning+"\n"+summary.Text;
   if(elements!=null)summary.Text=elements.Label+" · "+elements.Percent+"% текущего этапа · "+summary.Text;
   tips.SetToolTip(summary,summary.Text);
   if(session.Complete){
    busy=false;timer.Stop();foreach(var control in locked)control.Enabled=true;start.Enabled=true;stop.Enabled=emergency.Enabled=false;
    MessageBox.Show(this,session.Message+"\nГотово: "+done+"; ошибок/пропусков: "+failed+"\nЖурнал: "+jobDir,"IFC Export",MessageBoxButtons.OK,session.Failed?MessageBoxIcon.Warning:MessageBoxIcon.Information);
   }
  }catch(Exception ex){Journal.Write(jobDir,"session","ERROR","session.poll.failed",ex.Message,detail:ex.ToString());summary.Text="Ошибка контроля: "+ex.Message;tips.SetToolTip(summary,ex.ToString());}
 }
 string ReadTelemetry(string rowId,string stage){
  try {
   var sample=probe.Sample(session.OwnedProcess);
   string cpu=sample.CpuReady?sample.CpuPercent.ToString("F1")+"%":"—";
   resources.Text=String.Format("CPU {0}  ·  Revit {1:F2} ГБ  ·  Private {2:F2} ГБ\nRAM свободно {3:F1}/{4:F1} ГБ  ·  I/O {5:F2} МБ/с",cpu,sample.WorkingGB,sample.PrivateGB,sample.FreeGB,sample.TotalGB,sample.IoMBps);
   if((DateTime.UtcNow-lastResourceLog).TotalSeconds>=5){
    string file=Path.Combine(jobDir,"telemetry.csv");
    if(!File.Exists(file))File.WriteAllText(file,ResourceProbe.CsvHeader+Environment.NewLine,System.Text.Encoding.UTF8);
    File.AppendAllText(file,ResourceProbe.Csv(sample,rowId,stage)+Environment.NewLine,System.Text.Encoding.UTF8);lastResourceLog=DateTime.UtcNow;
   }
   return String.IsNullOrEmpty(Journal.LastError)?sample.Warning:"Не удалось записать журнал: "+Journal.LastError;
  } catch(Exception ex){resources.Text="Телеметрия временно недоступна";tips.SetToolTip(resources,ex.Message);return "";}
 }
 void PaintProgress(object sender,DataGridViewCellPaintingEventArgs e) {
  if(e.RowIndex<0||e.ColumnIndex!=grid.Columns["progress"].Index)return;
  e.PaintBackground(e.ClipBounds,true);
  bool unknown=grid.Rows[e.RowIndex].Tag is int&&(int)grid.Rows[e.RowIndex].Tag<0;
  int percent=grid.Rows[e.RowIndex].Tag is int?Math.Max(0,Math.Min(100,(int)grid.Rows[e.RowIndex].Tag)):0;
  string text=Convert.ToString(e.FormattedValue);
  bool error=text.StartsWith("Ошибка")||text.StartsWith("Revit закрыт");
  bool skipped=text.StartsWith("Пропущено")||text.StartsWith("Остановлено");
  Color accent=error?Color.FromArgb(205,72,83):skipped?Color.FromArgb(174,125,44):percent==100?Color.FromArgb(19,145,113):Color.FromArgb(0,122,255);
  var bounds=e.CellBounds;var label=new Rectangle(bounds.X+Px(14),bounds.Y+Px(12),Math.Max(1,bounds.Width-Px(64)),Px(23));
  TextRenderer.DrawText(e.Graphics,text,e.CellStyle.Font,label,error?accent:AppTheme.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  var number=new Rectangle(bounds.Right-Px(48),bounds.Y+Px(12),Px(36),Px(23));
  TextRenderer.DrawText(e.Graphics,unknown?"—":percent+"%",e.CellStyle.Font,number,accent,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
  var track=new Rectangle(bounds.X+Px(14),bounds.Bottom-Px(19),Math.Max(1,bounds.Width-Px(28)),Px(6));
  var smoothing=e.Graphics.SmoothingMode;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  using(var path=ModernButton.Round(track,Px(3)))using(var brush=new SolidBrush(AppTheme.Border))e.Graphics.FillPath(brush,path);
  int width=(int)(track.Width*percent/100.0);
  if(width>0) {
   var fill=new Rectangle(track.X,track.Y,Math.Max(Px(6),width),track.Height);
   using(var path=ModernButton.Round(fill,Px(3)))using(var brush=new SolidBrush(accent))e.Graphics.FillPath(brush,path);
  }
  e.Graphics.SmoothingMode=smoothing;e.Handled=true;
 }
 static void Error(Exception ex){MessageBox.Show(ex.Message,"IFC Export",MessageBoxButtons.OK,MessageBoxIcon.Error);}
}

internal class ModernButton : Button {
 public bool Primary {get;set;} public bool Success {get;set;} public bool Danger {get;set;} bool hovered,pressed;
 public ModernButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;DoubleBuffered=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
 protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)pressed=true;Invalidate();base.OnMouseDown(e);}
 protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)pressed=false;Invalidate();base.OnMouseCaptureChanged(e);}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space)pressed=true;Invalidate();base.OnKeyDown(e);}
 protected override void OnKeyUp(KeyEventArgs e){pressed=false;Invalidate();base.OnKeyUp(e);}
 protected override void OnPaint(PaintEventArgs e) {
  e.Graphics.Clear(Parent==null?SystemColors.Control:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var bounds=new Rectangle(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));
  Color bg=!Enabled?AppTheme.Input:Success?(hovered?Color.FromArgb(24,135,70):Color.FromArgb(34,163,83)):Danger?(hovered?Color.FromArgb(195,35,47):Color.FromArgb(225,47,61)):Primary?(hovered?Color.FromArgb(0,105,225):Color.FromArgb(0,122,255)):(hovered?AppTheme.Selected:AppTheme.Input);
  if(pressed&&Enabled)bg=ControlPaint.Dark(bg,0.04f);
  using(var path=Round(bounds,11))using(var brush=new SolidBrush(bg))e.Graphics.FillPath(brush,path);
  Color fg=!Enabled?AppTheme.Muted:(Primary||Danger||Success)?Color.White:AppTheme.Text;
  TextRenderer.DrawText(e.Graphics,Text,Font,bounds,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
  if(Focused&&ShowFocusCues){bounds.Inflate(-4,-4);ControlPaint.DrawFocusRectangle(e.Graphics,bounds,fg,bg);}
 }
 internal static GraphicsPath Round(Rectangle r,int radius) {
  var p=new GraphicsPath();int d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
  p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
}


internal class BufferedLayoutPanel : TableLayoutPanel {
 public BufferedLayoutPanel(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);}
}
internal class TileLayoutPanel : BufferedLayoutPanel {
 protected override void OnPaintBackground(PaintEventArgs e) {
  e.Graphics.Clear(Parent==null?Color.FromArgb(245,245,247):Parent.BackColor);
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var rect=new Rectangle(0,0,Math.Max(1,Width-1),Math.Max(1,Height-1));
  using(var path=ModernButton.Round(rect,18)) {
   using(var fill=new SolidBrush(AppTheme.Surface))e.Graphics.FillPath(fill,path);
   using(var stroke=new Pen(AppTheme.Border))e.Graphics.DrawPath(stroke,path);
  }
 }
}
internal class PillCheckBox : CheckBox {
 bool hovered;
 public PillCheckBox(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}
 protected override void OnPaint(PaintEventArgs e) {
  e.Graphics.Clear(Parent==null?SystemColors.Control:Parent.BackColor);
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  float scale=e.Graphics.DpiX/96f;int size=Math.Min((int)(18*scale),Math.Max(1,Height-(int)(4*scale)));var box=new Rectangle(1,(Height-size)/2,size,size);
  Color accent=Enabled?AppTheme.Accent:AppTheme.Muted;
  using(var path=ModernButton.Round(box,5)) {
   using(var brush=new SolidBrush(Checked?accent:hovered?AppTheme.Input:AppTheme.Surface))e.Graphics.FillPath(brush,path);
   using(var pen=new Pen(Checked?accent:AppTheme.Muted,1))e.Graphics.DrawPath(pen,path);
  }
  if(Checked)using(var pen=new Pen(Color.White,2)){pen.StartCap=pen.EndCap=LineCap.Round;e.Graphics.DrawLines(pen,new[]{new Point(box.X+(int)(4*scale),box.Y+(int)(9*scale)),new Point(box.X+(int)(7*scale),box.Y+(int)(12*scale)),new Point(box.X+(int)(13*scale),box.Y+(int)(5*scale))});}
  var text=new Rectangle(size+(int)(9*scale),0,Math.Max(1,Width-size-(int)(9*scale)),Height);
  TextRenderer.DrawText(e.Graphics,Text,Font,text,Enabled?AppTheme.Text:AppTheme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,text);
 }
 public override Size GetPreferredSize(Size proposedSize){var text=TextRenderer.MeasureText(Text,Font);return new Size(text.Width+32,Math.Max(26,text.Height+4));}
}

}














