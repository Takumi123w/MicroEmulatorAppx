package com.test.j2me

import android.app.Activity
import android.content.Context
import android.graphics.BitmapFactory
import android.net.Uri
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.FrameLayout
import android.widget.ImageView

/**
 * A user-picked picture shown in the bottom-right corner of the editor, project manager and emulator.
 * The picture is drawn faded and never takes touches, so it does not block the controls under it.
 */
object BackgroundImage {
    private const val PREFS = "ide_background"
    private const val KEY_URI = "uri"
    private const val TAG = "ide_background_image"
    private const val MAX_SIDE_PX = 1024
    private const val ALPHA = 0.35f
    private const val WIDTH_FRACTION = 0.6f

    fun uri(ctx: Context): Uri? = try {
        ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(KEY_URI, null)?.let { Uri.parse(it) }
    } catch (e: Exception) {
        null
    }

    fun save(ctx: Context, uri: Uri) {
        // Keep read access after the app restarts; some providers refuse this, which is fine to ignore.
        try {
            ctx.contentResolver.takePersistableUriPermission(uri, android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION)
        } catch (e: Exception) {
        }
        try {
            ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putString(KEY_URI, uri.toString()).apply()
        } catch (e: Exception) {
        }
    }

    fun clear(ctx: Context) {
        val old = uri(ctx)
        try {
            ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().remove(KEY_URI).apply()
        } catch (e: Exception) {
        }
        if (old != null) {
            try {
                ctx.contentResolver.releasePersistableUriPermission(old, android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION)
            } catch (e: Exception) {
            }
        }
    }

    /** Replaces any earlier corner image on [activity] with the current one, or removes it if none is set. */
    @JvmStatic
    fun applyTo(activity: Activity) {
        val content = activity.findViewById<ViewGroup>(android.R.id.content) ?: return
        content.findViewWithTag<View>(TAG)?.let { content.removeView(it) }
        val uri = uri(activity) ?: return
        val bitmap = decode(activity, uri) ?: return

        val density = activity.resources.displayMetrics.density
        val width = (activity.resources.displayMetrics.widthPixels * WIDTH_FRACTION).toInt()
        val image = ImageView(activity).apply {
            setImageBitmap(bitmap)
            scaleType = ImageView.ScaleType.FIT_END
            adjustViewBounds = true
            alpha = ALPHA
            isClickable = false
            isFocusable = false
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
            tag = TAG
        }
        val margin = (8 * density).toInt()
        val lp = FrameLayout.LayoutParams(width, FrameLayout.LayoutParams.WRAP_CONTENT, Gravity.BOTTOM or Gravity.END)
        lp.setMargins(margin, margin, margin, margin)
        content.addView(image, lp)
    }

    /** Decodes the picture at a reduced size so large photos do not use much memory. */
    private fun decode(ctx: Context, uri: Uri) = try {
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        ctx.contentResolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, bounds) }
        var sample = 1
        while (bounds.outWidth / sample > MAX_SIDE_PX || bounds.outHeight / sample > MAX_SIDE_PX) sample *= 2
        val opts = BitmapFactory.Options().apply { inSampleSize = sample }
        ctx.contentResolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, opts) }
    } catch (e: Exception) {
        null
    }
}
