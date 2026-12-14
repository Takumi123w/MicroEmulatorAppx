package org.microemu.android.device.ui;

import java.util.ArrayList;
import java.util.List;
import java.util.Vector;

import org.microemu.DisplayAccess;
import org.microemu.MIDletAccess;
import org.microemu.MIDletBridge;
import org.microemu.android.MicroEmulatorActivity;

import com.test.j2me.R;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Rect;
import android.graphics.PorterDuff;
import android.graphics.RectF;
import android.graphics.drawable.Drawable;
import android.view.KeyEvent;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.widget.AdapterView;
import android.widget.ListView;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.widget.Toast;
import android.graphics.drawable.GradientDrawable;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.view.GestureDetector;
import android.view.Gravity;
import com.test.j2me.CompactLogView;

/**
 * Emulates a real J2ME phone. The whole displayable (game canvas, list, form) is laid out and
 * drawn at the real 240x320 pixel size into one fixed screen picture, which is then scaled to fit
 * the phone body. The keypad sits below it. Touches are mapped back into the 240x320 screen.
 * Canvas games get MIDP key codes directly; lists and forms get arrow/OK key events and the
 * softkeys trigger the screen's commands.
 */
public class DeviceFrame extends ViewGroup {

    /** Emulated screen size in pixels, chosen before the MIDlet launches (default 240x320). */
    private int screenPxW;
    private int screenPxH;
    /** The most recently created frame, so a player can resize the screen when the phone rotates. */
    public static DeviceFrame latest;
    private static final float KEYPAD_FRACTION = 0.26f;
    /** Landscape: share of the width for the phone screen; the log and keypad share the right-hand column. */
    private static final float LAND_SCREEN_FRACTION = 0.40f;
    /** Landscape: share of the height the keypad takes at the bottom of the right-hand column. */
    private static final float LAND_KEYPAD_FRACTION = 0.40f;
    /** Side-key landscape: how far the key grid drops below centre, in key cells. */
    private static final float LAND_KEY_DROP = 0.5f;
    private static final float BEZEL_FRACTION = 0f;

    /** Player APKs hide the debug log, and touch-only players also hide the keypad. Set by MidletActivity. */
    public static boolean hideLog = false;
    public static boolean hideKeypad = false;
    /** Landscape with nothing beside the screen: centre the phone screen instead of putting it on the left. */
    public static boolean centerLandscape = false;
    /** Width share of each side panel when the keypad sits either side of a centred screen. */
    private static final float SIDE_PANEL_FRACTION = 0.20f;
    /** Centred landscape with keys: number keys on the left, D-pad on the right. */
    private boolean sideKeys;
    private float sidePanel, sideUnit;
    private int frameW;
    /** Size and edge margin of the red close button the activity floats over the top right corner. */
    public static final float CLOSE_BTN_SIZE_DP = 36f;
    public static final float CLOSE_BTN_MARGIN_DP = 8f;
    private static final float KEY_MARGIN_FRACTION = 0.06f;
    private static final int REDRAW_MS = 33;


    // MIDP key codes in the reference layout: 4 rows x 7 columns, column 3 is the gap; 0 = empty cell
    private static final int DIAG_UL = 1001, DIAG_UR = 1002, DIAG_DL = 1003, DIAG_DR = 1004;
    private static final int[][] PAD_CODES = {
        {49, 50, 51, 0, -6, 0, -7},
        {52, 53, 54, 0, DIAG_UL, -1, DIAG_UR},
        {55, 56, 57, 0, -3, -5, -4},
        {42, 48, 35, 0, DIAG_DL, -2, DIAG_DR}
    };

    private static final String[][] PAD_LABELS = {
        {"1", "2", "3", "", "L", "", "R"},
        {"4", "5", "6", "", "", "F", ""},
        {"7", "8", "9", "", "", "", ""},
        {"*", "0", "#", "", "", "", ""}
    };

    /**
     * Arrow keys are drawn as XML vector drawables instead of arrow glyphs: many phone fonts lack the
     * Unicode arrow characters and would show empty boxes. 0 = draw PAD_LABELS text instead.
     */
    private static final int[][] PAD_ICONS = {
        {0, 0, 0, 0, 0, 0, 0},
        {0, 0, 0, 0, R.drawable.ic_arrow_up_left, R.drawable.ic_arrow_up, R.drawable.ic_arrow_up_right},
        {0, 0, 0, 0, R.drawable.ic_arrow_left, R.drawable.ic_pad_center, R.drawable.ic_arrow_right},
        {0, 0, 0, 0, R.drawable.ic_arrow_down_left, R.drawable.ic_arrow_down, R.drawable.ic_arrow_down_right}
    };

    /** Column widths in key units; the gap column is narrower. */
    private static final float[] COL_W = {1f, 1f, 1f, 0.5f, 1f, 1f, 1f};

    /** MIDP has no diagonal keys: a diagonal cell presses its two arrow keys together. */
    private static int[] diagParts(int code) {
        switch (code) {
        case DIAG_UL: return new int[] { -1, -3 };
        case DIAG_UR: return new int[] { -1, -4 };
        case DIAG_DL: return new int[] { -2, -3 };
        case DIAG_DR: return new int[] { -2, -4 };
        default: return null;
        }
    }

    private final MicroEmulatorActivity activity;
    private final View content;
    private final AndroidDisplayableUI ui;
    private Bitmap screenBitmap;
    private Canvas screenCanvas;
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint bitmapPaint = new Paint();
    /** Outline for buttons: light line that stays visible on the dark emulator theme. */
    private final Paint outlinePaint = new Paint(Paint.ANTI_ALIAS_FLAG);
    {
        outlinePaint.setStyle(Paint.Style.STROKE);
        outlinePaint.setColor(0xB3FFFFFF);
    }
    private final Paint textPaint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final RectF rect = new RectF();

    /**
     * Canvases draw in real 240x320 pixels (unit 1). Native lists and forms are laid out in dp,
     * so a 240x320 dp screen gets density-correct text, rows and wrapping, then it is scaled down (unit = density).
     */
    private final float unit;

