package com.noddsay.backend.camera;

import java.io.*;
import java.nio.ByteBuffer;
import java.nio.charset.*;
import java.nio.file.*;
import java.security.MessageDigest;
import java.time.Instant;
import java.util.*;
import java.util.zip.GZIPInputStream;
import com.noddsay.backend.game.GameSupport;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import static com.noddsay.backend.game.GameSupport.error;

@Component
public class CameraLogStorage {
    public static final int MAX_BYTES = 5 * 1024 * 1024;
    public static final int MAX_EXPANDED_BYTES = 50 * 1024 * 1024;
    public static final String CSV_HEADER = "t,kind,slot,present,verdict,tracking,row,bowHit,nose,torso,scale,upright,moves,pFwd,pBack,pNone,sdy,sdz,smile";
    private final Path root;
    private final long quotaBytes, minFreeBytes;
    private final GameSupport g;

    public CameraLogStorage(GameSupport g,
            @Value("${app.camera-logs.directory:./var/camera-logs}") String directory,
            @Value("${app.camera-logs.quota-bytes:10737418240}") long quotaBytes,
            @Value("${app.camera-logs.min-free-bytes:5368709120}") long minFreeBytes) {
        this.g = g; this.root = Path.of(directory).toAbsolutePath().normalize();
        this.quotaBytes = quotaBytes; this.minFreeBytes = minFreeBytes;
        if (quotaBytes < MAX_BYTES || minFreeBytes < 0) throw new IllegalArgumentException("Invalid camera storage limits");
    }

    public String validate(UUID eventId, byte[] bytes) {
        if (bytes.length > MAX_BYTES) throw error(413, "PAYLOAD_TOO_LARGE");
        if (bytes.length == 0) throw error(400, "INVALID_CAMERA_LOG");
        try (var in = new GZIPInputStream(new ByteArrayInputStream(bytes))) {
            // Verify CRC/truncation and cap expansion without holding the decompressed log in memory.
            byte[] block = new byte[8192];
            var prefix = new ByteArrayOutputStream();
            int count, total = 0, newlines = 0;
            while ((count = in.read(block)) != -1) {
                total += count;
                if (total > MAX_EXPANDED_BYTES) throw error(413, "CAMERA_LOG_EXPANSION_LIMIT");
                for (int i = 0; i < count && newlines < 2; i++) {
                    prefix.write(block[i]);
                    if (block[i] == '\n') newlines++;
                    if (prefix.size() > 16 * 1024) throw error(400, "INVALID_CAMERA_LOG");
                }
            }
            String[] lines = StandardCharsets.UTF_8.newDecoder().onMalformedInput(CodingErrorAction.REPORT)
                    .decode(ByteBuffer.wrap(prefix.toByteArray())).toString().split("\\r?\\n");
            if (lines.length != 2 || !lines[0].startsWith("#meta ") || !lines[1].equals(CSV_HEADER)) throw error(400, "INVALID_CAMERA_LOG");
            var meta = g.parse(lines[0].substring(6));
            if (!meta.isObject() || !meta.path("schema").isIntegralNumber() || !meta.path("schema").canConvertToLong() || meta.path("schema").longValue() != 1
                    || !meta.path("eventId").asText().equals(eventId.toString())) throw error(400, "INVALID_CAMERA_LOG");
            return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(bytes));
        } catch (com.noddsay.backend.common.ApiException e) { throw e; }
        catch (Exception e) { throw error(400, "INVALID_CAMERA_LOG"); }
    }

    /** Caller holds the DB-wide storage lock until the summary transaction commits. */
    public String publish(UUID userId, UUID eventId, String sha, byte[] bytes, long usedBytes) {
        if (usedBytes > quotaBytes - bytes.length) throw error(503, "CAMERA_STORAGE_FULL");
        String key = userId + "/" + eventId + "/" + sha + ".csv.gz";
        Path target = resolve(key), temp = null;
        try {
            Files.createDirectories(root);
            rejectSymlinks(root);
            if (Files.getFileStore(root).getUsableSpace() - bytes.length < minFreeBytes) throw error(503, "CAMERA_STORAGE_FULL");
            rejectSymlinks(target.getParent());
            Files.createDirectories(target.getParent());
            if (Files.exists(target, LinkOption.NOFOLLOW_LINKS)) {
                if (Files.isSymbolicLink(target) || !Arrays.equals(Files.readAllBytes(target), bytes)) throw new IOException("Existing log mismatch");
                return key; // Recover a complete file left behind by a crash before DB commit.
            }
            temp = Files.createTempFile(target.getParent(), "upload-", ".tmp");
            try (var out = new FileOutputStream(temp.toFile())) { out.write(bytes); out.getFD().sync(); }
            Files.move(temp, target, StandardCopyOption.ATOMIC_MOVE);
            // If the DB commit fails, keep the complete file for a retry or the orphan sweep.
            // Deleting it in afterCompletion could race a retry after the advisory lock releases.
            return key;
        } catch (IOException e) { throw error(503, "CAMERA_STORAGE_UNAVAILABLE"); }
        finally { if (temp != null) try { Files.deleteIfExists(temp); } catch (IOException ignored) { } }
    }

    public void delete(String key) throws IOException { Path p = resolve(key); rejectSymlinks(p); Files.deleteIfExists(p); }
    public boolean exists(String key) { try { Path p = resolve(key); rejectSymlinks(p); return Files.isRegularFile(p, LinkOption.NOFOLLOW_LINKS); } catch (IOException e) { return false; } }
    public Path resolve(String key) {
        if (!key.matches("[0-9a-f-]{36}/[0-9a-f-]{36}/[0-9a-f]{64}\\.csv\\.gz")) throw error(503, "CAMERA_STORAGE_UNAVAILABLE");
        Path p = root.resolve(key).normalize();
        if (!p.startsWith(root)) throw error(503, "CAMERA_STORAGE_UNAVAILABLE");
        return p;
    }
    private static void rejectSymlinks(Path path) throws IOException {
        for (Path p = path; p != null; p = p.getParent()) if (Files.isSymbolicLink(p)) throw new IOException("Symlink in storage path");
    }
    /** Accounts can be removed by SQL; files with no summary are purged after a one-hour crash grace. */
    public int sweepOrphans(Set<String> live, Instant cutoff) throws IOException {
        if (!Files.exists(root)) return 0;
        rejectSymlinks(root);
        int removed = 0;
        try (var paths = Files.walk(root, 3)) {
            for (var path : paths.filter(p -> Files.isRegularFile(p, LinkOption.NOFOLLOW_LINKS)).toList()) {
                String key = root.relativize(path).toString().replace('\\', '/');
                boolean log = key.matches("[0-9a-f-]{36}/[0-9a-f-]{36}/[0-9a-f]{64}\\.csv\\.gz");
                boolean temp = path.getFileName().toString().matches("upload-.*\\.tmp");
                if ((log && !live.contains(key) || temp) && Files.getLastModifiedTime(path).toInstant().isBefore(cutoff)) {
                    Files.delete(path); removed++;
                }
            }
        }
        // Old event/user directories must not accumulate after their files expire.
        try (var paths = Files.walk(root, 2)) {
            for (var path : paths.filter(p -> !p.equals(root) && Files.isDirectory(p, LinkOption.NOFOLLOW_LINKS))
                    .sorted(Comparator.reverseOrder()).toList()) {
                try { Files.delete(path); } catch (DirectoryNotEmptyException ignored) { }
            }
        }
        return removed;
    }
}
