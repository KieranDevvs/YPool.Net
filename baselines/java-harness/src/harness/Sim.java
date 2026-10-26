package harness;

/**
 * Adapter over one physics variant (common.po fixed-point, common.po2 float).
 * All coordinates passed in/out are table pixels as doubles; the adapter
 * converts them to the variant's native representation exactly once and
 * reports the exact native values it used via {@link #lastInputLine()}.
 */
public interface Sim {
	String variant();

	/** game: 8ball | 9ball | training | 9training */
	void newGame(String game);

	int ballCount();

	int whiteIndex();

	double x(int i);

	double y(int i);

	double radius();

	boolean inSlot(int i);

	boolean running();

	int turn();

	int currentState();

	/** returns false if the game rejected the strike */
	boolean strike(int index, double cueX, double cueY, double engX,
			double engY, double fcX, double fcY, int collBall);

	String lastInputLine();

	void tick();

	boolean moving();

	/** Apply end-of-shot rules exactly as the server does (tj + doNotifyTStat). */
	void applyRules();

	boolean selectType(int type);

	boolean placeBall(int index, double x, double y);

	/** Canonical state serialisation (see README) used for the per-tick CRC. */
	byte[] stateBytes();

	/** Human-readable full state, exact native values in hex. */
	String stateLine();

	String rulesLine();

	/** Pool.write(DataOutput) of the whole game (what the server sends to a joining client). */
	byte[] gameBytes();

	/** Pool.tj() written with PoolData.write (the shot result sent after a shot). */
	byte[] shotResultBytes();
}
