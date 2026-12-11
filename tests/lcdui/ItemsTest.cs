using System;
using MicroEmu.Lcdui;
using MicroEmu.Lcdui.Game;

class IT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static bool Throws<E>(Action a) where E : Exception
    {
        try { a(); return false; } catch (E) { return true; } catch (Exception) { return false; }
    }

    static void Main()
    {
        // Gauge keeps its value and maximum
        var gauge = new Gauge("g", true, 5, 2);
        gauge.SetValue(3);
        C(gauge.GetValue() == 3 && gauge.GetMaxValue() == 5, "gauge value and max");
        C(gauge.IsInteractive(), "interactive gauge reports interactive");
        C(new Gauge("i", false, Gauge.INDEFINITE, 0).GetMaxValue() == Gauge.INDEFINITE, "indefinite gauge max");

        // ChoiceGroup: exclusive keeps one selection, multiple keeps several
        var group = new ChoiceGroup("cg", ChoiceType.EXCLUSIVE);
        group.Append("a", null);
        group.Append("b", null);
        group.Append("c", null);
        group.SetSelectedIndex(0, true);
        group.SetSelectedIndex(2, true);
        C(group.Size() == 3 && !group.IsSelected(0) && group.IsSelected(2), "exclusive choice group keeps one");
        var multi = new ChoiceGroup("cm", ChoiceType.MULTIPLE, new[] { "x", "y" }, null);
        multi.SetSelectedIndex(0, true);
        multi.SetSelectedIndex(1, true);
        C(multi.IsSelected(0) && multi.IsSelected(1), "multiple choice group keeps both");

        // TextField: string, insert, size limit
        var tf = new TextField("t", "abc", 5, TextField.ANY);
        C(tf.GetString() == "abc" && tf.GetMaxSize() == 5, "text field initial value and max size");
        tf.Insert("de", 3);
        C(tf.GetString() == "abcde", "text field insert");
        C(Throws<ArgumentException>(() => tf.Insert("zz", 0)) && tf.GetString() == "abcde", "text field rejects insert past max size");

        // Spacer: label is not allowed
        var sp = new Spacer(10, 4);
        C(Throws<InvalidOperationException>(() => sp.SetLabel("no")), "spacer rejects label");

        // DateField: mode validation
        var df = new DateField("d", DateField.DATE_TIME);
        C(df.GetInputMode() == DateField.DATE_TIME, "date field mode");
        df.SetInputMode(DateField.DATE);
        C(df.GetInputMode() == DateField.DATE, "date field set mode");
        C(Throws<ArgumentException>(() => df.SetInputMode(99)), "date field rejects bad mode");

        // Form: holds mixed item types
        var form = new Form("f");
        form.Append(new StringItem("s", "plain"));
        var g2 = new Gauge("g2", true, 10, 0);
        form.Append(g2);
        form.Append(new Spacer(1, 1));
        C(form.Size() == 3, "form with mixed items");

        // Layers: LayerManager counts layers and removes them
        var lm = new LayerManager();
        lm.Append(new TiledLayer(2, 2, Image.CreateImage(16, 16), 4, 4));
        C(lm.GetSize() == 1, "layer manager append");

        if (fails == 0) Console.WriteLine("ITEMS TESTS PASS");
        else { Console.WriteLine(fails + " FAILED"); Environment.Exit(1); }
    }
}
