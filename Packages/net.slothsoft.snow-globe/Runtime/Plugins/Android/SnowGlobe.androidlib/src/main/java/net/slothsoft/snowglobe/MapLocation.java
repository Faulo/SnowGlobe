package net.slothsoft.snowglobe;

import android.Manifest;
import android.content.Context;
import android.content.pm.PackageManager;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.os.Bundle;
import android.os.Looper;

// The foreground Unity session owns one subscription across the menu and map.
public final class MapLocation implements LocationListener {
    private static final long INTERVAL_MS = 10_000;
    private static final double[] UNCHANGED = new double[0];
    private final LocationManager manager;
    private Location latest;
    private boolean changed;
    private boolean stopped;

    public MapLocation(Context context) {
        manager = context.getSystemService(LocationManager.class);
        if (manager == null) {
            return;
        }
        if (context.checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED) {
            listen(LocationManager.GPS_PROVIDER);
        }
        listen(LocationManager.NETWORK_PROVIDER);
    }

    private void listen(String provider) {
        try {
            // Keep the registration when location is switched off and back on.
            manager.requestLocationUpdates(provider, INTERVAL_MS, 0f, this, Looper.getMainLooper());
            Location known = manager.getLastKnownLocation(provider);
            if (known != null) {
                onLocationChanged(known);
            }
        } catch (IllegalArgumentException | SecurityException ignored) {
            // A provider can be absent or permission can change during registration.
        }
    }

    @Override
    public synchronized void onLocationChanged(Location fix) {
        if (stopped || !fix.hasAccuracy()) {
            return;
        }
        if (latest != null) {
            long elapsed = fix.getElapsedRealtimeNanos() - latest.getElapsedRealtimeNanos();
            if (elapsed < 0 || (elapsed < INTERVAL_MS * 1_000_000L && fix.getAccuracy() > latest.getAccuracy())) {
                return;
            }
        }
        latest = fix;
        changed = true;
    }

    // Only marshal fresh values across JNI. Callbacks run on Android's main looper.
    public synchronized double[] take() {
        if (!changed) {
            return UNCHANGED;
        }
        changed = false;
        return new double[] {latest.getLatitude(), latest.getLongitude(), latest.getAccuracy(), latest.getTime()};
    }

    public void stop() {
        synchronized (this) {
            stopped = true;
        }
        if (manager != null) {
            manager.removeUpdates(this);
        }
    }

    // Android 7–10 require all three callbacks.
    @Override public void onProviderEnabled(String provider) {}
    @Override public void onProviderDisabled(String provider) {}
    @SuppressWarnings("deprecation")
    @Override public void onStatusChanged(String provider, int status, Bundle extras) {}
}
