using System;
using System.Collections.Generic;
using YPool.Common.Java;

namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolBall</c> (and its interface <c>IBall</c>, which had no other implementation).
/// Position is the inherited <see cref="YIPoint.X"/>/<see cref="YIPoint.Y"/> in 16.16 pixels.
/// <para>Motion state: <see cref="Velocity"/> (velocity per tick), <see cref="Roll"/> (the rolling/top-spin vector the
/// velocity converges to while sliding), <see cref="SpinState"/> (side spin) and <see cref="Sliding"/>.</para>
/// <para>Every method mirrors the Java line by line; renamed methods list the original name.</para>
/// </summary>
public sealed class PoolBall : YIPoint, IJavaSerializable
{
    public int Radius;
    public YIVector Velocity;

    /// <summary>Java <c>d</c>: per-ball bit flag (from <c>Pool._d</c>/<c>nineBallD</c>).</summary>
    public int BitMask;

    /// <summary>Java <c>type</c>: group (0 cue/8, 0x400 solids, 0x800 stripes) or 0x800 for the 9-ball.</summary>
    public int Type;

    /// <summary>Java <c>wX</c>.</summary>
    public YIVector Roll;

    /// <summary>Java <c>h</c>: side spin.</summary>
    public Vel SpinState;

    public bool Sliding;
    public int Index;
    public int X0;
    public int Y0;
    public IPoolHandler? Handler;

    /// <summary>Java <c>obstacle</c>: the cushion found by the last <see cref="TimeToObstacle"/>.</summary>
    public Obstacle? Obstacle;

    /// <summary>Java <c>o</c> (unused).</summary>
    public int Unused;

    /// <summary>Java <c>m_inSlot</c>: pocket index, or -1 while on the table.</summary>
    public sbyte PocketIndex;

    // Java scratch vectors u, v, w, x, A, C and point D.
    private YIVector _rollTransfer;
    private YIVector _velocityTransfer;
    private YIVector _workVector;
    private YIVector _x;
    private YIVector _velocityBeforeCollision;
    private YIVector _direction;
    private YIPoint _contactPoint;

    /// <summary>Java <c>ballColided</c>: the aimer supplied a first-contact hint for this shot.</summary>
    public bool BallCollided;
    private YIPoint? _firstContact;
    private int _hintBall;
    private YIVector _unusedVector;
    private readonly List<string> _messages = [];

    /// <summary>Java <c>K</c>: the ball may leave the bounce-free zone this tick (checked for out-of-bounds).</summary>
    public bool NearCushion;

    /// <summary>Java <c>L</c>: this strike is an opening break.</summary>
    public bool OpeningBreak;

    public IPoolParams? Pool;

    public PoolBall()
        : base(0, 0)
    {
        Velocity = new YIVector();
        Type = 0;
        Roll = new YIVector();
        SpinState = new Vel();
        Sliding = true;

        X0 = 0;
        Y0 = 0;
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
        : base(PoolMath.IntToFixed(x), PoolMath.IntToFixed(y))
    {
        Velocity = new YIVector();
        Type = 0;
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

        Radius = PoolMath.IntToFixed(radius);
    }

    private PoolContext GameContext => Pool!.Context;

    /// <summary>Java static <c>Az</c>: set the opening-break boost from the cue ball's speed.</summary>
    public static void SetBreakBoost(PoolContext context, YIVector velocity)
    {
        var speed = (int)PoolMath.FixedToFloat(velocity.Abs());
        var boost = 0x10000;

        if (speed > 5)
        {
            boost += (speed - 5) * 579;
        }

        context.BreakBoost = boost;
    }

    public void AppendMessage(string message)
    {
        if (_messages.Count > 20)
        {
            _messages.RemoveAt(0);
        }

        _messages.Add(message);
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
        Type = ball.Type;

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
                && GameContext.PocketArea.ContainsPoint((int)PoolMath.FixedToFloat(X), (int)PoolMath.FixedToFloat(Y)))
            || !IsMoving())
        {
            return;
        }

