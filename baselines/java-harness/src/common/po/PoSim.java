package common.po;

import java.io.ByteArrayOutputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.util.Hashtable;

import harness.Sim;

/** Fixed-point (16.16) variant. Lives in common.po for package access. */
public final class PoSim implements Sim {
	private Pool pool;
	private String lastInput = "";
	private static final harness.VecCache VC = new harness.VecCache(YIVector.class, "e");

	public String variant() { return "po"; }

	public void newGame(String game) {
		Hashtable<String, String> props = new Hashtable<String, String>();
		if (game.equals("9ball") || game.equals("9training"))
			props.put("nineBallGame", "1");
		if (game.equals("training") || game.equals("9training"))
			props.put("training", "1");
		pool = new Pool();
		pool.initialize(props, harness.Handlers.noop(PoolHandler.class), 2);
		if (pool.setup instanceof NineBallSetup || pool.setup instanceof NineBallTrainingSetup)
			seedRack(pool.setup);
		pool.setup();
		pool.running = true;
		pool.m_turn = 0;
		pool.m_currentState = 0;
		pool.poolEngine.logMessages = false;
	}

	/**
	 * NineBallSetup shuffles the rack with Math.random(), which cannot be seeded.
	 * Replace the shuffled rack with the same algorithm driven by a fixed-seed
	 * java.util.Random so trace files are reproducible. (The trace's "init" line
	 * records the rack, so the C# side never needs to reproduce this shuffle.)
	 */
	private static void seedRack(Object setup) {
		try {
			java.lang.reflect.Field init = NineBallSetup.class.getDeclaredField("initPos");
			init.setAccessible(true);
			YIPoint[] initPos = (YIPoint[]) init.get(null);
			YIPoint[] rack = initPos.clone();
			java.util.Random r = new java.util.Random(0x9BA11L);
			for (int j = 2; j < 9; j++) {
				int k = j + (int) (r.nextDouble() * (9 - j));
				YIPoint t = rack[j]; rack[j] = rack[k]; rack[k] = t;
			}
			java.lang.reflect.Field f = setup.getClass().getDeclaredField("rackPos");
			f.setAccessible(true);
			f.set(setup, rack);
		} catch (ReflectiveOperationException e) { throw new RuntimeException(e); }
	}

	private PoolBall b(int i) { return (PoolBall) pool.ball[i]; }

	public int ballCount() { return pool.ball.length; }
	public int whiteIndex() {
		// TrainingSetup never assigns its white ball (the client lets you strike ball 0).
		IBall w = pool.setup.getWhiteBall();
		return w == null ? 0 : w.getIndex();
	}
	public double x(int i) { return PoolMath.yintToFloat(b(i).a); }
	public double y(int i) { return PoolMath.yintToFloat(b(i).b); }
	public double radius() { return PoolMath.yintToFloat(b(0).radius); }
	public boolean inSlot(int i) { return b(i).inSlot(); }
	public boolean running() { return pool.running; }
	public int turn() { return pool.m_turn; }
	public int currentState() { return pool.m_currentState; }

	private static int fx(double v) { return PoolMath.floatToYInt((float) v); }

	public boolean strike(int index, double cueX, double cueY, double engX,
			double engY, double fcX, double fcY, int collBall) {
		YIPoint cue = new YIPoint(fx(cueX), fx(cueY));
		YIPoint eng = new YIPoint(fx(engX), fx(engY));
		YIPoint fc = collBall < 0 ? new YIPoint(0, 0) : new YIPoint(fx(fcX), fx(fcY));
		lastInput = String.format("turn=%d index=%d cueDist=%08x,%08x english=%08x,%08x firstColl=%08x,%08x collBall=%d",
				pool.m_turn, index, cue.a, cue.b, eng.a, eng.b, fc.a, fc.b, collBall);
		pool.poolEngine.resetLog();
		return pool.doStrike(pool.m_turn, index, cue, eng, fc, collBall);
	}

	public String lastInputLine() { return lastInput; }

	public void tick() { pool.poolEngine.handleTimer(15L); }

	public boolean moving() { return pool.poolEngine.movingExist(); }

	public void applyRules() {
		PoolData d = pool.tj();
		pool.doNotifyTStat(d, false);
	}

	public boolean selectType(int type) { return pool.selectType(pool.m_turn, type); }

	public boolean placeBall(int index, double x, double y) {
		return pool.doUpdatePB(pool.m_turn, index, fx(x), fx(y));
	}

	public byte[] stateBytes() {
		try {
			ByteArrayOutputStream bos = new ByteArrayOutputStream();
			DataOutputStream o = new DataOutputStream(bos);
			for (int i = 0; i < pool.ball.length; i++) {
				PoolBall p = b(i);
				o.writeInt(p.a); o.writeInt(p.b); o.writeByte(p.m_inSlot);
				o.writeInt(p.vel.a); o.writeInt(p.vel.b);
				o.writeInt(p.wX.a); o.writeInt(p.wX.b);
				o.writeInt(p.h.a); o.writeInt(p.h.b); o.writeInt(p.h.ke());
				VC.write(o, p.vel); VC.write(o, p.wX); VC.write(o, p.h);
				o.writeBoolean(p.sliding);
			}
			o.flush();
			return bos.toByteArray();
		} catch (IOException e) { throw new RuntimeException(e); }
	}

	public String stateLine() {
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < pool.ball.length; i++) {
			PoolBall p = b(i);
			if (i > 0) sb.append(' ');
			sb.append(String.format("%d:%08x,%08x,%d,%08x,%08x,%08x,%08x,%08x,%08x,%08x,%d",
					i, p.a, p.b, p.m_inSlot, p.vel.a, p.vel.b, p.wX.a, p.wX.b,
					p.h.a, p.h.b, p.h.ke(), p.sliding ? 1 : 0));
			sb.append(',').append(VC.text(p.vel)).append(',').append(VC.text(p.wX)).append(',').append(VC.text(p.h));
		}
		return sb.toString();
	}

	public byte[] gameBytes() {
		try {
			ByteArrayOutputStream bos = new ByteArrayOutputStream();
			DataOutputStream o = new DataOutputStream(bos);
			pool.write(o);
			o.flush();
			return bos.toByteArray();
		} catch (IOException e) { throw new RuntimeException(e); }
	}

	public byte[] shotResultBytes() {
		try {
			ByteArrayOutputStream bos = new ByteArrayOutputStream();
			DataOutputStream o = new DataOutputStream(bos);
			pool.tj().write(o);
			o.flush();
			return bos.toByteArray();
		} catch (IOException e) { throw new RuntimeException(e); }
	}

	public String rulesLine() {
		StringBuilder pocketed = new StringBuilder();
		for (IBall ib : pool.turnPocketed) {
			if (pocketed.length() > 0) pocketed.append(',');
			pocketed.append(ib.getIndex());
		}
		// NB: setup.getState() has side effects (re-spots the cue ball), never call it here.
		return String.format("running=%b turn=%d turnNum=%d state=%d type0=%d type1=%d aimInit=%b slot=%d turnChanged=%b firstColl=%d sideColl=%b pocketed=[%s]",
				pool.running, pool.m_turn, pool.m_turnNum, pool.m_currentState, pool.type0, pool.type1,
				pool.m_aimStateInit, pool.selectedSlotIndex, pool.setup.isTurnChanged(),
				pool.firstCollidedBall == null ? -1 : pool.firstCollidedBall.getIndex(),
				pool.sideCollided, pocketed);
	}
}
