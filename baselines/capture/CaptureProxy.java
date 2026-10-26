import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.atomic.AtomicInteger;

/**
 * Transparent TCP recording proxy for the legacy Yahoo Pool protocol.
 *
 * Run (JDK 11+, no compile step):
 *   java CaptureProxy.java <listenPort> <targetHost> <targetPort> <out.ycap>
 * e.g.
 *   java CaptureProxy.java 21998 127.0.0.1 11998 pool_session.ycap
 *
 * Point the applet's "port" param at listenPort. Every byte in both directions is
 * appended to the .ycap file (format in ../README.md) with millisecond timestamps.
 * Ctrl+C to stop; the file is flushed after every chunk.
 */
public final class CaptureProxy {
	private static PrintWriter out;
	private static long t0;
	private static final AtomicInteger ids = new AtomicInteger();

	public static void main(String[] a) throws Exception {
		if (a.length < 4) {
			System.err.println("usage: java CaptureProxy.java <listenPort> <targetHost> <targetPort> <out.ycap>");
			System.exit(2);
		}
		int listen = Integer.parseInt(a[0]);
		String host = a[1];
		int port = Integer.parseInt(a[2]);
		out = new PrintWriter(new OutputStreamWriter(new FileOutputStream(a[3], true), StandardCharsets.US_ASCII), true);
		t0 = System.currentTimeMillis();
		log("YCAP 1");
		log("target " + host + ":" + port + " listen " + listen + " started " + new java.util.Date(t0));
		try (ServerSocket ss = new ServerSocket(listen, 50, InetAddress.getLoopbackAddress())) {
			System.out.println("Recording 127.0.0.1:" + listen + " -> " + host + ":" + port + " into " + a[3]);
			while (true) {
				Socket client = ss.accept();
				int id = ids.incrementAndGet();
				Socket server;
				try {
					server = new Socket(host, port);
				} catch (IOException e) {
					log("conn " + id + " connect-failed t=" + t() + " " + e);
					client.close();
					continue;
				}
				client.setTcpNoDelay(true);
				server.setTcpNoDelay(true);
				log("conn " + id + " open t=" + t());
				System.out.println("connection " + id + " opened");
				pump(id, "C>S", client, server);
				pump(id, "S>C", server, client);
			}
		}
	}

	private static long t() { return System.currentTimeMillis() - t0; }

	private static synchronized void log(String s) { out.println(s); }

	/** timestamp taken under the lock so lines are always in time order */
	private static synchronized void logChunk(int id, String dir, CharSequence hex) {
		out.println(id + " " + dir + " t=" + t() + " " + hex);
	}

	private static void pump(int id, String dir, Socket from, Socket to) {
		Thread th = new Thread(() -> {
			byte[] buf = new byte[65536];
			try (InputStream in = from.getInputStream(); OutputStream o = to.getOutputStream()) {
				int n;
				while ((n = in.read(buf)) > 0) {
					o.write(buf, 0, n);
					o.flush();
					StringBuilder sb = new StringBuilder(n * 2);
					for (int i = 0; i < n; i++) sb.append(String.format("%02x", buf[i] & 0xff));
					logChunk(id, dir, sb);
				}
			} catch (IOException ignored) {
			} finally {
				log("conn " + id + " " + dir + " closed t=" + t());
				try { from.close(); } catch (IOException ignored) { }
				try { to.close(); } catch (IOException ignored) { }
			}
		}, "pump-" + id + "-" + dir);
		th.setDaemon(true);
		th.start();
	}
}
