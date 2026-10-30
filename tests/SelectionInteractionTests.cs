using System;
using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

class SelectionInteractionTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static Type type;
    static object Field(Form form, string name) { return type.GetField(name, Private).GetValue(form); }
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Mouse(Form form, string method, Point point, MouseButtons button)
    {
        type.GetMethod(method, Private).Invoke(form,
            new object[] { new MouseEventArgs(button, 1, point.X, point.Y, 0) });
    }
    static void Hover(Form form, Point point) { Mouse(form, "OnMouseMove", point, MouseButtons.None); }
    static void Drag(Form form, Point start, Point end)
    {
        Mouse(form, "OnMouseDown", start, MouseButtons.Left);
        Mouse(form, "OnMouseMove", end, MouseButtons.Left);
        Mouse(form, "OnMouseUp", end, MouseButtons.Left);
    }
    static Rectangle Selection(Form form) { return (Rectangle)Field(form, "selection"); }
    static Control Button(Form form, string name)
    {
        var tool = Enum.Parse(type.GetField("activeTool", Private).FieldType, name);
        return (Control)((IDictionary)Field(form, "toolButtons"))[tool];
    }
    static void Choose(Form form, string name)
    {
        typeof(Control).GetMethod("OnClick", Private).Invoke(Button(form, name), new object[] { EventArgs.Empty });
    }
    static bool Selected(Form form, string name)
    {
        var button = Button(form, name);
        return (bool)button.GetType().GetField("Selected", Private).GetValue(button);
    }
    static Form Create()
    {
        var form = (Form)Activator.CreateInstance(type, Private, null, new object[] { "" }, null);
        form.ClientSize = new Size(1200, 900);
        Drag(form, new Point(200, 200), new Point(600, 500));
        return form;
    }
    static void Movement()
    {
        using (var form = Create())
        {
            Hover(form, new Point(350, 350));
            Check(form.Cursor == Cursors.SizeAll, "New selection must show the four-way move cursor");
            Check(Selected(form, "Select") && !Selected(form, "Rectangle"),
                "Toolbar must select Select, not Rectangle, after capture");
            Drag(form, new Point(350, 350), new Point(370, 380));
            Check(Selection(form) == new Rectangle(220, 230, 400, 300),
                "Default interior drag must move without resizing");
            Check(((IList)Field(form, "annotations")).Count == 0, "Moving must not draw a rectangle");

            Choose(form, "Rectangle");
            Drag(form, new Point(300, 300), new Point(400, 400));
            Check(((IList)Field(form, "annotations")).Count == 1, "Rectangle toolbar action must still draw");
            Choose(form, "Select");
            Hover(form, new Point(350, 350));
            Check(form.Cursor == Cursors.SizeAll && Selected(form, "Select"),
                "Select toolbar action must restore movement");
            Drag(form, new Point(350, 350), new Point(390, 400));
            Check(Selection(form).Location == new Point(260, 280), "Move after annotation must work");

            Drag(form, new Point(700, 100), new Point(1000, 400));
            Check(Selection(form) == new Rectangle(700, 100, 300, 300), "Outside drag must select a new region");
            Hover(form, new Point(800, 250));
            Check(form.Cursor == Cursors.SizeAll && Selected(form, "Select"),
                "Replacement selection must also default to movement");
            Drag(form, new Point(800, 250), new Point(820, 270));
            Check(Selection(form).Location == new Point(720, 120), "Replacement region must move immediately");
            Check(((Control)Field(form, "toolbar")).Cursor == Cursors.Default,
                "Toolbar must not inherit move cursor");
        }
        Console.WriteLine("PASS: default movement, toolbar selection, annotation switching and replacement selection.");
    }
    static void Resizing()
    {
        using (var form = Create())
        {
            foreach (var tool in new[] { "Rectangle", "Pen" })
            {
                Choose(form, tool);
                var original = Selection(form);
                var edge = new Point(original.Right, original.Top + original.Height / 2);
                Hover(form, edge);
                Check(form.Cursor == Cursors.SizeWE, tool + ": exact edge must show resize cursor");
                Drag(form, edge, new Point(edge.X + 20, edge.Y));
                Check(Selection(form) == new Rectangle(original.X, original.Y, original.Width + 20, original.Height),
                    tool + ": edge drag must resize while annotation tool is selected");
                Check(Selected(form, tool), "Resize must preserve toolbar selection");
                Check(((IList)Field(form, "annotations")).Count == 0, "Edge resize must not draw");
                Check(((Control)Field(form, "toolbar")).Cursor == Cursors.Default &&
                    ((Control)Field(form, "optionsToolbar")).Cursor == Cursors.Default,
                    "Both toolbars must reset the resize cursor");
                Check(!form.Capture && !(bool)Field(form, "selecting"), "Resize must release capture");
            }
        }
        Console.WriteLine("PASS: toolbar-selected annotation tools retain edge resizing and normal toolbar cursors.");
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            type = Assembly.LoadFrom(args[0]).GetType("ZedSnap.ScreenToolForm", true);
            var mode = args.Length > 1 ? args[1] : "all";
            if (mode != "all" && mode != "move" && mode != "resize") throw new ArgumentException("Unknown test mode");
            if (mode != "resize") Movement();
            if (mode != "move") Resizing();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.GetBaseException().Message);
            return 1;
        }
    }
}
