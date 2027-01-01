package net.slothsoft.snowglobe.updates;

import android.Manifest;
import android.app.Activity;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.SystemClock;

import androidx.work.Constraints;
import androidx.work.Data;
import androidx.work.ExistingWorkPolicy;
import androidx.work.NetworkType;
import androidx.work.OneTimeWorkRequest;
import androidx.work.OutOfQuotaPolicy;
import androidx.work.WorkInfo;
import androidx.work.WorkManager;
import androidx.work.Worker;
import androidx.work.WorkerParameters;

import java.io.File;
import java.io.IOException;
import java.net.HttpURLConnection;
import java.net.ProtocolException;
import java.net.URL;
import java.text.MessageFormat;
import java.util.UUID;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;

public final class UpdateDownload extends Worker {
    private static final String NAME = "snowglobe-update";
    private static final int NOTICE = 42;
    private static Future<WorkInfo> query;
    private final SharedPreferences transfer;
    private long nextNotice;

    public UpdateDownload(Context context, WorkerParameters parameters) {
        super(context, parameters);
        transfer = preferences(context);
    }

    private static SharedPreferences preferences(Context context) {
        return context.getSharedPreferences(NAME, Context.MODE_PRIVATE);
    }

    private static File apk(Context context, String id) {
        return new File(context.getNoBackupFilesDir(), id + ".apk");
    }

