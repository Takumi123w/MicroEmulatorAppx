package com.test.j2me

import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Typeface
import android.util.AttributeSet
import android.view.GestureDetector
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import kotlin.math.abs

/**
 * Lightweight build-log panel.
 * - Keeps a capped buffer of lines (no unbounded TextView growth).
 * - Draws only the visible lines on a Canvas (no TextView/ScrollView layout passes).
 * - Anchored to the newest line; drag to scroll back, tap to open full logs.
 */
class CompactLogView @JvmOverloads constructor(
    context: Context,
    attrs: AttributeSet? = null
) : View(context, attrs) {

    /** Effectively unlimited, so the whole log stays available; only drawn rows cost anything. */
    var maxLines = 200_000
    var onTap: (() -> Unit)? = null

    /** Called when an "ERROR in File.java (at line N)" entry (or its source line) is tapped. */
    var onErrorTap: ((fileName: String, lineNumber: Int) -> Unit)? = null
    private val errorLocation = Regex("""(?:ERROR|WARNING) in (.+?) \(at line (\d+)\)""")

    private val lines = ArrayDeque<String>()
    private val density = resources.displayMetrics.density
    private val touchSlop = ViewConfiguration.get(context).scaledTouchSlop

    /** 0 = all lines, 1 = warnings only, 2 = errors only. */
    var filterMode = 0
        private set

    /** Index into the filtered list of the long-pressed line, or -1. */
    private var selectedIndex = -1
    private val selectPaint = Paint().apply { color = Color.parseColor("#3D5A80") }
    private val linkPaint = Paint().apply { color = Color.parseColor("#4FA3FF") }
    private val gestures = GestureDetector(context, object : GestureDetector.SimpleOnGestureListener() {
        override fun onLongPress(e: MotionEvent) {
            val lh = paint.fontSpacing
            val index = ((e.y - padding + scrollPx) / lh).toInt()
            ensureLayout()
            if (index in rows.indices) {
                // Select and copy the whole log line, not just the wrapped row that was pressed.
                val lineIndex = rows[index].lineIndex
                if (lineIndex < 0) return  // spacer row between error entries
                selectedIndex = lineIndex
                copyToClipboard(shownLines[lineIndex])
                invalidate()
            }
        }
    })

    private fun isError(line: String) = line.contains("ERROR")
    private fun isWarning(line: String) = line.contains("WARNING")

    /** Lines shown for the current filter. */
    private fun visibleLines(): List<String> = when (filterMode) {
        1 -> lines.filter { isWarning(it) }
        2 -> lines.filter { isError(it) }
        else -> lines.toList()
    }

    /** Switches between all, warnings and errors. */
    fun setFilter(mode: Int) {
        filterMode = mode
        selectedIndex = -1
        scrollPx = 0f
        layoutDirty = true
        invalidate()
    }

    /** One drawn row: a slice of a log line, so long lines wrap instead of being cut off. */
    private class Row(val text: String, val lineIndex: Int)

    private var shownLines = ArrayList<String>()
    private var rows = ArrayList<Row>()
    private var layoutDirty = true
    private var layoutWidth = -1

    /** Rebuilds the wrapped rows only when the lines, filter or view width changed. */
    private fun ensureLayout() {
        if (!layoutDirty && layoutWidth == width) return
        layoutDirty = false
        layoutWidth = width
        shownLines = ArrayList(visibleLines())
        val availW = width - 2 * padding
        val out = ArrayList<Row>(shownLines.size)
        shownLines.forEachIndexed { i, line -> wrapLine(line, i, availW, out) }
        rows = out
    }

    /** Splits [line] into rows that fit [availW], breaking after a space when possible. */
    private fun wrapLine(line: String, lineIndex: Int, availW: Float, out: MutableList<Row>) {
        // Blank spacer before each error entry (not before the first row) to separate entries.
        if (isError(line) && out.isNotEmpty()) out.add(Row("", -1))
        if (line.isEmpty() || availW <= 0f) {
            out.add(Row(line, lineIndex))
            return
        }
        var start = 0
        while (start < line.length) {
            val fit = paint.breakText(line, start, line.length, true, availW, null)
            var end = start + fit.coerceAtLeast(1)
            if (end < line.length) {
                val space = line.lastIndexOf(' ', end - 1)
                if (space > start) end = space + 1
            }
            out.add(Row(line.substring(start, end), lineIndex))
            start = end
        }
    }

    private fun copyToClipboard(text: String) {
        val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as android.content.ClipboardManager
        cm.setPrimaryClip(android.content.ClipData.newPlainText("log", text))
        android.widget.Toast.makeText(context, "Line copied", android.widget.Toast.LENGTH_SHORT).show()
    }
    private val padding = 8f * density

    private val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        typeface = Typeface.MONOSPACE
        textSize = 12f * density
    }

    private var colorNormal = Color.parseColor("#4CAF50")
    private var colorError = Color.parseColor("#FF6B6B")
    private var colorWarn = Color.parseColor("#FFC107")
    private val bgPaint = Paint().apply { color = Color.parseColor("#333333") }

    /** Pixels scrolled past the first line. 0 = showing the top of the log. */
    private var scrollPx = 0f
    /** When true the view keeps the newest line in view (set by scrollToEnd, cleared by the reader dragging). */
    private var followEnd = false
    private var downY = 0f
    private var downScroll = 0f
    private var dragging = false
    private var redrawPosted = false

    /** Plain-text view of the buffer, so existing `tvLogs.text` callers keep working. */
    var text: CharSequence
        get() = lines.joinToString("\n")
        set(value) {
            clear()
            append(value)
        }

    /** Called from the IDE theme so the log panel follows light/dark themes. */
    fun applyTheme(textColor: Int, backgroundColor: Int, errorColor: Int, warnColor: Int) {
        colorNormal = textColor
        colorError = errorColor
        colorWarn = warnColor
        bgPaint.color = backgroundColor
        invalidate()
    }

    fun append(message: CharSequence) {
        val trimmed = message.toString().removeSuffix("\n")
        val newLines = trimmed.split('\n')
        var droppedOld = false
        newLines.forEach {
            lines.addLast(it)
            if (isWarning(it)) warnCount++
            if (isError(it)) errorCount++
        }
        while (lines.size > maxLines) {
            val old = lines.removeFirst()
            if (isWarning(old)) warnCount--
            if (isError(old)) errorCount--
            droppedOld = true
        }
        if (!layoutDirty && !droppedOld && filterMode == 0 && layoutWidth == width && width > 0) {
            // Fast path: wrap only the new lines instead of re-wrapping the whole log.
            val availW = width - 2 * padding
            for (l in newLines) {
                shownLines.add(l)
                wrapLine(l, shownLines.size - 1, availW, rows)
            }
        } else {
            layoutDirty = true
        }
        scheduleRedraw()
    }

    /** Opens at the newest line and keeps following new output until the reader drags. */
    fun scrollToEnd() {
        followEnd = true
        invalidate()
    }

    /** Replaces the whole log but keeps the reader's place (and the newest-line follow state). */
    fun replaceKeepingPlace(value: CharSequence) {
        val saved = scrollPx
        clear()
        append(value)
        scrollPx = saved
        scheduleRedraw()
    }

    fun clear() {
        lines.clear()
        warnCount = 0
        errorCount = 0
        scrollPx = 0f
        layoutDirty = true
        scheduleRedraw()
    }

    /** Called with the number of warning and error lines whenever either changes. */
    var onCountsChanged: ((warnings: Int, errors: Int) -> Unit)? = null
    private var lastWarnCount = -1
    private var lastErrorCount = -1

    /** Pushes the current counts to [onCountsChanged], e.g. right after the listener is set. */
    fun refreshCounts() {
        lastWarnCount = -1
        notifyCounts()
    }

    private var warnCount = 0
    private var errorCount = 0

    private fun notifyCounts() {
        val w = warnCount
        val e = errorCount
        if (w != lastWarnCount || e != lastErrorCount) {
            lastWarnCount = w
            lastErrorCount = e
            onCountsChanged?.invoke(w, e)
        }
    }

    /** Coalesces many log() calls into one redraw per frame. */
    private fun scheduleRedraw() {
        if (redrawPosted) return
        redrawPosted = true
        postOnAnimation {
            redrawPosted = false
            notifyCounts()
            invalidate()
        }
    }

    private fun colorFor(line: String): Int = when {
        line.contains("ERROR") -> colorError
        line.contains("WARNING") -> colorWarn
        else -> colorNormal
    }

    /**
     * True when tapping [lineIndex] opens a source location: the line is an
     * "ERROR/WARNING in File (at line N)" entry, or an indented source line under one.
     * Mirrors the lookup in [handleErrorTap].
     */
    private fun isClickable(lineIndex: Int): Boolean {
        if (onErrorTap == null) return false
        val line = shownLines[lineIndex]
        if (errorLocation.containsMatchIn(line)) return true
        return lineIndex > 0 && line.startsWith("    ") &&
            errorLocation.containsMatchIn(shownLines[lineIndex - 1])
    }

    override fun onDraw(canvas: Canvas) {
        super.onDraw(canvas)
        canvas.drawRect(0f, 0f, width.toFloat(), height.toFloat(), bgPaint)

        ensureLayout()
        val n = rows.size
        val lh = paint.fontSpacing
        val innerH = height - 2 * padding
        val contentH = n * lh
        val maxScroll = (contentH - innerH).coerceAtLeast(0f)
        if (followEnd) scrollPx = maxScroll
        scrollPx = scrollPx.coerceIn(0f, maxScroll)

        // Text flows from the top down; scrollPx moves the block up past the top edge.
        val contentTop = padding - scrollPx
        for (k in 0 until n) {
            val top = contentTop + k * lh
            val bottom = top + lh
            if (bottom < 0f) continue       // above the view
            if (top > height) break         // below the view
            val row = rows[k]
            if (row.lineIndex < 0) continue  // spacer row
            if (row.lineIndex == selectedIndex) canvas.drawRect(0f, top, width.toFloat(), bottom, selectPaint)
            paint.color = colorFor(shownLines[row.lineIndex])
            val baseline = top - paint.ascent()
            canvas.drawText(row.text, padding, baseline, paint)
            if (isClickable(row.lineIndex)) {
                // Blue underline drawn separately so it does not take the error's red color.
                val underlineY = baseline + 2f * density
                canvas.drawRect(padding, underlineY, padding + paint.measureText(row.text),
                    underlineY + 1.5f * density, linkPaint)
            }
        }
    }

    /** Finds the error entry at [y] (its source line counts too) and reports its file and line. */
    private fun handleErrorTap(y: Float): Boolean {
        val callback = onErrorTap ?: return false
        ensureLayout()
        val row = ((y - padding + scrollPx) / paint.fontSpacing).toInt()
        if (row !in rows.indices) return false
        val lineIndex = rows[row].lineIndex
        if (lineIndex < 0) return false
        var m = errorLocation.find(shownLines[lineIndex])
        if (m == null && lineIndex > 0 && shownLines[lineIndex].startsWith("    ")) {
            m = errorLocation.find(shownLines[lineIndex - 1])
        }
        val match = m ?: return false
        val lineNumber = match.groupValues[2].toIntOrNull() ?: return false
        callback(match.groupValues[1].trim().substringAfterLast('/'), lineNumber)
        return true
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        gestures.onTouchEvent(event)
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                downY = event.y
                downScroll = scrollPx
                dragging = false
                return true
            }
            MotionEvent.ACTION_MOVE -> {
                val dy = event.y - downY
                if (!dragging && abs(dy) > touchSlop) dragging = true
                if (dragging) {
                    // Content follows the finger: dragging up reveals lines further down.
                    followEnd = false
                    scrollPx = downScroll - dy
                    invalidate()
                }
                return true
            }
            MotionEvent.ACTION_UP -> {
                if (!dragging) {
                    performClick()
                    if (!handleErrorTap(event.y)) onTap?.invoke()
                }
                return true
            }
            MotionEvent.ACTION_CANCEL -> return true
        }
        return super.onTouchEvent(event)
    }
}