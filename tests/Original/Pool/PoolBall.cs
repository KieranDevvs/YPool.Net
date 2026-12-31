using System;
using System.Numerics;
using YPool.Common.Protocol.Wire;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// A ball on the table (or, built with the pixel constructor, a fixed ball obstacle).
/// Position is the inherited <see cref="YIPoint.X"/>/<see cref="YIPoint.Y"/> in 16.16 pixels.
/// <para>Motion state: <see cref="Velocity"/> (velocity per tick), <see cref="Roll"/> (the rolling/top-spin vector the
/// velocity converges to while sliding), <see cref="SpinState"/> (side spin) and <see cref="Sliding"/>.</para>
/// <para>Every method mirrors the original line by line.</para>
/// </summary>
[SnapshotState]
public sealed partial class PoolBall : YIPoint, IWireSerializable
{
    public Fixed Radius;

    [SnapshotFormerName("Vel")]
    public YIVector Velocity;

    /// <summary>Per-ball bit flag (from <c>Pool._d</c>/<c>nineBallD</c>).</summary>
    public int BitMask;

    /// <summary>Group (0 cue/8, 0x400 solids, 0x800 stripes) or 0x800 for the 9-ball.</summary>
    [SnapshotFormerName("Type")]
    public BallGroup Group;

    [SnapshotFormerName("WX")]
    public YIVector Roll;

    /// <summary>Side spin.</summary>
    [SnapshotFormerName("H")]
    public Vel SpinState;

    public bool Sliding;
    public int Index;
    public Fixed X0;
    public Fixed Y0;

    [SnapshotIgnore]
    public IPoolHandler? Handler;

    /// <summary>The cushion found by the last <see cref="TimeToObstacle"/>.</summary>
    public Obstacle? Obstacle;

    /// <summary>Unused.</summary>
    [SnapshotFormerName("O")]
    public int Unused;

    /// <summary>Pocket index, or -1 while on the table.</summary>
    public sbyte PocketIndex;

    // Scratch vectors and point, reused across calls.
    [SnapshotFormerName("_u")]
    private YIVector _rollTransfer;

    [SnapshotFormerName("_v")]
    private YIVector _velocityTransfer;

    [SnapshotFormerName("_w")]
    private YIVector _workVector;

    private YIVector _x;

    [SnapshotFormerName("_a")]
    private YIVector _velocityBeforeCollision;

    [SnapshotFormerName("_c")]
    private YIVector _direction;

    [SnapshotFormerName("_d")]
    private YIPoint _contactPoint;

    /// <summary>The aimer supplied a first-contact hint for this shot.</summary>
    public bool BallCollided;

    [SnapshotFormerName("_firstColl")]
    private YIPoint? _firstContact;

    [SnapshotFormerName("_collBall")]
    private int _hintBall;

    [SnapshotFormerName("_h2")]
    private YIVector _unusedVector;

    /// <summary>The ball may leave the bounce-free zone this tick (checked for out-of-bounds).</summary>
    public bool NearCushion;

    /// <summary>
    /// The ball's path this tick passed over a pocket and it was put there (<see cref="CatchOverPocket"/>): the engine
    /// drops it in at the end of the tick, if the pocket's own look hasn't. Never set between ticks.
    /// </summary>
    [SnapshotIgnore]
    public bool CaughtOverPocket;

    /// <summary>
    /// The ball has hit a cushion this tick for being on its line (<c>Obstacle.IsOnLine</c>): once a tick, so a ball
    /// on two cushions' lines at once (in a pocket's jaw) can't be bounced between them for ever. Never set between ticks.
    /// </summary>
    [SnapshotIgnore]
    public bool HitOnLine;

    /// <summary>This strike is an opening break.</summary>
    public bool OpeningBreak;

    /// <summary>How many ticks the ball has slid with nothing else changing its velocity or roll (<see cref="SlideGoesRound"/>).</summary>
    [SnapshotIgnore]
    private int _slideTicks;

    /// <summary>What the last tick of the slide left.</summary>
    [SnapshotIgnore]
    private SlideState _slideLast;

    /// <summary>What an earlier tick of the slide left: the 1st, 2nd, 4th, 8th and so on.</summary>
    [SnapshotIgnore]
    private SlideState _slideMark;

    [SnapshotIgnore]
    public IPoolParams? Pool;

    public PoolBall()
        : base(Fixed.Zero, Fixed.Zero)
    {
        Velocity = new YIVector();
        Group = BallGroup.None;
        Roll = new YIVector();
        SpinState = new Vel();
        Sliding = true;

        X0 = Fixed.Zero;
        Y0 = Fixed.Zero;
        Unused = 1;
        PocketIndex = -1;

        _rollTransfer = new YIVector();
        _velocityTransfer = new YIVector();
        _workVector = new YIVector();
        _x = new YIVector();
        _velocityBeforeCollision = new YIVector();
        _direction = new YIVector();
        _contactPoint = new YIPoint();
        BallCollided = false;
        _unusedVector = new YIVector();
        NearCushion = false;
        OpeningBreak = false;

        Reset();
    }

    /// <summary>A fixed ball at (<paramref name="x"/>, <paramref name="y"/>) with <paramref name="radius"/>, all in pixels; used for ball obstacles.</summary>
    public PoolBall(int x, int y, int radius)
        : base(Fixed.FromInt(x), Fixed.FromInt(y))
    {
        Velocity = new YIVector();
        Group = BallGroup.None;
        Roll = new YIVector();
        SpinState = new Vel();
        Sliding = true;

        Unused = 1;
        PocketIndex = -1;

        _rollTransfer = new YIVector();
        _velocityTransfer = new YIVector();
        _workVector = new YIVector();
        _x = new YIVector();
        _velocityBeforeCollision = new YIVector();
        _direction = new YIVector();
        _contactPoint = new YIPoint();
        _unusedVector = new YIVector();

        Radius = Fixed.FromInt(radius);
    }