    public static void start(Activity activity, String target, String url, long size,
            String channel, String title, String progress, String install, String retry, String failed) throws PackageManager.NameNotFoundException {
        SharedPreferences settings = activity.getSharedPreferences("notifications", Context.MODE_PRIVATE);
        if (Build.VERSION.SDK_INT >= 33 && activity.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)
                != PackageManager.PERMISSION_GRANTED && !settings.getBoolean("asked", false)) {
            settings.edit().putBoolean("asked", true).apply();
            activity.runOnUiThread(() -> activity.requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS}, NOTICE));
        }
        OneTimeWorkRequest.Builder builder = new OneTimeWorkRequest.Builder(UpdateDownload.class)
            .setInputData(new Data.Builder()
                .putString("channel", channel).putString("title", title).putString("progress", progress)
                .putString("install", install).putString("retry", retry).putString("failed", failed).build())
            .setConstraints(new Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
            .keepResultsForAtLeast(30, TimeUnit.DAYS);
        if (Build.VERSION.SDK_INT >= 31) {
            builder.setExpedited(OutOfQuotaPolicy.RUN_AS_NON_EXPEDITED_WORK_REQUEST);
        }
        OneTimeWorkRequest work = builder.build();
        preferences(activity).edit().clear()
            .putString("id", work.getId().toString()).putString("source", Installer.installedBuild(activity))
            .putString("target", target).putString("url", url).putLong("size", size).apply();
        query = null;
        WorkManager.getInstance(activity).enqueueUniqueWork(NAME, ExistingWorkPolicy.REPLACE, work);
    }

    public static String pending(Activity activity) throws PackageManager.NameNotFoundException {
        SharedPreferences current = preferences(activity);
        if (current.contains("id") && !Installer.installedBuild(activity).equals(current.getString("source", ""))) {
            cancel(activity);
        }
        return current.getString("target", "");
    }

    // Poll the previous asynchronous query. Never wait for WorkManager's database on Unity's thread.
    public static int progress(Activity activity) throws Exception {
        SharedPreferences current = preferences(activity);
        String id = current.getString("id", null);
        if (id == null) {
            return -2;
        }
        WorkInfo info = null;
        if (query != null && query.isDone()) {
            info = query.get();
            query = null;
            if (info == null || info.getState() == WorkInfo.State.FAILED || info.getState() == WorkInfo.State.CANCELLED) {
                return -2;
            }
            if (info.getState() == WorkInfo.State.SUCCEEDED) {
                return 100;
            }
        }
        if (query == null) {
            query = WorkManager.getInstance(activity).getWorkInfoById(UUID.fromString(id));
        }
        if (info == null || info.getState() != WorkInfo.State.RUNNING) {
            return -1;
        }
        return Math.min(99, (int) (100.0 * apk(activity, id).length() / current.getLong("size", 1)));
    }

    public static void cancel(Activity activity) {
        String id = preferences(activity).getString("id", null);
        if (id != null) {
            clear(activity);
            WorkManager.getInstance(activity).cancelWorkById(UUID.fromString(id));
            apk(activity, id).delete();
        }
    }

    public static void install(Activity activity) {
        SharedPreferences current = preferences(activity);
        File file = apk(activity, current.getString("id", ""));
        String target = current.getString("target", "");
        long size = current.getLong("size", 0);
        clear(activity);
        Installer.install(activity, file, target, size);
    }

    private static synchronized void clear(Context context) {
        preferences(context).edit().clear().apply();
        query = null;
        context.getSystemService(NotificationManager.class).cancel(NOTICE);
    }

    private boolean active() {
        return !isStopped() && getId().toString().equals(transfer.getString("id", null));
    }

    @Override
    public Result doWork() {
        Context context = getApplicationContext();
        File file = apk(context, getId().toString());
        HttpURLConnection connection = null;
        try {
            if (!active()) {
                return Result.failure();
            }
            URL url = new URL(transfer.getString("url", ""));
            long size = transfer.getLong("size", 0);
            if (!"https".equals(url.getProtocol()) || !"daniel-schulz.slothsoft.net".equals(url.getAuthority())
                    || size <= 0 || !Installer.installedBuild(context).equals(transfer.getString("source", ""))) {
                throw new ProtocolException("Invalid update");
            }
            connection = (HttpURLConnection) url.openConnection();
            notifyProgress(Math.min(99, (int) (100.0 * file.length() / size)));
            ApkTransfer.download(connection, file, size, transfer.getString("etag", null), this::saveTag,
                () -> !active(), percent -> notifyProgress(Math.min(99, percent)));
            if (active()) {
                notifyProgress(100);
                return Result.success();
            }
        } catch (IOException | PackageManager.NameNotFoundException e) {
            if (e instanceof IOException && !(e instanceof ProtocolException) && getRunAttemptCount() < 4) {
                notifyProgress(-1);
                return Result.retry();
            }
            notifyProgress(-2);
        } finally {
            if (connection != null) {
                connection.disconnect();
            }
            if (!getId().toString().equals(transfer.getString("id", null))) {
                file.delete();
            }
        }
        if (!isStopped()) {
            file.delete();
        }
        return Result.failure();
    }

    private void saveTag(String tag) {
        synchronized (UpdateDownload.class) {
            if (active()) {
                transfer.edit().putString("etag", tag).apply();
            }
        }
    }

    @SuppressWarnings("deprecation")
    private void notifyProgress(int percent) {
        long now = SystemClock.elapsedRealtime();
        if (percent >= 0 && percent < 100 && now < nextNotice) {
            return;
        }
        nextNotice = now + 1000;
        Context context = getApplicationContext();
        NotificationManager manager = context.getSystemService(NotificationManager.class);
        if (!manager.areNotificationsEnabled()) {
            return;
        }
        Data labels = getInputData();
        Notification.Builder builder;
        if (Build.VERSION.SDK_INT >= 26) {
            manager.createNotificationChannel(new NotificationChannel(NAME, labels.getString("channel"), NotificationManager.IMPORTANCE_LOW));
            builder = new Notification.Builder(context, NAME);
        } else {
            builder = new Notification.Builder(context);
        }
        Intent launch = context.getPackageManager().getLaunchIntentForPackage(context.getPackageName());
        PendingIntent open = PendingIntent.getActivity(context, 0, launch, PendingIntent.FLAG_IMMUTABLE);
        boolean done = percent == 100 || percent == -2;
        String message;
        if (percent == 100) {
            message = labels.getString("install");
        } else if (percent == -1) {
            message = labels.getString("retry");
        } else if (percent == -2) {
            message = labels.getString("failed");
        } else {
            message = MessageFormat.format(labels.getString("progress"), percent);
        }
        builder.setSmallIcon(done ? android.R.drawable.stat_sys_download_done : android.R.drawable.stat_sys_download)
            .setContentTitle(labels.getString("title"))
            .setContentText(message).setContentIntent(open).setOnlyAlertOnce(true).setOngoing(!done).setAutoCancel(done);
        if (!done) {
            builder.setProgress(100, Math.max(0, percent), percent < 0);
        }
        synchronized (UpdateDownload.class) {
            if (active()) {
                try {
                    manager.notify(NOTICE, builder.build());
                } catch (SecurityException ignored) {
                    // Revoking notifications must not interrupt a download.
                }
            }
        }
    }
}
