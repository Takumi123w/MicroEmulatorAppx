// Port of javax.microedition.lcdui.Choice. C# 7.3 (the project's language version) has no
// constants in interfaces, so the interface lists the methods and ChoiceType holds the constants.
using System;

namespace MicroEmu.Lcdui
{
    public static class ChoiceType
    {
        public const int EXCLUSIVE = 1;
        public const int MULTIPLE = 2;
        public const int IMPLICIT = 3;
        public const int POPUP = 4;
    }

    public static class FitPolicy
    {
        public const int TEXT_WRAP_DEFAULT = 0;
        public const int TEXT_WRAP_ON = 1;
        public const int TEXT_WRAP_OFF = 2;
    }

    public interface IChoice
    {
        int Append(string stringPart, Image imagePart);
        void Delete(int elementNum);
        void DeleteAll();
        Font GetFont(int elementNum);
        Image GetImage(int elementNum);
        int GetSelectedFlags(bool[] selectedArray_return);
        int GetSelectedIndex();
        string GetString(int elementNum);
        void Insert(int elementNum, string stringPart, Image imagePart);
        bool IsSelected(int elementNum);
        void Set(int elementNum, string stringPart, Image imagePart);
        void SetFont(int elementNum, Font font);
        void SetSelectedFlags(bool[] selectedArray);
        void SetSelectedIndex(int elementNum, bool selected);
        int Size();
    }
}