    // layout, in device pixels
    private float scale = 1f;
    private float bezel = 0f;
    private float bodyLeft, bodyTop, bodyW, bodyH;
    private float screenLeft, screenTop, screenW, screenH;
    /** Keypad region (portrait: below the log; landscape: middle column). */
    private float kpLeft, kpTop, kpRight, kpBottom;
    /** Log panel columns; rows are logTop..logBottom. Portrait spans the full width. */
    private float logLeft, logRight;
    /** Key cell size in device pixels, and the y where the key grid starts (centred in its region). */
    private float cellPx, gridTop;
    private boolean landscape;
    private float logTop, logBottom;
    /** Editor-style log panel: a handle row, an All/Warn/Error row, then the log text (CompactLogView). */
    private static final float HANDLE_DP = 28f;
    private static final float FILTER_DP = 28f;
    /** The filter row shows only once the log is tall enough, as in the editor. */
    private static final float FILTER_MIN_DP = 48f;
    private static final float OPEN_MIN_DP = 20f;
    private static final float OPEN_DP = 72f;
    private static final float CLOSE_DP = 30f;
    private static final float MAX_LOG_SHARE = 0.8f;
    private final CompactLogView logView;
    private final TextView logHandleView;
    /** Handle label, Copy and Share in one row. */
    private final LinearLayout logHeader;
    /** Drag and tap behaviour of the handle; the grip thumb shares it. */
    private final View.OnTouchListener handleTouch;
    private final LinearLayout logFilter;
    private final TextView[] filterButtons = new TextView[3];
    private final GestureDetector handleGestures;
    /** Height in pixels of the log text; 0 when the log is closed. */
    private float logBodyH;
    private float handleDownRawY, handleStartH;
    private View logTouchTarget;
    private int logVersion = -1;
    private long logSyncedAt;
    /** Debug options: KEYS logs key presses to the run log. */
    public static boolean showMemory = true;
    public static boolean logKeys = false;

    /** Writes a key event to the log when key logging is on. */
    public static void logKey(String action, int code) {
        if (logKeys) {
            RunLog.append("[key] " + action + " " + code + "\n");
        }
    }
    private float logDp;
    private float keyLeft, keyRight;
    private int pressedCode = 0;
    /** Keys currently held on the physical keyboard; each is highlighted on the emulated keypad. */
    private final java.util.Set<Integer> keyboardKeys = new java.util.HashSet<Integer>();
    /** Index of the form item the cursor is on (forms only). */
    private int formCursor = 0;
    /** Row the cursor is on in a list (lists only). */
    private int listCursor = 0;

