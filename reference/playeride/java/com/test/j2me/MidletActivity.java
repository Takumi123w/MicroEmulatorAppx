package com.test.j2me;

import android.app.AlertDialog;
import android.content.Intent;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.os.Bundle;
import android.util.Log;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.KeyEvent;
import android.view.Menu;
import android.view.MenuItem;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.TextView;
import android.widget.Toast;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.io.PrintStream;
import java.io.PrintWriter;
import java.io.StringWriter;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

import com.test.j2me.ThemedDialogs;
import interp.Interp;
import interp.Model;
import org.microemu.MIDletBridge;
import org.microemu.android.MicroEmulatorActivity;
import org.microemu.android.device.ui.AndroidCommandUI;
import org.microemu.android.device.ui.AndroidDisplayableUI;
import org.microemu.android.device.ui.DeviceFrame;
import org.microemu.android.device.ui.EmulatorTheme;
import org.microemu.android.device.ui.RunLog;
import org.microemu.android.device.ui.SoftkeyRouter;
import org.microemu.android.device.AndroidDevice;
import org.microemu.android.util.AndroidRecordStoreManager;
import org.microemu.app.Common;
import org.microemu.cldc.file.FileSystem;
import org.microemu.cldc.file.FileSystemFileConnection;
import org.microemu.microedition.ImplementationInitialization;

/**
 * Runs a built MIDlet jar on the MicroEmulator core. Intent extras: EXTRA_JAR (absolute path)
 * and EXTRA_MAIN (dotted MIDlet class name taken from MIDlet-1).
 * The game's System.out/err are kept in memory; the menu item "Copy log" copies them.
 * A crash (uncaught exception) is saved with the log to a file and shown the next time
 * the activity opens, so a process that dies still leaves its trace behind.
 */
public final class MidletActivity extends MicroEmulatorActivity {

    public static final String EXTRA_JAR = "jar";
    public static final String EXTRA_MAIN = "main";
    /** Build-and-run: skip the E: drive consent screen and use the app's private folder. */
    public static final String EXTRA_SKIP_SDCARD_PROMPT = "skip_sdcard_prompt";
    /** Emulated screen size in pixels; 240x320 when not given. */
    public static final String EXTRA_WIDTH = "width";
    public static final String EXTRA_HEIGHT = "height";
    /** Match-screen player: the screen size follows the phone when it is rotated. */
    public static final String EXTRA_AUTO = "auto";
    /** With EXTRA_AUTO: the width stays as chosen (240) and only the height follows the phone. */
    public static final String EXTRA_MATCH_HEIGHT = "match_height";
    /** Player APK: hide the debug log. EXTRA_KEYS false also hides the keypad (touch only). */
    public static final String EXTRA_PLAYER = "player";
    public static final String EXTRA_KEYS = "keys";
    /** The controls were chosen when the APK was built, so the in-app Controls menu is not shown. */
    public static final String EXTRA_FIXED = "fixed";
    /** Player APK: centre the screen in landscape when the keypad and log are hidden. */
    public static final String EXTRA_CENTER = "center";
    public static final String PLAYER_PREFS = "player";
    public static final String PREF_KEYS = "keys";
    private static final String TAG = "MidletRun";
    private static final String CRASH_FILE = "last_crash.txt";
    private static final int MENU_COPY_LOG = 1;
    private static final int MENU_CONTROLS = 2;
    // options-menu ids for the current screen's commands start here
    private static final int CMD_BASE = 1000;
    private boolean backConsumed = false;
    private TextView closeButton;

    /**
     * The emulator swaps its content view whenever the MIDlet shows another screen, which clears the
     * content frame, so the close button is put back on top after every swap.
     */
    @Override
    public void setContentView(View view) {
        super.setContentView(view);
        attachCloseButton();
        com.test.j2me.BackgroundImage.applyTo(this);
    }

