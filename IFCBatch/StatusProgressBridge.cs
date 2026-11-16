using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace IFCBatch {
// Autodesk's IFC exporter sends WM_SETTEXT to its native status bar for each element.
// Observe those messages inside Revit; no cross-process request to the busy UI thread is needed.
public sealed class StatusProgressBridge : NativeWindow, IDisposable {
 readonly Action<ElementProgress> changed;DateTime sent;ElementProgress previous;
 public bool Attached {get{return Handle!=IntPtr.Zero;}}
 public string LastError {get;private set;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string text);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out uint pid);
 [DllImport("user32.dll")]static extern bool IsWindowUnicode(IntPtr handle);
 public StatusProgressBridge(IntPtr main,Action<ElementProgress> callback){
  changed=callback;IntPtr status=FindWindowEx(main,IntPtr.Zero,"msctls_statusbar32",null);
  uint pid;if(status!=IntPtr.Zero){GetWindowThreadProcessId(status,out pid);if(pid==(uint)Process.GetCurrentProcess().Id)AssignHandle(status);}
 }
 protected override void WndProc(ref Message message){
  if(message.Msg==0x000C&&message.LParam!=IntPtr.Zero){
   try{
    string caption=IsWindowUnicode(Handle)?Marshal.PtrToStringUni(message.LParam):Marshal.PtrToStringAnsi(message.LParam);
    var progress=RevitProgress.Parse(caption);
    if(progress!=null){
     bool boundary=previous==null||previous.Stage!=progress.Stage||previous.Total!=progress.Total||progress.Processed<previous.Processed||progress.Processed==progress.Total;
     if(boundary||(DateTime.UtcNow-sent).TotalMilliseconds>=400){changed(progress);sent=DateTime.UtcNow;previous=progress;}
    }
   }catch(Exception ex){LastError=ex.Message;}
  }
  base.WndProc(ref message);
 }
 public void Dispose(){if(Attached)ReleaseHandle();}
}
}
