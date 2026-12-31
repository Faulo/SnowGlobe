package net.slothsoft.snowglobe.updates;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import android.content.pm.PackageManager;
import android.content.pm.Signature;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;

import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.OutputStream;
import java.util.Arrays;

public final class Installer extends BroadcastReceiver {
    private static final String BUILD = "net.slothsoft.snowglobe.build";
    private static volatile String status = "idle";

    public static String installedBuild(Activity activity) throws PackageManager.NameNotFoundException {
        return activity.getPackageManager().getApplicationInfo(activity.getPackageName(), PackageManager.GET_META_DATA)
            .metaData.getString(BUILD);
    }

    public static String downloadPath(Activity activity) {
        return new File(activity.getCacheDir(), "SnowGlobe.apk").getAbsolutePath();
    }

    public static boolean canInstall(Activity activity) {
        return Build.VERSION.SDK_INT < 26 || activity.getPackageManager().canRequestPackageInstalls();
    }

    public static void openSettings(Activity activity) {
        activity.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
            Uri.parse("package:" + activity.getPackageName())));
    }

    public static String getStatus() {
        return status;
    }

    public static void install(Activity activity, String expectedBuild, long size) {
        status = "checking";
        Context context = activity.getApplicationContext();
        File file = new File(downloadPath(activity));
        new Thread(() -> {
            try {
                if (file.length() != size || !matches(context, file, expectedBuild)) {
                    status = "rejected";
                    return;
                }
                submit(context, file);
            } catch (Exception e) {
                status = "failed";
            } finally {
                file.delete();
            }
        }, "SnowGlobe installer").start();
    }

    @SuppressWarnings("deprecation")
    private static boolean matches(Context context, File file, String expectedBuild) throws PackageManager.NameNotFoundException {
        PackageManager manager = context.getPackageManager();
        int flags = Build.VERSION.SDK_INT >= 28 ? PackageManager.GET_SIGNING_CERTIFICATES : PackageManager.GET_SIGNATURES;
        PackageInfo installed = manager.getPackageInfo(context.getPackageName(), flags);
        PackageInfo apk = manager.getPackageArchiveInfo(file.getAbsolutePath(), flags | PackageManager.GET_META_DATA);
        Signature[] current = signers(installed);
        return apk != null && installed.packageName.equals(apk.packageName)
            && (Build.VERSION.SDK_INT >= 28 ? apk.getLongVersionCode() : apk.versionCode) == 1
            && apk.applicationInfo.metaData != null && expectedBuild.equals(apk.applicationInfo.metaData.getString(BUILD))
            && current != null && current.length == 1 && Arrays.equals(current, signers(apk));
    }

    @SuppressWarnings("deprecation")
    private static Signature[] signers(PackageInfo info) {
        if (Build.VERSION.SDK_INT >= 28) {
            return info.signingInfo == null ? null : info.signingInfo.getApkContentsSigners();
        }
        return info.signatures;
    }

    private static void submit(Context context, File file) throws IOException {
        PackageInstaller installer = context.getPackageManager().getPackageInstaller();
        PackageInstaller.SessionParams params = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        params.setAppPackageName(context.getPackageName());
        params.setSize(file.length());
        int id = installer.createSession(params);
        try (PackageInstaller.Session session = installer.openSession(id)) {
            try (FileInputStream input = new FileInputStream(file);
                 OutputStream output = session.openWrite("base.apk", 0, file.length())) {
                byte[] buffer = new byte[65536];
                int count;
                while ((count = input.read(buffer)) != -1) {
                    output.write(buffer, 0, count);
                }
                session.fsync(output);
            }
            // Android fills in the result and confirmation intent on this private callback.
            int flags = Build.VERSION.SDK_INT >= 31 ? PendingIntent.FLAG_MUTABLE : 0;
            Intent callback = new Intent(context, Installer.class);
            status = "installing";
            session.commit(PendingIntent.getBroadcast(context, id, callback, flags).getIntentSender());
        } catch (IOException | RuntimeException e) {
            installer.abandonSession(id);
            throw e;
        }
    }

    @Override
    public void onReceive(Context context, Intent intent) {
        switch (intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE)) {
            case PackageInstaller.STATUS_PENDING_USER_ACTION:
                Intent confirmation = Build.VERSION.SDK_INT >= 33
                    ? intent.getParcelableExtra(Intent.EXTRA_INTENT, Intent.class)
                    : intent.getParcelableExtra(Intent.EXTRA_INTENT);
                try {
                    context.startActivity(confirmation.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
                } catch (RuntimeException e) {
                    status = "failed";
                }
                break;
            case PackageInstaller.STATUS_SUCCESS:
                status = "installed";
                break;
            case PackageInstaller.STATUS_FAILURE_ABORTED:
                status = "cancelled";
                break;
            default:
                status = "failed";
        }
    }
}
