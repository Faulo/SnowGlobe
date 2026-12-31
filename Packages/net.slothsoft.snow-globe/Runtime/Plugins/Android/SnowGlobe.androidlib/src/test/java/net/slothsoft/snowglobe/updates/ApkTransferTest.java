package net.slothsoft.snowglobe.updates;

import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

import java.io.ByteArrayInputStream;
import java.io.EOFException;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.ProtocolException;
import java.nio.file.Files;

import static org.junit.Assert.*;

public class ApkTransferTest {
    @Rule public TemporaryFolder folder = new TemporaryFolder();
    private String tag;
    private static final String VERSION = "\"first\"";

    private void run(File file, HttpURLConnection connection) throws IOException {
        ApkTransfer.download(connection, file, 4, tag, value -> tag = value, () -> false, percent -> {});
    }

    @Test
    public void resumesInterruptedDownloadWithStrongValidator() throws IOException {
        File file = folder.newFile();
        assertThrows(EOFException.class, () -> run(file, response(200, VERSION, null, new byte[]{1, 2})));
        HttpURLConnection next = response(206, VERSION, "bytes 2-3/4", new byte[]{3, 4});
        run(file, next);
        assertEquals("bytes=2-", next.getRequestProperty("Range"));
        assertEquals(VERSION, next.getRequestProperty("If-Range"));
        assertArrayEquals(new byte[]{1, 2, 3, 4}, Files.readAllBytes(file.toPath()));
    }

    @Test
    public void replacesPartialFileWhenServerSendsFullResponse() throws IOException {
        File file = folder.newFile();
        assertThrows(EOFException.class, () -> run(file, response(200, VERSION, null, new byte[]{9})));
        byte[] replacement = {1, 2, 3, 4};
        run(file, response(200, "\"second\"", null, replacement));
        assertArrayEquals(replacement, Files.readAllBytes(file.toPath()));
        assertEquals("\"second\"", tag);
    }

    @Test
    public void ignoresWeakValidator() throws IOException {
        File file = folder.newFile();
        assertThrows(EOFException.class, () -> run(file, response(200, "W/" + VERSION, null, new byte[]{9})));
        HttpURLConnection next = response(200, VERSION, null, new byte[4]);
        run(file, next);
        assertNull(next.getRequestProperty("Range"));
    }

    @Test
    public void refusesInvalidRangesAndChangedValidators() throws IOException {
        File file = folder.newFile();
        assertThrows(EOFException.class, () -> run(file, response(200, VERSION, null, new byte[]{1})));
        assertThrows(ProtocolException.class, () -> run(file, response(206, VERSION, "bytes 0-3/4", new byte[4])));
        assertThrows(ProtocolException.class, () -> run(file, response(206, "\"changed\"", "bytes 1-3/4", new byte[3])));
        assertEquals(1, file.length());
    }

    @Test
    public void rejectsRedirectAndOversizedResponse() throws IOException {
        File file = folder.newFile();
        HttpURLConnection redirect = response(302, VERSION, null, new byte[4]);
        assertThrows(ProtocolException.class, () -> run(file, redirect));
        assertFalse(redirect.getInstanceFollowRedirects());
        assertThrows(ProtocolException.class, () -> run(file, response(200, VERSION, null, new byte[5])));
        assertEquals(0, file.length());
    }

    private static HttpURLConnection response(int code, String etag, String range, byte[] body) {
        return new HttpURLConnection(null) {
            public int getResponseCode() { return code; }
            public String getHeaderField(String key) { return "ETag".equals(key) ? etag : range; }
            public InputStream getInputStream() { return new ByteArrayInputStream(body); }
            public void connect() {}
            public void disconnect() {}
            public boolean usingProxy() { return false; }
        };
    }
}
