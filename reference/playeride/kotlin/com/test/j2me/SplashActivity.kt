package com.test.j2me

import android.app.Activity
import android.app.AlertDialog
import android.content.Intent
import android.graphics.Typeface
import android.os.Bundle
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.io.PrintWriter
import java.io.StringWriter
import java.util.zip.ZipFile

/**
 * Launcher of a game APK made by "Build APK". It copies assets/game.jar to private storage and
 * starts [MidletActivity] with the controls and screen size the IDE chose. This is the player-only
 * version of the IDE's SplashActivity: no IDE screens, so the APK stays small.
 *
 * The asset names must match ApkPackager in the IDE.
 */
class SplashActivity : Activity() {

    private val crashFile by lazy { File(filesDir, "last_crash.txt") }

    override fun onCreate(savedInstanceState: Bundle?) {
        installCrashSaver()
        super.onCreate(savedInstanceState)
        if (showLastCrashIfAny()) return
        if (!startPlayer()) {
            Toast.makeText(this, "This APK has no game.jar", Toast.LENGTH_LONG).show()
            finish()
        }
    }

    private fun startPlayer(): Boolean {
        val jar = File(filesDir, "player/$ASSET_NAME")
        jar.parentFile?.mkdirs()
        try {
            assets.open(ASSET_NAME).use { input -> jar.outputStream().use { input.copyTo(it) } }
        } catch (e: java.io.IOException) {
            return false
        }
        val main = midletClass(jar)
        if (main == null) {
            Toast.makeText(this, "Bundled jar has no MIDlet-1 entry", Toast.LENGTH_LONG).show()
            return false
        }
        val size = builtPlayerSize()
        val built = builtPlayerKeys()
        if (built != null) {
            val auto = builtPlayerAuto()
            // a match-screen player without keys is locked to portrait, so its size is the portrait size
            val portrait = if (auto && !built) minOf(size.first, size.second) to maxOf(size.first, size.second) else size
            launch(jar.absolutePath, main, built, fixed = true, size = portrait, center = builtPlayerCenter(),
                auto = auto, matchHeight = builtPlayerMatchHeight())
            return true
        }
        val keys = savedPlayerKeys()
        if (keys == null) {
            AlertDialog.Builder(this)
                .setTitle("Controls")
                .setItems(arrayOf("Touch only", "Touch + keys")) { _, which ->
                    getSharedPreferences(MidletActivity.PLAYER_PREFS, MODE_PRIVATE).edit()
                        .putBoolean(MidletActivity.PREF_KEYS, which == 1).apply()
                    launch(jar.absolutePath, main, which == 1, fixed = false, size = size, center = false)
                }
                .setCancelable(false)
                .showThemed()
            return true
        }
        launch(jar.absolutePath, main, keys, fixed = false, size = size, center = false)
        return true
    }

    private fun readAsset(name: String): String? = try {
        assets.open(name).use { it.readBytes().toString(Charsets.UTF_8).trim() }
    } catch (e: java.io.IOException) {
        null
    }

    private fun builtPlayerKeys(): Boolean? = readAsset(CONTROLS_NAME)?.let { it == "keys" }

    /** "auto" and "240xMatch height" both follow the phone when it is rotated. */
    private fun builtPlayerAuto(): Boolean = readAsset(SCREEN_NAME)?.let {
        it.startsWith("auto") || MATCH_HEIGHT.containsMatchIn(it)
    } == true

    /** "240xMatch height": the width stays 240, the height is the phone's full height. */
    private fun builtPlayerMatchHeight(): Boolean = readAsset(SCREEN_NAME)?.let { MATCH_HEIGHT.containsMatchIn(it) } == true

    private fun builtPlayerCenter(): Boolean = readAsset(SCREEN_NAME)?.contains(" center") == true

    private fun builtPlayerSize(): Pair<Int, Int> = try {
        val text = readAsset(SCREEN_NAME) ?: "240x320"
        val d = resources.displayMetrics
        val matchHeight = MATCH_HEIGHT.find(text)
        if (matchHeight != null) {
            // scale the phone (portrait) down to the chosen width; the height keeps the phone's proportions
            val width = matchHeight.groupValues[1].toInt()
            val shortSide = minOf(d.widthPixels, d.heightPixels) / d.density
            val longSide = maxOf(d.widthPixels, d.heightPixels) / d.density
            width to Math.round(width * longSide / shortSide)
        } else if (text.startsWith("auto")) {
            (d.widthPixels / d.density).toInt() to (d.heightPixels / d.density).toInt()
        } else {
            val (w, h) = text.substringBefore(' ').split("x")
            w.toInt() to h.toInt()
        }
    } catch (e: Exception) {
        240 to 320
    }

