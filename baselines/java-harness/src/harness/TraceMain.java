package harness;

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.zip.CRC32;

/**
 * Golden-trace generator for the Java pool physics (po + po2).
 *
 * Usage: TraceMain <outDir> [--full]
 *   --full  also write every tick's full state (large; for local diffing only)
 *
 * Output: <outDir>/<variant>/<scenario>.trace  (format: see dotnet/baselines/README.md)
 */
public final class TraceMain {
	static final int MAX_TICKS = 40000;
	static final int SNAP_EVERY = 25;
	static boolean full;

	/** One shot: aim either at an absolute angle or at a ball (with cut offset). */
	static final class Shot {
		String aim;       // "angle:<deg>" | "ball:<index>[:<cutPx>]" | "point:<x>,<y>"
		double power;     // pullback beyond radius, px (UI range 0..120; break boost can exceed)
		double engX, engY;// english offset from ball centre, px (|e| < radius)
		boolean hint;     // supply firstColl/collBall like the client aimer does
		Shot(String aim, double power, double ex, double ey, boolean hint) {
			this.aim = aim; this.power = power; engX = ex; engY = ey; this.hint = hint;
		}
		public String toString() {
			return String.format(Locale.ROOT, "aim=%s power=%s english=%s,%s hint=%b", aim, power, engX, engY, hint);
		}
	}

	static final class Scenario {
		String name, game;
		List<Shot> shots = new ArrayList<Shot>();
		/** if > 0, append this many seeded random shots after the scripted ones */
		int fuzz; long seed;
		Scenario(String n, String g) { name = n; game = g; }
		Scenario s(String aim, double p, double ex, double ey, boolean h) { shots.add(new Shot(aim, p, ex, ey, h)); return this; }
		Scenario fuzz(int n, long seed) { fuzz = n; this.seed = seed; return this; }
	}

	static List<Scenario> scenarios() {
		List<Scenario> l = new ArrayList<Scenario>();
		// --- 8-ball breaks: power / english sweep (rack apex is ball index nearest the head spot)
		l.add(new Scenario("8ball_break_tap", "8ball").s("angle:0", 1, 0, 0, false));
		l.add(new Scenario("8ball_break_soft", "8ball").s("angle:0", 20, 0, 0, false));
		l.add(new Scenario("8ball_break_medium", "8ball").s("angle:0", 60, 0, 0, false));
		l.add(new Scenario("8ball_break_max", "8ball").s("angle:0", 120, 0, 0, false));
		l.add(new Scenario("8ball_break_boosted", "8ball").s("angle:0", 168, 0, 0, false));
		l.add(new Scenario("8ball_break_max_hint", "8ball").s("ball:1", 120, 0, 0, true));
		l.add(new Scenario("8ball_break_follow", "8ball").s("angle:0", 120, 0, -7, false));
		l.add(new Scenario("8ball_break_draw", "8ball").s("angle:0", 120, 0, 7, false));
		l.add(new Scenario("8ball_break_left", "8ball").s("angle:0", 120, -7, 0, false));
		l.add(new Scenario("8ball_break_right", "8ball").s("angle:0", 120, 7, 0, false));
		l.add(new Scenario("8ball_break_angled", "8ball").s("angle:3.5", 110, 2, -3, false));
		// --- cushions only (no object ball contact)
		l.add(new Scenario("8ball_cushion_long", "8ball").s("angle:180", 90, 0, 0, false));
		l.add(new Scenario("8ball_cushion_diag", "8ball").s("angle:225", 120, 0, 0, false));
		l.add(new Scenario("8ball_cushion_sidespin", "8ball").s("angle:90", 100, 8, 0, false));
		l.add(new Scenario("8ball_cushion_steep_draw", "8ball").s("angle:271", 120, 0, 8, false));
		// --- scratch towards a corner pocket
		l.add(new Scenario("8ball_scratch_corner", "8ball").s("point:35,35", 80, 0, 0, false)
				.s("ball:1", 80, 0, 0, true));
		// --- multi-shot games with hints (like real client play) + fuzz
		l.add(new Scenario("8ball_game_hinted", "8ball").s("angle:0", 120, 0, 0, false).fuzz(40, 0x8BA11L));
		l.add(new Scenario("8ball_game_fuzz_a", "8ball").s("angle:0", 100, 0, 0, false).fuzz(60, 1L));
		l.add(new Scenario("8ball_game_fuzz_b", "8ball").s("angle:-1.2", 120, 0, 3, false).fuzz(60, 2L));
		// --- 9-ball
		l.add(new Scenario("9ball_break_max", "9ball").s("angle:0", 120, 0, 0, false));
		l.add(new Scenario("9ball_break_draw", "9ball").s("angle:0", 100, 0, 6, false));
		l.add(new Scenario("9ball_game_fuzz", "9ball").s("angle:0", 120, 0, 0, false).fuzz(60, 9L));
		// --- training modes
		l.add(new Scenario("training_fuzz", "training").fuzz(30, 77L));
		l.add(new Scenario("9training_fuzz", "9training").fuzz(30, 99L));
		return l;
	}

