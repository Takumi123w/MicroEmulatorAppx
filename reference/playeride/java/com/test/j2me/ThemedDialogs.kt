package com.test.j2me

import android.app.AlertDialog
import android.graphics.Color
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.os.Build
import android.content.res.ColorStateList
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.PopupWindow
import android.widget.TextView

/** Restyles dialogs and popup menus so they follow the IDE theme. */
object ThemedDialogs {

    /** The framework's button bar id; it is not public, so look it up by name. */
    private val buttonPanelId: Int by lazy {
        android.content.res.Resources.getSystem().getIdentifier("buttonPanel", "id", "android")
    }

    /** Applies the current IDE theme to a dialog that is already showing. */
    fun style(d: AlertDialog) {
        val th = ThemeManager.current(d.context)
        val density = d.context.resources.displayMetrics.density
        d.window?.setBackgroundDrawable(GradientDrawable().apply {
            cornerRadius = 24f * density
            setColor(th.panel)
            setStroke((1 * density).toInt().coerceAtLeast(1), th.outline)
        })
        // No dimmed backdrop behind the popup.
        d.window?.clearFlags(android.view.WindowManager.LayoutParams.FLAG_DIM_BEHIND)
        d.window?.setDimAmount(0f)
        if (Build.VERSION.SDK_INT >= 21) d.window?.decorView?.elevation = 12f * density
        d.window?.decorView?.let { colorize(it, th, false) }
        // List items (setItems) are created lazily by the ListView, so colour each row as it appears.
        d.listView?.let { lv ->
            lv.setOnHierarchyChangeListener(object : ViewGroup.OnHierarchyChangeListener {
                override fun onChildViewAdded(parent: View, child: View) = colorize(child, th, false)
                override fun onChildViewRemoved(parent: View, child: View) {}
            })
            for (i in 0 until lv.childCount) colorize(lv.getChildAt(i), th, false)
        }
    }

    private fun colorize(v: View, th: IdeTheme, inButtonBar: Boolean) {
        val bar = inButtonBar || v.id == buttonPanelId
        when (v) {
            is Button -> if (bar) {
                RoundedUi.paint(v, th.surface, 14f)
                v.setTextColor(RoundedUi.textOn(th.surface, th.text))
            }
            is EditText -> {
                v.setTextColor(th.text)
                v.setHintTextColor(th.textSecondary)
            }
            // Close buttons keep their red fill and white ✕.
            is TextView -> if (v.tag != "close") v.setTextColor(th.text)
        }
        if (v is ViewGroup) {
            for (i in 0 until v.childCount) colorize(v.getChildAt(i), th, bar)
        }
    }

    /** Themed popup menu anchored under [anchor]. [onPick] receives the index of the chosen item. */
    fun showMenu(anchor: View, items: List<String>, onPick: (Int) -> Unit) {
        val ctx = anchor.context
        val th = ThemeManager.current(ctx)
        val density = ctx.resources.displayMetrics.density
        fun dp(v: Int) = (v * density).toInt()

        val list = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(6), dp(6), dp(6), dp(6))
            background = GradientDrawable().apply {
                cornerRadius = 16f * density
                setColor(th.panel)
                setStroke(dp(1).coerceAtLeast(1), th.outline)
            }
        }
        val popup = PopupWindow(
            list,
            ViewGroup.LayoutParams.WRAP_CONTENT,
            ViewGroup.LayoutParams.WRAP_CONTENT,
            true
        )
        popup.setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
        popup.elevation = 8f * density
        popup.isOutsideTouchable = true

        items.forEachIndexed { index, label ->
            list.addView(TextView(ctx).apply {
                text = label
                textSize = 15f
                setTextColor(th.text)
                setPadding(dp(16), dp(12), dp(28), dp(12))
                background = RippleDrawable(
                    ColorStateList.valueOf((th.accent and 0x00FFFFFF) or 0x40000000),
                    null, null
                )
                setOnClickListener {
                    popup.dismiss()
                    onPick(index)
                }
            })
        }
        popup.showAsDropDown(anchor, 0, dp(4))
    }
}

/** Shows a builder's dialog with the IDE theme applied. */
fun AlertDialog.Builder.showThemed(): AlertDialog {
    val d = create()
    d.show()
    ThemedDialogs.style(d)
    return d
}

/** Shows an existing dialog with the IDE theme applied. */
fun AlertDialog.showThemed() {
    show()
    ThemedDialogs.style(this)
}