    /** A small red rounded-square X in the top right corner that closes the emulator and returns to the IDE editor. */
    private void attachCloseButton() {
        ViewGroup content = (ViewGroup) findViewById(android.R.id.content);
        if (content == null) return;
        float d = getResources().getDisplayMetrics().density;
        if (closeButton == null) {
            TextView b = new TextView(this);
            b.setText("\u2715");
            b.setTextColor(Color.WHITE);
            b.setTextSize(TypedValue.COMPLEX_UNIT_SP, 16);
            b.setGravity(Gravity.CENTER);
            GradientDrawable bg = new GradientDrawable();
            bg.setShape(GradientDrawable.RECTANGLE);
            bg.setCornerRadius(8 * d);
            bg.setColor(EmulatorTheme.danger);
            b.setBackground(bg);
            b.setContentDescription("Close emulator");
            b.setOnClickListener(new View.OnClickListener() {
                public void onClick(View v) {
                    finish();
                }
            });
            closeButton = b;
        }
        if (closeButton.getBackground() instanceof GradientDrawable) {
            ((GradientDrawable) closeButton.getBackground()).setStroke(
                    Math.max(1, (int) (1.5f * d)), EmulatorTheme.outlineFor(EmulatorTheme.danger));
        }
        if (closeButton.getParent() instanceof ViewGroup) {
            ((ViewGroup) closeButton.getParent()).removeView(closeButton);
        }
        // DeviceFrame leaves this much room in its log header, so the button never covers Copy, Clear or Full
        int size = (int) (DeviceFrame.CLOSE_BTN_SIZE_DP * d);
        int margin = (int) (DeviceFrame.CLOSE_BTN_MARGIN_DP * d);
        FrameLayout.LayoutParams lp = new FrameLayout.LayoutParams(size, size, Gravity.TOP | Gravity.END);
        lp.setMargins(0, margin, margin, 0);
        content.addView(closeButton, lp);
    }


    @Override
    protected void onCreate(Bundle savedInstanceState) {
        try {
            EmulatorTheme.load(this);
            // the emulator screen is built inside super.onCreate, so the size must be set first
            boolean player = isPlayer();
            if (player) {
                // built APKs hide the action bar; the status bar stays
                setTheme(android.R.style.Theme_Material_NoActionBar);
            }
            DeviceFrame.hideLog = player;
            DeviceFrame.hideKeypad = player && !getIntent().getBooleanExtra(EXTRA_KEYS, true);
            DeviceFrame.centerLandscape = player && getIntent().getBooleanExtra(EXTRA_CENTER, false);
            MicroEmulatorActivity.config.ORIG_DISPLAY_WIDTH = getIntent().getIntExtra(EXTRA_WIDTH, 240);
            MicroEmulatorActivity.config.ORIG_DISPLAY_HEIGHT = getIntent().getIntExtra(EXTRA_HEIGHT, 320);
            super.onCreate(savedInstanceState);
            // a match-screen player without keys always runs in portrait
            if (player && getIntent().getBooleanExtra(EXTRA_AUTO, false)
                    && !getIntent().getBooleanExtra(EXTRA_KEYS, true)) {
                setRequestedOrientation(android.content.pm.ActivityInfo.SCREEN_ORIENTATION_PORTRAIT);
            }
            installLogTee();
            org.microemu.android.media.CameraPreview.activity = this;
            // the FPS readout is for the IDE emulator only; built APKs do not show it
            org.microemu.android.device.ui.FpsMeter.showOverlay = !isPlayer();
            installCrashReporter();
            showLastCrash();
            startMidletFromIntent();
        } catch (Throwable t) {
            launchFailed(t);
        }
    }

    /** Shows and saves any error from the launch setup, so it is visible instead of closing the app. */
    private void launchFailed(Throwable t) {
        String trace = stackTrace(t);
        System.err.println("[IDE] launch failed: " + t);
        System.err.println(trace);
        try {
            OutputStream out = new FileOutputStream(new File(getFilesDir(), CRASH_FILE));
            out.write(("Launch failed\n" + trace + "\n--- game log ---\n" + logText()).getBytes("UTF-8"));
            out.close();
        } catch (Throwable ignored) {
        }
        ThemedDialogs.INSTANCE.style(new AlertDialog.Builder(this)
                .setTitle("Launch failed")
                .setMessage(trace)
                .setPositiveButton("OK", null)
                .show());
    }

