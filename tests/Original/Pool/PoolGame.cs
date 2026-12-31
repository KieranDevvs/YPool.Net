using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Wire;
using YPool.Original.Games;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// One game of pool (8-ball, 9-ball, or a training variant) on top of a
/// <see cref="PoolEngine"/>. Both the client and the server run one of these per table and feed it the same
/// strikes; the server's <see cref="BuildShotResult"/> + <see cref="DoNotifyTStat"/> decide the outcome.
/// </summary>
[SnapshotState]
public sealed partial class PoolGame : Game, IPoolEngineHandler, IPoolParams
{
    public static bool LogStateMessages;

    // Per-ball bit flag and group, for 8-ball and 9-ball.
    private static readonly int[] EightBallBits = [0x0001, 0x0010, 0x0020, 0x0008, 0x0004, 0x0040, 0x0002, 0x0020, 0x0080, 0x0010, 0x0008, 0x0004, 0x0100, 0x0100, 0x0080, 0x0040];
    private static readonly BallGroup[] EightBallTypes = [BallGroup.None, BallGroup.Solids, BallGroup.Stripes, BallGroup.Solids, BallGroup.Stripes, BallGroup.Solids, BallGroup.None, BallGroup.Solids, BallGroup.Solids, BallGroup.Stripes, BallGroup.Stripes, BallGroup.Solids, BallGroup.Stripes, BallGroup.Solids, BallGroup.Stripes, BallGroup.Stripes];
    private static readonly int[] NineBallBits = [0x0001, 0x0010, 0x0008, 0x0004, 0x0100, 0x0020, 0x0040, 0x0080, 0x0002, 0x0010];
    private static readonly BallGroup[] NineBallTypes = [BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.Stripes];

    [SnapshotIgnore]
    private IPoolHandler _handler = null!;

    /// <summary>How far <see cref="VaryRack"/> moves a ball at most, each way (16.16): a tenth of a pixel.</summary>
    private const int RackOffsetLimit = 6554;

    /// <summary>The most a <see cref="BreakPowerDraw"/> can be.</summary>
    private const int BreakPowerDrawLimit = 65536;

    /// <summary>How much longer the client makes the pull of a break aimed at the rack (<see cref="IsOpeningBreakShot"/>).</summary>
    public static readonly Fixed BreakBoost = Fixed.FromFloat(1.4f);

    /// <summary>The longest pull, in pixels: full power.</summary>
    private static readonly Fixed FullPower = Fixed.FromInt(120);

    /// <summary>How far a break's power can end up from what was pulled, in pixels of pull, each way.</summary>
    private static readonly Fixed BreakPowerSpread = Fixed.FromInt(10);

    /// <summary>The table's time per move (<see cref="InitialTimePerMove"/>); not game state.</summary>
    [SnapshotIgnore]
    private int? _initialTimePerMove;

    /// <summary>The table timestamp seed for <see cref="TurnRandom"/>.</summary>
    private long _seed;

    private bool _playedBefore;

    /// <summary>Who broke last game (-1 before the first game).</summary>
    private int _lastBreaker;

    [SnapshotIgnore]
    private ShotResult _result = null!;

    private int _index;

    [SnapshotFormerName("_cueDist")]
    private YIPoint? _cueTip;

    [SnapshotFormerName("_englishDist")]
    private YIPoint? _englishOffset;

    [SnapshotFormerName("_firstColl")]
    private YIPoint? _firstContact;

    [SnapshotFormerName("_collBall")]
    private int _hintBall;

    public PoolGame(PoolContext context)
    {
        Context = context;
        Training = false;
        Automatic = false;
        _seed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        TurnNumber = 0;
        Group0 = BallGroup.None;
        Group1 = BallGroup.None;
        _playedBefore = false;
        _lastBreaker = -1;

        TurnPocketed = [];
        TurnCollided = false;
        Pocketed = false;
        SideCollided = false;
        GroupsJustAssigned = false;
        InitialAimState = true;
        SelectedSlotIndex = -1;
    }