	public static void main(String[] args) throws Exception {
		if (args.length > 0 && args[0].equals("--list")) {
			for (Scenario sc : scenarios()) System.out.println(sc.name);
			return;
		}
		File out = new File(args.length > 0 ? args[0] : "out");
		full = Arrays.asList(args).contains("--full");
		String only = System.getProperty("variant");
		// Pool2 (common.po2) is out of scope for now; Po2Sim is kept for when it is revisited.
		Sim[] sims = { new common.po.PoSim() };
		if ("po2".equals(only)) sims = new Sim[] { new common.po2.Po2Sim() };
		for (Sim sim : sims) {
			if (only != null && !only.equals(sim.variant())) continue;
			File dir = new File(out, sim.variant());
			dir.mkdirs();
			String onlyScenario = System.getProperty("scenario");
			for (Scenario sc : scenarios()) {
				if (onlyScenario != null && !sc.name.equals(onlyScenario)) continue;
				File f = new File(dir, sc.name + ".trace");
				try (PrintWriter w = new PrintWriter(new OutputStreamWriter(new FileOutputStream(f), StandardCharsets.US_ASCII), true)) {
					w.print("");
					run(sim, sc, w);
				}
				System.out.println(sim.variant() + "/" + sc.name + " -> " + f.length() + " bytes");
			}
		}
	}

	static void run(Sim sim, Scenario sc, PrintWriter w) {
		w.println("YPOOL-TRACE 1");
		w.println("variant " + sim.variant());
		w.println("scenario " + sc.name);
		w.println("game " + sc.game);
		sim.newGame(sc.game);
		w.println("init " + sim.stateLine());
		w.println("rules " + sim.rulesLine());

		List<Shot> shots = new ArrayList<Shot>(sc.shots);
		Random rnd = new Random(sc.seed);
		for (int i = 0; i < sc.fuzz; i++) {
			boolean towardsBall = rnd.nextInt(10) < 7;
			String aim = towardsBall ? "nearest:" + (rnd.nextInt(9) - 4) : "angle:" + (rnd.nextInt(3600) / 10.0);
			double p = 2 + rnd.nextInt(119);
			double er = rnd.nextInt(4) == 0 ? 0 : rnd.nextDouble() * 8.5;
			double ea = rnd.nextDouble() * Math.PI * 2;
			shots.add(new Shot(aim, p, Math.round(er * Math.cos(ea) * 4) / 4.0, Math.round(er * Math.sin(ea) * 4) / 4.0, towardsBall));
		}

		int n = 0;
		for (Shot shot : shots) {
			if (!sim.running()) {
				// game over: re-rack and keep going so fuzz runs exercise many shots
				w.println("newgame before shot " + (n + 1));
				sim.newGame(sc.game);
				w.println("init " + sim.stateLine());
				w.println("rules " + sim.rulesLine());
			}
			if (sim.currentState() == 3) {
				boolean ok = sim.selectType(1024);
				w.println("select type=1024 ok=" + ok);
				w.println("rules " + sim.rulesLine());
			}
			int white = sim.whiteIndex();
			if (sim.inSlot(white)) {
				boolean ok = false;
				double[][] spots = { { 154, 149 }, { 140, 120 }, { 140, 180 }, { 100, 149 }, { 270, 149 }, { 300, 100 }, { 300, 200 } };
				for (double[] sp : spots) {
					ok = sim.placeBall(white, sp[0], sp[1]);
					if (ok) { w.println(String.format(Locale.ROOT, "place index=%d x=%s y=%s", white, sp[0], sp[1])); break; }
				}
				if (!ok) { w.println("note could-not-place-white"); break; }
			}
			n++;
			double cx = sim.x(white), cy = sim.y(white), r = sim.radius();
			double[] dir = direction(sim, shot, white);
			double dist = r + shot.power;
			double cueX = cx - dir[0] * dist, cueY = cy - dir[1] * dist;
			double[] hit = shot.hint ? firstHit(sim, white, dir) : null;
			int coll = hit == null ? -1 : (int) hit[2];
			w.println("shot " + n + " " + shot);
			boolean ok = sim.strike(white, cueX, cueY, shot.engX, shot.engY,
					hit == null ? 0 : hit[0], hit == null ? 0 : hit[1], coll);
			w.println("input " + sim.lastInputLine() + " accepted=" + ok);
			if (!ok) { w.println("note strike-rejected"); break; }
			int ticks = 0;
			CRC32 crc = new CRC32();
			do {
				sim.tick();
				ticks++;
				crc.reset();
				crc.update(sim.stateBytes());
				w.println(String.format("t %d %08x", ticks, crc.getValue()));
				if (full || ticks % SNAP_EVERY == 0)
					w.println("snap " + ticks + " " + sim.stateLine());
			} while (sim.moving() && ticks < MAX_TICKS);
			w.println("stop ticks=" + ticks + (ticks >= MAX_TICKS ? " TIMEOUT" : ""));
			w.println("final " + sim.stateLine());
			sim.applyRules();
			w.println("rules " + sim.rulesLine());
			w.println("after " + sim.stateLine());
		}
		w.println("end shots=" + n);
	}