    /**
     * The preferred drive folder if it can be created, otherwise this app's own external folder
     * (no permission needed), so the game's saves always have somewhere to go. Logged either way.
     */
    private File driveFolder(String drive, File preferred) {
        if (preferred.isDirectory() || preferred.mkdirs()) {
            System.out.println("[IDE] drive " + drive + ": -> " + preferred.getAbsolutePath());
            return preferred;
        }
        File base = getExternalFilesDir(null);
        File fallback = new File(base != null ? base : getFilesDir(), "fs/" + drive);
        fallback.mkdirs();
        System.out.println("[IDE] drive " + drive + ": cannot create " + preferred.getAbsolutePath()
                + " (allow All files access for this app?), using " + fallback.getAbsolutePath());
        return fallback;
    }

    /** Runs use /sdcard as E: once storage access is granted. */
    private static final int REQ_SDCARD_ACCESS = 4401;
    /** Set when the player chose "Not now" this run, so the question is not asked again until restart. */
    private static boolean sdcardDeclinedThisRun = false;
    private boolean sdcardSettingsPending = false;

    private boolean hasSdcardAccess() {
        if (android.os.Build.VERSION.SDK_INT >= 30) {
            return android.os.Environment.isExternalStorageManager();
        }
        return checkSelfPermission(android.Manifest.permission.READ_EXTERNAL_STORAGE)
                == android.content.pm.PackageManager.PERMISSION_GRANTED
                && checkSelfPermission(android.Manifest.permission.WRITE_EXTERNAL_STORAGE)
                == android.content.pm.PackageManager.PERMISSION_GRANTED;
    }

    private void askSdcardAccess() {
        ThemedDialogs.INSTANCE.style(new AlertDialog.Builder(this)
                .setTitle("Allow E: drive access")
                .setMessage("This game saves to the E: drive, which is the phone's /sdcard.\n\n"
                        + "Allow access to /sdcard? If you say no, E: uses this app's own folder.")
                .setCancelable(false)
                .setPositiveButton("Allow", new android.content.DialogInterface.OnClickListener() {
                    public void onClick(android.content.DialogInterface d, int w) {
                        requestSdcardAccess();
                    }
                })
                .setNegativeButton("Not now", new android.content.DialogInterface.OnClickListener() {
                    public void onClick(android.content.DialogInterface d, int w) {
                        sdcardDeclinedThisRun = true;
                        startMidletFromIntent();
                    }
                })
                .show());
    }

