package net.slothsoft.snowglobe.updates;

import java.io.EOFException;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.ProtocolException;
import java.util.function.BooleanSupplier;
import java.util.function.Consumer;
import java.util.function.IntConsumer;

final class ApkTransfer {
    private ApkTransfer() {
    }

    static void download(HttpURLConnection connection, File file, long size, String tag, Consumer<String> saveTag,
                         BooleanSupplier stopped, IntConsumer onProgress) throws IOException {
        long offset = file.length();
        if (offset == size) {
            return;
        }
        boolean resume = offset > 0 && offset < size && tag != null && tag.startsWith("\"") && tag.endsWith("\"");
        connection.setInstanceFollowRedirects(false);
        connection.setConnectTimeout(20000);
        connection.setReadTimeout(30000);
        connection.setRequestProperty("Accept-Encoding", "identity");
        if (resume) {
            connection.setRequestProperty("Range", "bytes=" + offset + "-");
            connection.setRequestProperty("If-Range", tag);
        }

        int code = connection.getResponseCode();
        String etag = connection.getHeaderField("ETag");
        if (code == HttpURLConnection.HTTP_PARTIAL) {
            String range = "bytes " + offset + "-" + (size - 1) + "/" + size;
            if (!resume || !tag.equals(etag) || !range.equals(connection.getHeaderField("Content-Range"))) {
                throw new ProtocolException("Unexpected partial APK");
            }
        } else if (code == HttpURLConnection.HTTP_OK) {
            // The server can return a complete replacement if If-Range did not match.
            offset = 0;
        } else if (code == 408 || code == 429 || code >= 500) {
            throw new IOException("Temporary HTTP error " + code);
        } else {
            throw new ProtocolException("Unexpected HTTP status " + code);
        }

        try (InputStream input = connection.getInputStream();
             FileOutputStream output = new FileOutputStream(file, offset > 0)) {
            if (offset == 0) {
                saveTag.accept(etag);
            }
            byte[] buffer = new byte[65536];
            int count;
            while (!stopped.getAsBoolean() && (count = input.read(buffer)) != -1) {
                if (count > size - offset) {
                    throw new ProtocolException("APK exceeds expected size");
                }
                output.write(buffer, 0, count);
                offset += count;
                onProgress.accept((int) (100.0 * offset / size));
            }
            if (offset != size) {
                throw new EOFException("Incomplete APK");
            }
        }
    }
}
