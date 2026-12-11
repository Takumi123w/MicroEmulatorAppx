// Port of javax.microedition.lcdui.Command (label, type, priority). UI is handled by the host.
namespace MicroEmu.Lcdui
{
    public class Command
    {
        public const int SCREEN = 1;
        public const int BACK = 2;
        public const int CANCEL = 3;
        public const int OK = 4;
        public const int HELP = 5;
        public const int STOP = 6;
        public const int EXIT = 7;
        public const int ITEM = 8;

        public string Label { get; private set; }
        public string LongLabel { get; private set; }
        public int CommandType { get; private set; }
        public int Priority { get; private set; }

        public Command(string label, int commandType, int priority)
            : this(label, label, commandType, priority)
        {
        }

        public Command(string shortLabel, string longLabel, int commandType, int priority)
        {
            Label = shortLabel;
            LongLabel = longLabel;
            CommandType = commandType;
            Priority = priority;
        }
    }

    public interface ICommandListener
    {
        void CommandAction(Command command, Displayable displayable);
    }
}