    [SnapshotIgnore]
    public PoolContext Context { get; }

    /// <summary>
    /// Called for every accepted strike before anything changes (no effect on the game): the shot recorder
    /// captures the state here.
    /// </summary>

    [SnapshotIgnore]
    public Action<StrikeInfo>? BeforeStrike { get; set; }

    public PoolBall[] Balls { get; private set; } = [];

    [SnapshotIgnore]
    public ISetup Rules { get; private set; } = null!;

    [SnapshotIgnore]
    public PoolEngine Engine { get; private set; } = null!;

    public bool Training;

    /// <summary>Automat (bot practice) table.</summary>
    [SnapshotFormerName("Automat")]
    public bool Automatic;

    /// <summary>Seat to shoot.</summary>
    public int Turn;

    [SnapshotFormerName("TurnNum")]
    public int TurnNumber;

    /// <summary>Group of seat 0 (0 none, 0x400 solids, 0x800 stripes).</summary>
    [SnapshotFormerName("Type0")]
    public BallGroup Group0;

    [SnapshotFormerName("Type1")]
    public BallGroup Group1;

    public List<PoolBall> TurnPocketed;
    public PoolBall? FirstCollidedBall;
    public bool TurnCollided;
    public bool Pocketed;
    public bool SideCollided;
    public bool FirstStrike;

    /// <summary>Groups were assigned during this shot.</summary>
    public bool GroupsJustAssigned;

    /// <summary>The shooter has ball in hand.</summary>
    [SnapshotFormerName("AimStateInit")]
    public bool InitialAimState;

    public int SelectedSlotIndex;

    /// <summary>0 aiming, 1 balls moving, 3 choosing a group.</summary>
    [SnapshotFormerName("CurrentState")]
    public GamePhase Phase;

    public static int GetTimer(IReadOnlyDictionary<string, string> properties)
    {
        var timer = -1;

        if (properties.TryGetValue("timer", out var text)
            && int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var value)
            && value > 0)
        {
            timer = value >= 5 ? value : 5;
        }

