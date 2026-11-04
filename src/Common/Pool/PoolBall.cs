using System;
using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolBall</c> (and its interface <c>IBall</c>, which had no other implementation).
/// Position is the inherited <see cref="YIPoint.X"/>/<see cref="YIPoint.Y"/> in 16.16 pixels.
/// <para>Motion state: <see cref="Velocity"/> (velocity per tick), <see cref="Roll"/> (the rolling/top-spin vector the
/// velocity converges to while sliding), <see cref="SpinState"/> (side spin) and <see cref="Sliding"/>.</para>
/// <para>Every method mirrors the Java line by line; renamed methods list the original name.</para>
/// </summary>
[SnapshotState]
public sealed partial class PoolBall : YIPoint, IWireSerializable
{
    public Fixed Radius;

    [SnapshotFormerName("Vel")]
    public YIVector Velocity;

    /// <summary>Java <c>d</c>: per-ball bit flag (from <c>Pool._d</c>/<c>nineBallD</c>).</summary>
    public int BitMask;

    /// <summary>Java <c>type</c>: group (0 cue/8, 0x400 solids, 0x800 stripes) or 0x800 for the 9-ball.</summary>
    [SnapshotFormerName("Type")]
    public BallGroup Group;

    /// <summary>Java <c>wX</c>.</summary>
    [SnapshotFormerName("WX")]
    public YIVector Roll;

    /// <summary>Java <c>h</c>: side spin.</summary>
    [SnapshotFormerName("H")]
    public Vel SpinState;

    public bool Sliding;
    public int Index;
    public Fixed X0;
    public Fixed Y0;

    [SnapshotIgnore]
    public IPoolHandler? Handler;

    /// <summary>Java <c>obstacle</c>: the cushion found by the last <see cref="TimeToObstacle"/>.</summary>
    public Obstacle? Obstacle;

    /// <summary>Java <c>o</c> (unused).</summary>
    [SnapshotFormerName("O")]
    public int Unused;

    /// <summary>Java <c>m_inSlot</c>: pocket index, or -1 while on the table.</summary>
    public sbyte PocketIndex;

    // Java scratch vectors u, v, w, x, A, C and point D.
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

    /// <summary>Java <c>ballColided</c>: the aimer supplied a first-contact hint for this shot.</summary>
    public bool BallCollided;

    [SnapshotFormerName("_firstColl")]
    private YIPoint? _firstContact;

    [SnapshotFormerName("_collBall")]
    private int _hintBall;

    [SnapshotFormerName("_h2")]
    private YIVector _unusedVector;

    /// <summary>Java <c>K</c>: the ball may leave the bounce-free zone this tick (checked for out-of-bounds).</summary>
    public bool NearCushion;

    /// <summary>Java <c>L</c>: this strike is an opening break.</summary>
    public bool OpeningBreak;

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

    /// <summary>Java <c>PoolBall(int x, int y, int r)</c> (pixels; used for ball obstacles).</summary>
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
    private PoolContext GameContext => Pool!.Context;

    /// <summary>Java static <c>Az</c>: set the opening-break boost from the cue ball's speed.</summary>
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

    /// <summary>Java <c>Bv</c>.</summary>
    public Vel SideSpin => SpinState;