    /// <summary>No time from the aimer's hint (as raw -1, which the comparisons rely on).</summary>
    private static readonly Fixed NoGuidedTime = Fixed.FromRaw(-1);

    [SnapshotFormerName("Ctx")]
    internal PoolContext GameContext => Pool!.Context;

    /// <summary>Set the opening-break boost from the cue ball's speed.</summary>
    public static void SetBreakBoost(PoolContext context, YIVector velocity)
    {
        var speed = (int)velocity.Abs().ToFloat();
        var boost = 0x10000;

        if (speed > 5)
        {
            boost += (speed - 5) * 579;
        }

        context.BreakBoost = Fixed.FromRaw(boost);
    }

    public void Assign(PoolBall ball)
    {
        Index = ball.Index;
        X0 = ball.X0;
        Y0 = ball.Y0;
        X = ball.X;
        Y = ball.Y;
        PocketIndex = ball.PocketIndex;
        Radius = ball.Radius;
        BitMask = ball.BitMask;
        Group = ball.Group;

        Reset();
    }

    public Vel SideSpin => SpinState;

    /// <summary>Drop the ball into a pocket it is over, or let a nearby pocket pull it in slightly.</summary>
    public void CheckSlots(Pocket[]? pockets)
    {
        if (pockets is null)
        {
            return;
        }

        // (The area test is pure, so the cheaper test goes first.)
        if (!IsMoving
            || (GameContext.PocketAreaInUse is { } area
                && area.ContainsPoint((int)X.ToFloat(), (int)Y.ToFloat())))
        {
            return;
        }

        foreach (var pocket in pockets)
        {
            if (pocket is null)
            {
                continue;
            }

            // Captures and IsNear are both a (pure) distance test: computed once.
            var distance = pocket.Distance(this);

            if (distance < pocket.Radius - Fixed.Epsilon)
            {
                DropInto(pocket);
                break;
            }

            if (distance <= pocket.Radius + Pocket.Margin)
            {
                pocket.AddPullTo(Velocity, this);
            }
        }
    }

    /// <summary>Position and identity only.</summary>
    public PoolBall CopyBall()
    {
        var result = new PoolBall();
        result.SetCoordinates(X, Y);
        result.Radius = Radius;
        result.Index = Index;
        result.X0 = X0;
        result.Y0 = Y0;
        result.PocketIndex = PocketIndex;
        result.BitMask = BitMask;
        result.Group = Group;

        return result;
    }

    public sbyte Slot
    {
        get => PocketIndex;
        set => PocketIndex = value;
    }

    public float FloatX => X.ToFloat();

    public float FloatY => Y.ToFloat();

    public bool InSlot => PocketIndex >= 0;

    public bool IsAtInitialPosition => X == X0 && Y == Y0;

    public bool IsMoving => Velocity.X != Fixed.Zero || Velocity.Y != Fixed.Zero;

    public bool IsStripe => Group == BallGroup.Stripes;

