package net.slothsoft.snowglobe;

import android.Manifest;
import android.content.Context;
import android.content.pm.PackageManager;
import android.location.Location;
import android.location.LocationManager;
import android.os.CancellationSignal;

import androidx.core.content.ContextCompat;
import androidx.core.location.LocationManagerCompat;

import java.util.concurrent.Executor;

// One request per tap. Unity reads the result on its main thread.
public final class MapLocation {
    private final CancellationSignal gpsRequest = new CancellationSignal();
    private final CancellationSignal networkRequest = new CancellationSignal();
    private volatile double[] result = new double[0];
    private int pending;
    private Location best;

    public MapLocation(Context context) {
        LocationManager manager = context.getSystemService(LocationManager.class);
        boolean precise = context.checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED;
        boolean gps = precise && manager.isProviderEnabled(LocationManager.GPS_PROVIDER);
        boolean network = manager.isProviderEnabled(LocationManager.NETWORK_PROVIDER);
        pending = (gps ? 1 : 0) + (network ? 1 : 0);
        if (pending == 0) {
            result = new double[] {-1};
            return;
        }
        Executor executor = ContextCompat.getMainExecutor(context);
        try {
            if (gps) {
                LocationManagerCompat.getCurrentLocation(manager, LocationManager.GPS_PROVIDER, gpsRequest, executor, this::accept);
            }
            if (network) {
                LocationManagerCompat.getCurrentLocation(manager, LocationManager.NETWORK_PROVIDER, networkRequest, executor, this::accept);
            }
        } catch (RuntimeException error) {
            cancel();
            throw error;
        }
    }

    private void accept(Location fix) {
        if (fix != null && (best == null || fix.getAccuracy() < best.getAccuracy())) {
            best = fix;
        }
        pending--;
        if (pending == 0 || (best != null && best.getAccuracy() <= 50)) {
            result = best == null ? new double[] {0} : new double[] {best.getLatitude(), best.getLongitude(), best.getAccuracy()};
        }
    }

    public double[] getResult() {
        return result;
    }

    public void cancel() {
        gpsRequest.cancel();
        networkRequest.cancel();
    }
}
