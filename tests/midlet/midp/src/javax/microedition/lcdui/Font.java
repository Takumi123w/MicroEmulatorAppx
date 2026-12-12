package javax.microedition.lcdui;
// Compile-time stub. The port's real Font implementation lives in C#.
public class Font {
    public static final int STYLE_PLAIN = 0, STYLE_BOLD = 1, STYLE_ITALIC = 2, STYLE_UNDERLINED = 4;
    public static final int SIZE_SMALL = 8, SIZE_MEDIUM = 0, SIZE_LARGE = 16;
    public static final int FACE_SYSTEM = 0, FACE_MONOSPACE = 32, FACE_PROPORTIONAL = 64;
    public static final int FONT_STATIC_TEXT = 0, FONT_INPUT_TEXT = 1;
    public static final native Font getFont(int specifier);
    public static final native Font getFont(int face, int style, int size);
    public static final native Font getDefaultFont();
    public native int getHeight();
    public native int getBaselinePosition();
    public native int charWidth(char ch);
    public native int charsWidth(char[] ch, int offset, int length);
    public native int stringWidth(String str);
    public native int substringWidth(String str, int offset, int len);
    public native int getFace();
    public native int getStyle();
    public native int getSize();
    public native boolean isPlain();
    public native boolean isBold();
    public native boolean isItalic();
    public native boolean isUnderlined();
}