        foreach (var pocket in pockets)
        {
            if (pocket is null)
            {
                continue;
            }

            if (pocket.Captures(this))
            {
                DropInto(pocket);
                break;
            }

            if (pocket.IsNear(this))
            {
                Velocity.Add(pocket.PullVector(this));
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
        result.Type = Type;

        return result;
    }

    public sbyte GetSlot() => PocketIndex;

    public float FloatX => PoolMath.FixedToFloat(X);

    public float FloatY => PoolMath.FixedToFloat(Y);

    public bool InSlot => PocketIndex >= 0;

    public bool IsAtInitialPosition() => X == X0 && Y == Y0;

    public bool IsMoving() => Velocity.X != 0 || Velocity.Y != 0;

    /// <summary>Java <c>Jv</c>.</summary>
    public bool IsStripe => Type == 2048;

    /// <summary>
    /// Java <c>Kv(int)</c>: move by <paramref name="ticks"/> ticks of velocity. If the ball ends up outside the
    /// table (and not over a pocket), push it back towards the centre until it is clear of other balls.
    /// Returns whether the ball still has any motion or spin.
    /// </summary>
    public bool Advance(int ticks)
    {
        if (IsMoving())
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
                    int fromX = X, fromY = Y;
                    AppendMessage($" outOfBoundFix{this}");
                    ClearMessages();
                    // Java also computed vel.je().neg2().mul(1.2) here; the result was unused and had no side effects.
                    var towardsCenter = new YIVector(this, GameContext.Geometry.CenterPoint);
                    towardsCenter.Normalize();
                    towardsCenter.Multiply(PoolMath.Two);
                    var others = Pool!.GetBallsInPlayArea();
                    var playArea = GameContext.Geometry.PlayAreaBalls;

                    for (var overlapping = false; !playArea.ContainsPoint(X, Y) || overlapping;)
                    {
                        Add(towardsCenter);
                        var touching = false;

                        for (var k = 0; k < others.Count; k++)
                        {
                            var other = others[k];

                            if (!ReferenceEquals(this, other) && Distance(other) < PoolMath.IntToFixed(20))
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

        if (IsMoving() || Roll.Abs() > 0 || SpinState.AbsSpin > 0)
        {
            Handler?.HandleSetPosition(Index, 1, X, Y, Roll, SpinState);
            return true;
        }

        return false;
    }

    /// <summary>Java <c>Mv</c>: the ball drops into <paramref name="pocket"/>.</summary>
    public void DropInto(Pocket pocket)
    {
        Velocity.Set(0, 0);
        Roll.Set(0, 0);
        SpinState.SetSpin(0);
        X = pocket.X;
        Y = pocket.Y;
        PocketIndex = pocket.IndexByte;
        Handler?.HandleSetPosition(Index, 2, X, Y, null, null);
    }

    /// <summary>Apply friction for the rest of the tick (Java <c>nextPosition</c>).</summary>
    public void NextPosition()
    {
        if (IsMoving() || Roll.Abs() > 0 || SpinState.AbsSpin > 0)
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

    /// <summary>Java <c>nv</c>.</summary>
    public void ClearMessages()
    {
        _messages.Clear();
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
                if (IsMoving())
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
        _direction.Multiply((int)delta);
        Velocity.SubFrom(_direction);

        if (OpeningBreak && Distance(PoolContext.BreakBoostCenter) < PoolMath.IntToFixed(40) && Index < 11
            && (_velocityBeforeCollision.Norm() < 5L || _velocityBeforeCollision.AngleTo(Velocity) > PoolMath.Pi / 4))
        {
            Velocity.Multiply(Velocity.Norm() >= PoolMath.One
                ? context.BreakBoost
                : context.BreakBoost * (5 - (int)PoolMath.FixedToFloat(Velocity.Abs() * 5)));
        }

        var impulse = JavaMath.Abs(Velocity.Projection(_direction));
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

        if (Velocity.Norm() > PoolMath.Four && Handler is not null)
        {
            Handler.HandleCollision(2);
        }

        var normal = Obstacle.NormalFor(this);
        var spinLoss = 0;
        var normalSpeed = JavaMath.Abs(Velocity.Projection(normal));
        var speedLoss = PoolMath.Multiply(normalSpeed, context.Quarter);

        if (Roll.IsNonZero())
        {
            var amount = PoolMath.Multiply(normalSpeed, context.CushionRollLossFactor);
            normal.CopyTo(_direction);
            _direction.Normalize();
            _direction.Multiply(amount);
            spinLoss = JavaMath.Abs(_direction.Projection(Roll));
        }

        var angle = Velocity.AngleFrom(normal);
        Velocity.Rotate(PoolMath.Multiply(angle, PoolMath.Two));
        Velocity.Negate2();
        Velocity.Shorten(speedLoss);

        if (SpinState.AbsSpin > 0)
        {
            var spinChange = PoolMath.Multiply(context.CushionSpinFactor, normalSpeed);
            spinChange = SpinState.Spin <= 0 ? -spinChange : spinChange;
            var appliedSpin = SpinState.AbsSpin <= JavaMath.Abs(spinChange) ? SpinState.Spin : spinChange;
            normal.CopyTo(_direction);
            _direction.Rotate(-PoolMath.HalfPi);
            _direction.Normalize();
            _direction.Multiply(appliedSpin);
            Velocity.Add(_direction);
            SpinState.ReduceSpin(appliedSpin);
        }

        if (spinLoss > 0)
        {
            Roll.Shorten(spinLoss);
        }

        Sliding = true;
        Uncollide();
    }

    /// <summary>Java <c>Pv</c>.</summary>
    public void SetOpeningBreak(bool value) => OpeningBreak = value;

    public override void Read(JavaDataReader input)
    {
        Index = input.ReadInt();
        X0 = input.ReadInt();
        Y0 = input.ReadInt();
        X = input.ReadInt();
        Y = input.ReadInt();
        PocketIndex = input.ReadByte();
        Radius = input.ReadInt();
        BitMask = input.ReadInt();
        Type = input.ReadInt();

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
        Velocity.Set(0, 0);
        Roll.Set(0, 0);
        SpinState.Set(0, 0);
        SpinState.SetSpin(0);
        PocketIndex = -1;
        SetCoordinates(X0, Y0);
        Handler?.HandleSetPosition(Index, 0, X, Y, Roll, SpinState);
    }

    public void SetHandler(IPoolHandler? handler) => Handler = handler;

    /// <summary>Java <c>setNull</c>: stop all motion before a strike (note: does not reset <see cref="SpinState"/>'s vector part).</summary>
    public void SetNull()
    {
        Velocity.Set(0, 0);
        Roll.Set(0, 0);
        SpinState.SetSpin(0);
        _velocityTransfer.Set(0, 0);
        _rollTransfer.Set(0, 0);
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

    public void SetPosition(int x, int y)
    {
        SetCoordinates(x, y);
        Handler?.HandleSetPosition(Index, 1, x, y, Roll, SpinState);
    }

    /// <summary>Java <c>setRadius</c> (pixels).</summary>
    public void SetRadius(int radius) => Radius = PoolMath.IntToFixed(radius);

    public void SetSlot(sbyte slot) => PocketIndex = slot;

    /// <summary>
    /// Java <c>start</c>: strike this ball. <paramref name="cueTip"/> is the cue tip position (distance
    /// beyond the radius is the power), <paramref name="englishOffset"/> the contact offset (spin) and
    /// <paramref name="firstContact"/>/<paramref name="hintBall"/> the aimer's first-contact hint (X == 0: none).
    /// </summary>
    public void Start(YIPoint cueTip, YIPoint englishOffset, YIPoint firstContact, int hintBall)
    {
        var context = GameContext;
        var power = Distance(cueTip) - Radius;

        if (power <= 0)
        {
            return;
        }

        var englishLength = englishOffset.Abs();
        var english = PoolMath.Divide(englishLength, Radius);
        int speed;

        if (englishLength != 0)
        {
            speed = PoolMath.Divide(PoolMath.Multiply(PoolMath.Multiply(PoolMath.FloatToFixed(30F), power), PoolMath.FloatToFixed(0.001F)), PoolMath.FloatToFixed(0.157F));
            var offCentre = PoolMath.Sqrt(PoolMath.IntToFixed(1) - PoolMath.Multiply(english, english));
            speed = PoolMath.Multiply(speed, offCentre);
        }
        else
        {
            speed = PoolMath.Divide(PoolMath.Multiply(PoolMath.Multiply(PoolMath.FloatToFixed(30F), power), PoolMath.FloatToFixed(0.001F)), PoolMath.FloatToFixed(0.157F));
        }

        var direction = new YIVector(X - cueTip.X, Y - cueTip.Y);
        direction.Normalize();
        direction.Multiply(speed);
        Velocity.SetFrom(direction);
        Roll.Set(0, 0);
        SpinState.Set(0, 0);

        if (englishLength != 0)
        {
            var spin = PoolMath.Divide(
                PoolMath.Multiply(PoolMath.FloatToFixed(30F), PoolMath.Multiply(power, PoolMath.Multiply(PoolMath.FloatToFixed(0.001F), PoolMath.Multiply(PoolMath.FloatToFixed(2.5F), english)))),
                PoolMath.Multiply(PoolMath.FloatToFixed(0.157F), Radius));

            var spinDir = new YIVector(englishOffset.X, -1 * englishOffset.Y);
            spinDir.Normalize();
            spinDir.Multiply(spin);

            var roll = Velocity.Copy();
            roll.Normalize();
            roll.Multiply(PoolMath.Multiply(spinDir.Y, Radius));
            Roll.SetFrom(roll);
            SpinState.SetSpin(PoolMath.Multiply(spinDir.X, PoolMath.Two));
        }

        Sliding = true;
        Uncollide();

        if (firstContact.X != 0)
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

            if (context.BreakDirection.X == PoolMath.One)
            {
                context.BreakDirection.Multiply(PoolMath.One / 2);
            }

            context.BreakBoostPending = true;
        }
        else
        {
            context.BreakBoostPending = false;
        }

        Handler?.HandleCollision(3);
        ClearMessages();
    }

    public void Stop()
    {
        Velocity.Set(0, 0);
        Roll.Set(0, 0);
        SpinState.SetSpin(0);
        Handler?.HandleSetPosition(Index, 3, X, Y, Roll, SpinState);
    }

    /// <summary>Java <c>timeToBall</c>: time (16.16 fraction of a tick) until this ball touches <paramref name="other"/>.</summary>
    public int TimeToBall(PoolBall other)
    {
        var contactDistance = Radius + other.Radius;
        var dvx = Velocity.X - other.Velocity.X;
        var dvy = Velocity.Y - other.Velocity.Y;
        var deltaX = X - other.X;
        var deltaY = Y - other.Y;

        if (dvx == 0 && dvy == 0)
        {
            return NearFirstCollisionWithinTick(other, PoolMath.Two);
        }

        if (JavaMath.Abs(deltaX) - JavaMath.Abs(dvx) > contactDistance + PoolMath.Five
            && JavaMath.Abs(deltaY) - JavaMath.Abs(dvy) > contactDistance + PoolMath.Five)
        {
            return NearFirstCollisionWithinTick(other, PoolMath.Two);
        }

        long wideContactDistance = contactDistance;
        long wideVelocityDeltaX = dvx;
        long wideVelocityDeltaY = dvy;
        long wideDeltaX = deltaX;
        long wideDeltaY = deltaY;
        var quadratic = PoolMath64.Multiply(wideVelocityDeltaX, wideVelocityDeltaX) + PoolMath64.Multiply(wideVelocityDeltaY, wideVelocityDeltaY);

        if (quadratic == 0L)
        {
            return NearFirstCollisionWithinTick(other, PoolMath.Two);
        }

        var linear = PoolMath64.Multiply(PoolMath64.Two, PoolMath64.Multiply(wideDeltaX, wideVelocityDeltaX) + PoolMath64.Multiply(wideDeltaY, wideVelocityDeltaY));
        var constant = PoolMath64.Multiply(wideDeltaX, wideDeltaX) + PoolMath64.Multiply(wideDeltaY, wideDeltaY) - PoolMath64.Multiply(wideContactDistance, wideContactDistance);
        var delta = PoolMath64.Multiply(linear, linear) - PoolMath64.Multiply(PoolMath64.Four, PoolMath64.Multiply(quadratic, constant));

        if (delta < 0L)
        {
            return NearFirstCollisionWithinTick(other, PoolMath.Two);
        }

        var sqrtDelta = PoolMath64.Sqrt(delta);
        var x2 = PoolMath64.Divide(-linear - sqrtDelta, PoolMath64.Multiply(PoolMath64.Two, quadratic));

        return NearFirstCollisionWithinTick(other, PoolMath64.ToInt(x2));
    }

    private int NearFirstCollisionWithinTick(PoolBall other, int defaultTime)
    {
        var guided = NearFirstCollisionWithinTick(this, other);

        if (guided > 0)
        {
            return defaultTime == PoolMath.Two ? guided : Math.Min(defaultTime, guided);
        }

        guided = NearFirstCollisionWithinTick(other, this);

        if (guided > 0)
        {
            return defaultTime == PoolMath.Two ? guided : Math.Min(defaultTime, guided);
        }

        return defaultTime;
    }

    /// <summary>
    /// If <paramref name="moving"/> carries an aimer hint for <paramref name="target"/> and the hinted
    /// contact point lies on this tick's path, return the time to reach it (so the collision happens
    /// exactly where the shooter aimed). Mixes float maths in, exactly as the Java does.
    /// </summary>
    private static int NearFirstCollisionWithinTick(PoolBall moving, PoolBall target)
    {
        if (!moving.BallCollided || moving._firstContact is null || moving._hintBall != target.Index)
        {
            return -1;
        }

        var speed = moving.Velocity.Abs();

        if (speed <= 0)
        {
            return -1;
        }

        moving._contactPoint.SetCoordinates(moving._firstContact);
        moving._direction.SetFrom(moving, moving._contactPoint);

        if (moving.Velocity.Dot(moving._direction) <= 0L)
        {
            return -1;
        }

        var distanceToFirstCollision = moving._direction.Abs();

        if (distanceToFirstCollision > speed + moving.Radius)
        {
            return -1;
        }

        var startX = PoolMath.FixedToFloat(moving.X);
        var startY = PoolMath.FixedToFloat(moving.Y);
        var endX = PoolMath.FixedToFloat(moving.X + moving.Velocity.X);
        var endY = PoolMath.FixedToFloat(moving.Y + moving.Velocity.Y);
        var pointX = PoolMath.FixedToFloat(moving._firstContact.X);
        var pointY = PoolMath.FixedToFloat(moving._firstContact.Y);
        var segmentX = endX - startX;
        var segmentY = endY - startY;
        var segmentLengthSquared = segmentX * segmentX + segmentY * segmentY;

        if (segmentLengthSquared <= 0.0F)
        {
            return -1;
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
        var tolerance = Math.Max(0.4F, PoolMath.FixedToFloat(moving.Radius) * 0.2F);

        if (distanceToSegment > tolerance)
        {
            return -1;
        }

        var guidedTime = PoolMath.Divide(distanceToFirstCollision, speed);

        if (guidedTime <= 0)
        {
            guidedTime = PoolMath.Divide(PoolMath.One, PoolMath.IntToFixed(16));
        }

        if (guidedTime <= 0 || guidedTime > PoolMath.One)
        {
            return -1;
        }

        return guidedTime;
    }

    /// <summary>Java <c>timeToObstacle</c>: earliest cushion hit this tick; also sets <see cref="Obstacle"/> and <see cref="NearCushion"/>.</summary>
    public int TimeToObstacle(Obstacle[] obstacles)
    {
        var best = PoolMath.Hundred;

        if (Velocity.Abs() == 0)
        {
            return best;
        }

        if (GameContext.BounceArea.ContainsPoint((int)PoolMath.FixedToFloat(X + Velocity.X), (int)PoolMath.FixedToFloat(Y + Velocity.Y)))
        {
            NearCushion = false;
            return best;
        }

        NearCushion = true;
        Obstacle = null;

        foreach (var obstacle in obstacles)
        {
            var time = obstacle.TimeToHit(this);

            if (time < best && time >= 0)
            {
                best = time;
                Obstacle = obstacle;
            }
        }

        return best;
    }

    public override string ToString() => FormattableString.Invariant(
        $"Ball {Index}({PoolMath.FixedToFloat(X)},{PoolMath.FixedToFloat(Y)})vel=({PoolMath.FixedToFloat(Velocity.X)} {PoolMath.FixedToFloat(Velocity.Y)}) wX=({PoolMath.FixedToFloat(Roll.X)},{PoolMath.FixedToFloat(Roll.Y)}) sliding={Sliding} m_inSlot={PocketIndex}");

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
        context.SlideFrictionFactor = PoolMath.FloatToFixed(0.4F);
        context.SpinTransferFactor = PoolMath.FloatToFixed(0.3F);
        context.RotationFriction = geometry.RotationFriction;
        context.SideRotationFriction = geometry.SideRotationFriction;
        context.CushionRollLossFactor = PoolMath.FloatToFixed(6F);
        context.CushionSpinFactor = PoolMath.FloatToFixed(8F);
        context.Half = PoolMath.FloatToFixed(0.5F);
        context.Tenth = PoolMath.FloatToFixed(0.1F);
        context.Quarter = PoolMath.FloatToFixed(0.25F);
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
        var reducedFriction = PoolMath.Multiply(linearFriction, context.SlideFrictionFactor);

        if (Velocity.IsSameDirection(Roll) || direction == -1 || roll == 0)
        {
            Velocity.CopyDirectionTo(_velocityTransfer);

            if (direction == 1)
            {
                if (rollExcess < 0)
                {
                    if (rollExcess * -1 <= linearFriction + reducedFriction)
                    {
                        Velocity.Shorten(linearFriction);
                        Roll.SetFrom(Velocity);
                    }
                    else
                    {
                        Velocity.Shorten(reducedFriction);

                        if (!Roll.IsNonZero())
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

    /// <summary>Java <c>vv</c>.</summary>
    public int GetBitMask() => BitMask;

    public override void Write(JavaDataWriter output)
    {
        output.WriteInt(Index);
        output.WriteInt(X0);
        output.WriteInt(Y0);
        output.WriteInt(X);
        output.WriteInt(Y);
        output.WriteByte(PocketIndex);
        output.WriteInt(Radius);
        output.WriteInt(BitMask);
        output.WriteInt(Type);
    }

    /// <summary>Java <c>zz</c>: after a ball-ball collision, bleed roll and side spin and damp the velocity.</summary>
    public void ApplyCollisionSpin(int impulse, YIVector normal)
    {
        var context = GameContext;
        var halfImpulse = PoolMath.Multiply(impulse, context.Half);
        normal.CopyTo(_workVector);
        _workVector.Normalize();
        _workVector.Multiply(halfImpulse);
        var rollLoss = _workVector.Projection(Roll);

        if (rollLoss > 0)
        {
            Roll.Shorten(rollLoss);
        }

        if (SpinState.AbsSpin > 0)
        {
            var spinChange = PoolMath.Multiply(context.Tenth, impulse);
            spinChange = SpinState.Spin <= 0 ? -spinChange : spinChange;
            var appliedSpin = SpinState.AbsSpin <= JavaMath.Abs(spinChange) ? SpinState.Spin : spinChange;
            SpinState.ReduceSpin(appliedSpin);
        }

        Velocity.Multiply(55536);

        if (Velocity.Norm() < 5L)
        {
            Velocity.Set(0, 0);
            Roll.Set(0, 0);
        }
    }
}
