using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
internal static class OcrTests {
    [STAThread] private static int Main(string[] args) {
        var assembly=Assembly.LoadFrom(args[0]);
        var type=assembly.GetType("ZedSnap.ScreenToolForm",true);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var output=Path.Combine(Path.GetTempPath(),"ktalk-ocr-test-"+Guid.NewGuid()+".png");
        try {
            type.GetField("OcrOutputPath",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,output);
            using(var form=(Form)Activator.CreateInstance(type,flags,null,new object[]{"test"},null)) {
                var desktop=type.GetField("desktop",flags);
                ((Bitmap)desktop.GetValue(form)).Dispose();
                var source=new Bitmap(200,120);
                using(var g=Graphics.FromImage(source)){g.Clear(Color.Navy);g.FillRectangle(Brushes.Orange,30,20,70,40);}
                desktop.SetValue(form,source);
                type.GetField("selection",flags).SetValue(form,new Rectangle(30,20,70,40));
                var toolbar=(Control)type.GetField("toolbar",flags).GetValue(form);
                Control ocr=null;
                foreach(Control button in toolbar.Controls){
                    var icon=button.GetType().GetField("Icon",flags);
                    if(icon!=null && icon.GetValue(button).ToString()=="Ocr")ocr=button;
                }
                if(ocr==null || !ocr.Enabled)throw new Exception("OCR toolbar button missing/disabled");
                using(var image=new Bitmap(ocr.Width,ocr.Height)){
                    ocr.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                    image.Save(args[1]);
                }
                type.GetField("InitialCaptureMode",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,"ocr");
                type.GetMethod("StartInitialCaptureMode",flags).Invoke(form,null);
                if((string)type.GetField("InitialCaptureMode",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)!="screenshot")throw new Exception("Initial mode must reset after selection");
                if(Environment.ExitCode!=3)throw new Exception("OCR must use dedicated exit status 3");
                using(var image=new Bitmap(output)){
                    if(image.Width!=70 || image.Height!=40)throw new Exception("Wrong selection dimensions");
                    if(image.GetPixel(35,20).ToArgb()!=Color.Orange.ToArgb())throw new Exception("OCR did not crop selected pixels");
                }
            }
            type.GetField("OcrOutputPath",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
            Environment.ExitCode=0;
            Console.WriteLine("PASS: native OCR toolbar, selected-pixel handoff, icon rendering and dedicated exit status.");
            return 0;
        } finally {if(File.Exists(output))File.Delete(output);}
    }
}