    private void requestSdcardAccess() {
        if (android.os.Build.VERSION.SDK_INT >= 30) {
            sdcardSettingsPending = true;
            startActivity(new Intent(android.provider.Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION,
                    android.net.Uri.parse("package:" + getPackageName())));
        } else {
            requestPermissions(new String[] {
                    android.Manifest.permission.READ_EXTERNAL_STORAGE,
                    android.Manifest.permission.WRITE_EXTERNAL_STORAGE }, REQ_SDCARD_ACCESS);
        }
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] grantResults) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == REQ_SDCARD_ACCESS) {
            // start again: the game now uses /sdcard as E: if access was granted
            if (hasSdcardAccess()) {
                recreate();
            } else {
                sdcardDeclinedThisRun = true;
                startMidletFromIntent();
            }
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        // back from the "All files access" screen
        if (sdcardSettingsPending) {
            sdcardSettingsPending = false;
            if (hasSdcardAccess()) {
                recreate();
            } else {
                sdcardDeclinedThisRun = true;
                startMidletFromIntent();
            }
        }
    }

    private void startMidletFromIntent() {
        final String jar = getIntent().getStringExtra(EXTRA_JAR);
        final String main = getIntent().getStringExtra(EXTRA_MAIN);
        if (jar == null || main == null) {
            Toast.makeText(this, "Missing MIDlet jar or class", Toast.LENGTH_LONG).show();
            return;
        }
        // A build-and-run from Game Maker must start the game immediately: use the
        // private E: folder instead of stopping at the storage permission prompt.
        if (getIntent().getBooleanExtra(EXTRA_SKIP_SDCARD_PROMPT, false)) sdcardDeclinedThisRun = true;
        if (!hasSdcardAccess() && !sdcardDeclinedThisRun) {
            askSdcardAccess();
            return;
        }

        // Same setup the MicroEmulator Android host uses, minus the MIDlet class loader.
        Common common = new Common(getEmulatorContext());
        MIDletBridge.setMicroEmulator(common);
        common.setRecordStoreManager(new AndroidRecordStoreManager(this));
        common.setDevice(new AndroidDevice(getEmulatorContext(), this));
        common.setSuiteName(main);
        // the version and name the game reads with getAppProperty() come from the jar's manifest
        try {
            java.util.jar.JarFile jf = new java.util.jar.JarFile(jar);
            java.util.jar.Manifest mf = jf.getManifest();
            jf.close();
            if (mf != null) {
                common.jad = new org.microemu.util.JadProperties();
                common.jad.getMainAttributes().putAll(mf.getMainAttributes());
                System.out.println("[IDE] MIDlet-Version from jar: " + common.jad.getProperty("MIDlet-Version"));
            }
        } catch (Exception e) {
            System.out.println("[IDE] could not read the jar manifest: " + e);
        }

        // JSR-75 file access: root the file system in this app's own folder
        File fsRoot = new File(getFilesDir(), "fs");
        fsRoot.mkdirs();
        // drive roots: c: and e: are folders under the app data folder (/data/user/0/com.test.j2me/fs/), no permission needed
        File appData = getFilesDir().getParentFile();
        File driveC = new File(appData, "fs/c");
        // E: is the phone's /sdcard once access is granted, in debug runs as well as player APKs
        File driveE = hasSdcardAccess()
                ? android.os.Environment.getExternalStorageDirectory()
                : new File(appData, "fs/e");
        FileSystemFileConnection.driveRoots.put("c", driveFolder("c", driveC).getAbsolutePath());
        FileSystemFileConnection.driveRoots.put("e", driveFolder("e", driveE).getAbsolutePath());
        Map<String, String> fsParams = new HashMap<String, String>();
        fsParams.put(FileSystem.fsRootConfigProperty, fsRoot.getAbsolutePath() + "/");
        fsParams.put(ImplementationInitialization.PARAM_EMULATOR_ID, "MicroEmulator-Android");
        org.microemu.android.media.AndroidAudioPlayer.cacheDir = getCacheDir();
        new FileSystem().registerImplementation(fsParams);

        System.out.println("[IDE] starting " + main + " from " + jar);
        new Thread(new Runnable() {
            public void run() {
                runMidlet(jar, main);
            }
        }, "midlet-main").start();
    }

    private void runMidlet(String jar, String main) {
        try {
            Interp ip = new Interp();
            ip.loadJar(jar);
            final Interp runningInterp = ip;
            MicroEmulatorActivity.resourceResolver = new MicroEmulatorActivity.ResourceResolver() {
                public java.io.InputStream open(String name) throws java.io.IOException {
                    return runningInterp.openResource(name);
                }
            };
            ip.launchMidlet(main);
        } catch (final Throwable t) {
            Throwable real = (t instanceof Model.JavaThrow && ((Model.JavaThrow) t).obj instanceof Throwable)
                    ? (Throwable) ((Model.JavaThrow) t).obj : t;
            final String trace = stackTrace(real);
            Log.e(TAG, "MIDlet failed", real);
            System.err.println("[IDE] MIDlet failed: " + real);
            real.printStackTrace();
            runOnUiThread(new Runnable() {
                public void run() {
                    ThemedDialogs.INSTANCE.style(new AlertDialog.Builder(MidletActivity.this)
                            .setTitle("MIDlet failed")
                            .setMessage(trace)
                            .setPositiveButton("OK", null)
                            .show());
                }
            });
        }
    }

    private boolean isPlayer() {
        return getIntent().getBooleanExtra(EXTRA_PLAYER, false);
    }

    @Override
    public boolean onCreateOptionsMenu(Menu menu) {
        if (!isPlayer()) {
            menu.add(0, MENU_COPY_LOG, 0, "Copy log");
        }
        return true;
    }

    /** Player only: switch between touch only and touch with keys. Takes effect when the app opens again. */
    private void showControlsDialog() {
        ThemedDialogs.INSTANCE.style(new AlertDialog.Builder(this)
                .setTitle("Controls")
                .setItems(new String[] {"Touch only", "Touch + keys"}, new android.content.DialogInterface.OnClickListener() {
                    public void onClick(android.content.DialogInterface dialog, int which) {
                        getSharedPreferences(PLAYER_PREFS, MODE_PRIVATE).edit()
                                .putBoolean(PREF_KEYS, which == 1).apply();
                        Toast.makeText(MidletActivity.this,
                                "Close and open the app again to apply", Toast.LENGTH_LONG).show();
                    }
                })
                .setNegativeButton("Cancel", null)
                .show());
    }

    @Override
    public boolean onOptionsItemSelected(MenuItem item) {
        if (item.getItemId() >= CMD_BASE) {
            SoftkeyRouter.fireIndex(item.getItemId() - CMD_BASE);
            return true;
        }
        if (item.getItemId() == MENU_COPY_LOG) {
            copyLog();
            return true;
        }
        if (item.getItemId() == MENU_CONTROLS) {
            showControlsDialog();
            return true;
        }
        return super.onOptionsItemSelected(item);
    }

    private void copyLog() {
        ClipboardManager cm = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
        if (cm == null) {
            Toast.makeText(this, "Clipboard not available", Toast.LENGTH_SHORT).show();
            return;
        }
        cm.setPrimaryClip(ClipData.newPlainText("MIDlet log", logText()));
        Toast.makeText(this, "Log copied", Toast.LENGTH_SHORT).show();
    }

    private String logText() {
        return RunLog.text();
    }

    /** Sends System.out and System.err to the original stream and keeps a copy for "Copy log". */
    private void installLogTee() {
        System.setOut(new PrintStream(new TeeStream(System.out), true));
        System.setErr(new PrintStream(new TeeStream(System.err), true));
    }

    /** Saves the trace and log of an uncaught exception, then lets Android handle it as usual. */
    private void installCrashReporter() {
        final Thread.UncaughtExceptionHandler previous = Thread.getDefaultUncaughtExceptionHandler();
        Thread.setDefaultUncaughtExceptionHandler(new Thread.UncaughtExceptionHandler() {
            public void uncaughtException(Thread t, Throwable e) {
                try {
                    OutputStream out = new FileOutputStream(new File(getFilesDir(), CRASH_FILE));
                    out.write(("Thread: " + t.getName() + "\n" + stackTrace(e)
                            + "\n--- game log ---\n" + logText()).getBytes("UTF-8"));
                    out.close();
                } catch (Throwable ignored) {
                    // nothing more can be done in a dying process
                }
                if (previous != null) {
                    previous.uncaughtException(t, e);
                }
            }
        });
    }

    private void showLastCrash() {
        File f = new File(getFilesDir(), CRASH_FILE);
        if (!f.exists()) {
            return;
        }
        String text;
        try {
            InputStream in = new FileInputStream(f);
            ByteArrayOutputStream bytes = new ByteArrayOutputStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = in.read(buf)) > 0) {
                bytes.write(buf, 0, n);
            }
            in.close();
            text = new String(bytes.toByteArray(), "UTF-8");
        } catch (Exception e) {
            text = "Could not read crash file: " + e;
        }
        f.delete();
        if (text.length() > 6000) {
            text = text.substring(0, 6000) + "\n...";
        }
        ThemedDialogs.INSTANCE.style(new AlertDialog.Builder(this)
                .setTitle("Last crash")
                .setMessage(text)
                .setPositiveButton("OK", null)
                .show());
    }

    private final class TeeStream extends OutputStream {
        private final PrintStream original;

        TeeStream(PrintStream original) {
            this.original = original;
        }

        @Override
        public void write(int b) {
            write(new byte[] { (byte) b }, 0, 1);
        }

        @Override
        public void write(byte[] b, int off, int len) {
            original.write(b, off, len);
            RunLog.append(new String(b, off, len));
        }
    }

    private static String stackTrace(Throwable t) {
        StringWriter sw = new StringWriter();
        t.printStackTrace(new PrintWriter(sw));
        return sw.toString();
    }

    /**
     * Leaving the emulator (Back, Exit or the task closing) clears its debug log, so the next run starts
     * clean. A crash report saved for the next launch is kept.
     */
    /**
     * A match-screen player keeps its game running and changes the emulated screen to the phone's new
     * size, so the screen follows rotation.
     */
    @Override
    public void onConfigurationChanged(android.content.res.Configuration newConfig) {
        // with keys, landscape keeps the screen size, so the keys stay visible
        boolean keepInLandscape = getIntent().getBooleanExtra(EXTRA_KEYS, true)
                && newConfig.orientation == android.content.res.Configuration.ORIENTATION_LANDSCAPE;
        if (isPlayer() && getIntent().getBooleanExtra(EXTRA_AUTO, false) && !keepInLandscape) {
            android.util.DisplayMetrics d = getResources().getDisplayMetrics();
            int w = (int) (d.widthPixels / d.density);
            int h = (int) (d.heightPixels / d.density);
            if (getIntent().getBooleanExtra(EXTRA_MATCH_HEIGHT, false)) {
                // scale the phone (portrait) down to the chosen width; the height keeps the phone's proportions
                int shortSide = Math.min(w, h);
                int longSide = Math.max(w, h);
                w = MicroEmulatorActivity.config.ORIG_DISPLAY_WIDTH;
                if (shortSide > 0) {
                    h = Math.round(w * (float) longSide / shortSide);
                }
            }
            if (w != MicroEmulatorActivity.config.ORIG_DISPLAY_WIDTH
                    || h != MicroEmulatorActivity.config.ORIG_DISPLAY_HEIGHT) {
                MicroEmulatorActivity.config.ORIG_DISPLAY_WIDTH = w;
                MicroEmulatorActivity.config.ORIG_DISPLAY_HEIGHT = h;
                org.microemu.android.device.ui.DeviceFrame frame = org.microemu.android.device.ui.DeviceFrame.latest;
                if (frame != null) {
                    frame.resizeScreen(w, h);
                }
                System.out.println("[IDE] screen follows rotation: " + w + "x" + h);
            }
        }
        super.onConfigurationChanged(newConfig);
    }

    @Override
    protected void onDestroy() {
        org.microemu.android.media.CameraPreview.release();
        if (isFinishing()) {
            RunLog.clear();
        }
        super.onDestroy();
    }

    /**
     * A physical keyboard drives the emulated phone keypad (digits, * and #, arrows or WASD, Enter/Space
     * for fire, Q/E or F1/F2 for the softkeys). Back and Menu keep their own handling.
     */
    @Override
    public boolean dispatchKeyEvent(KeyEvent event) {
        int keyCode = event.getKeyCode();
        if (keyCode != KeyEvent.KEYCODE_BACK && keyCode != KeyEvent.KEYCODE_MENU) {
            View content = getContentView();
            if (content instanceof DeviceFrame && ((DeviceFrame) content).onKeyboardEvent(event)) {
                return true;
            }
        }
        return super.dispatchKeyEvent(event);
    }

    /** Hardware Back runs the screen's back/cancel/exit command; otherwise it leaves the game. */
    @Override
    public boolean onKeyDown(int keyCode, KeyEvent event) {
        if (keyCode == KeyEvent.KEYCODE_BACK) {
            AndroidCommandUI cmd = SoftkeyRouter.backCommand(SoftkeyRouter.currentUi());
            if (cmd != null) {
                backConsumed = true;
                SoftkeyRouter.fire(cmd);
                return true;
            }
        }
        if (keyCode == KeyEvent.KEYCODE_MENU) {
            openOptionsMenu();
            return true;
        }
        org.microemu.android.device.ui.DeviceFrame.logKey("hw down", keyCode);
        return super.onKeyDown(keyCode, event);
    }

    @Override
    public boolean onKeyUp(int keyCode, KeyEvent event) {
        if (keyCode == KeyEvent.KEYCODE_BACK && backConsumed) {
            backConsumed = false;
            return true;
        }
        org.microemu.android.device.ui.DeviceFrame.logKey("hw up", keyCode);
        return super.onKeyUp(keyCode, event);
    }

    /** Menu lists the current screen's commands, plus the log copy item. */
    @Override
    public boolean onPrepareOptionsMenu(Menu menu) {
        menu.clear();
        if (isPlayer()) {
            if (!getIntent().getBooleanExtra(EXTRA_FIXED, false)) {
                menu.add(0, MENU_CONTROLS, 0, "Controls");
            }
        } else {
            menu.add(0, MENU_COPY_LOG, 0, "Copy log");
        }
        AndroidDisplayableUI ui = SoftkeyRouter.currentUi();
        if (ui != null) {
            List<AndroidCommandUI> cmds = ui.getCommandsUI();
            for (int i = 0; i < cmds.size(); i++) {
                menu.add(0, CMD_BASE + i, 0, cmds.get(i).getCommand().getLabel());
            }
        }
        return true;
    }
}