    /// <summary>
    /// Move by <paramref name="ticks"/> ticks of velocity. If the ball ends up outside the table (and not over a
    /// pocket), put it back inside the cushion it went into (<see cref="PutBackInsideCushion"/>), or push it towards the
    /// centre until it's clear of the other balls (see <see cref="PoolContext.LegacyOutOfBoundsFix"/>).
    /// Returns whether the ball still has any motion or spin.
    /// </summary>
    public bool Advance(Fixed ticks)
    {
        if (IsMoving)
        {
            var stepStartX = X;
            var stepStartY = Y;
            Velocity.CopyTo(_workVector);
            _workVector.Multiply(ticks);
            Add(_workVector);

            // Caught over a pocket, it's the pocket's to take (at the next look), wherever that is.
            var caught = PocketIndex == -1 && !GameContext.LegacyPocketSweep && CatchOverPocket(stepStartX, stepStartY);

            if (!caught && NearCushion && PocketIndex == -1 && !GameContext.InArea.ContainsPoint(X, Y))
            {
                var overPocket = false;

                for (var i = 0; i < 6; i++)
                {
                    if (!GameContext.PocketBoxesInUse[i].ContainsPoint(X, Y))
                    {
                        continue;
                    }

                    overPocket = true;

                    break;
                }

                // Back inside the cushion it went into; failing that (another ball is there), or as the original did,
                // towards the centre until clear of the other balls (see PoolContext.LegacyOutOfBoundsFix).
                if (!overPocket && (GameContext.LegacyOutOfBoundsFix || !PutBackInsideCushion()))
                {
                    var fromX = X;
                    var fromY = Y;
                    // The original also computed a scaled, negated copy of the velocity here; the result was unused and had no side effects.
                    var towardsCenter = new YIVector(this, GameContext.Geometry.CenterPoint);
                    towardsCenter.Normalize();
                    towardsCenter.Multiply(Fixed.Two);
                    var others = Pool!.GetBallsInPlayArea();
                    var playArea = GameContext.Geometry.PlayAreaBalls;

                    for (var overlapping = false; !playArea.ContainsPoint(X, Y) || overlapping;)
                    {
                        Add(towardsCenter);
                        var touching = false;

                        for (var k = 0; k < others.Count; k++)
                        {
                            var other = others[k];

                            if (!ReferenceEquals(this, other) && Distance(other) < Fixed.FromInt(20))
                            {
                                touching = true;
                            }
                        }

                        overlapping = touching;
                    }

                    GameContext.Diagnostic?.Invoke(this, "out-of-bounds fix", fromX, fromY);
                }
            }
        }

        if (IsMoving || Roll.Abs() > Fixed.Zero || SpinState.AbsSpin > Fixed.Zero)
        {
            Handler?.HandleSetPosition(Index, BallPositionKind.Moved, X, Y, Roll, SpinState);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Out of the play area (inside a cushion): back to the nearest point in it, just inside the cushion (both, in a
    /// corner), slid along the cushion clear of a ball it's then on (touching it, as a ball pressed against another on
    /// a cushion is); the velocity heading into the cushion bounces off it, a quarter of that lost, as a cushion takes
    /// it (without the spin a cushion gives: this only catches what the cushions missed). Wedged between balls, it's
    /// put back on the cushion all the same, a little on one of them: balls overlapping and closing collide at once,
    /// which parts them, where pushing it clear of them took it through them (docs/divergences.md row 54). True: it's
    /// always put back.
    /// </summary>
    private bool PutBackInsideCushion()
    {
        var area = GameContext.Geometry.PlayAreaBalls;
        var right = area.Left + area.Width - Fixed.FromRaw(1);
        var bottom = area.Top + area.Height - Fixed.FromRaw(1);
        var fromX = X;
        var fromY = Y;
        var outsideX = X < area.Left || X > right;
        var outsideY = Y < area.Top || Y > bottom;

        var x = X < area.Left ? area.Left : X > right ? right : X;
        var y = Y < area.Top ? area.Top : Y > bottom ? bottom : Y;
        var (onCushionX, onCushionY) = (x, y);
        var others = Pool!.GetBallsInPlayArea();
        var widthSquared = Fixed.FromInt(400);

        // Along the cushion, away from each ball the spot is on (a few times: clearing one may put it on another); not
        // in a corner, where there's no along.
        for (var pass = 0; pass < 3 && outsideX != outsideY; pass++)
        {
            var moved = false;

            for (var k = 0; k < others.Count; k++)
            {
                var other = others[k];

                if (ReferenceEquals(this, other) || !Overlaps(x, y, other))
                {
                    continue;
                }

                var deltaX = x - other.X;
                var deltaY = y - other.Y;

                // Across the cushion the other ball is this far off; along it, the rest of a ball's width (and a 32nd of a
                // pixel: the root is a little low).
                var across = outsideX ? deltaX : deltaY;
                var along = (widthSquared - across * across).Sqrt() + Fixed.FromRaw(2048);
                var side = outsideX ? deltaY : deltaX;

                if (side == Fixed.Zero)
                {
                    side = outsideX ? fromY - other.Y : fromX - other.X;
                }

                var position = (outsideX ? other.Y : other.X) + (side < Fixed.Zero ? -along : along);

                if (outsideX)
                {
                    y = position;
                }
                else
                {
                    x = position;
                }

                moved = true;
            }

            if (!moved)
            {
                break;
            }
        }

        // Slid off the end of the cushion, or still on a ball: on the cushion where it went in, all the same.
        var clear = area.ContainsPoint(x, y);

        for (var k = 0; k < others.Count && clear; k++)
        {
            clear = ReferenceEquals(this, others[k]) || !Overlaps(x, y, others[k]);
        }

        if (!clear)
        {
            (x, y) = (onCushionX, onCushionY);
        }

        SetCoordinates(x, y);
        var intoCushion = Fixed.Zero;
        var velocityX = Velocity.X;
        var velocityY = Velocity.Y;

        if ((fromX < area.Left && velocityX < Fixed.Zero) || (fromX > right && velocityX > Fixed.Zero))
        {
            intoCushion += velocityX.Abs();
            velocityX = -velocityX;
        }

        if ((fromY < area.Top && velocityY < Fixed.Zero) || (fromY > bottom && velocityY > Fixed.Zero))
        {
            intoCushion += velocityY.Abs();
            velocityY = -velocityY;
        }

        Velocity.Set(velocityX, velocityY);

        if (intoCushion > Fixed.Zero)
        {
            Velocity.Shorten(intoCushion * GameContext.Quarter);
        }

        GameContext.Diagnostic?.Invoke(this, "put back inside the cushion", fromX, fromY);

        return true;
    }

    /// <summary>
    /// A ball at (x, y) would be on <paramref name="other"/>: their centres less than a ball's width (20 pixels) apart.
    /// Balls further off along either axis aren't squared (in 16.16 that overflows past 181 pixels).
    /// </summary>
    private static bool Overlaps(Fixed x, Fixed y, PoolBall other)
    {
        var width = Fixed.FromInt(20);
        var deltaX = x - other.X;
        var deltaY = y - other.Y;

        return deltaX.Abs() < width && deltaY.Abs() < width && deltaX * deltaX + deltaY * deltaY < Fixed.FromInt(400);
    }

    /// <summary>
    /// The ball went from (<paramref name="fromX"/>, <paramref name="fromY"/>) to where it is in a straight line (a step
    /// ends at every cushion and collision). If that line passed over a pocket, close enough to its centre to drop, the
    /// ball is put at the point on it nearest the pocket's centre, where the pocket takes it. Pockets are looked for
    /// only where the ball is, so a fast ball crossing a pocket's mouth in one step flew over it (docs/divergences.md
    /// row 58).
    /// </summary>
    private bool CatchOverPocket(Fixed fromX, Fixed fromY)
    {
        var area = GameContext.PocketAreaInUse;

        // Inside the area no pocket reaches, at both ends: so the whole line is.
        if (area is not null && area.ContainsPoint((int)fromX.ToFloat(), (int)fromY.ToFloat()) && area.ContainsPoint((int)X.ToFloat(), (int)Y.ToFloat()))
        {
            return false;
        }

        Fixed64 lineX = X - fromX;
        Fixed64 lineY = Y - fromY;
        var length = lineX * lineX + lineY * lineY;

        if (length == Fixed64.Zero)
        {
            return false;
        }

        foreach (var pocket in GameContext.Geometry.Pockets)
        {
            // The nearest point of the line to the pocket's centre (as a fraction of the line).
            Fixed64 toPocketX = pocket.X - fromX;
            Fixed64 toPocketY = pocket.Y - fromY;
            var along = (toPocketX * lineX + toPocketY * lineY) / length;

            // Its start is where the pocket looked already. Its end is where it looks next, but the out-of-bounds fix
            // comes first: a ball deep in a pocket's mouth, past the pocket's box, was put back on the table from
            // inside the pocket's reach (docs/divergences.md row 58).
            if (along <= Fixed64.Zero)
            {
                continue;
            }

            var nearestX = along >= Fixed64.One ? X : fromX + (Fixed)(lineX * along);
            var nearestY = along >= Fixed64.One ? Y : fromY + (Fixed)(lineY * along);

            if (pocket.Captures(nearestX, nearestY))
            {
                SetCoordinates(nearestX, nearestY);
                CaughtOverPocket = true;
                GameContext.Diagnostic?.Invoke(this, "caught over a pocket", fromX, fromY);

                return true;
            }
        }

        return false;
    }

    /// <summary>The ball drops into <paramref name="pocket"/>.</summary>
    public void DropInto(Pocket pocket)
    {
        Velocity.Set(Fixed.Zero, Fixed.Zero);
        Roll.Set(Fixed.Zero, Fixed.Zero);
        SpinState.SetSpin(Fixed.Zero);
        X = pocket.X;
        Y = pocket.Y;
        PocketIndex = pocket.IndexByte;
        Handler?.HandleSetPosition(Index, BallPositionKind.Pocketed, X, Y, null, null);
    }

    /// <summary>Apply friction for the rest of the tick.</summary>
    public void NextPosition()
    {
        HitOnLine = false;

        if (IsMoving || Roll.Abs() > Fixed.Zero || SpinState.AbsSpin > Fixed.Zero)
        {
            if (Sliding)
            {
                if (!SlideState.Of(this).SameMotion(_slideLast))
                {
                    _slideTicks = 0;
                }

                SlideStep();

                if (Sliding && !GameContext.LegacySlideCrawl && SlideGoesRound())
                {
                    Roll.SetFrom(Velocity);
                    Sliding = false;
                }
            }
            else
            {
                _slideTicks = 0;
                RollStep();
            }
        }
        else
        {
            _slideTicks = 0;
        }

        SpinState.ReduceSpin(GameContext.SideRotationFriction);
    }

    /// <summary>
    /// Resolve a ball-ball collision for this ball, given the other
    /// ball's velocity before the collision (<paramref name="otherVelocity"/>).
    /// </summary>
    public void ResolveBallCollision(PoolBall other, YIVector otherVelocity)
    {
        var context = GameContext;

        if (BallCollided && _hintBall == other.Index)
        {
            SetPosition(_firstContact!.X, _firstContact.Y);
        }

        if (OpeningBreak)
        {
            _velocityBeforeCollision.SetFrom(Velocity);

            if (context.BreakBoostPending)
            {
                if (IsMoving)
                {
                    SetBreakBoost(context, Velocity);
                }
                else
                {
                    SetBreakBoost(context, otherVelocity);
                }

                context.BreakBoostPending = false;
            }
        }

        _direction.SetFrom(this, other);
        _direction.Normalize();
        var mine = Velocity.Dot(_direction);
        var theirs = otherVelocity.Dot(_direction);
        var delta = mine - theirs;
        _direction.Multiply((Fixed)delta);
        Velocity.SubFrom(_direction);

        if (OpeningBreak && Distance(PoolContext.BreakBoostCenter) < Fixed.FromInt(40) && Index < 11
            && (_velocityBeforeCollision.Norm() < new Fixed64(5) || _velocityBeforeCollision.AngleTo(Velocity) > Fixed.Pi / 4))
        {
            Velocity.Multiply(Velocity.Norm() >= Fixed.One
                ? context.BreakBoost
                : context.BreakBoost * (5 - (int)(Velocity.Abs() * 5).ToFloat()));
        }

        var impulse = Velocity.Projection(_direction).Abs();
        _direction.Normalize();
        ApplyCollisionSpin(impulse, _direction);
        Uncollide();
    }

    /// <summary>Bounce off <see cref="Obstacle"/>.</summary>
    public void ResolveCushionCollision()
    {
        if (Obstacle is null)
        {
            return;
        }

        var context = GameContext;

        if (Velocity.Norm() > Fixed.Four && Handler is not null)
        {
            Handler.HandleCollision(CollisionKind.Cushion);
        }

        var normal = Obstacle.NormalFor(this);
        var spinLoss = Fixed.Zero;
        var normalSpeed = Velocity.Projection(normal).Abs();
        var speedLoss = normalSpeed * context.Quarter;

        if (Roll.IsNonZero)
        {
            var amount = normalSpeed * context.CushionRollLossFactor;
            normal.CopyTo(_direction);
            _direction.Normalize();
            _direction.Multiply(amount);
            spinLoss = _direction.Projection(Roll).Abs();
        }

        var angle = Velocity.AngleFrom(normal);
        Velocity.Rotate(angle * Fixed.Two);
        Velocity.Negate2();
        Velocity.Shorten(speedLoss);

        if (SpinState.AbsSpin > Fixed.Zero)
        {
            var spinChange = context.CushionSpinFactor * normalSpeed;
            spinChange = SpinState.Spin <= Fixed.Zero ? -spinChange : spinChange;
            var appliedSpin = SpinState.AbsSpin <= spinChange.Abs() ? SpinState.Spin : spinChange;
            normal.CopyTo(_direction);
            _direction.Rotate(-Fixed.HalfPi);
            _direction.Normalize();
            _direction.Multiply(appliedSpin);
            Velocity.Add(_direction);
            SpinState.ReduceSpin(appliedSpin);
        }

        if (spinLoss > Fixed.Zero)
        {
            Roll.Shorten(spinLoss);
        }

        // Moving all but along the cushion, the turn through nearly a right angle can round back, leaving the ball
        // still heading into the cushion: then its velocity across the cushion is reversed. Otherwise the tick finds it
        // hitting the cushion at the same instant again, for ever (docs/divergences.md row 55).
        var into = Velocity.Dot(normal);

        if (into < Fixed64.Zero && !context.LegacyCushionBounce)
        {
            normal.CopyTo(_direction);
            _direction.Multiply((Fixed)(-into) * Fixed.Two);
            Velocity.Add(_direction);
        }

        Sliding = true;
        Uncollide();
    }

    public void SetOpeningBreak(bool value) => OpeningBreak = value;

    public override void Read(IWireReader input)
    {
        Index = input.ReadInt();
        X0 = Fixed.FromRaw(input.ReadInt());
        Y0 = Fixed.FromRaw(input.ReadInt());
        X = Fixed.FromRaw(input.ReadInt());
        Y = Fixed.FromRaw(input.ReadInt());
        PocketIndex = input.ReadByte();
        Radius = Fixed.FromRaw(input.ReadInt());
        BitMask = input.ReadInt();
        Group = (BallGroup)input.ReadInt();

        Reset();
    }

    /// <summary>Replaces the motion vectors with fresh objects (fresh caches), as in the original.</summary>
    public void Reset()
    {
        Velocity = new YIVector();
        Roll = new YIVector();
        SpinState = new Vel();
    }

    /// <summary>Back to the initial position, off the pockets, at rest.</summary>
    public void ResetBall()
    {
        Velocity.Set(Fixed.Zero, Fixed.Zero);
        Roll.Set(Fixed.Zero, Fixed.Zero);
        SpinState.Set(Fixed.Zero, Fixed.Zero);
        SpinState.SetSpin(Fixed.Zero);
        PocketIndex = -1;
        SetCoordinates(X0, Y0);
        Handler?.HandleSetPosition(Index, BallPositionKind.Placed, X, Y, Roll, SpinState);
    }

    public void SetHandler(IPoolHandler? handler) => Handler = handler;

    /// <summary>Stop all motion before a strike (note: does not reset <see cref="SpinState"/>'s vector part).</summary>
    public void SetNull()
    {
        Velocity.Set(Fixed.Zero, Fixed.Zero);
        Roll.Set(Fixed.Zero, Fixed.Zero);
        SpinState.SetSpin(Fixed.Zero);
        _velocityTransfer.Set(Fixed.Zero, Fixed.Zero);
        _rollTransfer.Set(Fixed.Zero, Fixed.Zero);
        Sliding = false;

        // Or a table that has seen earlier shots could stop a crawling ball on another tick than one that hasn't.
        _slideTicks = 0;
    }

    public void SetPool(IPoolParams pool)
    {
        Pool = pool;

        if (!pool.Context.BallParametersLoaded)
        {
            UpdateParameters();
        }
    }

    public void SetPosition(Fixed x, Fixed y)
    {
        SetCoordinates(x, y);
        Handler?.HandleSetPosition(Index, BallPositionKind.Moved, x, y, Roll, SpinState);
    }

    /// <summary>Sets the radius from <paramref name="radius"/> pixels.</summary>
    public void SetRadius(int radius) => Radius = Fixed.FromInt(radius);

    /// <summary>
    /// Strike this ball. <paramref name="cueTip"/> is the cue tip position (distance
    /// beyond the radius is the power), <paramref name="englishOffset"/> the contact offset (spin) and
    /// <paramref name="firstContact"/>/<paramref name="hintBall"/> the aimer's first-contact hint (X == 0: none).
    /// </summary>
    public void Start(YIPoint cueTip, YIPoint englishOffset, YIPoint firstContact, int hintBall)
    {
        var context = GameContext;
        var power = Distance(cueTip) - Radius;

        if (power <= Fixed.Zero)
        {
            return;
        }

        var englishLength = englishOffset.Abs();
        var english = englishLength / Radius;
        Fixed speed;

        if (englishLength != Fixed.Zero)
        {
            speed = Fixed.FromFloat(30F) * power * Fixed.FromFloat(0.001F) / Fixed.FromFloat(0.157F);
            var offCentre = (Fixed.One - english * english).Sqrt();
            speed *= offCentre;
        }
        else
        {
            speed = Fixed.FromFloat(30F) * power * Fixed.FromFloat(0.001F) / Fixed.FromFloat(0.157F);
        }

        var direction = new YIVector(X - cueTip.X, Y - cueTip.Y);
        direction.Normalize();
        direction.Multiply(speed);
        Velocity.SetFrom(direction);
        Roll.Set(Fixed.Zero, Fixed.Zero);
        SpinState.Set(Fixed.Zero, Fixed.Zero);

        if (englishLength != Fixed.Zero)
        {
            // Intended design, not real physics (README, "Fuzzing the physics"): these constants put on up to about
            // twice as much roll as speed, more than a real cue can, so a spin shot ends up to about 1.4 times as fast
            // as it was struck. That's the game's English as the original played it; keep it.
            var spin = (Fixed.FromFloat(30F) * (power * (Fixed.FromFloat(0.001F) * (Fixed.FromFloat(2.5F) * english)))) / (Fixed.FromFloat(0.157F) * Radius);

            var spinDir = new YIVector(englishOffset.X, -1 * englishOffset.Y);
            spinDir.Normalize();
            spinDir.Multiply(spin);

            var roll = Velocity.Copy();
            roll.Normalize();
            roll.Multiply(spinDir.Y * Radius);
            Roll.SetFrom(roll);
            SpinState.SetSpin(spinDir.X * Fixed.Two);
        }

        Sliding = true;
        Uncollide();

        if (firstContact.X != Fixed.Zero)
        {
            BallCollided = true;
            _firstContact = firstContact;
            _hintBall = hintBall;
        }
        else
        {
            BallCollided = false;
            _firstContact = null;
            _hintBall = -1;
        }

        if (OpeningBreak)
        {
            context.BreakDirection = Velocity.CopyTo(context.BreakDirection);
            context.BreakDirection.Normalize();

            if (context.BreakDirection.X == Fixed.One)
            {
                context.BreakDirection.Multiply(Fixed.One / 2);
            }

            context.BreakBoostPending = true;
        }
        else
        {
            context.BreakBoostPending = false;
        }

        Handler?.HandleCollision(CollisionKind.Cue);
    }

    public void Stop()
    {
        Velocity.Set(Fixed.Zero, Fixed.Zero);
        Roll.Set(Fixed.Zero, Fixed.Zero);
        SpinState.SetSpin(Fixed.Zero);
        Handler?.HandleSetPosition(Index, BallPositionKind.Stopped, X, Y, Roll, SpinState);
    }

    /// <summary>Time (16.16 fraction of a tick) until this ball touches <paramref name="other"/>.</summary>
    public Fixed TimeToBall(PoolBall other) => TimeToBall(other, catchOverlap: false);

    /// <summary>
    /// Time (16.16 fraction of a tick) until this ball touches <paramref name="other"/>. With
    /// <paramref name="catchOverlap"/>, balls already touching or overlapping and still closing meet now (the smallest
    /// time, as the engine takes only times above zero) instead of at the time the gap closed, which has passed, or at
    /// a time too small to be one (docs/divergences.md rows 44 and 57).
    /// </summary>
    public Fixed TimeToBall(PoolBall other, bool catchOverlap) => TimeToBall(other, catchOverlap, catchOverlap);

    /// <summary>
    /// As <see cref="TimeToBall(PoolBall, bool)"/>; <paramref name="catchTouching"/>: balls a hair apart and closing,
    /// whose time to meet is too small to be one, meet now too (docs/divergences.md row 57).
    /// </summary>
    public Fixed TimeToBall(PoolBall other, bool catchOverlap, bool catchTouching)
    {
        var contactDistance = Radius + other.Radius;
        var dvx = Velocity.X - other.Velocity.X;
        var dvy = Velocity.Y - other.Velocity.Y;
        var deltaX = X - other.X;
        var deltaY = Y - other.Y;

        if (dvx == Fixed.Zero && dvy == Fixed.Zero)
        {
            return NearFirstCollisionWithinTick(other, Fixed.Two);
        }

        if (deltaX.Abs() - dvx.Abs() > contactDistance + Fixed.Five
            && deltaY.Abs() - dvy.Abs() > contactDistance + Fixed.Five)
        {
            return NearFirstCollisionWithinTick(other, Fixed.Two);
        }

        Fixed64 wideContactDistance = contactDistance;
        Fixed64 wideVelocityDeltaX = dvx;
        Fixed64 wideVelocityDeltaY = dvy;
        Fixed64 wideDeltaX = deltaX;
        Fixed64 wideDeltaY = deltaY;
        var quadratic = wideVelocityDeltaX * wideVelocityDeltaX + wideVelocityDeltaY * wideVelocityDeltaY;

        if (quadratic == Fixed64.Zero)
        {
            return NearFirstCollisionWithinTick(other, Fixed.Two);
        }

        var linear = Fixed64.Two * (wideDeltaX * wideVelocityDeltaX + wideDeltaY * wideVelocityDeltaY);
        var constant = wideDeltaX * wideDeltaX + wideDeltaY * wideDeltaY - wideContactDistance * wideContactDistance;
        var delta = linear * linear - Fixed64.Four * (quadratic * constant);

        if (delta < Fixed64.Zero)
        {
            return NearFirstCollisionWithinTick(other, Fixed.Two);
        }

        var sqrtDelta = delta.Sqrt();
        var x2 = (-linear - sqrtDelta) / (Fixed64.Two * quadratic);

        // Closing and touching now: overlapping already (the time they met has passed), or a hair apart (the time is
        // less than the smallest time there is, so it comes out as none). Either way they meet now.
        if (catchOverlap && linear < Fixed64.Zero && (Fixed)x2 <= Fixed.Zero
            && ((constant <= Fixed64.Zero && x2 <= Fixed64.Zero) || (catchTouching && constant > Fixed64.Zero && x2 >= Fixed64.Zero)))
        {
            return NearFirstCollisionWithinTick(other, Fixed.Epsilon);
        }

        return NearFirstCollisionWithinTick(other, (Fixed)x2);
    }

    private Fixed NearFirstCollisionWithinTick(PoolBall other, Fixed defaultTime)
    {
        // Without an aimer's hint on either ball there's no guided time (the usual case: said first, for speed).
        if (!BallCollided && !other.BallCollided)
        {
            return defaultTime;
        }

        var guided = NearFirstCollisionWithinTick(this, other);

        if (guided > Fixed.Zero)
        {
            return defaultTime == Fixed.Two ? guided : Fixed.Min(defaultTime, guided);
        }

        guided = NearFirstCollisionWithinTick(other, this);

        if (guided > Fixed.Zero)
        {
            return defaultTime == Fixed.Two ? guided : Fixed.Min(defaultTime, guided);
        }

        return defaultTime;
    }

    /// <summary>
    /// If <paramref name="moving"/> carries an aimer hint for <paramref name="target"/> and the hinted
    /// contact point lies on this tick's path, return the time to reach it (so the collision happens
    /// exactly where the shooter aimed). Mixes float maths in, exactly as the original does.
    /// </summary>
    private static Fixed NearFirstCollisionWithinTick(PoolBall moving, PoolBall target)
    {
        if (!moving.BallCollided || moving._firstContact is null || moving._hintBall != target.Index)
        {
            return NoGuidedTime;
        }

        var speed = moving.Velocity.Abs();

        if (speed <= Fixed.Zero)
        {
            return NoGuidedTime;
        }

        moving._contactPoint.SetCoordinates(moving._firstContact);
        moving._direction.SetFrom(moving, moving._contactPoint);

        if (moving.Velocity.Dot(moving._direction) <= Fixed64.Zero)
        {
            return NoGuidedTime;
        }

        var distanceToFirstCollision = moving._direction.Abs();

        if (distanceToFirstCollision > speed + moving.Radius)
        {
            return NoGuidedTime;
        }

        var startX = moving.X.ToFloat();
        var startY = moving.Y.ToFloat();
        var endX = (moving.X + moving.Velocity.X).ToFloat();
        var endY = (moving.Y + moving.Velocity.Y).ToFloat();
        var pointX = moving._firstContact.X.ToFloat();
        var pointY = moving._firstContact.Y.ToFloat();
        var segmentX = endX - startX;
        var segmentY = endY - startY;
        var segmentLengthSquared = segmentX * segmentX + segmentY * segmentY;

        if (segmentLengthSquared <= 0.0F)
        {
            return NoGuidedTime;
        }

        var fraction = ((pointX - startX) * segmentX + (pointY - startY) * segmentY) / segmentLengthSquared;

        if (fraction < 0.0F)
        {
            fraction = 0.0F;
        }
        else if (fraction > 1.0F)
        {
            fraction = 1.0F;
        }

        var closestX = startX + segmentX * fraction;
        var closestY = startY + segmentY * fraction;
        var deltaX = pointX - closestX;
        var deltaY = pointY - closestY;
        var distanceToSegment = (float)Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
        var tolerance = Math.Max(0.4F, moving.Radius.ToFloat() * 0.2F);

        if (distanceToSegment > tolerance)
        {
            return NoGuidedTime;
        }

        var guidedTime = distanceToFirstCollision / speed;

        if (guidedTime <= Fixed.Zero)
        {
            guidedTime = Fixed.One / Fixed.FromInt(16);
        }

        if (guidedTime <= Fixed.Zero || guidedTime > Fixed.One)
        {
            return NoGuidedTime;
        }

        return guidedTime;
    }

    /// <summary>Earliest cushion hit this tick; also sets <see cref="Obstacle"/> and <see cref="NearCushion"/>.</summary>
    public Fixed TimeToObstacle(Obstacle[] obstacles)
    {
        var best = Fixed.Hundred;

        if (Velocity.Abs() == Fixed.Zero)
        {
            return best;
        }

        if (GameContext.BounceArea.ContainsPoint((int)(X + Velocity.X).ToFloat(), (int)(Y + Velocity.Y).ToFloat()))
        {
            NearCushion = false;
            return best;
        }

        NearCushion = true;
        Obstacle = null;

        foreach (var obstacle in obstacles)
        {
            var time = obstacle.TimeToHit(this);

            if (time < best && time >= Fixed.Zero)
            {
                best = time;
                Obstacle = obstacle;
            }
        }

        return best;
    }

    public override string ToString() => FormattableString.Invariant(
        $"Ball {Index}({X.ToFloat()},{Y.ToFloat()})vel=({Velocity.X.ToFloat()} {Velocity.Y.ToFloat()}) wX=({Roll.X.ToFloat()},{Roll.Y.ToFloat()}) sliding={Sliding} m_inSlot={PocketIndex}");

    /// <summary>Rolling friction.</summary>
    public void RollStep()
    {
        Velocity.Shorten(GameContext.RotationFriction);
        Velocity.CopyTo(Roll);

        if (BallCollided)
        {
            _contactPoint.SetCoordinates(_firstContact!.X, _firstContact.Y);
            _direction.SetFrom(this, _contactPoint);

            if (!GameContext.LegacyHintRoll)
            {
                Velocity.TurnTo(_direction);
                Velocity.CopyTo(Roll);

                return;
            }

            _direction.Normalize();
            _direction.Multiply(Velocity.Abs());
            _direction.CopyTo(Velocity);
            _direction.CopyTo(Roll);
        }
    }

    public void Uncollide()
    {
        BallCollided = false;
        _firstContact = null;
        _hintBall = -1;
    }

    private void UpdateParameters()
    {
        var context = GameContext;
        var geometry = context.Geometry;

        context.InArea = geometry.InArea;
        context.LinearFriction = geometry.LinearFriction;
        context.SlideFrictionFactor = Fixed.FromFloat(0.4F);
        context.SpinTransferFactor = Fixed.FromFloat(0.3F);
        context.RotationFriction = geometry.RotationFriction;
        context.SideRotationFriction = geometry.SideRotationFriction;
        context.CushionRollLossFactor = Fixed.FromFloat(6F);
        context.CushionSpinFactor = Fixed.FromFloat(8F);
        context.Half = Fixed.FromFloat(0.5F);
        context.Tenth = Fixed.FromFloat(0.1F);
        context.Quarter = Fixed.FromFloat(0.25F);
        context.BounceArea = geometry.OutOfBounceArea;
        context.PocketArea = geometry.OutOfPocketArea;

        context.BallParametersLoaded = true;
    }

    /// <summary>Sliding friction, converging velocity and roll.</summary>
    public void SlideStep()
    {
        var context = GameContext;
        var linearFriction = context.LinearFriction;
        var direction = (sbyte)(Velocity.IsOpposite(Roll) ? -1 : 1);
        Velocity.CopyTo(_velocityTransfer);
        var speed = Velocity.Abs();
        var roll = Roll.Abs();
        var rollExcess = roll - speed;
        var reducedFriction = linearFriction * context.SlideFrictionFactor;

        if (Velocity.IsSameDirection(Roll) || direction == -1 || roll == Fixed.Zero)
        {
            Velocity.CopyDirectionTo(_velocityTransfer);

            if (direction == 1)
            {
                if (rollExcess < Fixed.Zero)
                {
                    if (rollExcess * -1 <= linearFriction + reducedFriction)
                    {
                        Velocity.Shorten(linearFriction);
                        Roll.SetFrom(Velocity);
                    }
                    else
                    {
                        Velocity.Shorten(reducedFriction);

                        if (!Roll.IsNonZero)
                        {
                            Velocity.CopyDirectionTo(Roll);
                        }

                        Roll.Add(linearFriction);
                    }
                }
                else if (rollExcess <= linearFriction + reducedFriction)
                {
                    Velocity.Shorten(reducedFriction);
                    Roll.SetFrom(Velocity);
                }
                else
                {
                    Roll.Shorten(linearFriction);
                    Velocity.Add(reducedFriction);
                }
            }
            else
            {
                Roll.Shorten(linearFriction);
                Velocity.Shorten(reducedFriction);
            }

            if (Velocity.EqualsCoarse(Roll))
            {
                Sliding = false;
            }
        }
        else
        {
            Roll.CopyTo(_rollTransfer);
            Velocity.CopyTo(_velocityTransfer);
            _velocityTransfer.AbsoluteMultiply(context.SpinTransferFactor);
            _velocityTransfer.Multiply(linearFriction);
            _rollTransfer.AbsoluteMultiply(context.SpinTransferFactor);
            _rollTransfer.Multiply(linearFriction);

            // Below 3.3 pixels a tick, each trade is a whole friction's worth (AbsoluteMultiply makes it a unit
            // vector): for a slow ball more than it has, so velocity and roll swapped over and grew, tick after tick
            // (docs/divergences.md row 60). When the trade would carry them past each other, they meet halfway, and
            // the ball rolls.
            if (!context.LegacySpinTransfer && TradeOvershoots())
            {
                Velocity.Add(Roll);
                Velocity.Multiply(context.Half);
                Roll.SetFrom(Velocity);
                Sliding = false;

                return;
            }

            Roll.SubFrom(_rollTransfer);
            Roll.Add(_velocityTransfer);

            if (!Roll.IsSameDirection(Velocity))
            {
                Velocity.SubFrom(_velocityTransfer);
                Velocity.Add(_rollTransfer);
            }
            else
            {
                var rollSpeed = Roll.Abs();
                Velocity.CopyTo(Roll);
                Roll.Normalize();

                // Turned along the velocity, keeping its speed: AbsoluteMultiply made a roll slower than a pixel a
                // tick a pixel a tick (row 60).
                if (context.LegacySpinTransfer)
                {
                    Roll.AbsoluteMultiply(rollSpeed);
                }
                else
                {
                    Roll.Multiply(rollSpeed);
                }
            }
        }
    }

    /// <summary>
    /// Whether the slide has come back to a state it was in before, so it would go round for ever (docs/divergences.md
    /// row 65): the next state depends on nothing but this one. The state it is compared with is kept from the slide's
    /// 1st, 2nd, 4th, 8th tick and so on, which finds a round of any length.
    /// </summary>
    private bool SlideGoesRound()
    {
        var state = SlideState.Of(this);
        _slideLast = state;

        if (_slideTicks > 0 && state == _slideMark)
        {
            return Velocity.IsNonZero || Roll.IsNonZero;
        }

        _slideTicks++;

        if (BitOperations.IsPow2(_slideTicks))
        {
            _slideMark = state;
        }

        return false;
    }

    /// <summary>All that a sliding step goes by: the velocity and the roll, with their hidden caches.</summary>
    private readonly record struct SlideState(
        int VelocityX, int VelocityY, (int Cos, int Sin, int Abs, int Flags) VelocityCache, int RollX, int RollY, (int Cos, int Sin, int Abs, int Flags) RollCache)
    {
        public static SlideState Of(PoolBall ball) =>
            new(ball.Velocity.X.Raw, ball.Velocity.Y.Raw, ball.Velocity.CacheState, ball.Roll.X.Raw, ball.Roll.Y.Raw, ball.Roll.CacheState);

        /// <summary>The same velocity and roll. (Reading a length between ticks fills in a cache, and changes nothing else.)</summary>
        public bool SameMotion(in SlideState other) =>
            VelocityX == other.VelocityX && VelocityY == other.VelocityY && RollX == other.RollX && RollY == other.RollY;
    }

    /// <summary>
    /// Whether trading <c>_velocityTransfer</c> and <c>_rollTransfer</c> would move velocity and roll at least as far
    /// as they are apart: past where they meet. Each moves by the difference of the two trades.
    /// </summary>
    private bool TradeOvershoots()
    {
        Fixed64 apartX = Velocity.X - Roll.X;
        Fixed64 apartY = Velocity.Y - Roll.Y;
        var stepX = (Fixed64)_rollTransfer.X - _velocityTransfer.X;
        var stepY = (Fixed64)_rollTransfer.Y - _velocityTransfer.Y;

        // Each moves by the step; the gap closes by twice it.
        return 4 * (stepX * stepX + stepY * stepY).Raw >= (apartX * apartX + apartY * apartY).Raw;
    }

    public override void Write(IWireWriter output)
    {
        output.WriteInt(Index);
        output.WriteInt(X0.Raw);
        output.WriteInt(Y0.Raw);
        output.WriteInt(X.Raw);
        output.WriteInt(Y.Raw);
        output.WriteByte(PocketIndex);
        output.WriteInt(Radius.Raw);
        output.WriteInt(BitMask);
        output.WriteInt((int)Group);
    }

    /// <summary>After a ball-ball collision, bleed roll and side spin and damp the velocity.</summary>
    public void ApplyCollisionSpin(Fixed impulse, YIVector normal)
    {
        var context = GameContext;
        var halfImpulse = impulse * context.Half;
        normal.CopyTo(_workVector);
        _workVector.Normalize();
        _workVector.Multiply(halfImpulse);
        var rollLoss = _workVector.Projection(Roll);

        if (rollLoss > Fixed.Zero)
        {
            Roll.Shorten(rollLoss);
        }

        if (SpinState.AbsSpin > Fixed.Zero)
        {
            var spinChange = context.Tenth * impulse;
            spinChange = SpinState.Spin <= Fixed.Zero ? -spinChange : spinChange;
            var appliedSpin = SpinState.AbsSpin <= spinChange.Abs() ? SpinState.Spin : spinChange;
            SpinState.ReduceSpin(appliedSpin);
        }

        Velocity.Multiply(Fixed.FromRaw(55536));

        if (Velocity.Norm() < new Fixed64(5))
        {
            Velocity.Set(Fixed.Zero, Fixed.Zero);
            Roll.Set(Fixed.Zero, Fixed.Zero);
        }
    }
}
