using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Xml.Linq;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("IFC Export Setup")]
[assembly:AssemblyVersion("1.0.17.0")]
[assembly:AssemblyFileVersion("1.0.17.0")]
namespace IFCBatchSetup {
internal static class Package {
 public const string Version="1.0.17",Id="IFCExport",Exe="IFC Export.exe",Marker="package.xml";
 public static string SelectedDir;
 public static string InstallDir {get{if(!String.IsNullOrEmpty(SelectedDir))return SelectedDir;using(var key=Registry.CurrentUser.OpenSubKey(RegistryPath)){if(key!=null){string path=Convert.ToString(key.GetValue("InstallLocation",""));if(!String.IsNullOrWhiteSpace(path))return Path.GetFullPath(path);}}return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","IFC Export");}}
 public static string ValidateDestination(string path){
  if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))throw new Exception("Выберите полный путь папки установки.");
  string full=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
  if(String.Equals(full,Path.GetPathRoot(full).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))throw new Exception("Выберите отдельную папку для IFC Export.");
  Within(full,Marker);
  if(Directory.Exists(full)&&Directory.EnumerateFileSystemEntries(full).Any())Upgrade.Read(full);
  return full;
 }
 public static void RegisterAddins(string root,IEnumerable<string> years,string addinRoot){
  foreach(string year in years){string worker=Path.Combine(root,"bin",year,"IFCBatch.Worker.dll");if(File.Exists(worker))IFCBatch.RevitDiscovery.Register(year,worker,addinRoot);}
 }
 static string CacheDir {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"IFCBatch","Installer",Version);}}
 static string RegistryPath {get{return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+Id;}}
 public static string Hash(string file){using(var sha=SHA256.Create())using(var input=File.OpenRead(file))return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");}
 public static string Within(string root,string relative){
  if(Path.IsPathRooted(relative))throw new Exception("Недопустимый путь пакета.");
  string parent=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  string target=Path.GetFullPath(Path.Combine(parent,relative));
  if(!target.StartsWith(parent,StringComparison.OrdinalIgnoreCase))throw new Exception("Путь вне папки пакета.");
  for(string dir=Path.GetDirectoryName(target);dir!=null&&dir.StartsWith(parent.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);dir=Path.GetDirectoryName(dir)){
   if(Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new Exception("Папка пакета не должна содержать перенаправления.");
   if(String.Equals(dir,parent.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))break;
  }
  return target;
 }
 static XElement Manifest(string root){
  return Upgrade.Read(root);
 }
 public static void Validate(string root){
  var manifest=Manifest(root);if((string)manifest.Attribute("id")!=Id||(string)manifest.Attribute("version")!=Version)throw new Exception("Неверная версия пакета.");
  foreach(var file in manifest.Elements("File")){
   string path=Within(root,(string)file.Attribute("path"));
   if(!File.Exists(path)||new FileInfo(path).Length!=(long)file.Attribute("bytes")||!String.Equals(Hash(path),(string)file.Attribute("sha256"),StringComparison.OrdinalIgnoreCase))
    throw new Exception("Проверка файла не прошла: "+(string)file.Attribute("path"));
  }
  if(!File.Exists(Path.Combine(root,Exe))||!File.Exists(Path.Combine(root,Exe+".config")))throw new Exception("Неполный комплект.");
 }
 public static void Extract(string root){
  Directory.CreateDirectory(root);
  if(Directory.EnumerateFileSystemEntries(root).Any())throw new Exception("Папка распаковки должна быть пустой.");
  using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
  using(var zip=new ZipArchive(resource,ZipArchiveMode.Read)){
   foreach(var entry in zip.Entries){
    string target=Within(root,entry.FullName);
    if(String.IsNullOrEmpty(entry.Name)){Directory.CreateDirectory(target);continue;}
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    using(var input=entry.Open())using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
   }
  }
  Validate(root);
 }
 public static void CopyFiles(string source,string dest){
  Upgrade.Copy(source,dest);
 }
 public static void CheckUnlocked(string root,XElement manifest){
  foreach(var file in manifest.Elements("File")){
   string path=Within(root,(string)file.Attribute("path"));
   try{if(File.Exists(path))using(var stream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){} }catch(IOException ex){throw new IOException("Закройте IFC Export / IFC Batch и Revit, затем повторите установку. Занят файл: "+path,ex);}
  }
 }
 public static void RemoveFiles(string root){
  string resolved=Path.GetFullPath(root);
  var manifest=Manifest(resolved);CheckUnlocked(resolved,manifest);
  var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in manifest.Elements("File")){
   string path=Within(resolved,(string)file.Attribute("path"));if(File.Exists(path))File.Delete(path);
   string dir=Path.GetDirectoryName(path);
   while(!String.Equals(dir,resolved,StringComparison.OrdinalIgnoreCase)&&dir.StartsWith(resolved+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)){dirs.Add(dir);dir=Path.GetDirectoryName(dir);}
  }
  File.Delete(Path.Combine(resolved,Marker));
  foreach(var dir in dirs.OrderByDescending(p=>p.Length))if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
  if(!Directory.EnumerateFileSystemEntries(resolved).Any())Directory.Delete(resolved);
 }
 public static void Shortcut(string path,string target,bool remove){
  object shell=null,link=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic api=shell;link=api.CreateShortcut(path);dynamic shortcut=link;
   if(remove){if(String.Equals(Convert.ToString(shortcut.TargetPath),target,StringComparison.OrdinalIgnoreCase)&&File.Exists(path))File.Delete(path);}
   else {Directory.CreateDirectory(Path.GetDirectoryName(path));shortcut.TargetPath=target;shortcut.WorkingDirectory=Path.GetDirectoryName(target);shortcut.IconLocation=target+",0";shortcut.Description="Пакетная выгрузка Revit в IFC";shortcut.Save();}
  }finally{if(link!=null)Marshal.FinalReleaseComObject(link);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
 }
 static string MenuLink {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"IFC Export.lnk");}}
 static string DesktopLink {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"IFC Export.lnk");}}
 public static void Install(bool desktop){
  var old=Upgrade.Find(Registry.CurrentUser,Upgrade.RegistryRoot);
  SelectedDir=ValidateDestination(InstallDir);
  string staging=Path.Combine(Path.GetTempPath(),"IFCBatch-package-"+Guid.NewGuid().ToString("N"));Extract(staging);CopyFiles(staging,InstallDir);
  Directory.CreateDirectory(CacheDir);string cache=Path.Combine(CacheDir,"Setup.exe"),self=Assembly.GetExecutingAssembly().Location;
  if(!String.Equals(Path.GetFullPath(cache),Path.GetFullPath(self),StringComparison.OrdinalIgnoreCase)){
   File.Copy(self,cache,true);string config=self+".config";if(File.Exists(config))File.Copy(config,cache+".config",true);
  }
  Upgrade.RemoveOld(old,InstallDir,Registry.CurrentUser,Upgrade.RegistryRoot,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.Programs),IFCBatch.RevitDiscovery.AddinRoot);
  RegisterAddins(InstallDir,IFCBatch.RevitDiscovery.Find().Keys,IFCBatch.RevitDiscovery.AddinRoot);
  string target=Path.Combine(InstallDir,Exe);Shortcut(MenuLink,target,false);if(desktop)Shortcut(DesktopLink,target,false);
  using(var key=Registry.CurrentUser.CreateSubKey(RegistryPath)){
   key.SetValue("DisplayName","IFC Export");key.SetValue("DisplayVersion",Version);key.SetValue("Publisher","IFC Export");
   key.SetValue("InstallLocation",InstallDir);key.SetValue("DisplayIcon",target);
   key.SetValue("UninstallString","\""+cache+"\" --uninstall");key.SetValue("NoModify",1);key.SetValue("NoRepair",1);
  }
 }
 public static void Uninstall(){
  if(!Directory.Exists(InstallDir))throw new Exception("Установленная версия не найдена.");
  var manifest=Manifest(InstallDir);CheckUnlocked(InstallDir,manifest);
  Upgrade.RemoveAddins(InstallDir,IFCBatch.RevitDiscovery.AddinRoot);
  string target=Path.Combine(InstallDir,Exe);Shortcut(MenuLink,target,true);if(File.Exists(DesktopLink))Shortcut(DesktopLink,target,true);
  RemoveFiles(InstallDir);Registry.CurrentUser.DeleteSubKeyTree(RegistryPath,false);
 }
 public static void SelfTest(string root){
  root=Path.GetFullPath(root);Directory.CreateDirectory(root);
  string payload=Within(root,"payload"),app=Within(root,"custom install path"),sentinel=Within(root,"keep.txt"),shortcut=Within(root,"test.lnk");
  File.WriteAllText(sentinel,"keep");
  Extract(payload);CopyFiles(payload,app);Validate(app);
  if(ValidateDestination(app)!=Path.GetFullPath(app))throw new Exception("Custom installation path failed.");
  bool rejected=false;try{ValidateDestination(Path.GetPathRoot(app));}catch{rejected=true;}if(!rejected)throw new Exception("Root installation allowed.");
  string addinRoot=Within(root,"addins");RegisterAddins(app,IFCBatch.RevitDiscovery.SupportedYears.Concat(new[]{"2019","2027"}),addinRoot);
  foreach(string year in IFCBatch.RevitDiscovery.SupportedYears){string registered=XDocument.Load(Path.Combine(addinRoot,year,"IFCBatch.addin")).Descendants("Assembly").Single().Value;if(!String.Equals(registered,Path.Combine(app,"bin",year,"IFCBatch.Worker.dll"),StringComparison.OrdinalIgnoreCase))throw new Exception("Wrong addin path: "+year);}
  if(Directory.Exists(Path.Combine(addinRoot,"2019"))||Directory.Exists(Path.Combine(addinRoot,"2027")))throw new Exception("Unsupported addin registered.");
  var found=new SortedDictionary<string,string>();IFCBatch.RevitDiscovery.Add(found,"2024",Path.Combine(app,Exe));if(found.Count!=0)throw new Exception("Invalid Revit executable accepted.");
  string fake=Within(root,"custom-Revit");Directory.CreateDirectory(fake);File.WriteAllText(Path.Combine(fake,"Revit.exe"),"test");IFCBatch.RevitDiscovery.Add(found,"2024",fake);if(found.Count!=1)throw new Exception("Custom Revit path not found.");
  Shortcut(shortcut,Path.Combine(app,Exe),false);
  if(!File.Exists(shortcut))throw new Exception("Ярлык не создан.");
  Shortcut(shortcut,Path.Combine(app,Exe),true);
  var process=Process.Start(new ProcessStartInfo(Path.Combine(app,Exe),"--layout-check \""+Within(root,"dpi")+"\""){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden});
  if(!process.WaitForExit(20000)||process.ExitCode!=0)throw new Exception("Упакованное приложение не прошло проверку DPI.");
  process.Dispose();
  File.WriteAllText(Path.Combine(app,"user-file.txt"),"preserve");
  RemoveFiles(app);
  if(File.Exists(Path.Combine(app,Exe))||!File.Exists(Path.Combine(app,"user-file.txt"))||!File.Exists(sentinel))throw new Exception("Неверное удаление файлов.");
  UpgradeChecks.Run(root,payload);
  File.WriteAllText(Within(root,"result.txt"),"PASS: migration 1.0.3 + 1.0.4 + 1.0.5, modules and addin registration for Revit 2020–2026, rejection of unsupported worker paths, legacy shortcut/registry cleanup, locked-file preflight, repeated install, same-path upgrade, repair, preservation of models, extraction, SHA256, custom installation path, Revit path discovery, shortcut, packaged app DPI, removal, preservation of unrelated files. No user-profile registration performed.");
 }
}
internal sealed class SetupWindow : Form {
 Label heading=new Label(),description=new Label(),status=new Label();TextBox path=new TextBox();CheckBox desktop=new CheckBox(),launch=new CheckBox();Button back=new Button(),next=new Button(),cancel=new Button(),browse=new Button();Panel page=new Panel();Panel[] pages={new Panel(),new Panel(),new Panel()};bool uninstall;int step;
 public SetupWindow(bool remove){
  uninstall=remove;Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);SuspendLayout();AutoScaleMode=AutoScaleMode.None;Font=new Font("Segoe UI",10);Text="Установка IFC Export";ClientSize=new Size(600,390);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};grid.RowStyles.Add(new RowStyle(SizeType.Absolute,82));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
  var header=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(24,16,24,10)};heading.Dock=DockStyle.Top;heading.Height=28;heading.Font=new Font(Font,FontStyle.Bold);description.Dock=DockStyle.Bottom;description.Height=24;header.Controls.Add(heading);header.Controls.Add(description);grid.Controls.Add(header,0,0);
  page.Dock=DockStyle.Fill;page.Padding=new Padding(24);grid.Controls.Add(page,0,1);
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(12,10,12,8),WrapContents=false};foreach(var b in new[]{cancel,next,back}){b.Size=new Size(110,30);buttons.Controls.Add(b);}cancel.Text="Отмена";back.Text="Назад";cancel.Click+=(s,e)=>Close();back.Click+=(s,e)=>{step--;Render();};next.Click+=(s,e)=>Advance();grid.Controls.Add(buttons,0,2);Controls.Add(grid);
  path.Text=Package.InstallDir;desktop.Text="Создать ярлык на рабочем столе";desktop.Checked=true;launch.Text="Запустить IFC Export";launch.Checked=true;
  browse.Text="Обзор…";browse.Click+=(s,e)=>{using(var dialog=new FolderBrowserDialog{Description="Папка установки IFC Export",SelectedPath=path.Text})if(dialog.ShowDialog(this)==DialogResult.OK)path.Text=dialog.SelectedPath;};
  BuildPages();Render();AcceptButton=next;CancelButton=cancel;ResumeLayout(true);using(var graphics=Graphics.FromHwnd(IntPtr.Zero)){float scale=graphics.DpiX/96f;if(scale!=1)Scale(new SizeF(scale,scale));}
 }
 public void PreviewPage(int value){step=value;Render();}
 void BuildPages(){
  foreach(var panel in pages){panel.Dock=DockStyle.Fill;page.Controls.Add(panel);}
  var fields=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=2,RowCount=2,Height=90};fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));fields.RowStyles.Add(new RowStyle(SizeType.Absolute,28));fields.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
  var label=new Label{Text="Установить в папку:",Dock=DockStyle.Fill};fields.Controls.Add(label,0,0);fields.SetColumnSpan(label,2);path.Dock=DockStyle.Fill;browse.Dock=DockStyle.Fill;fields.Controls.Add(path,0,1);fields.Controls.Add(browse,1,1);pages[0].Controls.Add(fields);
  status.Dock=DockStyle.Top;status.Height=110;desktop.Dock=DockStyle.Bottom;desktop.Height=36;pages[1].Controls.Add(status);pages[1].Controls.Add(desktop);launch.Dock=DockStyle.Top;launch.Height=36;pages[2].Controls.Add(launch);
 }
 void Render(){
  int index=uninstall?1:step==3?2:step;for(int i=0;i<pages.Length;i++)pages[i].Visible=i==index;pages[index].BringToFront();
  back.Visible=!uninstall&&step>0&&step<3;cancel.Text=step==3?"Закрыть":"Отмена";next.Text=uninstall?"Удалить":step==0?"Далее >":step==1?"Установить":"Готово";
  if(uninstall){heading.Text="Удаление IFC Export";description.Text="Мастер удаления";desktop.Visible=false;status.Text="Удалить IFC Export с этого компьютера?\n\nПапка: "+Package.InstallDir;return;}
  if(step==0){heading.Text="Папка установки";description.Text="Выберите, куда установить IFC Export.";}
  else if(step==1){heading.Text="Готово к установке";description.Text="Нажмите «Установить», чтобы продолжить.";status.Text="Папка установки:\n"+path.Text;}
  else{heading.Text="Установка завершена";description.Text="IFC Export установлен на компьютер.";}
 }
 void Advance(){
  try{
   if(!uninstall&&step==0){path.Text=Package.ValidateDestination(path.Text);step=1;Render();return;}
   if(!uninstall&&step==3){if(launch.Checked)Process.Start(new ProcessStartInfo(Path.Combine(Package.InstallDir,Package.Exe)){UseShellExecute=true});Close();return;}
   next.Enabled=back.Enabled=cancel.Enabled=false;UseWaitCursor=true;
   if(uninstall){Package.Uninstall();MessageBox.Show(this,"Удаление завершено.","IFC Export");Close();}
   else{Package.SelectedDir=path.Text;Package.Install(desktop.Checked);step=3;Render();}
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"IFC Export",MessageBoxButtons.OK,MessageBoxIcon.Error);}
  finally{next.Enabled=back.Enabled=cancel.Enabled=true;UseWaitCursor=false;}
 }
}
internal static class Entry {
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length==2&&args[0]=="--self-test"){Package.SelfTest(args[1]);return 0;}
   if(args.Length==2&&args[0]=="--ui-check"){
    Directory.CreateDirectory(args[1]);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    using(var form=new SetupWindow(false)){
     form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);
     form.Shown+=(sender,e)=>form.BeginInvoke(new Action(()=>{for(int i=0;i<3;i++){form.PreviewPage(i==2?3:i);form.PerformLayout();using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(args[1],"setup-"+i+".png"));}}File.WriteAllText(Path.Combine(args[1],"setup-dpi.txt"),"DPI="+form.DeviceDpi);form.Close();}));Application.Run(form);
    }return 0;
   }
   using(var baseKey=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry32))using(var key=baseKey.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))if(key==null||Convert.ToInt32(key.GetValue("Release",0))<528040)throw new Exception("Для IFC Export требуется .NET Framework 4.8 или новее.");
   if(!Environment.Is64BitOperatingSystem)throw new Exception("Требуется 64-разрядная Windows.");
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new SetupWindow(args.Contains("--uninstall")));return 0;
  }catch(Exception ex){if(args.Length>0&&args[0]=="--self-test"){File.WriteAllText(Path.Combine(args[1],"failure.txt"),ex.ToString());return 1;}MessageBox.Show(ex.Message,"IFC Export Setup");return 1;}
 }
}
}








