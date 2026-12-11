// Port of javax.microedition.lcdui.AlertType. The sound for each type is played through a host
// hook (PlaySoundHook); without one, playSound reports that no sound was played.
using System;

namespace MicroEmu.Lcdui
{
    public sealed class AlertType
    {
        public static readonly AlertType INFO = new AlertType("INFO");
        public static readonly AlertType WARNING = new AlertType("WARNING");
        public static readonly AlertType ERROR = new AlertType("ERROR");
        public static readonly AlertType ALARM = new AlertType("ALARM");
        public static readonly AlertType CONFIRMATION = new AlertType("CONFIRMATION");

        // Set by the host to play the alert's sound. Returns true when a sound was started.
        public static Func<AlertType, Display, bool> PlaySoundHook;

        private readonly string _name;

        private AlertType(string name)
        {
            _name = name;
        }

        public bool PlaySound(Display display)
        {
            if (display == null) throw new ArgumentNullException("display");
            var hook = PlaySoundHook;
            return hook != null && hook(this, display);
        }

        public override string ToString() { return _name; }
    }
}
