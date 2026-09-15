using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
class PinProcessTests {
 delegate bool EnumCallback(IntPtr h, IntPtr p);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback, IntPtr p);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string name);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [StructLayout(LayoutKind.Sequential)] struct Rect { public int L,T,R,B; }
 static IntPtr Find(int id) { IntPtr found=IntPtr.Zero; EnumWindows(delegate(IntPtr h,IntPtr p){uint pid;GetWindowThreadProcessId(h,out pid);if(pid==id && GetProp(h,"ZedSnap.PinnedImage.Window.v1")!=IntPtr.Zero)found=h;return true;},IntPtr.Zero);return found; }
 [STAThread] static int Main(string[] args) {
  SetProcessDPIAware();
  string file=Path.Combine(Path.GetTempPath(),"ZedSnap-pin-"+Guid.NewGuid().ToString("N")+".png");
  var processes=new Process[2]; var handles=new IntPtr[2];
  try {
   for(int i=0;i<2;i++) {
    using(var bitmap=new Bitmap(400,200)) bitmap.Save(file,System.Drawing.Imaging.ImageFormat.Png);
    var start=new ProcessStartInfo(Path.GetFullPath(args[0]),"--pin-image=\""+file+"\" --pin-x=0 --pin-y=0");
    start.UseShellExecute=false;start.WindowStyle=ProcessWindowStyle.Hidden;
    processes[i]=Process.Start(start);
    for(int attempt=0;attempt<50 && handles[i]==IntPtr.Zero;attempt++){Thread.Sleep(100);handles[i]=Find(processes[i].Id);}
    if(handles[i]==IntPtr.Zero)throw new Exception("Pin process did not show a marked window");
    Rect bounds;GetWindowRect(handles[i],out bounds);
    if(bounds.R-bounds.L!=402 || bounds.B-bounds.T!=202)throw new Exception("DPI inflated pin dimensions: "+(bounds.R-bounds.L)+"x"+(bounds.B-bounds.T));
    if(File.Exists(file))throw new Exception("Handoff PNG was not removed");
   }
   bool otherPins=false;
   EnumWindows(delegate(IntPtr h,IntPtr p){if(h!=handles[0] && h!=handles[1] && GetProp(h,"ZedSnap.PinnedImage.Window.v1")!=IntPtr.Zero)otherPins=true;return true;},IntPtr.Zero);
   if(!otherPins) {
    var type=Assembly.LoadFrom(args[0]).GetType("ZedSnap.PinnedImageForm",true);
    type.GetMethod("CloseAllPins",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
    foreach(var process in processes)if(!process.WaitForExit(3000))throw new Exception("Close all failed across processes");
   }
   Console.WriteLine("PASS: real pin processes launch at 1:1 pixel size and clean handoff files; "+(otherPins?"close-all skipped to preserve existing user pins":"close-all closes both processes"));
   return 0;
  } finally {
   for(int i=0;i<2;i++){if(handles[i]!=IntPtr.Zero)PostMessage(handles[i],0x10,IntPtr.Zero,IntPtr.Zero);if(processes[i]!=null)processes[i].Dispose();}
   if(File.Exists(file))File.Delete(file);
  }
 }
}