	static double[] direction(Sim sim, Shot shot, int white) {
		double cx = sim.x(white), cy = sim.y(white);
		double tx, ty;
		String a = shot.aim;
		if (a.startsWith("angle:")) {
			double deg = Double.parseDouble(a.substring(6));
			return new double[] { Math.cos(Math.toRadians(deg)), Math.sin(Math.toRadians(deg)) };
		}
		double cut = 0;
		int target;
		if (a.startsWith("point:")) {
			String[] p = a.substring(6).split(",");
			tx = Double.parseDouble(p[0]); ty = Double.parseDouble(p[1]);
		} else {
			String[] p = a.split(":");
			if (p[0].equals("nearest")) {
				target = nearest(sim, white);
				cut = Double.parseDouble(p[1]);
			} else {
				target = Integer.parseInt(p[1]);
				if (p.length > 2) cut = Double.parseDouble(p[2]);
			}
			if (target < 0) return new double[] { 1, 0 };
			tx = sim.x(target); ty = sim.y(target);
		}
		double dx = tx - cx, dy = ty - cy, len = Math.hypot(dx, dy);
		dx /= len; dy /= len;
		// cut: shift the aim point perpendicular to the line of centres
		tx += -dy * cut; ty += dx * cut;
		dx = tx - cx; dy = ty - cy; len = Math.hypot(dx, dy);
		return new double[] { dx / len, dy / len };
	}

	static int nearest(Sim sim, int white) {
		int best = -1; double bd = Double.MAX_VALUE;
		for (int i = 0; i < sim.ballCount(); i++) {
			if (i == white || sim.inSlot(i)) continue;
			double d = Math.hypot(sim.x(i) - sim.x(white), sim.y(i) - sim.y(white));
			if (d < bd) { bd = d; best = i; }
		}
		return best;
	}

	/** Ray-cast for the first ball the cue ball would touch: returns {contactX, contactY, index} or null. */
	static double[] firstHit(Sim sim, int white, double[] d) {
		double cx = sim.x(white), cy = sim.y(white), R = sim.radius() * 2;
		double bestT = Double.MAX_VALUE; int best = -1;
		for (int i = 0; i < sim.ballCount(); i++) {
			if (i == white || sim.inSlot(i)) continue;
			double ox = sim.x(i) - cx, oy = sim.y(i) - cy;
			double b = ox * d[0] + oy * d[1];
			double c = ox * ox + oy * oy - R * R;
			double disc = b * b - c;
			if (b <= 0 || disc < 0) continue;
			double t = b - Math.sqrt(disc);
			if (t > 0 && t < bestT) { bestT = t; best = i; }
		}
		if (best < 0) return null;
		return new double[] { cx + d[0] * bestT, cy + d[1] * bestT, best };
	}
}
