package com.avringames.diagnostics;

import android.app.Activity;
import android.app.ActivityManager;
import android.app.ApplicationExitInfo;
import android.os.Build;
import android.os.Process;
import java.io.*;
import java.util.List;

public final class CrashRecorder {
    private static boolean installed;

    public static synchronized void install(final Activity activity, String path) throws IOException {
        if (installed) return;
        installed = true;
        final File folder = new File(path);
        rotate(folder, "android-current.txt", "android-previous.txt");
        rotate(folder, "java-crash-current.txt", "java-crash-previous.txt");
        final Thread.UncaughtExceptionHandler previous = Thread.getDefaultUncaughtExceptionHandler();
        Thread.setDefaultUncaughtExceptionHandler((thread, error) -> {
            try (PrintWriter out = new PrintWriter(new FileOutputStream(new File(folder, "java-crash-current.txt"), true))) {
                out.println("UTC milliseconds=" + System.currentTimeMillis() + " thread=" + thread.getName());
                error.printStackTrace(out);
                out.flush();
            } catch (Throwable ignored) {
            } finally {
                // Preserve Android/Unity's normal crash reporting and termination.
                if (previous != null) previous.uncaughtException(thread, error);
                else { Process.killProcess(Process.myPid()); System.exit(10); }
            }
        });

        Thread collector = new Thread(() -> {
            java.lang.Process logcat = null;
            try {
                logcat = new ProcessBuilder("logcat", "-v", "threadtime", "--pid=" + Process.myPid())
                    .redirectErrorStream(true).start();
                try (BufferedReader input = new BufferedReader(new InputStreamReader(logcat.getInputStream()));
                     PrintWriter out = new PrintWriter(new FileOutputStream(new File(folder, "android-current.txt")), true)) {
                    String line;
                    long size = 0;
                    while ((line = input.readLine()) != null) {
                        out.println(line);
                        size += line.length() * 2L;
                        if (size > 8 * 1024 * 1024) {
                            out.println("Logcat capture limit reached; Java crash handler remains active.");
                            break;
                        }
                    }
                }
            } catch (Throwable error) {
                try (PrintWriter out = new PrintWriter(new FileOutputStream(new File(folder, "android-current.txt"), true))) {
                    error.printStackTrace(out);
                } catch (Throwable ignored) {}
            } finally { if (logcat != null) logcat.destroy(); }
        }, "CrashLogcatRecorder");
        collector.setDaemon(true);
        collector.start();

        Thread history = new Thread(() -> recordExitHistory(activity, folder), "CrashExitHistory");
        history.setDaemon(true);
        history.start();
    }

    private static void rotate(File folder, String current, String previous) throws IOException {
        File source = new File(folder, current);
        if (!source.exists()) return;
        File target = new File(folder, previous);
        if (target.exists() && !target.delete()) throw new IOException("Cannot rotate " + target);
        if (!source.renameTo(target)) throw new IOException("Cannot rotate " + source);
    }

    private static void recordExitHistory(Activity activity, File folder) {
        try (PrintWriter out = new PrintWriter(new FileOutputStream(new File(folder, "android-exit-history.txt")))) {
            if (Build.VERSION.SDK_INT < 30) { out.println("OS exit history requires Android 11 or newer."); return; }
            ActivityManager manager = (ActivityManager) activity.getSystemService(Activity.ACTIVITY_SERVICE);
            List<ApplicationExitInfo> exits = manager.getHistoricalProcessExitReasons(activity.getPackageName(), 0, 5);
            for (ApplicationExitInfo exit : exits) {
                out.println("timestamp=" + exit.getTimestamp() + " reason=" + exit.getReason() +
                    " status=" + exit.getStatus() + " process=" + exit.getProcessName());
                out.println("description=" + exit.getDescription());
                out.flush();
                try (InputStream trace = exit.getTraceInputStream()) {
                    if (trace == null) continue;
                    byte[] buffer = new byte[4096];
                    int count, total = 0;
                    while (total < 512 * 1024 && (count = trace.read(buffer)) != -1) {
                        out.write(new String(buffer, 0, count, java.nio.charset.StandardCharsets.UTF_8));
                        total += count;
                    }
                } catch (Throwable error) { out.println("Trace unavailable: " + error); }
            }
            if (exits.isEmpty()) out.println("No previous OS exit records.");
        } catch (Throwable ignored) {}
    }
}