    public DeviceFrame(MicroEmulatorActivity activity, View content, AndroidDisplayableUI ui) {
        super(activity);
        this.activity = activity;
        this.content = content;
        FpsMeter.setOnChange(new Runnable() {
            public void run() {
                invalidate();
            }
        });
        this.ui = ui;
        logView = new CompactLogView(activity);
        logView.applyTheme(EmulatorTheme.logText, EmulatorTheme.logBody, EmulatorTheme.danger, 0xFFFFC107);
        logHandleView = new TextView(activity);
        logHandleView.setBackgroundColor(EmulatorTheme.panel);
        logHandleView.setTextColor(EmulatorTheme.title);
        logHandleView.setTextSize(14);
        logHandleView.setGravity(Gravity.CENTER_VERTICAL);
        logHandleView.setPadding(16, 0, 16, 0);
        handleGestures = new GestureDetector(activity, new GestureDetector.SimpleOnGestureListener() {
            @Override
            public boolean onDown(MotionEvent e) {
                return true;
            }

            @Override
            public boolean onSingleTapUp(MotionEvent e) {
                toggleLog();
                return true;
            }
        });
        handleTouch = new View.OnTouchListener() {
            @Override
            public boolean onTouch(View v, MotionEvent ev) {
                handleGestures.onTouchEvent(ev);
                switch (ev.getActionMasked()) {
                case MotionEvent.ACTION_DOWN:
                    handleDownRawY = ev.getRawY();
                    handleStartH = logBodyH;
                    break;
                case MotionEvent.ACTION_MOVE: {
                    float maxH = getHeight() * MAX_LOG_SHARE;
                    float newH = Math.max(0f, Math.min(maxH, handleStartH - (ev.getRawY() - handleDownRawY)));
                    if (newH > OPEN_MIN_DP * logDp || logBodyH > 0) {
                        if (logBodyH <= 0) {
                            logView.scrollToEnd();
                        }
                        logBodyH = newH;
                    }
                    logChanged();
                    break;
                }
                case MotionEvent.ACTION_UP:
                case MotionEvent.ACTION_CANCEL:
                    if (logBodyH < CLOSE_DP * logDp) {
                        logBodyH = 0;
                    }
                    logChanged();
                    break;
                default:
                    break;
                }
                return true;
            }
        };
        logHandleView.setOnTouchListener(handleTouch);
        updateHandleLabel();
        logFilter = new LinearLayout(activity);
        logFilter.setOrientation(LinearLayout.HORIZONTAL);
        logFilter.setBackgroundColor(EmulatorTheme.panel);
        String[] names = { "All", "Warn", "Error" };
        for (int i = 0; i < names.length; i++) {
            final int mode = i;
            TextView b = new TextView(activity);
            b.setText(names[i]);
            b.setTextSize(12);
            b.setTextColor(EmulatorTheme.title);
            b.setGravity(Gravity.CENTER);
            b.setOnClickListener(new View.OnClickListener() {
                @Override
                public void onClick(View v) {
                    logView.setFilter(mode);
                    updateFilterAlpha();
                }
            });
            filterButtons[i] = b;
            logFilter.addView(b, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MATCH_PARENT, 1f));
        }
        updateFilterAlpha();
        logHeader = new LinearLayout(activity);
        logHeader.setOrientation(LinearLayout.HORIZONTAL);
        logHeader.setBackgroundColor(EmulatorTheme.panel);
        logHeader.addView(logHandleView, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MATCH_PARENT, 1f));
        // grip thumb centred between the label and the Copy button; dragging it works like the handle
        float density = getResources().getDisplayMetrics().density;
        GradientDrawable thumbShape = new GradientDrawable();
        thumbShape.setShape(GradientDrawable.RECTANGLE);
        thumbShape.setCornerRadius(2 * density);
        thumbShape.setStroke(Math.max(1, Math.round(1.5f * density)), EmulatorTheme.muted);
        View thumb = new View(activity);
        thumb.setBackground(thumbShape);
        thumb.setLayoutParams(new LinearLayout.LayoutParams(Math.round(40 * density), Math.round(4 * density)));
        LinearLayout thumbHolder = new LinearLayout(activity);
        thumbHolder.setGravity(Gravity.CENTER);
        thumbHolder.addView(thumb);
        thumbHolder.setOnTouchListener(handleTouch);
        logHeader.addView(thumbHolder, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MATCH_PARENT, 1f));
        logHeader.addView(headerButton("Copy", new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                copyLog();
            }
        }));
        logHeader.addView(headerButton("Share", new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                shareLog();
            }
        }));
        logHeader.addView(headerButton("Full", new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                showFullLog();
            }
        }));
        addView(logHeader, new ViewGroup.LayoutParams(0, 0));
        addView(logFilter, new ViewGroup.LayoutParams(0, 0));
        addView(logView, new ViewGroup.LayoutParams(0, 0));
        this.unit = (ui instanceof AndroidCanvasUI) ? 1f : activity.getResources().getDisplayMetrics().density;
        this.screenPxW = MicroEmulatorActivity.config.ORIG_DISPLAY_WIDTH;
        this.screenPxH = MicroEmulatorActivity.config.ORIG_DISPLAY_HEIGHT;
        this.screenBitmap = Bitmap.createBitmap(screenPxW, screenPxH, Bitmap.Config.ARGB_8888);
        this.screenCanvas = new Canvas(screenBitmap);
        latest = this;
        // nearest-neighbour scaling keeps the screen pixels crisp, like a real phone screen
        bitmapPaint.setFilterBitmap(false);
        setBackgroundColor(EmulatorTheme.frame);
        if (content.getParent() instanceof ViewGroup) {
            ((ViewGroup) content.getParent()).removeView(content);
        }
        addView(content, new ViewGroup.LayoutParams(screenPxW, screenPxH));
    }

    /** Changes the emulated screen size in place, for example when a match-screen player is rotated. */
    public void resizeScreen(int w, int h) {
        screenPxW = w;
        screenPxH = h;
        screenBitmap = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888);
        screenCanvas = new Canvas(screenBitmap);
        content.setLayoutParams(new ViewGroup.LayoutParams(w, h));
        requestLayout();
        invalidate();
    }

    @Override
    protected void onMeasure(int widthSpec, int heightSpec) {
        int w = MeasureSpec.getSize(widthSpec);
        int h = MeasureSpec.getSize(heightSpec);
        setMeasuredDimension(w, h);
        logDp = getResources().getDisplayMetrics().density;
        landscape = w > h;
        bezel = w * BEZEL_FRACTION;

        float screenRegionW;
        float screenRegionH;
        float regionX = 0f;
        frameW = w;
        // landscape with keys: number keys on the left, the screen centred, the D-pad on the right
        sideKeys = landscape && !hideKeypad;
        if (sideKeys) {
            // centred screen; the D-pad is in the left panel and the number keys in the right panel
            sidePanel = w * SIDE_PANEL_FRACTION;
            sideUnit = sidePanel / 3.2f;
            regionX = sidePanel;
            screenRegionW = w - 2 * sidePanel;
            kpLeft = 0;
            kpRight = w;
            kpTop = 0;
            kpBottom = h;
        } else if (landscape) {
            // landscape: phone screen on the left, keypad in the right-hand column
            boolean alone = centerLandscape && hideKeypad;
            screenRegionW = alone ? w : w * LAND_SCREEN_FRACTION;
            kpLeft = screenRegionW;
            kpRight = w;
            kpBottom = h;
            kpTop = h - h * (hideKeypad ? 0f : LAND_KEYPAD_FRACTION);
        } else {
            // portrait, top to bottom: phone, keypad
            screenRegionW = w;
            kpLeft = 0;
            kpRight = w;
            kpTop = h - h * (hideKeypad ? 0f : KEYPAD_FRACTION);
            kpBottom = h;
        }
        // the log panel sits in the phone's column: above the keypad in portrait, at the bottom in landscape
        logLeft = regionX;
        logRight = regionX + screenRegionW;
        logBottom = landscape ? h : kpTop;
        logTop = logBottom - logPanelH();
        screenRegionH = logTop;
        float widthDp = w / logDp;

        // the 240x320 screen fits its region with the bezel around it, proportions kept exactly
        float availW = screenRegionW - 4 * bezel;
        float availH = screenRegionH - 4 * bezel;
        scale = Math.max(0.01f, Math.min(availW / screenPxW, availH / screenPxH));
        screenW = screenPxW * scale;
        screenH = screenPxH * scale;
        bodyW = screenW + 2 * bezel;
        bodyH = screenH + 2 * bezel;
        bodyLeft = regionX + (screenRegionW - bodyW) / 2f;
        bodyTop = (screenRegionH - bodyH) / 2f;
        screenLeft = bodyLeft + bezel;
        screenTop = bodyTop + bezel;

        float kpW = kpRight - kpLeft;
        keyLeft = kpLeft + kpW * KEY_MARGIN_FRACTION;
        keyRight = kpRight - kpW * KEY_MARGIN_FRACTION;

        // key cells fill the keypad height; in landscape they stay no taller than they are wide, centred vertically
        float kpH = kpBottom - kpTop;
        float rowH = kpH / PAD_CODES.length;
        cellPx = landscape ? Math.min(rowH, unitW()) : rowH;
        float freeH = kpH - cellPx * PAD_CODES.length;
        gridTop = kpTop + freeH / 2f;
        if (sideKeys) {
            // side keys sit a little below centre, but never past the bottom of the keypad
            gridTop += Math.min(cellPx * LAND_KEY_DROP, freeH / 2f);
        }

        content.measure(MeasureSpec.makeMeasureSpec(layoutW(), MeasureSpec.EXACTLY),
                MeasureSpec.makeMeasureSpec(layoutH(), MeasureSpec.EXACTLY));
    }

    @Override
    protected void onLayout(boolean changed, int l, int t, int r, int b) {
        content.layout(0, 0, layoutW(), layoutH());
        if (!logPanelOn()) {
            return;
        }
        int left = Math.round(logLeft);
        int right = Math.round(logRight);
        int y = Math.round(logTop);
        int handleBottom = y + Math.round(HANDLE_DP * logDp);
        layoutLogChild(logHeader, left, y, right, handleBottom);
        y = handleBottom;
        if (logFilterOn()) {
            int filterBottom = y + Math.round(FILTER_DP * logDp);
            layoutLogChild(logFilter, left, y, right, filterBottom);
            y = filterBottom;
        }
        layoutLogChild(logView, left, y, right, y + Math.round(logBodyH));
    }

    private int layoutW() { return Math.round(screenPxW * unit); }

    private int layoutH() { return Math.round(screenPxH * unit); }

    private boolean paintFailed;


    @Override
    protected void dispatchDraw(Canvas canvas) {
        // render the whole screen as a 240x320 picture, then scale that picture onto the phone
        screenBitmap.eraseColor(0xFF000000);
        screenCanvas.save();
        try {
            screenCanvas.scale(1f / unit, 1f / unit);
            content.draw(screenCanvas);
            drawFormCursor(screenCanvas);
            drawSoftkeyBar(screenCanvas);
        } catch (RuntimeException e) {
            // a failing game paint must not kill the whole app on every frame: report once, keep the frame alive
            if (!paintFailed) { paintFailed = true; e.printStackTrace(); }
        } finally {
            screenCanvas.restore();
        }
        canvas.save();
        canvas.translate(screenLeft, screenTop);
        canvas.scale(scale, scale);
        canvas.drawBitmap(screenBitmap, 0, 0, bitmapPaint);
        canvas.restore();

        drawKeypad(canvas);
        if (logPanelOn()) {
            syncLog();
            drawChild(canvas, logHeader, getDrawingTime());
            if (logFilterOn()) {
                drawChild(canvas, logFilter, getDrawingTime());
            }
            drawChild(canvas, logView, getDrawingTime());
        }

        // keep the screen fresh, like a real display refresh
        postInvalidateDelayed(REDRAW_MS);
    }

    /** Width of one key unit; the keypad spans the whole grid (6 keys + half a gap). */
    private float unitW() {
        if (sideKeys) {
            return sideUnit;
        }
        return (keyRight - keyLeft) / 6.5f;
    }

    private float colLeft(int col) {
        if (sideKeys) {
            float margin = sideUnit * 0.1f;
            // number keys (columns 0-2) in the left panel, D-pad (columns 4-6) in the right panel
            return col >= 4 ? frameW - sidePanel + margin + (col - 4) * sideUnit : margin + col * sideUnit;
        }
        float x = keyLeft;
        for (int i = 0; i < col; i++) {
            x += COL_W[i] * unitW();
        }
        return x;
    }

    private float cellH() {
        return cellPx;
    }

    private void drawKeypad(Canvas c) {
        if (kpBottom <= kpTop) {
            return;
        }
        paint.setStyle(Paint.Style.FILL);
        paint.setColor(EmulatorTheme.keypad);
        if (sideKeys) {
            c.drawRect(0, kpTop, sidePanel, kpBottom, paint);
            c.drawRect(frameW - sidePanel, kpTop, frameW, kpBottom, paint);
        } else {
            c.drawRect(kpLeft, kpTop, kpRight, kpBottom, paint);
        }

        float ch = cellH();
        float unit = unitW();
        float key = Math.min(unit, ch);
        textPaint.setColor(EmulatorTheme.keyText);
        textPaint.setTextAlign(Paint.Align.CENTER);
        textPaint.setTextSize(key * 0.34f);
        for (int r = 0; r < PAD_CODES.length; r++) {
            for (int col = 0; col < PAD_CODES[0].length; col++) {
                String label = PAD_LABELS[r][col];
                int icon = PAD_ICONS[r][col];
                if (COL_W[col] < 1f || (label.length() == 0 && icon == 0)) {
                    continue;
                }
                float left = colLeft(col);
                float inset = key * 0.08f;
                rect.set(left + inset, gridTop + r * ch + inset,
                        left + COL_W[col] * unit - inset, gridTop + (r + 1) * ch - inset);
                boolean held = PAD_CODES[r][col] == pressedCode || keyboardKeys.contains(PAD_CODES[r][col]);
                paint.setColor(held ? EmulatorTheme.keyHeld : EmulatorTheme.keyFace);
                c.drawRoundRect(rect, key * 0.25f, key * 0.25f, paint);
                outlinePaint.setColor(EmulatorTheme.outlineFor(held ? EmulatorTheme.keyHeld : EmulatorTheme.keyFace));
                outlinePaint.setStrokeWidth(Math.max(1f, key * 0.03f));
                c.drawRoundRect(rect, key * 0.25f, key * 0.25f, outlinePaint);
                if (icon != 0) {
                    drawArrowIcon(c, icon, rect.centerX(), rect.centerY(), key * 0.22f);
                } else {
                    float baseline = rect.centerY() - (textPaint.descent() + textPaint.ascent()) / 2f;
                    c.drawText(label, rect.centerX(), baseline, textPaint);
                }
            }
        }
    }

    /** Draws one arrow key icon (vector drawable) centred on (cx, cy), half-size half. */
    private void drawArrowIcon(Canvas c, int resId, float cx, float cy, float half) {
        Drawable d = activity.getDrawable(resId);
        if (d == null) {
            return;
        }
        d.setBounds(Math.round(cx - half), Math.round(cy - half), Math.round(cx + half), Math.round(cy + half));
        d.setColorFilter(EmulatorTheme.keyText, PorterDuff.Mode.SRC_IN);
        d.draw(c);
        d.clearColorFilter();
    }

    /** The log panel is shown in every mode except player APKs, which have no log. */
    private boolean logPanelOn() {
        return !hideLog;
    }

    /** The All/Warn/Error row shows only when the log is tall enough, as in the editor. */
    private boolean logFilterOn() {
        return logPanelOn() && logBodyH >= FILTER_MIN_DP * logDp;
    }

    /** Height of the whole log panel: the handle, the filter row when shown, then the log text. */
    private float logPanelH() {
        if (!logPanelOn()) {
            return 0f;
        }
        return HANDLE_DP * logDp + (logFilterOn() ? FILTER_DP * logDp : 0f) + logBodyH;
    }

    private void toggleLog() {
        logBodyH = logBodyH > 0 ? 0 : OPEN_DP * logDp;
        if (logBodyH > 0) {
            logView.scrollToEnd();
        }
        logChanged();
    }

    /** A header button: Copy or Share the whole run log, drawn with a rounded outline. */
    private TextView headerButton(String label, View.OnClickListener listener) {
        float density = activity.getResources().getDisplayMetrics().density;
        TextView b = new TextView(activity);
        b.setText(label);
        b.setTextSize(12);
        b.setTextColor(EmulatorTheme.accent);
        b.setGravity(Gravity.CENTER);
        b.setPadding(Math.round(12 * density), 0, Math.round(12 * density), 0);
        GradientDrawable outline = new GradientDrawable();
        outline.setShape(GradientDrawable.RECTANGLE);
        outline.setCornerRadius(12 * density);
        outline.setStroke(Math.max(1, Math.round(1.5f * density)), EmulatorTheme.outlineFor(EmulatorTheme.panel));
        b.setBackground(outline);
        b.setOnClickListener(listener);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT, Math.round(24 * density));
        lp.gravity = Gravity.CENTER_VERTICAL;
        lp.setMargins(0, 0, Math.round(6 * density), 0);
        b.setLayoutParams(lp);
        return b;
    }

    private void copyLog() {
        String text = RunLog.text();
        if (text.isEmpty()) {
            Toast.makeText(activity, "No logs to copy", Toast.LENGTH_SHORT).show();
            return;
        }
        ClipboardManager cm = (ClipboardManager) activity.getSystemService(Context.CLIPBOARD_SERVICE);
        cm.setPrimaryClip(ClipData.newPlainText("Build Logs", text));
        Toast.makeText(activity, "Logs copied to clipboard", Toast.LENGTH_SHORT).show();
    }

    /** Full-screen build log, the same view as the editor's Build Logs full view. */
    private void showFullLog() {
        com.test.j2me.FullLogsView.show(activity, RunLog.text(), new Runnable() {
            public void run() {
                RunLog.clear();
            }
        });
    }

    private void shareLog() {
        String text = RunLog.text();
        if (text.isEmpty()) {
            Toast.makeText(activity, "No logs to share", Toast.LENGTH_SHORT).show();
            return;
        }
        Intent share = new Intent(Intent.ACTION_SEND);
        share.setType("text/plain");
        share.putExtra(Intent.EXTRA_SUBJECT, "Build Logs");
        share.putExtra(Intent.EXTRA_TEXT, text);
        activity.startActivity(Intent.createChooser(share, "Share Logs"));
    }

    /** After the log's size changes: refresh the handle and filter row, then re-lay out the frame. */
    private void logChanged() {
        updateHandleLabel();
        updateFilterAlpha();
        requestLayout();
        invalidate();
    }

    private void updateHandleLabel() {
        logHandleView.setText("Logs: " + (logBodyH > 0 ? "▼" : "▶"));
    }

    private void updateFilterAlpha() {
        int mode = logView.getFilterMode();
        for (int i = 0; i < filterButtons.length; i++) {
            filterButtons[i].setAlpha(i == mode ? 1f : 0.5f);
        }
    }

    /** Hands the run log to the log view, a few times a second at most. */
    private void syncLog() {
        int version = RunLog.version();
        long now = System.currentTimeMillis();
        if (version == logVersion || now - logSyncedAt < 250) {
            return;
        }
        logVersion = version;
        logSyncedAt = now;
        logView.replaceKeepingPlace(RunLog.text());
    }

    /** The part of the log panel under a touch, or null when the touch is on the phone or keypad. */
    private View logTargetAt(float x, float y) {
        if (!logPanelOn()) {
            return null;
        }
        if (inView(logHeader, x, y)) {
            return logHeader;
        }
        if (logFilterOn() && inView(logFilter, x, y)) {
            return logFilter;
        }
        if (inView(logView, x, y)) {
            return logView;
        }
        return null;
    }

    private static boolean inView(View v, float x, float y) {
        return x >= v.getLeft() && x < v.getRight() && y >= v.getTop() && y < v.getBottom();
    }

    /** Lays out one log child at an exact size, so the filter row and the log text fill their slots. */
    private void layoutLogChild(View v, int left, int top, int right, int bottom) {
        v.measure(MeasureSpec.makeMeasureSpec(right - left, MeasureSpec.EXACTLY),
                MeasureSpec.makeMeasureSpec(Math.max(0, bottom - top), MeasureSpec.EXACTLY));
        v.layout(left, top, right, bottom);
    }

    private boolean inKeypad(float x, float y) {
        if (sideKeys) {
            return (x < sidePanel || x >= frameW - sidePanel) && y >= kpTop && y < kpBottom;
        }
        return x >= kpLeft && x < kpRight && y >= kpTop && y < kpBottom;
    }


    private int codeAt(float x, float y) {
        if (!inKeypad(x, y) || cellPx <= 0) {
            return 0;
        }
        int row = Math.min(PAD_CODES.length - 1, Math.max(0, (int) ((y - gridTop) / cellPx)));
        for (int col = 0; col < PAD_CODES[0].length; col++) {
            float left = colLeft(col);
            if (x >= left && x < left + COL_W[col] * unitW()) {
                return COL_W[col] < 1f ? 0 : PAD_CODES[row][col];
            }
        }
        return 0;
    }

    /** Touches on the keypad drive the keys; touches on the screen are mapped into 240x320 coordinates. */
    @Override
    public boolean dispatchTouchEvent(MotionEvent ev) {
        // the log panel (handle, filter row, log text) takes its own touches, as in the editor
        if (ev.getActionMasked() == MotionEvent.ACTION_DOWN) {
            logTouchTarget = logTargetAt(ev.getX(), ev.getY());
        }
        View target = logTouchTarget;
        if (target != null) {
            MotionEvent local = MotionEvent.obtain(ev);
            local.offsetLocation(-target.getLeft(), -target.getTop());
            target.dispatchTouchEvent(local);
            local.recycle();
            if (ev.getActionMasked() == MotionEvent.ACTION_UP || ev.getActionMasked() == MotionEvent.ACTION_CANCEL) {
                logTouchTarget = null;
            }
            return true;
        }
        if (pressedCode != 0 || inKeypad(ev.getX(), ev.getY())) {
            return onTouchEvent(ev);
        }
        float x = (ev.getX() - screenLeft) / scale;
        float y = (ev.getY() - screenTop) / scale;
        // the soft key bar at the bottom of the screen is drawn in the picture, so touches on it are handled here
        if (touchSoftkey != 0 || (ev.getActionMasked() == MotionEvent.ACTION_DOWN && inSoftkeyBar(x, y))) {
            return onSoftkeyTouch(ev, x);
        }
        if (x < 0 || y < 0 || x > screenPxW || y > screenPxH) {
            return false;
        }
        MotionEvent local = MotionEvent.obtain(ev);
        local.setLocation(x * unit, y * unit);
        boolean handled = content.dispatchTouchEvent(local);
        local.recycle();
        return handled;
    }

    @Override
    public boolean onTouchEvent(MotionEvent event) {
        // a press must start on a key; releases always reach the key that was pressed
        if (event.getActionMasked() == MotionEvent.ACTION_DOWN && !inKeypad(event.getX(), event.getY())) {
            return false;
        }
        switch (event.getActionMasked()) {
        case MotionEvent.ACTION_DOWN: {
            int code = codeAt(event.getX(), event.getY());
            if (code != 0) {
                pressedCode = code;
                keyDown(code);
            }
            break;
        }
        case MotionEvent.ACTION_UP:
        case MotionEvent.ACTION_CANCEL:
            if (pressedCode != 0) {
                keyUp(pressedCode);
                pressedCode = 0;
            }
            break;
        default:
            break;
        }
        invalidate();
        return true;
    }

    private DisplayAccess displayAccess() {
        MIDletAccess ma = MIDletBridge.getMIDletAccess();
        return (ma != null) ? ma.getDisplayAccess() : null;
    }

    private boolean isCanvas() {
        return ui instanceof AndroidCanvasUI;
    }

    private void keyDown(int code) {
        logKey("down", code);
        int[] parts = diagParts(code);
        if (parts != null) {
            for (int k : parts) {
                keyDown(k);
            }
            return;
        }
        if (code == -6 || code == -7) {
            // a softkey runs its command on release; a game canvas gets the key only when no command exists
            if (softkeyCommand(code) == null && isCanvas()) {
                DisplayAccess da = displayAccess();
                if (da != null) {
                    da.keyPressed(code);
                }
            }
            return;
        }
        if (isCanvas()) {
            DisplayAccess da = displayAccess();
            if (da != null) {
                da.keyPressed(code);
            }
            return;
        }
        if (handleFormKey(code)) {
            return;
        }
        int androidKey = toAndroidKey(code);
        if (androidKey != KeyEvent.KEYCODE_UNKNOWN) {
            View target = focusTarget();
            target.requestFocus();
            target.dispatchKeyEvent(new KeyEvent(KeyEvent.ACTION_DOWN, androidKey));
        }
    }

    private void keyUp(int code) {
        logKey("up", code);
        int[] parts = diagParts(code);
        if (parts != null) {
            for (int k : parts) {
                keyUp(k);
            }
            return;
        }
        if (code == -6 || code == -7) {
            AndroidCommandUI cmd = softkeyCommand(code);
            if (cmd != null) {
                SoftkeyRouter.fire(cmd);
            } else if (isCanvas()) {
                DisplayAccess da = displayAccess();
                if (da != null) {
                    da.keyReleased(code);
                }
            }
            return;
        }
        if (isCanvas()) {
            DisplayAccess da = displayAccess();
            if (da != null) {
                da.keyReleased(code);
            }
            return;
        }
        int androidKey = toAndroidKey(code);
        if (androidKey != KeyEvent.KEYCODE_UNKNOWN) {
            focusTarget().dispatchKeyEvent(new KeyEvent(KeyEvent.ACTION_UP, androidKey));
        }
    }

    /** Soft key (-6 left, -7 right) held by a touch on the bar, or 0. */
    private int touchSoftkey = 0;

    private boolean inSoftkeyBar(float x, float y) {
        boolean shown = SoftkeyRouter.leftCommand(ui) != null || SoftkeyRouter.rightCommand(ui) != null;
        return shown && x >= 0 && x <= screenPxW && y >= screenPxH - SOFTKEY_BAR_PX && y <= screenPxH;
    }

    /** A touch on the left half of the bar is the left soft key, the right half the right soft key. Runs on release, like the keys. */
    private boolean onSoftkeyTouch(MotionEvent ev, float x) {
        switch (ev.getActionMasked()) {
        case MotionEvent.ACTION_DOWN:
            touchSoftkey = (x < screenPxW / 2f) ? -6 : -7;
            break;
        case MotionEvent.ACTION_UP: {
            int code = touchSoftkey;
            touchSoftkey = 0;
            AndroidCommandUI cmd = (code == 0) ? null : softkeyCommand(code);
            if (cmd != null) {
                SoftkeyRouter.fire(cmd);
            }
            break;
        }
        case MotionEvent.ACTION_CANCEL:
            touchSoftkey = 0;
            break;
        default:
            break;
        }
        invalidate();
        return true;
    }

    private AndroidCommandUI softkeyCommand(int code) {
        return (code == -6) ? SoftkeyRouter.leftCommand(ui) : SoftkeyRouter.rightCommand(ui);
    }

    /** Physical keyboard key to keypad code, or 0 when the key has no keypad equivalent. */
    private static int midpForKeyCode(int keyCode) {
        if (keyCode >= KeyEvent.KEYCODE_0 && keyCode <= KeyEvent.KEYCODE_9) {
            return 48 + (keyCode - KeyEvent.KEYCODE_0);
        }
        if (keyCode >= KeyEvent.KEYCODE_NUMPAD_0 && keyCode <= KeyEvent.KEYCODE_NUMPAD_9) {
            return 48 + (keyCode - KeyEvent.KEYCODE_NUMPAD_0);
        }
        switch (keyCode) {
        case KeyEvent.KEYCODE_STAR:
        case KeyEvent.KEYCODE_NUMPAD_MULTIPLY:
            return 42;
        case KeyEvent.KEYCODE_POUND:
            return 35;
        case KeyEvent.KEYCODE_DPAD_UP:
        case KeyEvent.KEYCODE_W:
            return -1;
        case KeyEvent.KEYCODE_DPAD_DOWN:
        case KeyEvent.KEYCODE_S:
            return -2;
        case KeyEvent.KEYCODE_DPAD_LEFT:
        case KeyEvent.KEYCODE_A:
            return -3;
        case KeyEvent.KEYCODE_DPAD_RIGHT:
        case KeyEvent.KEYCODE_D:
            return -4;
        case KeyEvent.KEYCODE_DPAD_CENTER:
        case KeyEvent.KEYCODE_ENTER:
        case KeyEvent.KEYCODE_NUMPAD_ENTER:
        case KeyEvent.KEYCODE_SPACE:
            return -5;
        case KeyEvent.KEYCODE_Q:
        case KeyEvent.KEYCODE_F1:
            return -6;
        case KeyEvent.KEYCODE_E:
        case KeyEvent.KEYCODE_F2:
            return -7;
        default:
            return 0;
        }
    }

    /**
     * Routes a physical keyboard event to the emulated keypad. On a game canvas every mapped key is used.
     * On lists and forms only the softkeys (F1, F2) are taken, so typing and native navigation keep working;
     * the other mapped keys still light up their keypad button. Returns true when the event was used.
     */
    public boolean onKeyboardEvent(KeyEvent event) {
        int code = midpForKeyCode(event.getKeyCode());
        if (code == 0) {
            return false;
        }
        boolean down = event.getAction() == KeyEvent.ACTION_DOWN;
        boolean up = event.getAction() == KeyEvent.ACTION_UP;
        if (!down && !up) {
            return false;
        }
        if (down) {
            keyboardKeys.add(code);
        } else {
            keyboardKeys.remove(code);
        }
        boolean softkey = event.getKeyCode() == KeyEvent.KEYCODE_F1 || event.getKeyCode() == KeyEvent.KEYCODE_F2;
        // on a form or list, up, down and fire move and activate the cursor
        boolean formKey = (ui instanceof AndroidFormUI || ui instanceof AndroidListUI)
                && (code == -1 || code == -2 || code == -5);
        if (!isCanvas() && !softkey && !formKey) {
            // lists and other forms handle this key natively; it is only shown on the keypad
            return false;
        }
        if (down) {
            keyDown(code);
        } else {
            keyUp(code);
        }
        return true;
    }

    private static int toAndroidKey(int code) {
        switch (code) {
        case -1: return KeyEvent.KEYCODE_DPAD_UP;
        case -2: return KeyEvent.KEYCODE_DPAD_DOWN;
        case -3: return KeyEvent.KEYCODE_DPAD_LEFT;
        case -4: return KeyEvent.KEYCODE_DPAD_RIGHT;
        case -5: return KeyEvent.KEYCODE_DPAD_CENTER;
        default: return KeyEvent.KEYCODE_UNKNOWN;
        }
    }

    /** The items of the form, in order, that the form cursor can move over. */
    private List<View> formItems() {
        List<View> items = new ArrayList<View>();
        AndroidFormUI.AndroidListView list = findFormList(content);
        if (list != null) {
            for (int i = 0; i < list.getChildCount(); i++) {
                View item = list.getChildAt(i);
                if (item.getVisibility() == View.VISIBLE) {
                    items.add(item);
                }
            }
        }
        return items;
    }

    private static AndroidFormUI.AndroidListView findFormList(View v) {
        if (v instanceof AndroidFormUI.AndroidListView) {
            return (AndroidFormUI.AndroidListView) v;
        }
        if (v instanceof ViewGroup) {
            ViewGroup g = (ViewGroup) v;
            for (int i = 0; i < g.getChildCount(); i++) {
                AndroidFormUI.AndroidListView found = findFormList(g.getChildAt(i));
                if (found != null) {
                    return found;
                }
            }
        }
        return null;
    }

    /**
     * Up and down move the selection of a list one row at a time (the list scrolls to keep it visible);
     * fire selects the row, as the list's select command does. Driven directly so the emulator's keypad
     * and keyboard always move the selection, whatever the native list does with arrow keys.
     */
    private boolean handleListKey(int code) {
        View v = findAdapterView(content);
        if (!(v instanceof ListView)) {
            return false;
        }
        ListView list = (ListView) v;
        int count = list.getCount();
        if (count == 0) {
            return false;
        }
        // the emulator keeps its own cursor row, so the outline and fire follow the keys exactly
        int pos = Math.max(0, Math.min(listCursor, count - 1));
        if (code == -5) {
            System.out.println("[IDE] list select row " + pos + " of " + count);
            list.performItemClick(list.getChildAt(pos - list.getFirstVisiblePosition()), pos,
                    list.getAdapter().getItemId(pos));
            return true;
        }
        listCursor = code == -1 ? Math.max(0, pos - 1) : Math.min(count - 1, pos + 1);
        list.setSelection(listCursor);
        System.out.println("[IDE] list cursor row " + listCursor + " of " + count);
        invalidate();
        return true;
    }

    /**
     * Up and down move the form cursor between items (scrolling the form to keep it visible);
     * fire activates the item under the cursor. Returns true when the key was used by the cursor.
     */
    private boolean handleFormKey(int code) {
        if (code != -1 && code != -2 && code != -5) {
            return false;
        }
        if (ui instanceof AndroidListUI) {
            return handleListKey(code);
        }
        if (!(ui instanceof AndroidFormUI)) {
            return false;
        }
        List<View> items = formItems();
        if (items.isEmpty()) {
            return false;
        }
        formCursor = Math.max(0, Math.min(formCursor, items.size() - 1));
        View item = items.get(formCursor);
        if (code == -1) {
            formCursor = Math.max(0, formCursor - 1);
        } else if (code == -2) {
            formCursor = Math.min(items.size() - 1, formCursor + 1);
        } else {
            item.performClick();
            return true;
        }
        View moved = items.get(formCursor);
        moved.requestRectangleOnScreen(new Rect(0, 0, moved.getWidth(), moved.getHeight()), false);
        invalidate();
        return true;
    }

    /**
     * The view the cursor is on: the form item under the form cursor, or the selected row of a list.
     * Returns null when nothing is on screen to mark.
     */
    private View cursorItem() {
        if (ui instanceof AndroidFormUI) {
            List<View> items = formItems();
            if (items.isEmpty()) {
                return null;
            }
            return items.get(Math.max(0, Math.min(formCursor, items.size() - 1)));
        }
        if (ui instanceof AndroidListUI) {
            View v = findAdapterView(content);
            if (v instanceof ListView) {
                ListView list = (ListView) v;
                if (list.getCount() == 0) {
                    return null;
                }
                int pos = Math.max(0, Math.min(listCursor, list.getCount() - 1));
                return list.getChildAt(pos - list.getFirstVisiblePosition());
            }
        }
        return null;
    }

    /** Height of the soft key bar along the bottom of the phone screen, in screen pixels. */
    static final int SOFTKEY_BAR_PX = 18;

    /**
     * Draws the left and right soft key labels along the bottom of the phone screen, like a real phone.
     * Only the commands the screen has are shown; a canvas without commands keeps its whole screen.
     */
    private static String labelOf(String label) {
        return label == null ? "" : label;
    }

    private void drawSoftkeyBar(Canvas c) {
        AndroidCommandUI left = SoftkeyRouter.leftCommand(ui);
        AndroidCommandUI right = SoftkeyRouter.rightCommand(ui);
        if (left == null && right == null) {
            return;
        }
        // the canvas is scaled to screen pixels here, so the bar is sized in content pixels with unit
        float barH = SOFTKEY_BAR_PX * unit;
        float barTop = screenPxH * unit - barH;
        float barRight = screenPxW * unit;
        paint.setStyle(Paint.Style.FILL);
        paint.setColor(EmulatorTheme.panel);
        c.drawRect(0, barTop, barRight, screenPxH * unit, paint);
        paint.setColor(EmulatorTheme.divider);
        c.drawRect(0, barTop, barRight, barTop + unit, paint);

        textPaint.setTypeface(android.graphics.Typeface.DEFAULT_BOLD);
        textPaint.setTextSize(SOFTKEY_BAR_PX * 0.75f * unit);
        textPaint.setColor(EmulatorTheme.accent);
        float baseline = barTop + barH / 2f - (textPaint.descent() + textPaint.ascent()) / 2f;
        if (left != null) {
            textPaint.setTextAlign(Paint.Align.LEFT);
            c.drawText(labelOf(left.getCommand().getLabel()), 3 * unit, baseline, textPaint);
        }
        if (right != null) {
            textPaint.setTextAlign(Paint.Align.RIGHT);
            c.drawText(labelOf(right.getCommand().getLabel()), barRight - 3 * unit, baseline, textPaint);
        }
        textPaint.setTextAlign(Paint.Align.LEFT);
        textPaint.setTypeface(android.graphics.Typeface.DEFAULT);
    }

    /** Draws an outline around the item under the cursor, in the same picture as the form or list. */
    private void drawFormCursor(Canvas c) {
        View item = cursorItem();
        if (item == null) {
            return;
        }
        int[] origin = new int[2];
        int[] at = new int[2];
        content.getLocationInWindow(origin);
        item.getLocationInWindow(at);
        float left = at[0] - origin[0];
        float top = at[1] - origin[1];
        rect.set(left + 1, top + 1, left + item.getWidth() - 1, top + item.getHeight() - 1);
        paint.setStyle(Paint.Style.STROKE);
        paint.setStrokeWidth(2 * unit);
        paint.setColor(EmulatorTheme.accent);
        float radius = 4 * unit;
        c.drawRoundRect(rect, radius, radius, paint);
        paint.setStyle(Paint.Style.FILL);
    }

    private View focusTarget() {
        View adapter = findAdapterView(content);
        return adapter != null ? adapter : content;
    }

    private View findAdapterView(View v) {
        if (v instanceof AdapterView) {
            return v;
        }
        if (v instanceof ViewGroup) {
            ViewGroup g = (ViewGroup) v;
            for (int i = 0; i < g.getChildCount(); i++) {
                View found = findAdapterView(g.getChildAt(i));
                if (found != null) {
                    return found;
                }
            }
        }
        return null;
    }
}
