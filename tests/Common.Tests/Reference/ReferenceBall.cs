using System;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Reference;

/// <summary>
/// A ball of the reference: <c>PoolBall</c>'s play-area physics in double precision, method for method (the strike,
/// the rail and the aimer's first-contact hint are left out: see <see cref="ReferenceTable"/>).
/// </summary>
public sealed class ReferenceBall
{
    /// <summary>The smallest time a collision of balls already touching takes (<c>Fixed.Epsilon</c> of a tick).</summary>
    public const double Now = 1.0 / 65536;

    /// <summary>What's left of a ball's velocity after a collision (<c>Fixed.FromRaw(55536)</c>).</summary>
    private const double CollisionDamping = 55536.0 / 65536;

    /// <summary>Slower than this (squared, <c>new Fixed64(5)</c>) after a collision, a ball stops.</summary>
    private const double CollisionStopNorm = 5.0 / 65536;

    /// <summary>A ball's width squared: centres nearer than this overlap.</summary>
    private const double WidthSquared = 400;

    /// <summary>A ball's width.</summary>
    private const double Width = 20;

    /// <summary>The time "never" (this tick or the next): <c>Fixed.Two</c>.</summary>
    private const double Never = 2;

    /// <summary>No cushion within this tick (<c>Fixed.Hundred</c>).</summary>
    private const double NoCushion = 100;

    public ReferenceBall(int index) => Index = index;

    public int Index { get; }

    public double X { get; internal set; }

    public double Y { get; internal set; }

    public double Radius { get; internal set; }

    public ReferenceVector Velocity { get; internal set; }

    /// <summary>The rolling (top-spin) vector the velocity converges to while sliding (<c>PoolBall.Roll</c>).</summary>
    public ReferenceVector Roll { get; internal set; }

    /// <summary>Side spin (<c>PoolBall.SpinState.Spin</c>).</summary>
    public double Spin { get; internal set; }

    public bool Sliding { get; internal set; }

    /// <summary>The pocket the ball is in, or -1 on the table.</summary>
    public int PocketIndex { get; internal set; }

    public bool OnTable => PocketIndex < 0;

    public double VelocityX => Velocity.X;

    public double VelocityY => Velocity.Y;

    public bool NearCushion { get; internal set; }

    public bool HitOnLine { get; internal set; }

    public bool CaughtOverPocket { get; internal set; }

    /// <summary>The cushion the last <see cref="TimeToObstacle"/> found (its index), or -1.</summary>
    public int CushionIndex { get; internal set; } = -1;

    public bool IsMoving => Velocity.X != 0 || Velocity.Y != 0;

    /// <summary>Moving, rolling or spinning (what <c>Advance</c> returns and <c>MovingExist</c> asks).</summary>
    public bool HasMotion => IsMoving || Roll.Length > 0 || Spin != 0;

    /// <summary>The engine's ball, exactly (every 16.16 value is a double exactly).</summary>
    internal void LoadFrom(PoolBall ball)
    {
        if (ball.BallCollided || ball.OpeningBreak)
        {
            throw new NotSupportedException($"Ball {ball.Index}: the reference has no aimer's hint and no opening-break boost.");
        }

        X = ball.X.ToDouble();
        Y = ball.Y.ToDouble();
        Radius = ball.Radius.ToDouble();
        Velocity = new ReferenceVector(ball.Velocity.X.ToDouble(), ball.Velocity.Y.ToDouble());
        Roll = new ReferenceVector(ball.Roll.X.ToDouble(), ball.Roll.Y.ToDouble());
        Spin = ball.SpinState.Spin.ToDouble();
        Sliding = ball.Sliding;
        PocketIndex = ball.PocketIndex;
        NearCushion = ball.NearCushion;
        HitOnLine = ball.HitOnLine;
        CaughtOverPocket = ball.CaughtOverPocket;
        CushionIndex = -1;
    }

