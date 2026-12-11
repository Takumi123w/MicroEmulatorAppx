// Port of javax.microedition.lcdui.Screen: the base of Form, List, TextBox and Alert. Screens
// show a title bar; Canvas does not.
namespace MicroEmu.Lcdui
{
    public abstract class Screen : Displayable
    {
        protected Screen(string title) : base(title) { }

        protected override bool ShowsTitle { get { return true; } }
    }
}
