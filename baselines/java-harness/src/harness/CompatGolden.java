package harness;

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.Random;

import common.po.PoolMath;
import common.po.PoolMath2;
import common.yutils._cls159;

/**
 * Golden values for the Java-compatibility primitives the C# port reimplements:
 * java.util.Random, the _cls159 turn RNG, DataOutputStream encodings (incl. modified
 * UTF-8), Java float->int casts, and a seeded sweep of the fixed-point PoolMath API.
 *
 * Usage: CompatGolden <out.txt>
 * Format: one record per line, "<kind> <args...> = <result>" (all ints hex, see README).
 */
public final class CompatGolden {
	static PrintWriter w;

	static String hx(int v) { return String.format("%08x", v); }
	static String hx(long v) { return String.format("%016x", v); }

	public static void main(String[] a) throws Exception {
		w = new PrintWriter(new OutputStreamWriter(new FileOutputStream(a[0]), StandardCharsets.US_ASCII));
		w.println("YPOOL-COMPAT 1");
		random();
		turnRandom();
		dataOutput();
		casts();
		poolMath();
		gameState();
		w.close();
	}

	static void random() {
		long[] seeds = { 0L, 1L, 42L, -1L, 0x9BA11L, Long.MIN_VALUE, Long.MAX_VALUE, 0x00000110F1E74C51L };
		int[] bounds = { 1, 2, 3, 7, 100, 1 << 20, (1 << 30) + 1, Integer.MAX_VALUE };
		for (long s : seeds) {
			Random r = new Random(s);
			StringBuilder sb = new StringBuilder("random " + hx(s));
			for (int i = 0; i < 6; i++) sb.append(" i:").append(hx(r.nextInt()));
			for (int b : bounds) for (int i = 0; i < 3; i++) sb.append(" b").append(b).append(':').append(hx(r.nextInt(b)));
			for (int i = 0; i < 3; i++) sb.append(" l:").append(hx(r.nextLong()));
			for (int i = 0; i < 4; i++) sb.append(" d:").append(hx(Double.doubleToRawLongBits(r.nextDouble())));
			for (int i = 0; i < 3; i++) sb.append(" f:").append(hx(Float.floatToRawIntBits(r.nextFloat())));
			for (int i = 0; i < 3; i++) sb.append(" z:").append(r.nextBoolean() ? 1 : 0);
			for (int i = 0; i < 3; i++) sb.append(" g:").append(hx(Double.doubleToRawLongBits(r.nextGaussian())));
			w.println(sb);
		}
	}

	static void turnRandom() {
		long[] seeds = { 0L, 1L, 0x00000110F1E74C51L, 0x5DEECE66DL, -5L };
		for (long s : seeds) {
			_cls159 r = new _cls159(s);
			StringBuilder sb = new StringBuilder("turnrandom " + hx(s));
			for (int i = 0; i < 4; i++) sb.append(" n:").append(hx(r.fy()));
			for (int i = 0; i < 6; i++) sb.append(" c2:").append(r.cy(2));
			for (int i = 0; i < 3; i++) sb.append(" c7:").append(r.cy(7));
			w.println(sb);
		}
	}

	static String bytes(ByteArrayOutputStream b) {
		StringBuilder sb = new StringBuilder();
		for (byte x : b.toByteArray()) sb.append(String.format("%02x", x & 0xff));
		return sb.length() == 0 ? "-" : sb.toString();
	}

	static void dataOutput() throws IOException {
		String[] strs = { "", "abc", "\u0000", "a\u0000b", "é", "€", "😀", "߿ࠀ￿",
				"id=capture1 ção", "\ud800" /* lone surrogate */ };
		for (String s : strs) {
			ByteArrayOutputStream b = new ByteArrayOutputStream();
			new DataOutputStream(b).writeUTF(s);
			StringBuilder cps = new StringBuilder();
			for (int i = 0; i < s.length(); i++) cps.append(String.format("%04x", (int) s.charAt(i)));
			w.println("utf " + (cps.length() == 0 ? "-" : cps) + " = " + bytes(b));
		}
		int[] ints = { 0, 1, -1, 0x7fffffff, 0x80000000, 0x12345678, -123456 };
		for (int v : ints) {
			ByteArrayOutputStream b = new ByteArrayOutputStream();
			DataOutputStream o = new DataOutputStream(b);
			o.writeInt(v); o.writeShort(v); o.writeChar(v); o.writeByte(v); o.writeFloat(Float.intBitsToFloat(v));
			o.writeLong(((long) v << 32) ^ 0x0123456789abcdefL); o.writeDouble(Double.longBitsToDouble((long) v * 31));
			o.writeBoolean(v != 0);
			w.println("data " + hx(v) + " = " + bytes(b));
		}
	}