    public double Distance(double x, double y)
    {
        var deltaX = x - X;
        var deltaY = y - Y;

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    public double Distance(ReferenceBall other) => Distance(other.X, other.Y);

    /// <summary>
    /// Move by <paramref name="ticks"/> of velocity; caught over a pocket, or put back inside a cushion it went into
    /// (<c>PoolBall.Advance</c>). Returns whether the ball still moves, rolls or spins.
    /// </summary>
    internal bool Advance(double ticks, ReferenceTable table)
    {
        if (IsMoving)
        {
            var stepStartX = X;
            var stepStartY = Y;
            X += Velocity.X * ticks;
            Y += Velocity.Y * ticks;
            var caught = PocketIndex == -1 && CatchOverPocket(stepStartX, stepStartY, table);

            if (!caught && NearCushion && PocketIndex == -1 && !table.InArea.Contains(X, Y))
            {
                var overPocket = false;

                foreach (var box in table.PocketBoxes)
                {
                    if (box.Contains(X, Y))
                    {
                        overPocket = true;

                        break;
                    }
                }

                // The engine's push towards the centre runs only when this fails, and it never does (with the legacy
                // switch off): not ported.
                if (!overPocket)
                {
                    PutBackInsideCushion(table);
                }
            }
        }

        return HasMotion;
    }

    /// <summary>
    /// The step's straight path passed over a pocket, near enough its centre to drop: the ball is put at the point of
    /// the path nearest the centre (<c>PoolBall.CatchOverPocket</c>).
    /// </summary>
    private bool CatchOverPocket(double fromX, double fromY, ReferenceTable table)
    {
        var area = table.PocketArea;

        if (area.Contains(Math.Truncate(fromX), Math.Truncate(fromY)) && area.Contains(Math.Truncate(X), Math.Truncate(Y)))
        {
            return false;
        }

        var lineX = X - fromX;
        var lineY = Y - fromY;
        var length = lineX * lineX + lineY * lineY;

        if (length == 0)
        {
            return false;
        }

        foreach (var pocket in table.Pockets)
        {
            var along = ((pocket.X - fromX) * lineX + (pocket.Y - fromY) * lineY) / length;

            if (along <= 0)
            {
                continue;
            }

            var nearestX = along >= 1 ? X : fromX + lineX * along;
            var nearestY = along >= 1 ? Y : fromY + lineY * along;

            if (pocket.Captures(nearestX, nearestY))
            {
                X = nearestX;
                Y = nearestY;
                CaughtOverPocket = true;
                table.Record(ReferenceEventKind.CaughtOverPocket, Index, -1);

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Out of the play area: back just inside the cushion, slid along it clear of a ball it's on, the velocity into the
    /// cushion bounced off it, a quarter of that lost (<c>PoolBall.PutBackInsideCushion</c>).
    /// </summary>
    private void PutBackInsideCushion(ReferenceTable table)
    {
        var area = table.PlayAreaBalls;
        var right = area.Left + area.Width - ReferenceTable.Hair;
        var bottom = area.Top + area.Height - ReferenceTable.Hair;
        var fromX = X;
        var fromY = Y;
        var outsideX = X < area.Left || X > right;
        var outsideY = Y < area.Top || Y > bottom;
        var x = X < area.Left ? area.Left : X > right ? right : X;
        var y = Y < area.Top ? area.Top : Y > bottom ? bottom : Y;
        var (onCushionX, onCushionY) = (x, y);
        var others = table.InPlay;

        for (var pass = 0; pass < 3 && outsideX != outsideY; pass++)
        {
            var moved = false;

            foreach (var other in others)
            {
                if (ReferenceEquals(this, other) || !Overlaps(x, y, other))
                {
                    continue;
                }

                var deltaX = x - other.X;
                var deltaY = y - other.Y;
                var across = outsideX ? deltaX : deltaY;

                // The engine's margin for its low root (a 32nd of a pixel): part of where the model puts the ball.
                var along = Math.Sqrt(WidthSquared - across * across) + 2048.0 / 65536;
                var side = outsideX ? deltaY : deltaX;

                if (side == 0)
                {
                    side = outsideX ? fromY - other.Y : fromX - other.X;
                }

                var position = (outsideX ? other.Y : other.X) + (side < 0 ? -along : along);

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

        var clear = area.Contains(x, y);

        foreach (var other in others)
        {
            if (!clear)
            {
                break;
            }

            clear = ReferenceEquals(this, other) || !Overlaps(x, y, other);
        }

        if (!clear)
        {
            (x, y) = (onCushionX, onCushionY);
        }

        X = x;
        Y = y;
        var intoCushion = 0.0;
        var velocityX = Velocity.X;
        var velocityY = Velocity.Y;

        if ((fromX < area.Left && velocityX < 0) || (fromX > right && velocityX > 0))
        {
            intoCushion += Math.Abs(velocityX);
            velocityX = -velocityX;
        }

        if ((fromY < area.Top && velocityY < 0) || (fromY > bottom && velocityY > 0))
        {
            intoCushion += Math.Abs(velocityY);
            velocityY = -velocityY;
        }

        Velocity = new ReferenceVector(velocityX, velocityY);

        if (intoCushion > 0)
        {
            Velocity = Velocity.Shortened(intoCushion * table.Quarter);
        }

        table.Record(ReferenceEventKind.PutBack, Index, -1);
    }

    private static bool Overlaps(double x, double y, ReferenceBall other)
    {
        var deltaX = x - other.X;
        var deltaY = y - other.Y;

        return Math.Abs(deltaX) < Width && Math.Abs(deltaY) < Width && deltaX * deltaX + deltaY * deltaY < WidthSquared;
    }

    /// <summary>Drop into a pocket it is over, or be pulled a little by one it's at (<c>PoolBall.CheckSlots</c>).</summary>
    internal void CheckSlots(ReferenceTable table)
    {
        if (!IsMoving || table.PocketArea.Contains(Math.Truncate(X), Math.Truncate(Y)))
        {
            return;
        }

        for (var index = 0; index < table.Pockets.Length; index++)
        {
            var pocket = table.Pockets[index];
            var distance = pocket.Distance(X, Y);

            if (distance < pocket.Radius - ReferencePocket.Inside)
            {
                DropInto(table, index);

                break;
            }

            if (distance <= pocket.Radius + ReferencePocket.Margin)
            {
                Velocity += new ReferenceVector(pocket.X - X, pocket.Y - Y).Unit * ReferencePocket.Pull;
            }
        }
    }

    /// <summary>Into pocket <paramref name="pocket"/>: at its centre, still.</summary>
    internal void DropInto(ReferenceTable table, int pocket)
    {
        Velocity = ReferenceVector.Zero;
        Roll = ReferenceVector.Zero;
        Spin = 0;
        X = table.Pockets[pocket].X;
        Y = table.Pockets[pocket].Y;
        PocketIndex = pocket;
    }

    /// <summary>
    /// The time (fraction of a tick) until this ball touches <paramref name="other"/> (<c>PoolBall.TimeToBall</c> with
    /// catchOverlap and catchTouching): the earlier root of the quadratic; balls overlapping (or exactly touching) and
    /// closing meet <see cref="Now"/>; 2 for never.
    /// <para>The engine's "a hair apart, the time too small to be one" (a root of 0 with the gap above 0) is a 16.16
    /// case: in double the root is the small time itself, which does the same thing a hair later or sooner.</para>
    /// <para>Not reproduced, being 16.16 artefacts: the engine's square root is to 1/256 (of the 16.16 value), and the
    /// earlier root is a difference of two near numbers over 2·|relative velocity|², so for slow balls its time is off by
    /// up to 1/(512·|dv|²) of a tick (0.02 tick at 0.3 px/tick): a collision due just before the tick's end is put just
    /// after it, and caught at the next tick's start as an overlap. And its 64-bit products wrap for a relative speed
    /// over about 50 px/tick across the table, and the time is truncated to 32 bits.</para>
    /// </summary>
    internal double TimeToBall(ReferenceBall other)
    {
        var contactDistance = Radius + other.Radius;
        var velocityDeltaX = Velocity.X - other.Velocity.X;
        var velocityDeltaY = Velocity.Y - other.Velocity.Y;
        var deltaX = X - other.X;
        var deltaY = Y - other.Y;

        if (velocityDeltaX == 0 && velocityDeltaY == 0)
        {
            return Never;
        }

        if (Math.Abs(deltaX) - Math.Abs(velocityDeltaX) > contactDistance + 5
            && Math.Abs(deltaY) - Math.Abs(velocityDeltaY) > contactDistance + 5)
        {
            return Never;
        }

        var quadratic = velocityDeltaX * velocityDeltaX + velocityDeltaY * velocityDeltaY;
        var linear = 2 * (deltaX * velocityDeltaX + deltaY * velocityDeltaY);
        var constant = deltaX * deltaX + deltaY * deltaY - contactDistance * contactDistance;
        var delta = linear * linear - 4 * (quadratic * constant);

        if (delta < 0)
        {
            return Never;
        }

        var earlier = (-linear - Math.Sqrt(delta)) / (2 * quadratic);

        if (linear < 0 && earlier <= 0 && ((constant <= 0 && earlier <= 0) || (constant > 0 && earlier >= 0)))
        {
            return Now;
        }

        return earlier;
    }

    /// <summary>
    /// The earliest cushion hit this tick (100: none), setting <see cref="CushionIndex"/> and <see cref="NearCushion"/>
    /// (<c>PoolBall.TimeToObstacle</c>).
    /// </summary>
    internal double TimeToObstacle(ReferenceTable table)
    {
        var best = NoCushion;

        if (Velocity.Length == 0)
        {
            return best;
        }

        if (table.BounceArea.Contains(Math.Truncate(X + Velocity.X), Math.Truncate(Y + Velocity.Y)))
        {
            NearCushion = false;

            return best;
        }

        NearCushion = true;
        CushionIndex = -1;

        foreach (var cushion in table.Cushions)
        {
            var time = cushion.TimeToHit(this);

            if (time < best && time >= 0)
            {
                best = time;
                CushionIndex = cushion.Index;
            }
        }

        return best;
    }

    /// <summary>
    /// This ball's side of a collision with <paramref name="other"/>, whose velocity before it was
    /// <paramref name="otherVelocity"/> (<c>PoolBall.ResolveBallCollision</c>, without the opening-break boost).
    /// </summary>
    internal void ResolveBallCollision(ReferenceBall other, ReferenceVector otherVelocity, ReferenceTable table)
    {
        var direction = new ReferenceVector(other.X - X, other.Y - Y).Unit;
        var delta = Velocity.Dot(direction) - otherVelocity.Dot(direction);

        // The exchange along the line of centres; what's left of it (signed by the exchange) is the normal for the spin.
        var exchange = direction * delta;
        Velocity -= exchange;
        var impulse = Math.Abs(Velocity.Projection(exchange));
        ApplyCollisionSpin(impulse, exchange.Unit, table);
    }

    /// <summary>After a collision: roll and side spin bled, the velocity damped, stopped if slow (<c>PoolBall.ApplyCollisionSpin</c>).</summary>
    private void ApplyCollisionSpin(double impulse, ReferenceVector normal, ReferenceTable table)
    {
        var rollLoss = (normal.Unit * (impulse * table.Half)).Projection(Roll);

        if (rollLoss > 0)
        {
            Roll = Roll.Shortened(rollLoss);
        }

        if (Spin != 0)
        {
            var spinChange = table.Tenth * impulse;
            spinChange = Spin <= 0 ? -spinChange : spinChange;
            ReduceSpin(Math.Abs(Spin) <= Math.Abs(spinChange) ? Spin : spinChange);
        }

        Velocity *= CollisionDamping;

        if (Velocity.Norm < CollisionStopNorm)
        {
            Velocity = ReferenceVector.Zero;
            Roll = ReferenceVector.Zero;
        }
    }

    /// <summary>Bounce off the cushion <see cref="CushionIndex"/> (<c>PoolBall.ResolveCushionCollision</c>).</summary>
    internal void ResolveCushionCollision(ReferenceTable table)
    {
        if (CushionIndex < 0)
        {
            return;
        }

        var normal = table.Cushions[CushionIndex].Normal;
        var spinLoss = 0.0;
        var normalSpeed = Math.Abs(Velocity.Projection(normal));
        var speedLoss = normalSpeed * table.Quarter;

        if (Roll.IsNonZero)
        {
            spinLoss = Math.Abs((normal.Unit * (normalSpeed * table.CushionRollLossFactor)).Projection(Roll));
        }

        // A mirror about the cushion, as the engine makes it: turned through twice the angle to the normal, reversed.
        Velocity = -Velocity.Rotated(Velocity.AngleFrom(normal) * 2);
        Velocity = Velocity.Shortened(speedLoss);

        if (Spin != 0)
        {
            var spinChange = table.CushionSpinFactor * normalSpeed;
            spinChange = Spin <= 0 ? -spinChange : spinChange;
            var appliedSpin = Math.Abs(Spin) <= Math.Abs(spinChange) ? Spin : spinChange;
            Velocity += normal.Rotated(-Math.PI / 2).Unit * appliedSpin;
            ReduceSpin(appliedSpin);
        }

        if (spinLoss > 0)
        {
            Roll = Roll.Shortened(spinLoss);
        }

        // Still heading into the cushion (in 16.16, the turn rounding back): its velocity across the cushion reversed.
        var into = Velocity.Dot(normal);

        if (into < 0)
        {
            Velocity += normal * (-into * 2);
        }

        Sliding = true;
    }

    /// <summary>The spin's magnitude less |<paramref name="amount"/>|, at least zero, its sign kept (<c>Vel.ReduceSpin</c>).</summary>
    private void ReduceSpin(double amount)
    {
        var remaining = Math.Abs(Spin) - Math.Abs(amount);
        Spin = remaining < 0 ? 0 : Spin < 0 ? -remaining : remaining;
    }

    /// <summary>Friction for the rest of the tick (<c>PoolBall.NextPosition</c>).</summary>
    internal void NextPosition(ReferenceTable table)
    {
        HitOnLine = false;

        if (HasMotion)
        {
            if (Sliding)
            {
                SlideStep(table);
            }
            else
            {
                RollStep(table);
            }
        }

        ReduceSpin(table.SideRotationFriction);
    }

    /// <summary>The friction step's decisions, for <see cref="ReferenceEventKind.SlideThreshold"/>.</summary>
    public enum SlideTest
    {
        Opposite,
        SameDirection,
        RollShort,
        RollShortBy,
        RollLongBy,
        Stops,
        TransferToUnit,
        StillSameDirection,
        Overshoots,
    }

    /// <summary>How near the threshold a length decision may be for 16.16 to make it otherwise: two of its 1/256 pixel roundings.</summary>
    private const double LengthUncertainty = 2.0 / 256;

    /// <summary>Records a decision <paramref name="margin"/> from its threshold when that's within <paramref name="uncertainty"/>.</summary>
    private void Near(ReferenceTable table, SlideTest test, double margin, double uncertainty)
    {
        if (Math.Abs(margin) < uncertainty)
        {
            table.Record(ReferenceEventKind.SlideThreshold, Index, (int)test);
        }
    }

    /// <summary>
    /// Records a direction test (|1 ± cosine| against its tolerance) that 16.16 may have decided otherwise: its lengths
    /// are rounded down to 1/256 of a pixel, so its cosine is off by up to about that over the shorter length. With a
    /// vector shorter than <see cref="ShortVector"/>, that's <see cref="ReferenceEventKind.SlideShortVector"/>.
    /// </summary>
    private void NearDirection(ReferenceTable table, SlideTest test, ReferenceVector first, ReferenceVector second, double sign)
    {
        var shorter = Math.Min(first.Length, second.Length);

        if (shorter == 0)
        {
            return;
        }

        var margin = Math.Abs(1 + sign * first.Unit.Dot(second.Unit)) - 1000.0 / 65536;

        if (Math.Abs(margin) < 2 * LengthUncertainty / shorter + 1e-4)
        {
            table.Record(shorter < ShortVector ? ReferenceEventKind.SlideShortVector : ReferenceEventKind.SlideThreshold, Index, (int)test);
        }
    }

    /// <summary>Shorter than this (pixels), a vector's direction in 16.16 is off by more than a degree or so.</summary>
    private const double ShortVector = 0.25;

    /// <summary>Rolling friction (<c>PoolBall.RollStep</c>, without the aimer's hint).</summary>
    private void RollStep(ReferenceTable table)
    {
        Near(table, SlideTest.Stops, Velocity.Length - table.RotationFriction, LengthUncertainty);
        Velocity = Velocity.Shortened(table.RotationFriction);
        Roll = Velocity;
    }

    /// <summary>Sliding friction, velocity and roll converging (<c>PoolBall.SlideStep</c>).</summary>
    private void SlideStep(ReferenceTable table)
    {
        var linearFriction = table.LinearFriction;
        var opposite = Velocity.IsOpposite(Roll);
        var speed = Velocity.Length;
        var roll = Roll.Length;
        var rollExcess = roll - speed;
        var reducedFriction = linearFriction * table.SlideFrictionFactor;
        NearDirection(table, SlideTest.Opposite, Velocity, Roll, 1);
        NearDirection(table, SlideTest.SameDirection, Velocity, Roll, -1);

        if (Velocity.IsSameDirection(Roll) || opposite || roll == 0)
        {
            if (!opposite)
            {
                Near(table, SlideTest.RollShort, rollExcess, LengthUncertainty);

                if (rollExcess >= 0)
                {
                    Near(table, SlideTest.RollLongBy, rollExcess - (linearFriction + reducedFriction), LengthUncertainty);
                }

                if (rollExcess < 0)
                {
                    Near(table, SlideTest.RollShortBy, -rollExcess - (linearFriction + reducedFriction), LengthUncertainty);

                    if (-rollExcess <= linearFriction + reducedFriction)
                    {
                        Near(table, SlideTest.Stops, speed - linearFriction, LengthUncertainty);
                        Velocity = Velocity.Shortened(linearFriction);
                        Roll = Velocity;
                    }
                    else
                    {
                        Near(table, SlideTest.Stops, speed - reducedFriction, LengthUncertainty);
                        Velocity = Velocity.Shortened(reducedFriction);

                        if (!Roll.IsNonZero)
                        {
                            Roll = Velocity.Unit;
                        }

                        Roll = Roll.Lengthened(linearFriction);
                    }
                }
                else if (rollExcess <= linearFriction + reducedFriction)
                {
                    Near(table, SlideTest.Stops, speed - reducedFriction, LengthUncertainty);
                    Velocity = Velocity.Shortened(reducedFriction);
                    Roll = Velocity;
                }
                else
                {
                    Roll = Roll.Shortened(linearFriction);
                    Velocity = Velocity.Lengthened(reducedFriction);
                }
            }
            else
            {
                Near(table, SlideTest.Stops, speed - reducedFriction, LengthUncertainty);
                Roll = Roll.Shortened(linearFriction);
                Velocity = Velocity.Shortened(reducedFriction);
            }

            if (Velocity.EqualsCoarse(Roll))
            {
                Sliding = false;
            }
        }
        else
        {
            Near(table, SlideTest.TransferToUnit, roll * table.SpinTransferFactor - 1, LengthUncertainty);
            Near(table, SlideTest.TransferToUnit, speed * table.SpinTransferFactor - 1, LengthUncertainty);
            var rollTransfer = Roll.AbsoluteMultiplied(table.SpinTransferFactor) * linearFriction;
            var velocityTransfer = Velocity.AbsoluteMultiplied(table.SpinTransferFactor) * linearFriction;

            // A trade that would carry velocity and roll past each other: they meet halfway, and the ball rolls
            // (docs/divergences.md row 60).
            var step = rollTransfer - velocityTransfer;
            var overshoot = 4 * step.Norm - (Velocity - Roll).Norm;
            Near(table, SlideTest.Overshoots, overshoot, 4 * LengthUncertainty * (step.Length + (Velocity - Roll).Length));

            if (overshoot >= 0)
            {
                Velocity = (Velocity + Roll) * table.Half;
                Roll = Velocity;
                Sliding = false;

                return;
            }

            Roll = Roll - rollTransfer + velocityTransfer;
            NearDirection(table, SlideTest.StillSameDirection, Roll, Velocity, -1);

            if (!Roll.IsSameDirection(Velocity))
            {
                Velocity = Velocity - velocityTransfer + rollTransfer;
            }
            else
            {
                // Turned along the velocity, keeping its speed (row 60).
                Roll = Velocity.Unit * Roll.Length;
            }
        }
    }
}