    private fun savedPlayerKeys(): Boolean? = try {
        val prefs = getSharedPreferences(MidletActivity.PLAYER_PREFS, MODE_PRIVATE)
        if (prefs.contains(MidletActivity.PREF_KEYS)) prefs.getBoolean(MidletActivity.PREF_KEYS, true) else null
    } catch (e: Exception) {
        null
    }

    private fun launch(
        jar: String, main: String, keys: Boolean, fixed: Boolean, size: Pair<Int, Int>, center: Boolean,
        auto: Boolean = false, matchHeight: Boolean = false,
    ) {
        startActivity(
            Intent(this, MidletActivity::class.java)
                .putExtra(MidletActivity.EXTRA_JAR, jar)
                .putExtra(MidletActivity.EXTRA_MAIN, main)
                .putExtra(MidletActivity.EXTRA_WIDTH, size.first)
                .putExtra(MidletActivity.EXTRA_HEIGHT, size.second)
                .putExtra(MidletActivity.EXTRA_PLAYER, true)
                .putExtra(MidletActivity.EXTRA_KEYS, keys)
                .putExtra(MidletActivity.EXTRA_FIXED, fixed)
                .putExtra(MidletActivity.EXTRA_CENTER, center)
                .putExtra(MidletActivity.EXTRA_AUTO, auto)
                .putExtra(MidletActivity.EXTRA_MATCH_HEIGHT, matchHeight)
        )
        finish()
    }

    private fun midletClass(jar: File): String? = try {
        ZipFile(jar).use { zf ->
            val entry = zf.getEntry("META-INF/MANIFEST.MF") ?: return@use null
            val text = zf.getInputStream(entry).bufferedReader().readText()
            val line = text.lines().firstOrNull { it.startsWith("MIDlet-1:") } ?: return@use null
            line.removePrefix("MIDlet-1:").split(",").getOrNull(2)?.trim()?.takeIf { it.isNotEmpty() }
        }
    } catch (e: Exception) {
        null
    }

    private fun installCrashSaver() {
        val previous = Thread.getDefaultUncaughtExceptionHandler()
        Thread.setDefaultUncaughtExceptionHandler { thread, error ->
            try {
                val sw = StringWriter()
                error.printStackTrace(PrintWriter(sw))
                crashFile.writeText(
                    "Android ${android.os.Build.VERSION.RELEASE} (API ${android.os.Build.VERSION.SDK_INT}), " +
                        "${android.os.Build.MODEL}\n\n$sw"
                )
            } catch (e: Throwable) {
                // saving the report must never hide the original crash
            }
            previous?.uncaughtException(thread, error)
        }
    }

    /** Shows the report from the previous crash, then starts the game. Returns true if shown. */
    private fun showLastCrashIfAny(): Boolean {
        val file = crashFile
        if (!file.exists()) return false
        val report = try { file.readText() } catch (e: Exception) { "(could not read report)" }
        val tv = TextView(this).apply {
            text = report
            textSize = 10f
            typeface = Typeface.MONOSPACE
            setTextIsSelectable(true)
            setPadding(40, 20, 40, 20)
        }
        AlertDialog.Builder(this)
            .setTitle("Last crash report")
            .setView(ScrollView(this).apply { addView(tv) })
            .setCancelable(false)
            .setPositiveButton("OK") { _, _ ->
                file.delete()
                if (!startPlayer()) finish()
            }
            .showThemed()
        return true
    }

    companion object {
        // Same names as ApkPackager.ASSET_NAME, CONTROLS_NAME and SCREEN_NAME in the IDE.
        const val ASSET_NAME = "game.jar"
        const val CONTROLS_NAME = "player_controls.txt"
        const val SCREEN_NAME = "player_screen.txt"
        /** Screen setting "240xMatch height" (case-insensitive): the first number is the width. */
        private val MATCH_HEIGHT = Regex("""^(\d+)x(?i:match)""")
    }
}
