package com.test.j2me

import android.content.res.ColorStateList
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.os.Build
import android.view.View
import android.widget.TextView

/** Shared rounded-corner styling for buttons in the IDE UI. */
object RoundedUi {

    const val DEFAULT_RADIUS_DP = 16f

    /** Paints [view] with a subtle gradient, hairline stroke, ripple and elevation. */
    fun paint(view: View, color: Int, radiusDp: Float = DEFAULT_RADIUS_DP) {
        val density = view.resources.displayMetrics.density
        val shape = GradientDrawable(
            GradientDrawable.Orientation.TOP_BOTTOM,
            intArrayOf(lighten(color, 0.07f), darken(color, 0.06f))
        ).apply {
            this.shape = GradientDrawable.RECTANGLE
            cornerRadius = radiusDp * density
            // Visible outline on every button; light outline on dark fills, dark outline on light fills.
            setStroke((1.5f * density).toInt().coerceAtLeast(1), outlineFor(color))
        }
        view.background = if (Build.VERSION.SDK_INT >= 21) {
            RippleDrawable(ColorStateList.valueOf(Color.argb(0x38, 0xFF, 0xFF, 0xFF)), shape, shape)
        } else {
            shape
        }
        if (Build.VERSION.SDK_INT >= 21) {
            view.elevation = 2f * density
            view.stateListAnimator = null // keep a flat, modern look instead of the old raised animation
        }

        // A button filled with black/dark grey needs white text to stay readable.
        if (view is TextView && luminance(color) < 0.55f) {
            view.setTextColor(Color.WHITE)
        }
    }

    /**
     * Draws a visible outline on [view] without touching its fill. [fill] is the colour
     * behind the view, so the outline switches between light and dark to stay readable.
     */
    fun outline(view: View, fill: Int, radiusDp: Float = DEFAULT_RADIUS_DP) {
        if (Build.VERSION.SDK_INT < 23) return // View.foreground needs API 23
        val density = view.resources.displayMetrics.density
        view.foreground = GradientDrawable().apply {
            shape = GradientDrawable.RECTANGLE
            cornerRadius = radiusDp * density
            setColor(Color.TRANSPARENT)
            setStroke((1.5f * density).toInt().coerceAtLeast(1), outlineFor(fill))
        }
    }

    /** Outline colour that stays visible against the given fill. */
    fun outlineFor(fill: Int): Int =
        if (luminance(fill) < 0.55f) Color.argb(0xB3, 0xFF, 0xFF, 0xFF)
        else Color.argb(0x8C, 0x00, 0x00, 0x00)

    /** White text on a dark/black/grey fill, otherwise the caller's preferred colour. */
    fun textOn(fill: Int, preferredForLight: Int): Int =
        if (luminance(fill) < 0.55f) Color.WHITE else preferredForLight

    /**
     * [preferred] if it is readable on [bg] (WCAG contrast of at least 4.5), otherwise the
     * stronger of white or black. Keeps every theme's text legible.
     */
    fun readableText(bg: Int, preferred: Int): Int {
        if (contrast(preferred, bg) >= 4.5) return preferred
        return if (contrast(Color.WHITE, bg) >= contrast(Color.BLACK, bg)) Color.WHITE else Color.BLACK
    }

    private fun relLum(c: Int): Double {
        fun ch(v: Int): Double {
            val s = v / 255.0
            return if (s <= 0.03928) s / 12.92 else Math.pow((s + 0.055) / 1.055, 2.4)
        }
        return 0.2126 * ch(Color.red(c)) + 0.7152 * ch(Color.green(c)) + 0.0722 * ch(Color.blue(c))
    }

    private fun contrast(a: Int, b: Int): Double {
        val la = relLum(a)
        val lb = relLum(b)
        return (maxOf(la, lb) + 0.05) / (minOf(la, lb) + 0.05)
    }

    /** Perceived brightness of a fill colour, 0 (black) .. 1 (white). */
    private fun luminance(color: Int): Float =
        (0.299f * Color.red(color) + 0.587f * Color.green(color) + 0.114f * Color.blue(color)) / 255f

    private fun lighten(color: Int, amount: Float): Int = adjust(color, amount, -amount * 0.4f)

    private fun darken(color: Int, amount: Float): Int = adjust(color, -amount, amount * 0.3f)

    private fun adjust(color: Int, valueDelta: Float, satDelta: Float): Int {
        val hsv = FloatArray(3)
        Color.colorToHSV(color, hsv)
        hsv[2] = (hsv[2] + valueDelta).coerceIn(0f, 1f)
        hsv[1] = (hsv[1] + satDelta).coerceIn(0f, 1f)
        return Color.HSVToColor(Color.alpha(color), hsv)
    }
}