    /// <summary>Drop the ball into a pocket it is over, or let a nearby pocket pull it in slightly.</summary>
    public void CheckSlots(Pocket[]? pockets)
    {
        if (pockets is null)
        {
            return;
        }

        if ((GameContext.PocketArea is not null
                && GameContext.PocketArea.ContainsPoint((int)X.ToFloat(), (int)Y.ToFloat()))
            || !IsMoving)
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

    /// <summary>Java <c>Copy</c>: position and identity only.</summary>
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

    /// <summary>Java <c>Jv</c>.</summary>
    public bool IsStripe => Group == BallGroup.Stripes;

    /// <summary>
    /// Java <c>Kv(int)</c>: move by <paramref name="ticks"/> ticks of velocity. If the ball ends up outside the
    /// table (and not over a pocket), push it back towards the centre until it is clear of other balls.
    /// Returns whether the ball still has any motion or spin.
    /// </summary>
    public bool Advance(Fixed ticks)
    {
        if (IsMoving)
        {
            Velocity.CopyTo(_workVector);
            _workVector.Multiply(ticks);
            Add(_workVector);

            if (NearCushion && PocketIndex == -1 && !GameContext.InArea.ContainsPoint(X, Y))
            {
                var overPocket = false;

                for (var i = 0; i < 6; i++)
                {
                    if (!GameContext.PocketBoxes[i].ContainsPoint(X, Y))
                    {
                        continue;
                    }

                    overPocket = true;

                    break;
                }

                if (!overPocket)
                {
                    Fixed fromX = X, fromY = Y;
                    // Java also computed vel.je().neg2().mul(1.2) here; the result was unused and had no side effects.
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

    /// <summary>Java <c>Mv</c>: the ball drops into <paramref name="pocket"/>.</summary>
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

    /// <summary>Apply friction for the rest of the tick (Java <c>nextPosition</c>).</summary>
    public void NextPosition()
    {
        if (IsMoving || Roll.Abs() > Fixed.Zero || SpinState.AbsSpin > Fixed.Zero)
        {
            if (Sliding)
            {
                SlideStep();
            }
            else
            {
                RollStep();
            }
        }

        SpinState.ReduceSpin(GameContext.SideRotationFriction);
    }

    /// <summary>
    /// Java <c>ov(IBall, YIVector)</c>: resolve a ball-ball collision for this ball, given the other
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

    /// <summary>Java <c>pv</c>: bounce off <see cref="Obstacle"/>.</summary>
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

        Sliding = true;
        Uncollide();
    }

    /// <summary>Java <c>Pv</c>.</summary>
    public void SetOpeningBreak(bool value) => OpeningBreak = value;

    public override void Read(WireReader input)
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

    /// <summary>Replaces the motion vectors with fresh objects (fresh caches), as in Java.</summary>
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

    /// <summary>Java <c>setNull</c>: stop all motion before a strike (note: does not reset <see cref="SpinState"/>'s vector part).</summary>
    public void SetNull()
    {
        Velocity.Set(Fixed.Zero, Fixed.Zero);
        Roll.Set(Fixed.Zero, Fixed.Zero);
        SpinState.SetSpin(Fixed.Zero);
        _velocityTransfer.Set(Fixed.Zero, Fixed.Zero);
        _rollTransfer.Set(Fixed.Zero, Fixed.Zero);
        Sliding = false;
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

    /// <summary>Java <c>setRadius</c> (pixels).</summary>
    public void SetRadius(int radius) => Radius = Fixed.FromInt(radius);

    /// <summary>
    /// Java <c>start</c>: strike this ball. <paramref name="cueTip"/> is the cue tip position (distance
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

    /// <summary>Java <c>timeToBall</c>: time (16.16 fraction of a tick) until this ball touches <paramref name="other"/>.</summary>
    public Fixed TimeToBall(PoolBall other)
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

        return NearFirstCollisionWithinTick(other, (Fixed)x2);
    }

    private Fixed NearFirstCollisionWithinTick(PoolBall other, Fixed defaultTime)
    {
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
    /// exactly where the shooter aimed). Mixes float maths in, exactly as the Java does.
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

    /// <summary>Java <c>timeToObstacle</c>: earliest cushion hit this tick; also sets <see cref="Obstacle"/> and <see cref="NearCushion"/>.</summary>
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

    /// <summary>Java <c>tz</c>: rolling friction.</summary>
    public void RollStep()
    {
        Velocity.Shorten(GameContext.RotationFriction);
        Velocity.CopyTo(Roll);

        if (BallCollided)
        {
            _contactPoint.SetCoordinates(_firstContact!.X, _firstContact.Y);
            _direction.SetFrom(this, _contactPoint);
            _direction.Normalize();
            _direction.Multiply(Velocity.Abs());
            _direction.CopyTo(Velocity);
            _direction.CopyTo(Roll);
        }
    }

    /// <summary>Java <c>uncolide</c>.</summary>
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

    /// <summary>Java <c>uz</c>: sliding friction, converging velocity and roll.</summary>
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
                Roll.AbsoluteMultiply(rollSpeed);
            }
        }
    }

    public override void Write(WireWriter output)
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

    /// <summary>Java <c>zz</c>: after a ball-ball collision, bleed roll and side spin and damp the velocity.</summary>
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
