using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
class PinTests {
 [STAThread] static int Main(string[] args) {
  var type=Assembly.LoadFrom(args[0]).GetType("ZedSnap.PinnedImageForm",true);
  var ownerField=type.Assembly.GetType("ZedSnap.ScreenToolForm",true).GetField("PinOwner",BindingFlags.Static|BindingFlags.NonPublic);
  foreach(var monitor in Screen.AllScreens) {
   using(var owner=new Form())
   using(var source=new Bitmap(120,80)) {
    owner.StartPosition=FormStartPosition.Manual;
    owner.Bounds=new Rectangle(monitor.WorkingArea.Left+20,monitor.WorkingArea.Top+20,100,100);
    ownerField.SetValue(null,owner.Handle);
    using(var pin=(Form)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{source,new Point(0,0)},null)) {
     var area=monitor.WorkingArea;
     if(pin.Location!=new Point(area.Left+(area.Width-pin.Width)/2,area.Top+(area.Height-pin.Height)/2))
      throw new Exception("Pin must center on owner monitor: "+monitor.DeviceName);
    }
   }
  }
  ownerField.SetValue(null,IntPtr.Zero);
  Console.WriteLine("PASS: owner monitor centering on "+Screen.AllScreens.Length+" connected monitors.");
  using(var source=new Bitmap(120,80)) {
   using(var g=Graphics.FromImage(source)) g.Clear(Color.Coral);
   using(var form=(Form)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{source,new Point(-300,100)},null)) {
    var area=Screen.FromRectangle(new Rectangle(-300,100,120,80)).WorkingArea;
    if(!form.TopMost || form.FormBorderStyle!=FormBorderStyle.None ||
       form.Location!=new Point(area.Left+(area.Width-form.Width)/2,area.Top+(area.Height-form.Height)/2))
       throw new Exception("Pin centering/topmost failed");
    if(form.ClientSize!=new Size(122,82)) throw new Exception("Pin should display original pixels without enlargement");
    source.Dispose();
    using(var output=new Bitmap(form.Width,form.Height)) {
     form.DrawToBitmap(output,form.ClientRectangle);
     if(output.GetPixel(10,40).ToArgb()!=Color.Coral.ToArgb()) throw new Exception("Image ownership/render failed");
    }
    form.Location=new Point(-20000,-20000);
    form.Show();
    Application.DoEvents();
    var flags=BindingFlags.NonPublic|BindingFlags.Instance;
    if(form.Controls[0].Visible) throw new Exception("Close should be hidden by default");
    type.GetMethod("UpdateHover",flags).Invoke(form,new object[]{new Point(form.Left+5,form.Top+5)});
    if(!form.Controls[0].Visible) throw new Exception("Close should appear on hover");
    type.GetMethod("UpdateHover",flags).Invoke(form,new object[]{new Point(100,100)});
    if(form.Controls[0].Visible) throw new Exception("Close should hide after leaving");
    if(form.ContextMenuStrip.Items.Count!=5) throw new Exception("Missing pin menu actions");
    type.GetMethod("OnMouseWheel",flags).Invoke(form,new object[]{new MouseEventArgs(MouseButtons.None,0,0,0,-120)});
    if(form.Width>=122) throw new Exception("Wheel zoom failed");
    ((ToolStripMenuItem)form.ContextMenuStrip.Items[4]).PerformClick();
    if(form.ClientSize!=new Size(122,82)) throw new Exception("Restore original failed");
    form.Location=new Point(-20000,-20000);
    type.GetMethod("OnMouseDown",flags).Invoke(form,new object[]{new MouseEventArgs(MouseButtons.Left,1,10,10,0)});
    var pointer=Cursor.Position;
    type.GetField("dragOrigin",flags).SetValue(form,new Point(pointer.X-40,pointer.Y-30));
    type.GetMethod("OnMouseMove",flags).Invoke(form,new object[]{new MouseEventArgs(MouseButtons.Left,0,10,10,0)});
    if(form.Location!=new Point(-19960,-19970)) throw new Exception("Drag failed");
    type.GetMethod("OnMouseUp",flags).Invoke(form,new object[]{new MouseEventArgs(MouseButtons.Left,1,10,10,0)});
    if(form.Capture) throw new Exception("Drag capture not released");
    ((ToolStripMenuItem)form.ContextMenuStrip.Items[2]).PerformClick();
    if(!form.IsDisposed) throw new Exception("Close failed");
   }
  }
  Console.WriteLine("PASS: pinned image owns its bitmap, renders pixels, stays topmost, supports negative coordinates, drags and closes.");
  return 0;
 }
}
