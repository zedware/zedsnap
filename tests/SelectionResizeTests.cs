using System;
using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

class SelectionResizeTests
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static Type type;
    static FieldInfo Field(string name) { return type.GetField(name, Flags); }
    static void Mouse(Form form, string method, Point point)
    {
        type.GetMethod(method, Flags).Invoke(form, new object[] {
            new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0) });
    }
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    static Rectangle Selection(Form form) { return (Rectangle)Field("selection").GetValue(form); }

    [STAThread]
    static int Main(string[] args)
    {
        type = Assembly.LoadFrom(args[0]).GetType("ZedSnap.ScreenToolForm", true);
        var toolType = Field("activeTool").FieldType;
        using (var form = (Form)Activator.CreateInstance(type, Flags, null, new object[] { "" }, null))
        {
            form.ClientSize = new Size(1200, 900);
            var original = Rectangle.FromLTRB(200, 200, 600, 500);
            Mouse(form, "OnMouseDown", original.Location);
            Mouse(form, "OnMouseMove", new Point(original.Right, original.Bottom));
            Mouse(form, "OnMouseUp", new Point(original.Right, original.Bottom));
            Check(Field("activeTool").GetValue(form).ToString() == "Select", "New selections default to movement");
            Mouse(form, "OnMouseMove", new Point(350, 350));
            Check(form.Cursor == Cursors.SizeAll, "Selection interior shows four-way move cursor");
            Mouse(form, "OnMouseDown", new Point(350, 350));
            Check(Field("selectionDragMode").GetValue(form).ToString() == "Move", "Interior drag moves by default");
            Mouse(form, "OnMouseMove", new Point(370, 380));
            Check(form.Cursor == Cursors.SizeAll, "Move cursor remains during drag");
            Mouse(form, "OnMouseUp", new Point(370, 380));
            Check(Selection(form) == new Rectangle(220, 230, 400, 300), "Default drag moves without resizing");
            Check(((IList)Field("annotations").GetValue(form)).Count == 0, "Default drag does not draw");
            Check(!form.Capture && !(bool)Field("selecting").GetValue(form), "Move releases capture");

            Mouse(form, "OnMouseDown", new Point(370, 380));
            Mouse(form, "OnMouseMove", new Point(-2000, -2000));
            Check(Selection(form) == new Rectangle(0, 0, 400, 300), "Move clamps at top-left");
            Mouse(form, "OnMouseMove", new Point(3000, 3000));
            Mouse(form, "OnMouseUp", new Point(3000, 3000));
            Check(Selection(form) == new Rectangle(800, 600, 400, 300), "Move clamps at bottom-right");
            Field("selection").SetValue(form, original);

            // Include points just inside/outside the border, away from visible handles.
            var starts = new[] { new Point(192, 330), new Point(608, 330),
                new Point(330, 208), new Point(330, 508), new Point(192, 192),
                new Point(608, 192), new Point(192, 508), new Point(608, 508) };
            var modes = new[] { "Left", "Right", "Top", "Bottom", "TopLeft", "TopRight", "BottomLeft", "BottomRight" };
            var expected = new[] { Rectangle.FromLTRB(220, 200, 600, 500),
                Rectangle.FromLTRB(200, 200, 620, 500), Rectangle.FromLTRB(200, 230, 600, 500),
                Rectangle.FromLTRB(200, 200, 600, 530), Rectangle.FromLTRB(220, 230, 600, 500),
                Rectangle.FromLTRB(200, 230, 620, 500), Rectangle.FromLTRB(220, 200, 600, 530),
                Rectangle.FromLTRB(200, 200, 620, 530) };
            int cases = 0;
            foreach (var tool in Enum.GetValues(toolType))
            {
                Field("activeTool").SetValue(form, tool);
                for (int i = 0; i < starts.Length; i++)
                {
                    Field("selection").SetValue(form, original);
                    Mouse(form, "OnMouseMove", starts[i]);
                    var wantedCursor = i < 2 ? Cursors.SizeWE : i < 4 ? Cursors.SizeNS :
                        i == 4 || i == 7 ? Cursors.SizeNWSE : Cursors.SizeNESW;
                    Check(form.Cursor == wantedCursor, tool + " hover cursor " + modes[i]);
                    Mouse(form, "OnMouseDown", starts[i]);
                    Check(Field("selectionDragMode").GetValue(form).ToString() == modes[i], tool + " must resize " + modes[i]);
                    Check(Field("drawing").GetValue(form) == null, "Border drag must not create annotation");
                    var end = new Point(starts[i].X + 20, starts[i].Y + 30);
                    Mouse(form, "OnMouseMove", end);
                    Mouse(form, "OnMouseUp", end);
                    Check(Selection(form) == expected[i], tool + " resize geometry " + modes[i]);
                    Check(!form.Capture && !(bool)Field("selecting").GetValue(form), "Resize must release capture");
                    Check(Field("activeTool").GetValue(form).Equals(tool), "Resize must retain annotation tool");
                    cases++;
                }
            }

            Field("activeTool").SetValue(form, Enum.Parse(toolType, "Rectangle"));
            Field("selection").SetValue(form, original);
            Mouse(form, "OnMouseMove", new Point(350, 350));
            Check(form.Cursor == Cursors.Default, "Annotation interior resets resize cursor");
            Mouse(form, "OnMouseDown", new Point(300, 300));
            Mouse(form, "OnMouseMove", new Point(400, 400));
            Mouse(form, "OnMouseUp", new Point(400, 400));
            var annotations = (IList)Field("annotations").GetValue(form);
            Check(annotations.Count == 1 && Selection(form) == original, "Interior still draws annotations");
            var annotation = annotations[0];
            Mouse(form, "OnMouseDown", new Point(600, 330));
            Mouse(form, "OnMouseMove", new Point(650, 330));
            Mouse(form, "OnMouseUp", new Point(650, 330));
            Check(annotations.Count == 1 && Object.ReferenceEquals(annotation, annotations[0]), "Resize must preserve annotations");
            using (var image = (Bitmap)type.GetMethod("RenderSelection", Flags).Invoke(form, null))
                Check(image.Size == new Size(450, 300), "Export uses resized dimensions");

            // An annotation already being drawn must not turn into a resize at the border.
            Mouse(form, "OnMouseDown", new Point(300, 300));
            Mouse(form, "OnMouseMove", new Point(650, 500));
            Mouse(form, "OnMouseUp", new Point(650, 500));
            Check(annotations.Count == 2 && Selection(form).Right == 650, "Drawing to border remains annotation");

            Field("activeTool").SetValue(form, Enum.Parse(toolType, "Select"));
            Mouse(form, "OnMouseDown", new Point(350, 350));
            Mouse(form, "OnMouseMove", new Point(370, 380));
            Mouse(form, "OnMouseUp", new Point(370, 380));
            Check(Selection(form).Location == new Point(220, 230), "Select tool still moves region");
            Check((Point)annotation.GetType().GetField("Start", Flags).GetValue(annotation) == new Point(320, 330),
                "Moving selection translates existing annotations");

            Field("selection").SetValue(form, new Rectangle(200, 200, 4, 4));
            var hitTest = type.GetMethod("HitTestSelection", Flags);
            Check(hitTest.Invoke(form, new object[] { new Point(204, 204) }).ToString() == "BottomRight", "Small region picks nearest edges");
            Field("selection").SetValue(form, original);
            Mouse(form, "OnMouseDown", new Point(200, 330));
            Mouse(form, "OnMouseMove", new Point(900, 330));
            Mouse(form, "OnMouseUp", new Point(900, 330));
            Check(Selection(form).Width == 4, "Resize keeps minimum width");
            Mouse(form, "OnMouseDown", new Point(600, 330));
            Mouse(form, "OnMouseMove", new Point(2000, 330));
            Mouse(form, "OnMouseUp", new Point(2000, 330));
            Check(Selection(form).Right == 1200, "Resize clamps to desktop boundary");

            Console.WriteLine("PASS: " + cases + " edge/corner drags across every tool, cursors, annotation preservation, export, movement, small regions and bounds.");
        }
        return 0;
    }
}