        return timer;
    }

    public static bool IsAutomatic(IReadOnlyDictionary<string, string> properties) => properties.ContainsKey("automat");

    public static bool IsNineBallGame(IReadOnlyDictionary<string, string> properties) => properties.ContainsKey("nineBallGame");

    public static bool IsTraining(IReadOnlyDictionary<string, string> properties) => properties.ContainsKey("training");

    /// <summary>Training only — re-rack.</summary>
    public bool ActionReset(int turn)
    {
        if (Turn == turn && Training)
        {
            Reset();
            _handler.OnTableReset();

            if (LogStateMessages)
            {
                _handler.LogState("Pool.actionReset");
            }

            _handler.OnTurnChanged(Turn, true);

            return true;
        }

        return false;
    }

    public bool CanPlaceBall(PoolBall ball) => Rules.CanPlaceBall(ball);

    public override bool AllSeatsStarted()
    {
        var needed = (sbyte)(Training ? 1 : 2);
        return SeatsStartedCount >= needed && !Running;
    }

    public void Assign(PoolGame pool)
    {
        Running = pool.Running;
        _seed = pool._seed;
        Turn = pool.Turn;
        _lastBreaker = pool._lastBreaker;
        Phase = pool.Phase;
        TurnNumber = pool.TurnNumber;
        Group0 = pool.Group0;
        Group1 = pool.Group1;
        InitialAimState = pool.InitialAimState;
        SelectedSlotIndex = pool.SelectedSlotIndex;
        BreakPowerDraw = pool.BreakPowerDraw;

        var count = pool.Balls.Length;

        for (var j = 0; j < count; j++)
        {
            var ball = new PoolBall();
            ball.SetPool(this);
            ball.SetHandler(_handler);
            ball.Assign(pool.Balls[j]);
            Balls[ball.Index] = ball;
        }

        InitializeEngine();
        Rules.InitializeWB();
        _handler.OnStateLoaded();
    }

    public bool IsOpeningBreakForLastHint(PoolBall ball) => IsOpeningBreakShot(ball, _hintBall);

    private bool HasOpeningRackState(PoolBall cueBall)
    {
        var count = 0;

        foreach (var ball in Balls)
        {
            if (!ReferenceEquals(ball, cueBall) && ball.IsAtInitialPosition)
            {
                count++;
            }
        }

        return count > 5;
    }

    private bool IsRackClusterBall(int index)
    {
        if (index <= 0 || index >= Balls.Length)
        {
            return false;
        }

        var ball = GetBall(index);

        if (ball is null || ball.InSlot || !ball.IsAtInitialPosition)
        {
            return false;
        }

        var neighbours = 0;
        var range = Fixed.FromInt(26);

        foreach (var other in Balls)
        {
            if (other is null || other.Index == 0 || other.Index == index || other.InSlot || !other.IsAtInitialPosition)
            {
                continue;
            }

            if (ball.Distance(other) > range)
            {
                continue;
            }

            neighbours++;

            if (neighbours >= 2)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The rack is intact and the aimed ball is part of it (enables the break boost).</summary>
    public bool IsOpeningBreakShot(PoolBall cueBall, int hintBall) => HasOpeningRackState(cueBall) && IsRackClusterBall(hintBall);

    public void ChangeTurn(bool change, bool ballInHand)
    {
        if (ballInHand)
        {
            InitialAimState = true;
        }

        if (change)
        {
            Turn = 1 - Turn;
        }

        SelectedSlotIndex = Rules.GetSlotIndex();

        if (SelectedSlotIndex != -1)
        {
            _handler.OnPocketSelected(SelectedSlotIndex);
        }

        TurnNumber++;
        Phase = GamePhase.Aiming;

        if (LogStateMessages)
        {
            _handler.LogState("Pool.changeTurn.");
        }

        _handler.OnTurnChanged(Turn, InitialAimState);
    }

    public override void Close()
    {
        _handler = null!;
        Balls = [];
        Rules = null!;
        Engine?.Close();
        Engine = null!;
        _initialTimePerMove = null;
        TurnPocketed.Clear();
        FirstCollidedBall = null;
    }

    public override void ConfigureStart()
    {
        if (_lastBreaker == -1)
        {
            var random = new TurnRandom(_seed);
            Turn = random.NextIndex(2);
        }
        else
        {
            Turn = 1 - _lastBreaker;
        }

        if (Training)
        {
            Turn = 0;
        }

        _lastBreaker = Turn;
        TurnNumber = 0;
        Reset();
        _handler.OnGameStarted();

        if (LogStateMessages)
        {
            _handler.LogState("Pool.configDoStart.");
        }

        _handler.OnTurnChanged(Turn, InitialAimState);
    }

    /// <summary>The shooter's time ran out.</summary>
    public bool DoNotifyTimeElapsed(ShotResult? result)
    {
        if (result is not null)
        {
            Engine.Stop();

            for (var i = 0; i < result.TurnInArea.Count;)
            {
                var index = result.TurnInArea[i++];
                var x = Fixed.FromRaw(result.TurnInArea[i++]);
                var y = Fixed.FromRaw(result.TurnInArea[i++]);
                var slot = result.TurnInArea[i++];
                SetPosition(index, x, y, slot);
            }

            Engine.SettleRail();
        }

        _handler.OnTurnTimeElapsed();
        ChangeTurn(true, true);

        return true;
    }

    /// <summary>
    /// Apply a shot result (positions, contacts, pockets) and run the rules.
    /// The server calls it with its own <see cref="BuildShotResult"/>; clients with the server's.
    /// </summary>
    public bool DoNotifyTStat(ShotResult result, bool recompute = false)
    {
        if (Phase != GamePhase.Moving && Phase != GamePhase.Reserved)
        {
            return false;
        }

        // The original also had a server-side "recompute the shot" branch guarded by a flag that was never
        // set anywhere, so the branch was dead and is not ported (see docs/divergences.md).
        Engine.Stop();
        GroupsJustAssigned = false;
        FirstCollidedBall = null;
        TurnPocketed.Clear();
        TurnCollided = result.TurnCollided;
        SideCollided = result.SideCollided;

        if (TurnCollided)
        {
            FirstCollidedBall = Balls[result.FirstCollidedBall];
        }

        Pocketed = result.TurnPocketed.Count != 0;

        if (Pocketed)
        {
            for (var i = 0; i < result.TurnPocketed.Count; i++)
            {
                TurnPocketed.Add(Balls[result.TurnPocketed[i]]);
            }
        }

        for (var j = 0; j < result.TurnInArea.Count;)
        {
            var index = result.TurnInArea[j++];
            var x = Fixed.FromRaw(result.TurnInArea[j++]);
            var y = Fixed.FromRaw(result.TurnInArea[j++]);
            var slot = result.TurnInArea[j++];
            SetPosition(index, x, y, slot);
        }

        Engine.SettleRail();

        switch (Rules.JudgeShot())
        {
            case RulesVerdict.Continue:
                ChangeTurn(Rules.IsTurnChanged, false);
                break;
            case RulesVerdict.GameOver:
                EndGame(Rules.GetWinFlag());
                break;
            case RulesVerdict.ChooseGroup:
                Phase = GamePhase.ChoosingGroup;
                _handler.OnChooseGroup(Turn);
                break;
        }

        return true;
    }

    public override bool DoResign(int turn)
    {
        if (Running)
        {
            EndGame(turn != Turn);
            return true;
        }

        return false;
    }

    /// <summary>The shooter calls a pocket.</summary>
    public bool DoSetSlot(int turn, int slot)
    {
        if (Turn == turn && Phase == GamePhase.Aiming && Rules.GetSlotIndex() != -1)
        {
            SelectedSlotIndex = slot;
            _handler.OnPocketSelected(slot);

            return true;
        }

        return false;
    }

    public override bool DoStop()
    {
        if (Running)
        {
            DoStop(null);
            return true;
        }

        return false;
    }

    /// <summary>Strike ball <paramref name="index"/> (see <see cref="PoolBall.Start"/> for the parameters).</summary>
    public bool DoStrike(int turn, int index, YIPoint cueTip, YIPoint englishOffset, YIPoint firstContact, int hintBall)
    {
        if (Turn != turn)
        {
            return false;
        }

        if (Phase != GamePhase.Aiming)
        {
            return false;
        }

        BeforeStrike?.Invoke(new StrikeInfo(turn, index, cueTip.NewCopy(), englishOffset.NewCopy(), firstContact.NewCopy(), hintBall));
        Pocketed = false;
        TurnCollided = false;
        SideCollided = false;
        FirstCollidedBall = null;
        TurnPocketed.Clear();
        Rules.OnStrike();

        foreach (var ball in Balls)
        {
            ball.SetNull();
        }

        _index = index;
        _cueTip = cueTip;
        _englishOffset = englishOffset;
        _firstContact = firstContact;
        _hintBall = hintBall;
        FirstStrike = IsFirstStrike();
        // The original guarded this with a flag that is never set, so it always runs.
        var openingBreak = IsOpeningBreakShot(GetBall(index), hintBall);

        if (openingBreak || IsBreak(index))
        {
            cueTip = VaryBreakPower(Balls[index], cueTip, openingBreak);
        }

        lock (Engine.SyncRoot)
        {
            Phase = GamePhase.Moving;
            // Even a paper-thin tap should complete through the normal stop path.
            Engine.Moving = true;

            foreach (var ball in Balls)
            {
                ball.SetOpeningBreak(openingBreak);
            }

            _handler.OnStrike(turn);
            Engine.OnStrike();
            Balls[index].Start(cueTip, englishOffset, firstContact, hintBall);
        }

        return true;
    }

    public bool DoUpdateCue(int turn)
    {
        if (Turn == turn && Phase == GamePhase.Aiming)
        {
            _handler.HandleUpdateCue(turn);
            return true;
        }

        return false;
    }

    public bool DoUpdateEnglish(int turn)
    {
        if (Turn == turn && Phase == GamePhase.Aiming)
        {
            _handler.HandleUpdateEnglish(turn);
            return true;
        }

        return false;
    }

    /// <summary>Move a ball (ball in hand) if the move is legal.</summary>
    public bool DoUpdatePlacedBall(int turn, int index, Fixed x, Fixed y)
    {
        if (CanUpdatePlacedBall(turn, index, x, y))
        {
            Engine.SetPosition(index, x, y, -1);
            _handler.OnBallPlaced(Balls[index]);

            return true;
        }

        return false;
    }

    public bool CanUpdatePlacedBall(int turn, int index, Fixed x, Fixed y)
    {
        var ball = GetBall(index);

        if (Turn != turn || !Running || Phase != GamePhase.Aiming || !Rules.CanPlaceBall(ball))
        {
            return false;
        }

        if (!Engine.PointInPlayArea(x, y) || !Engine.IsFreeSpot(index, x, y))
        {
            return false;
        }

        return !Rules.RestrictsBreakPlacement() || !ReferenceEquals(ball, Rules.WhiteBall)
            || !IsFirstStrike() || Rules.GetAimBallInitialArea().ContainsPoint(x, y);
    }

    public bool GetInitialAimState() => Training || InitialAimState;

    public PoolBall GetBall(int index) => Balls[index];

    public List<PoolBall> GetBallsInPlayArea() => new(Engine.BallsInPlayArea);

    /// <summary>The table's time per move in seconds (its timer property), or -1 when the game isn't set up.</summary>
    public int InitialTimePerMove => _initialTimePerMove ?? -1;

    public Pocket? SelectedSlot => SelectedSlotIndex == -1 ? null : Context.Geometry.Pockets[SelectedSlotIndex];

    public void HandleBallCollision(PoolBall a, PoolBall b)
    {
        // Diagnostics read fields only: calling a vector method here would touch its cache and change the physics.
        Context.Diagnostic?.Invoke(a, $"collision with ball {b.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)}", a.X, a.Y);

        if (!TurnCollided)
        {
            FirstCollidedBall = a.IsMoving ? b : a;
            TurnCollided = true;
            _handler?.HandleFirstContact(FirstCollidedBall);
        }

        if (_handler is not null)
        {
            if (a.Velocity.Abs() > Fixed.Five || b.Velocity.Abs() > Fixed.Five)
            {
                _handler.HandleCollision(CollisionKind.Ball);
            }
            else
            {
                _handler.HandleCollision(CollisionKind.SoftBall);
            }
        }
    }

    public void HandleIterate() => _handler.HandleIterate();

    public void HandlePocket(PoolBall ball)
    {
        Context.Diagnostic?.Invoke(ball, "pocketed", ball.X, ball.Y);
        TurnPocketed.Add(ball);
        Pocketed = true;
    }

    public void HandleShiftFromIntersect() => _handler.HandleShiftFromIntersect();

    public void HandleSideCollision(PoolBall ball)
    {
        Context.Diagnostic?.Invoke(ball, "cushion", ball.X, ball.Y);
        SideCollided = true;
    }

    public void HandleStop() => _handler.HandleStopMoving();

    public void InitializeEngine() =>
        Engine.Initialize(Context.Geometry.PlayAreaBalls, Context.Geometry.Obstacles, Context.Geometry.Pockets, Balls);

    public override void InitializeProperties(IReadOnlyDictionary<string, string> properties, IGameHandler handler)
    {
        _handler = (IPoolHandler)handler;
        _initialTimePerMove = null;
        _result = new ShotResult();

        if (IsTraining(properties))
        {
            Training = true;
        }

        if (IsAutomatic(properties))
        {
            Automatic = true;
            Training = true;
        }

        _initialTimePerMove = GetTimer(properties);

        if (Training && IsNineBallGame(properties))
        {
            Rules = new NineBallTrainingSetup(this);
        }
        else if (Training)
        {
            Rules = new TrainingSetup(this);
        }
        else if (IsNineBallGame(properties))
        {
            Rules = new NineBallSetup(this);
        }
        else
        {
            Rules = new EightBallSetup(this);
        }

        Engine = new PoolEngine(Context, this);
        Balls = new PoolBall[Rules.BallCount];
        TurnNumber = 0;
    }

    public override bool IsCurrentTurn(int turn) => Turn == turn && (InitialAimState || !UseInitialTimePerMove());

    /// <summary>Every ball except the cue ball is still at its rack position.</summary>
    public bool IsFirstStrike()
    {
        foreach (var ball in Balls)
        {
            if (ReferenceEquals(ball, Rules.WhiteBall) || ball.IsAtInitialPosition)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// A shot of ball <paramref name="index"/> would be a break: every other ball is still at its rack position. Unlike
    /// <see cref="IsFirstStrike"/> it also holds in training, which has no <see cref="ISetup.WhiteBall"/>, once the cue ball is moved.
    /// </summary>
    private bool IsBreak(int index)
    {
        foreach (var ball in Balls)
        {
            if (ball.Index != index && !ReferenceEquals(ball, Rules.WhiteBall) && !ball.IsAtInitialPosition)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when the ball is <b>not</b> in a pocket.</summary>
    public bool IsOnTable(PoolBall ball) => !Engine.BallsInSlot.Contains(ball);

    public bool IsSameTurn(int turn) => Turn == turn;

    public override void Read(IWireReader input)
    {
        Running = input.ReadBoolean();
        _seed = input.ReadInt64();
        Turn = input.ReadInt();
        _lastBreaker = input.ReadInt();
        Phase = (GamePhase)input.ReadInt();
        TurnNumber = input.ReadInt();
        Group0 = (BallGroup)input.ReadInt();
        Group1 = (BallGroup)input.ReadInt();
        InitialAimState = input.ReadBoolean();
        SelectedSlotIndex = input.ReadInt();

        var count = input.ReadInt();

        for (var j = 0; j < count; j++)
        {
            var ball = new PoolBall();
            ball.SetPool(this);
            ball.SetHandler(_handler);
            ball.Read(input);
            Balls[ball.Index] = ball;
        }

        InitializeEngine();
        Rules.Read(input);
        Rules.InitializeWB();
        _handler.OnStateLoaded();
    }

    public void Reset()
    {
        Engine.Reset();

        InitialAimState = true;
        Group0 = BallGroup.None;
        Group1 = BallGroup.None;
        TurnPocketed.Clear();
        FirstCollidedBall = null;
        TurnCollided = false;
        Pocketed = false;
        SideCollided = false;
        SelectedSlotIndex = -1;
        Phase = GamePhase.Aiming;

        Rules.InitializeWB();
    }

    /// <summary>The shooter picks a group after an open-table pot.</summary>
    public bool SelectGroup(int turn, BallGroup group)
    {
        if (Turn == turn && Phase == GamePhase.ChoosingGroup)
        {
            AssignGroups(group);
            Phase = GamePhase.Aiming;
            ChangeTurn(false, false);

            return true;
        }

        return false;
    }

    public bool SetPosition(int index, Fixed x, Fixed y, int slot) => Engine.SetPosition(index, x, y, slot);

    public override void Setup()
    {
        Running = false;
        _seed = 0x00000110F1E74C51L;
        Turn = 0;
        _lastBreaker = -1;
        Phase = GamePhase.Aiming;
        TurnNumber = 0;
        Group0 = BallGroup.None;
        Group1 = BallGroup.None;
        InitialAimState = true;
        SelectedSlotIndex = -1;

        var count = Rules.BallCount;
        var nineBall = Rules is NineBallSetup or NineBallTrainingSetup;

        for (var j = 0; j < count; j++)
        {
            var initialPosition = Rules.GetInitialPosition(j);
            var ball = new PoolBall
            {
                Index = j,
                X0 = initialPosition.X,
                Y0 = initialPosition.Y,
                Radius = Fixed.FromInt(10),
                PocketIndex = -1,
                BitMask = nineBall ? NineBallBits[j] : EightBallBits[j],
                Group = nineBall ? NineBallTypes[j] : EightBallTypes[j],
            };
            ball.SetCoordinates(initialPosition.X, initialPosition.Y);
            ball.SetPool(this);
            ball.SetHandler(_handler);
            Balls[j] = ball;
        }

        InitializeEngine();
        Rules.InitializeWB();
        _handler.OnStateLoaded();
    }

    /// <summary>
    /// The server, as a 9-ball game is about to start: gives each ball of the rack its place for this game, a hair off
    /// its spot (<see cref="PoolContext.LegacyExactRack"/>), and never the cue ball. Always right and down, so every ball is
    /// still drawn on its spot's pixel. False when the rack is as it was, so there's nothing to tell the other tables
    /// (<see cref="SetRackPlace"/>).
    /// </summary>
    public bool VaryRack()
    {
        if (Context.LegacyExactRack || Rules is not NineBallSetup)
        {
            return false;
        }

        for (var j = 1; j < Balls.Length; j++)
        {
            var spot = Rules.GetInitialPosition(j);
            SetRackPlace(j, spot.X + NextRackOffset(), spot.Y + NextRackOffset());
        }

        return true;
    }

    private Fixed NextRackOffset() => Fixed.FromRaw((int)(Context.MathRandom() * RackOffsetLimit));

    /// <summary>
    /// How this game's break varies: 1 to 65536, from the least power to the most (<see cref="VaryBreakPower"/>), or 0 to play
    /// it exactly as struck. The server draws it as the game starts and tells every table then, so the shooter's own
    /// table plays the break at once.
    /// </summary>
    public int BreakPowerDraw { get; set; }

    /// <summary>
    /// The server, as a game starts or a training table is racked again: draws <see cref="BreakPowerDraw"/>. False when
    /// breaks are left as struck (<see cref="PoolContext.LegacyBreakPower"/>), so there's nothing to tell the other tables.
    /// </summary>
    public bool DrawBreakPower()
    {
        if (Context.LegacyBreakPower)
        {
            return false;
        }

        BreakPowerDraw = 1 + (int)(Context.MathRandom() * BreakPowerDrawLimit);

        return true;
    }

    /// <summary>
    /// The cue tip with this game's draw applied: the pull ends up anywhere within 10 pixels of what was pulled, but never
    /// past full power, so a full break loses up to 10 of its 120 as in the original. (The original used whole pixels,
    /// drawn by the shooter's client, and cut what went past the ends; a cut would let a break just short of full
    /// power come out at exactly full power in half the games.)
    /// </summary>
    private YIPoint VaryBreakPower(PoolBall ball, YIPoint cueTip, bool boosted)
    {
        var tip = new YIVector(ball, cueTip);
        // The pull starts at the ball's edge, and the boost stretches the whole of it, from the ball's centre.
        var power = Fixed.Min((boosted ? tip.Abs() / BreakBoost : tip.Abs()) - ball.Radius, FullPower);

        if (BreakPowerDraw == 0 || power < Fixed.One)
        {
            return cueTip;
        }

        var least = Fixed.Max(power - BreakPowerSpread, Fixed.One);
        var most = Fixed.Min(power + BreakPowerSpread, FullPower);
        var played = least + (most - least) * Fixed.FromRaw(BreakPowerDraw);
        tip.Multiply((played + ball.Radius) / (power + ball.Radius));
        var varied = ball.NewCopy();
        varied.Add(tip);

        return varied;
    }

    /// <summary>Where a ball goes when the balls are next racked.</summary>
    public void SetRackPlace(int index, Fixed x, Fixed y)
    {
        var ball = GetBall(index);
        ball.X0 = x;
        ball.Y0 = y;
    }

    public void PlaceBallAvoidingOverlap(PoolBall ball, Fixed x, Fixed y) => Engine.PlaceAvoidingOverlap(ball, x, y);

    /// <summary>Snapshot the shot's outcome (reuses one instance, as in the original).</summary>
    public ShotResult BuildShotResult()
    {
        _result.Reset();
        _result.TurnCollided = TurnCollided;
        _result.SideCollided = SideCollided;

        if (TurnCollided)
        {
            _result.FirstCollidedBall = FirstCollidedBall!.Index;
        }

        if (Pocketed)
        {
            for (var i = 0; i < TurnPocketed.Count; i++)
            {
                _result.TurnPocketed.Add(TurnPocketed[i].Index);
            }
        }

        foreach (var ball in Balls)
        {
            _result.TurnInArea.Add(ball.Index);
            _result.TurnInArea.Add(ball.X.Raw);
            _result.TurnInArea.Add(ball.Y.Raw);
            _result.TurnInArea.Add(ball.Slot);
        }

        return _result;
    }

    public override string ToString()
    {
        var builder = new System.Text.StringBuilder("Pool \n");
        builder.Append("m_turn=").Append(Turn).Append('\n');
        builder.Append("m_playedBefore=").Append(_playedBefore).Append('\n');
        builder.Append("m_aimStateInit=").Append(InitialAimState).Append('\n');
        builder.Append("m_currentState=").Append((int)Phase).Append('\n');
        builder.Append("m_turnNum=").Append(TurnNumber).Append('\n');

        foreach (var ball in Balls)
        {
            builder.Append(ball).Append('\n');
        }

        builder.Append("last strike data.\n");
        builder.Append("cueDist=").Append(_cueTip).Append("englishDist=").Append(_englishOffset)
            .Append("firstColl=").Append(_firstContact).Append("collBall=").Append(_hintBall);

        return builder.ToString();
    }

    public bool UseInitialTimePerMove() => InitialTimePerMove != -1;

    /// <summary>Called when the 8 went into a pocket other than the called one.</summary>
    public void OnWrongPocket()
    {
    }

    public void SetInitialAimState(bool value) => InitialAimState = value;

    public override void Write(IWireWriter output)
    {
        output.WriteBoolean(Running);
        output.WriteInt64(_seed);
        output.WriteInt(Turn);
        output.WriteInt(_lastBreaker);
        output.WriteInt((int)Phase);
        output.WriteInt(TurnNumber);
        output.WriteInt((int)Group0);
        output.WriteInt((int)Group1);
        output.WriteBoolean(InitialAimState);
        output.WriteInt(SelectedSlotIndex);

        output.WriteInt(Balls.Length);

        foreach (var ball in Balls)
        {
            ball.Write(output);
        }

        Rules.Write(output);
    }

    public bool IsWhiteBall(PoolBall ball) => Rules.IsWhiteBall(ball);

    /// <summary>Give <paramref name="group"/> to seat 0 and the other group to seat 1.</summary>
    public void AssignGroups(BallGroup group)
    {
        var other = group != BallGroup.Solids ? BallGroup.Solids : BallGroup.Stripes;
        Group0 = group;
        Group1 = other;
        _handler.OnGroupsAssigned(Group0);
        GroupsJustAssigned = true;
    }

    /// <summary>Every object ball is still at its rack position.</summary>
    public bool IsRackUntouched()
    {
        var white = Rules.WhiteBall;

        foreach (var ball in Balls)
        {
            if (ReferenceEquals(ball, white) || ball.IsAtInitialPosition)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>End the game; <paramref name="shooterWins"/> decides each seat's <see cref="SeatResult"/>.</summary>
    public void EndGame(bool shooterWins)
    {
        if (!Running)
        {
            return;
        }

        var result = new ByteArrayData(2);
        var mine = (sbyte)(shooterWins ? SeatResult.Won : SeatResult.Lost);
        var theirs = (sbyte)(shooterWins ? SeatResult.Lost : SeatResult.Won);
        result.SetByte(Turn, mine);
        result.SetByte(1 - Turn, theirs);
        var name = _handler.GetSeatName(shooterWins ? 1 - Turn : Turn);

        if (name is not null)
        {
            _playedBefore = true;
        }

        _handler.OnGameOver(result);
        DoStop(result);
        SelectedSlotIndex = -1;
    }

    public void SetSetup(ISetup setup) => Rules = setup;
}