	static void casts() {
		float[] fs = { 0f, 1.5f, -1.5f, 0.157f, 9.8f, 0.001f, 30f, 2.5f, 1.2f, 1e9f, -1e9f, 3.4e38f, Float.NaN,
				Float.POSITIVE_INFINITY, Float.NEGATIVE_INFINITY, 32767.99f, -0.0f, 1.0e-10f };
		for (float f : fs) {
			w.println("f2yint " + hx(Float.floatToRawIntBits(f)) + " = " + hx(PoolMath.floatToYInt(f))
					+ " " + hx((int) f) + " " + hx((long) (double) f));
		}
		double[] ds = { 154.0, 140.0, 0.5, 2.5, -2.5, 1e300, Double.NaN };
		for (double d : ds)
			w.println("rint " + hx(Double.doubleToRawLongBits(d)) + " = " + hx(Double.doubleToRawLongBits(Math.rint(d)))
					+ " " + hx(Math.round(d)) + " " + hx(Math.round((float) d)));
	}

	static void poolMath() {
		Random r = new Random(0xC0FFEEL);
		w.println("pm consts = " + hx(PoolMath.pi) + " " + hx(PoolMath.pi_180) + " " + hx(PoolMath.c));
		for (int n = 0; n < 4000; n++) {
			int x = pick(r), y = pick(r);
			StringBuilder sb = new StringBuilder("pm " + hx(x) + " " + hx(y) + " =");
			sb.append(' ').append(hx(PoolMath.mul(x, y)));
			sb.append(' ').append(y == 0 ? "-" : hx(PoolMath.div(x, y)));
			sb.append(' ').append(x < 0 ? "-" : hx(PoolMath.sqrt(x)));
			sb.append(' ').append(hx(PoolMath.sin(x)));
			sb.append(' ').append(hx(PoolMath.cos(x)));
			sb.append(' ').append(hx(PoolMath.Ga(x)));
			sb.append(' ').append(hx(PoolMath.ua(x)));
			sb.append(' ').append(hx(PoolMath.Aa(x)));
			sb.append(' ').append(hx(PoolMath.arctan(x, y)));
			int c = clampUnit(x);
			sb.append(' ').append(hx(PoolMath.arctan(c)));
			long lx = ((long) x << 7) ^ y, ly = y;
			sb.append(' ').append(hx(PoolMath2.mul(lx, ly)));
			sb.append(' ').append(ly == 0 ? "-" : hx(PoolMath2.div(lx, ly)));
			sb.append(' ').append(lx < 0 ? "-" : hx(PoolMath2.sqrt(lx)));
			w.println(sb);
		}
	}

	/** Serialised game state and shot result for each game type: after setup, then after a break + rules. */
	static void gameState() {
		String[] games = { "8ball", "9ball", "training", "9training" };
		for (String g : games) {
			Sim sim = new common.po.PoSim();
			sim.newGame(g);
			w.println("game " + g + " setup = " + hex(sim.gameBytes()));
			int white = sim.whiteIndex();
			double cx = sim.x(white), cy = sim.y(white);
			sim.strike(white, cx - 130, cy, 0, -4, 0, 0, -1);
			w.println("game " + g + " input = " + sim.lastInputLine());
			int ticks = 0;
			do { sim.tick(); ticks++; } while (sim.moving() && ticks < 40000);
			w.println("game " + g + " result = " + hex(sim.shotResultBytes()));
			sim.applyRules();
			w.println("game " + g + " after = " + hex(sim.gameBytes()));
		}
	}

	static String hex(byte[] b) {
		StringBuilder sb = new StringBuilder();
		for (byte x : b) sb.append(String.format("%02x", x & 0xff));
		return sb.toString();
	}

	static int clampUnit(int x) {
		int v = x % 0x10001;
		return v;
	}

	/** Mix of small fixed-point values, angles, table-edge values and raw ints. */
	static int pick(Random r) {
		switch (r.nextInt(6)) {
		case 0: return r.nextInt(0x20000) - 0x10000;          // [-1, 1)
		case 1: return r.nextInt(0x1000000) - 0x800000;       // [-128, 128)
		case 2: return r.nextInt(0x7000000) - 0x3800000;      // [-896, 896)
		case 3: return (r.nextInt(25) - 12) * 0x3243f / 4;   // multiples of pi/4
		case 4: return r.nextInt();
		default: return r.nextInt(512) - 256;
		}
	}
}
