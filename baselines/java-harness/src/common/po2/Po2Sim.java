package common.po2;

import java.io.ByteArrayOutputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.util.Hashtable;

import harness.Sim;

/** Float variant. Lives in common.po2 for package access. Floats are recorded as raw IEEE-754 bits. */
public final class Po2Sim implements Sim {
	private Pool pool;
	private String lastInput = "";
	private static final harness.VecCache VC = new harness.VecCache(YVector.class, "abs_cache");

	public String variant() { return "po2"; }

	public void newGame(String game) {
		Hashtable<String, String> props = new Hashtable<String, String>();
		if (game.equals("9ball") || game.equals("9training"))
			props.put("nineBallGame", "1");
		if (game.equals("training") || game.equals("9training"))
			props.put("training", "1");
		pool = new Pool();
		pool.initialize(props, harness.Handlers.noop(PoolHandler.class), 2);
		pool.setup();
		pool.running = true;
		pool.m_turn = 0;
		pool.m_currentState = 0;
		pool.poolEngine.logMessages = false;
	}

	private PoolBall b(int i) { return (PoolBall) pool.ball[i]; }

	public int ballCount() { return pool.ball.length; }
	public int whiteIndex() {
		// TrainingSetup never assigns its white ball (the client lets you strike ball 0).
		IBall w = pool.setup.getWhiteBall();
		return w == null ? 0 : w.getIndex();
	}
	public double x(int i) { return b(i).x; }
	public double y(int i) { return b(i).y; }
	public double radius() { return b(0).radius; }
	public boolean inSlot(int i) { return b(i).inSlot(); }
	public boolean running() { return pool.running; }
	public int turn() { return pool.m_turn; }
	public int currentState() { return pool.m_currentState; }

	private static String h(float f) { return String.format("%08x", Float.floatToRawIntBits(f)); }

	public boolean strike(int index, double cueX, double cueY, double engX,
			double engY, double fcX, double fcY, int collBall) {
		YPoint cue = new YPoint((float) cueX, (float) cueY);
		YPoint eng = new YPoint((float) engX, (float) engY);
		YPoint fc = collBall < 0 ? new YPoint(0f, 0f) : new YPoint((float) fcX, (float) fcY);
		lastInput = "turn=" + pool.m_turn + " index=" + index + " cueDist=" + h(cue.x) + "," + h(cue.y)
				+ " english=" + h(eng.x) + "," + h(eng.y) + " firstColl=" + h(fc.x) + "," + h(fc.y)
				+ " collBall=" + collBall;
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
		return pool.doUpdatePB(pool.m_turn, index, (float) x, (float) y);
	}

	public byte[] stateBytes() {
		try {
			ByteArrayOutputStream bos = new ByteArrayOutputStream();
			DataOutputStream o = new DataOutputStream(bos);
			for (int i = 0; i < pool.ball.length; i++) {
				PoolBall p = b(i);
				o.writeInt(Float.floatToRawIntBits(p.x)); o.writeInt(Float.floatToRawIntBits(p.y));
				o.writeByte(p.m_inSlot);
				o.writeInt(Float.floatToRawIntBits(p.vel.x)); o.writeInt(Float.floatToRawIntBits(p.vel.y));
				o.writeInt(Float.floatToRawIntBits(p.wX.x)); o.writeInt(Float.floatToRawIntBits(p.wX.y));
				o.writeInt(Float.floatToRawIntBits(p.h.x)); o.writeInt(Float.floatToRawIntBits(p.h.y));
				o.writeInt(Float.floatToRawIntBits(p.h.getVel()));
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
			sb.append(i).append(':').append(h(p.x)).append(',').append(h(p.y)).append(',').append(p.m_inSlot)
				.append(',').append(h(p.vel.x)).append(',').append(h(p.vel.y))
				.append(',').append(h(p.wX.x)).append(',').append(h(p.wX.y))
				.append(',').append(h(p.h.x)).append(',').append(h(p.h.y)).append(',').append(h(p.h.getVel()))
				.append(',').append(p.sliding ? 1 : 0)
				.append(',').append(VC.text(p.vel)).append(',').append(VC.text(p.wX)).append(',').append(VC.text(p.h));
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
		// NB: setup.getState() has side effects, never call it here.
		return String.format("running=%b turn=%d turnNum=%d state=%d type0=%d type1=%d aimInit=%b slot=%d turnChanged=%b firstColl=%d sideColl=%b pocketed=[%s]",
				pool.running, pool.m_turn, pool.m_turnNum, pool.m_currentState, pool.type0, pool.type1,
				pool.m_aimStateInit, pool.selectedSlotIndex, pool.setup.isTurnChanged(),
				pool.firstCollidedBall == null ? -1 : pool.firstCollidedBall.getIndex(),
				pool.sideCollided, pocketed);
	}
}
