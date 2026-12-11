package org.microemu.android.device.ui;

import android.content.Context;

import com.test.j2me.IdeTheme;
import com.test.j2me.ThemeManager;
import com.test.j2me.ThemeManagerKt;

/**
 * Colours for the emulator's own chrome (device frame, log panel, softkeys, form and list widgets).
 * They are copied from the IDE theme when the emulator starts, so the emulator follows the theme the
 * user picked in the IDE. The defaults are the old fixed dark colours, used if the theme cannot be read.
 */
public final class EmulatorTheme {

        /** Outline that stays visible on [fill]: light on dark fills, dark on light fills. */
    public static int outlineFor(int fill) {
        double r = ((fill >> 16) & 0xFF) / 255.0;
        double g = ((fill >> 8) & 0xFF) / 255.0;
        double b = (fill & 0xFF) / 255.0;
        double luma = 0.299 * r + 0.587 * g + 0.114 * b;
        return luma < 0.55 ? 0xB3FFFFFF : 0x8C000000;
    }

public static int frame = 0xFF0B0B0B;
    public static int keypad = 0xFF1E1E1E;
    public static int keyFace = 0xFF3A3A3A;
    public static int keyHeld = 0xFF5A5A5A;
    public static int keyText = 0xFFEEEEEE;
    public static int panel = 0xFF2A2A2A;
    public static int logBody = 0xFF1E2224;
    public static int divider = 0xFF3A3A3A;
    public static int title = 0xFFF7EBC6;
    public static int accent = 0xFFF5A623;
    public static int danger = 0xFFF0655E;
    public static int muted = 0xFF9A9A9A;
    public static int disabled = 0xFF777777;
    public static int ok = 0xFF7BC96F;
    public static int logText = 0xFFC8C43E;
    public static int formBg = 0xFFFFFFFF;
    public static int formText = 0xFF000000;
    public static int hint = 0xFF777777;

    private EmulatorTheme() {
    }

    /** Reads the current IDE theme. Call before the emulator screen is built. */
    public static void load(Context context) {
        try {
            IdeTheme t = ThemeManager.INSTANCE.current(context);
            frame = t.getBackground();
            keypad = t.getPanel();
            keyFace = t.getSurface();
            keyHeld = t.getActiveRow();
            keyText = t.getText();
            panel = t.getPanel();
            logBody = t.getLogsBg();
            divider = t.getDivider();
            title = t.getText();
            accent = t.getAccent();
            danger = ThemeManagerKt.getLogErrorColor(t);
            muted = t.getTextSecondary();
            disabled = t.getTextSecondary();
            ok = t.getLogsText();
            logText = t.getLogsText();
            formBg = t.getEditorBg();
            formText = t.getText();
            hint = t.getTextSecondary();
        } catch (Throwable ignored) {
            // keep the defaults
        }
    }
}
