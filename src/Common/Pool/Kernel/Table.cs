namespace YPool.Common.Pool.Kernel;

/// <summary>
/// A tick of the table. The first contact within what is left of it is found, every ball is moved up to there, what they came
/// to is checked, and the contact is resolved; and so on until the tick is over. Then friction acts.
/// </summary>
public static class Table
{
    public const int Count = 16;

    /// <summary>On the table (instead of the number of the pocket a ball is in).</summary>
    public const int InPlay = Pockets.None;

    /// <summary>Not in this game: 9-ball has ten balls.</summary>
    public const int Absent = Pockets.Count;

    /// <summary>The most contacts there can be in a tick: many times what the hardest break has. The rest of such a tick is left out.</summary>
    public const int MostContacts = 256;

    /// <summary>The closest two balls' centres may come, squared: 19 1/8 px, 7/8 of a pixel into one another.</summary>
    private const long ClosestSquared = 1253376L * 1253376L;

    //@ ghost predicate SaneBall(ball: Ball) { Friction.Sound(ball.Motion) && Friction.SoundSlide(ball.Slide) && InPlay <= ball.Pocket <= Absent && Cushions.Placed(ball.Place) && (IsInPlay(ball) ==> TableArea.Lies(ball.Place)) }
    //@ ghost predicate AllSane(balls: Balls) { forall i :: 0 <= i < Count ==> SaneBall(balls[i]) }
    //@ ghost predicate PairApart(a: Ball, b: Ball) { IsInPlay(a) && IsInPlay(b) && Cushions.Placed(a.Place) && Cushions.Placed(b.Place) ==> Apart(a.Place, b.Place) }
    //@ ghost predicate AllApart(balls: Balls) { forall i, j :: 0 <= i < j < Count ==> PairApart(balls[i], balls[j]) }
    //@ ghost predicate OnlyMoved(before: Balls, after: Balls) { forall i :: 0 <= i < Count ==> after[i] == before[i].(Place := after[i].Place) }
    public static bool IsInPlay(Ball ball) => ball.Pocket == InPlay;

    /// <summary>Two balls no further into one another than they may be.</summary>
    //@ requires Cushions.Placed(first) && Cushions.Placed(second)
    public static bool Apart(Vec first, Vec second) => Pockets.LengthSquared(Vectors.Less(second, first)) >= ClosestSquared;

    /// <summary>
    /// The first contact within <paramref name="left"/> of a tick. At the same instant a cushion comes before a ball, the lower
    /// ball's cushion before the higher's, and the highest pair of balls before the others.
    /// </summary>
    //@ requires AllSane(balls) && 0 < left <= Unit
    //@ ensures 0 <= result.Time <= left && SaneContact(balls, result.Contact)
    //@ ghost predicate SaneContact(balls: Balls, contact: Contact) { contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && IsInPlay(balls[contact.Ball]) && (contact.Kind == ContactKind.Cushion ==> 0 <= contact.Other < CushionTables.Count) && (contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < contact.Ball && IsInPlay(balls[contact.Other])) && contact.Kind != ContactKind.Pocket }
    public static Meeting First(in Balls balls, int left)
    {
        var cushion = new Meeting(left, new Contact(ContactKind.None, 0, 0));
        var pair = new Meeting(left, new Contact(ContactKind.None, 0, 0));

        //@ invariant AllSane(balls) && 0 < left <= Unit && 0 <= ball <= Count
        //@ invariant 0 <= cushion.Time <= left && SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && SaneContact(balls, pair.Contact)
        //@ ensures 0 <= result.Time <= left && SaneContact(balls, result.Contact)
        //@ decreases Count - ball
        for (var ball = 0; ball < Count; ball++)
        {
            if (IsInPlay(balls[ball]))
            {
                cushion = FirstCushion(balls[ball], ball, cushion);
                pair = FirstPair(balls, ball, pair);
            }
        }

        return cushion.Contact.Kind != ContactKind.None && cushion.Time <= pair.Time ? cushion : pair;
    }

    /// <summary>The first cushion this ball meets, if that is before <paramref name="first"/>.</summary>
    //@ requires SaneBall(ball) && IsInPlay(ball) && 0 <= number < Count && 0 <= first.Time <= Unit
    //@ ensures result == first || (0 <= result.Time < first.Time && result.Contact.Kind == ContactKind.Cushion && result.Contact.Ball == number && 0 <= result.Contact.Other < CushionTables.Count)
    public static Meeting FirstCushion(Ball ball, int number, Meeting first)
    {
        // No cushion lies within the long cushions' lines.
        if (TableArea.Inside(ball.Place, 0) && TableArea.Inside(Vectors.Add(ball.Place, ball.Motion.Velocity), 0))
        {
            return first;
        }

        var best = first;

        //@ invariant SaneBall(ball) && IsInPlay(ball) && 0 <= number < Count && 0 <= cushion <= CushionTables.Count && 0 <= best.Time <= first.Time <= Unit
        //@ invariant best == first || (0 <= best.Time < first.Time && best.Contact.Kind == ContactKind.Cushion && best.Contact.Ball == number && 0 <= best.Contact.Other < CushionTables.Count)
        //@ ensures result == first || (0 <= result.Time < first.Time && result.Contact.Kind == ContactKind.Cushion && result.Contact.Ball == number && 0 <= result.Contact.Other < CushionTables.Count)
        //@ decreases CushionTables.Count - cushion
        for (var cushion = 0; cushion < CushionTables.Count; cushion++)
        {
            var time = Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, cushion);

            if (time < best.Time)
            {
                best = new Meeting(time, new Contact(ContactKind.Cushion, number, cushion));
            }
        }

        return best;
    }

    /// <summary>The first ball of a lower number this one meets, if that is no later than <paramref name="first"/>.</summary>
    //@ requires AllSane(balls) && 0 <= number < Count && IsInPlay(balls[number]) && 0 <= first.Time <= Unit
    //@ ensures result == first || (1 <= result.Time <= first.Time && result.Contact.Kind == ContactKind.Ball && result.Contact.Ball == number && 0 <= result.Contact.Other < number && IsInPlay(balls[result.Contact.Other]))
    public static Meeting FirstPair(in Balls balls, int number, Meeting first)
    {
        var best = first;

        //@ invariant AllSane(balls) && 0 <= number < Count && IsInPlay(balls[number]) && 0 <= other <= number && 0 <= best.Time <= first.Time <= Unit
        //@ invariant best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == number && 0 <= best.Contact.Other < number && IsInPlay(balls[best.Contact.Other]))
        //@ ensures result == first || (1 <= result.Time <= first.Time && result.Contact.Kind == ContactKind.Ball && result.Contact.Ball == number && 0 <= result.Contact.Other < number && IsInPlay(balls[result.Contact.Other]))
        //@ decreases number - other
        for (var other = 0; other < number; other++)
        {
            if (!IsInPlay(balls[other]))
            {
                continue;
            }

            var time = TimeBetween(balls[number], balls[other]);

            if (time <= best.Time)
            {
                best = new Meeting(time, new Contact(ContactKind.Ball, number, other));
            }
        }

        return best;
    }

    //@ requires SaneBall(first) && SaneBall(second)
    //@ ensures (1 <= result && result <= Unit) || result == Contacts.Never
    private static int TimeBetween(Ball first, Ball second) =>
        Contacts.TimeToBall(Vectors.Less(first.Place, second.Place), Vectors.Less(first.Motion.Velocity, second.Motion.Velocity));

    //@ ghost predicate IsReal(contact: Contact) { 0 <= contact.Ball < Count && (contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < Count) }
    //@ opaque ghost predicate Real(log: ContactLog, logged: int) requires 0 <= logged <= LogSize { forall i :: 0 <= i < logged ==> IsReal(log[i]) }
    /// <summary>One tick: what is in <paramref name="log"/> up to <paramref name="logged"/> is what happened in it, in order.</summary>
    //@ requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize
    //@ ensures AllSane(result.0) && AllApart(result.0) && 0 <= result.1.Factor <= 3 * Unit && 0 <= result.3 <= LogSize
    //@ ensures Real(log, logged) ==> Real(result.2, result.3)
    public static void Tick(ref Balls balls, ref Boost boost, ref ContactLog log, ref int logged)
    {
        var left = Fix.One;

        //@ invariant AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize && 0 <= left <= Unit && 0 <= steps <= MostContacts
        //@ ensures AllSane(result.0) && AllApart(result.0) && 0 <= result.1.Factor <= 3 * Unit && 0 <= result.3 <= LogSize
        //@ ensures Real(log, logged) ==> Real(result.2, result.3)
        //@ decreases MostContacts - steps
        for (var steps = 0; steps < MostContacts && left > 0; steps++)
        {
            left = Step(ref balls, ref boost, ref log, ref logged, left);
        }

        Slow(ref balls);
    }

    /// <summary>Up to the next contact, or to the end of the tick; gives what is left of the tick.</summary>
    //@ requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize && 0 < left <= Unit
    //@ ensures AllSane(result.1) && AllApart(result.1) && 0 <= result.2.Factor <= 3 * Unit && 0 <= result.4 <= LogSize && 0 <= result.0 <= left
    //@ ensures Real(log, logged) ==> Real(result.3, result.4)
    public static int Step(ref Balls balls, ref Boost boost, ref ContactLog log, ref int logged, int left)
    {
        var first = First(balls, left);
        var before = balls;
        Move(ref balls, first.Time);
        var held = Guard(before, ref balls);
        LogPotted(before, balls, ref log, ref logged);

        if (held)
        {
            Note(balls, first.Contact, ref log, ref logged);
        }
        else
        {
            Meet(ref balls, ref boost, first.Contact, ref log, ref logged);
        }

        return left - first.Time;
    }

    /// <summary>Logs a contact that stands. One that the guard stood in for is told to the rules like any other.</summary>
    //@ requires 0 <= logged <= LogSize && contact.Kind != ContactKind.Pocket
    //@ requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    //@ ensures logged <= result.1 <= LogSize
    //@ ensures Real(log, logged) ==> Real(result.0, result.1)
    public static void Note(in Balls balls, Contact contact, ref ContactLog log, ref int logged)
    {
        if (Stands(balls, contact))
        {
            Log(contact, ref log, ref logged);
        }
    }

    /// <summary>Resolves a contact, if it stands, and logs it.</summary>
    //@ requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize && contact.Kind != ContactKind.Pocket
    //@ requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    //@ ensures AllSane(result.0) && AllApart(result.0) && 0 <= result.1.Factor <= 3 * Unit && 0 <= result.3 <= LogSize
    //@ ensures Real(log, logged) ==> Real(result.2, result.3)
    public static void Meet(ref Balls balls, ref Boost boost, Contact contact, ref ContactLog log, ref int logged)
    {
        if (Stands(balls, contact))
        {
            Resolve(ref balls, ref boost, contact);
            Log(contact, ref log, ref logged);
        }
    }

    /// <summary>A contact between things that are still there: neither ball has dropped into a pocket on the way.</summary>
    //@ requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    public static bool Stands(in Balls balls, Contact contact) =>
        contact.Kind != ContactKind.None && IsInPlay(balls[contact.Ball]) && (contact.Kind != ContactKind.Ball || IsInPlay(balls[contact.Other]));

    public const int LogSize = 272;

    //@ requires 0 <= logged <= LogSize
    //@ ensures logged <= result.1 <= LogSize
    //@ ensures Real(log, logged) && IsReal(contact) ==> Real(result.0, result.1)
    //@ reveal Real()
    private static void Log(Contact contact, ref ContactLog log, ref int logged)
    {
        if (logged < LogSize)
        {
            log[logged] = contact;
            logged++;
        }
    }

    //@ requires 0 <= logged <= LogSize && AllSane(before) && AllSane(after)
    //@ ensures logged <= result.1 <= LogSize
    //@ ensures Real(log, logged) ==> Real(result.0, result.1)
    private static void LogPotted(in Balls before, in Balls after, ref ContactLog log, ref int logged)
    {
        //@ invariant 0 <= logged <= LogSize && 0 <= ball <= Count && AllSane(before) && AllSane(after)
        //@ ensures logged <= result.1 <= LogSize
        //@ ensures Real(log, logged) ==> Real(result.0, result.1)
        //@ decreases Count - ball
        for (var ball = 0; ball < Count; ball++)
        {
            if (IsInPlay(before[ball]) && !IsInPlay(after[ball]))
            {
                Log(new Contact(ContactKind.Pocket, ball, after[ball].Pocket), ref log, ref logged);
            }
        }
    }

    /// <summary>Every ball gone on by <paramref name="step"/> of a tick; one whose path a pocket catches is in the pocket.</summary>
    //@ requires AllSane(balls) && 0 <= step <= Unit
    //@ ensures forall i :: 0 <= i < Count ==> result[i] == Gone(balls[i], step)
    public static void Move(ref Balls balls, int step)
    {
        //@ invariant 0 <= step <= Unit && 0 <= ball <= Count && (forall i :: ball <= i < Count ==> SaneBall(balls[i]))
        //@ ensures forall i :: 0 <= i < Count ==> result[i] == if i < ball then balls[i] else Gone(balls[i], step)
        //@ decreases Count - ball
        for (var ball = 0; ball < Count; ball++)
        {
            balls[ball] = Gone(balls[ball], step);
        }
    }

    /// <summary>A ball gone on by <paramref name="step"/> of a tick.</summary>
    //@ requires SaneBall(ball) && 0 <= step <= Unit
    //@ ensures MovedBall(ball, result)
    //@ ghost predicate MovedBall(before: Ball, after: Ball) { Friction.Sound(after.Motion) && Friction.SoundSlide(after.Slide) && Cushions.Placed(after.Place) && InPlay <= after.Pocket <= Absent && (IsInPlay(after) ==> IsInPlay(before)) }
    public static Ball Gone(Ball ball, int step)
    {
        if (!IsInPlay(ball) || Vectors.IsZero(ball.Motion.Velocity))
        {
            return ball;
        }

        var place = Along(ball.Place, ball.Motion.Velocity, step);
        var pocket = Pockets.Catching(ball.Place, place);

        return pocket == Pockets.None
            ? ball with { Place = place }
            : ball with { Place = Pockets.Centre(pocket), Motion = AtRest(ball.Motion), Pocket = pocket };
    }

    //@ requires TableArea.Lies(place) && Friction.SoundVelocity(velocity) && 0 <= step <= Unit
    //@ ensures Cushions.Placed(result)
    //@ ensures Within(result.X - place.X, Size(velocity.X)) && Within(result.Y - place.Y, Size(velocity.Y))
    public static Vec Along(Vec place, Vec velocity, int step) => Vectors.Add(place, Vectors.Scale(velocity, step));

    //@ ensures Friction.Sound(result)
    public static Motion AtRest(Motion motion) => motion with { Velocity = new Vec(0, 0), Roll = new Vec(0, 0), Spin = 0 };

    /// <summary>
    /// The balls' new places, checked. A ball that would be off the table or too far into another stays where it was, and stops.
    /// Gives whether any did.
    /// </summary>
    //@ requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    //@ ensures AllSane(result.1) && AllApart(result.1)
    //@ ensures !result.0 ==> result.1 == after
    public static bool Guard(in Balls before, ref Balls after)
    {
        var held = false;

        //@ invariant AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && 0 <= round <= Count
        //@ ensures AllSane(result.1) && AllApart(result.1)
        //@ ensures !result.0 ==> result.1 == after && !held
        //@ decreases Count - round
        //@ isolate
        for (var round = 0; round < Count; round++)
        {
            var bad = HoldBad(before, ref after);

            if (!bad)
            {
                return held;
            }

            held = true;
        }

        after = HoldAll(before, after);

        return true;
    }

    //@ ghost predicate Settled(before: Balls, after: Balls, i: int) requires 0 <= i < Count { Stayed(before[i], after[i]) || ((forall k :: 0 <= k < Count ==> Cushions.Placed(after[k].Place)) && IsFine(after, i)) }
    //@ lemma SettledIsSane(before: Balls, after: Balls) requires AllSane(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> Settled(before, after, i)) ensures AllSane(after) { forall i | 0 <= i < Count ensures SaneBall(after[i]) { assert MovedBall(before[i], after[i]); assert SaneBall(before[i]); assert Settled(before, after, i); } }
    //@ lemma SettledIsApart(before: Balls, after: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> Settled(before, after, i)) ensures AllApart(after) { forall i, j | 0 <= i < j < Count ensures PairApart(after[i], after[j]) { assert MovedBall(before[i], after[i]) && MovedBall(before[j], after[j]); assert PairApart(before[i], before[j]); assert Settled(before, after, i) && Settled(before, after, j); } }
    //@ lemma SettledIsRight(held: bool, before: Balls, after: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (!held ==> forall i :: 0 <= i < Count ==> Settled(before, after, i)) ensures !held ==> AllSane(after) && AllApart(after) { if !held { SettledIsSane(before, after); SettledIsApart(before, after); } }
    /// <summary>Holds each ball whose new place isn't right; gives whether any was.</summary>
    //@ requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    //@ ensures forall i :: 0 <= i < Count ==> MovedBall(before[i], result.1[i])
    //@ ensures !result.0 ==> result.1 == after && AllSane(after) && AllApart(after)
    //@ isolate
    private static bool HoldBad(in Balls before, ref Balls after)
    {
        var held = false;

        //@ invariant AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && 0 <= ball <= Count
        //@ invariant !held ==> forall i :: 0 <= i < ball ==> Settled(before, after, i)
        //@ ensures forall i :: 0 <= i < Count ==> MovedBall(before[i], result.1[i])
        //@ ensures held ==> result.0
        //@ ensures !result.0 ==> result.1 == after && AllSane(after) && AllApart(after)
        //@ decreases Count - ball
        for (var ball = 0; ball < Count; ball++)
        {
            //@ assert forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]) && Cushions.Placed(after[i].Place)
            if (!Stayed(before[ball], after[ball]) && !IsFine(after, ball))
            {
                after[ball] = Held(before[ball]);
                held = true;
            }
        }

        //@ by SettledIsRight(held, before, after)
        return held;
    }

    //@ ghost predicate HeldOrPotted(before: Ball, after: Ball, result: Ball) requires SaneBall(before) { result == if IsInPlay(after) then Held(before) else after }
    //@ lemma HeldIsApart(before: Balls, after: Balls, result: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])) ensures AllApart(result) { forall i, j | 0 <= i < j < Count ensures PairApart(result[i], result[j]) { assert HeldOrPotted(before[i], after[i], result[i]) && HeldOrPotted(before[j], after[j], result[j]); assert MovedBall(before[i], after[i]) && MovedBall(before[j], after[j]); assert PairApart(before[i], before[j]); } }
    //@ lemma HeldIsSane(before: Balls, after: Balls, result: Balls) requires AllSane(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])) ensures AllSane(result) { forall i | 0 <= i < Count ensures SaneBall(result[i]) { assert HeldOrPotted(before[i], after[i], result[i]); assert MovedBall(before[i], after[i]); assert SaneBall(before[i]); } }
    //@ lemma HeldIsRight(before: Balls, after: Balls, result: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])) ensures AllSane(result) && AllApart(result) { HeldIsSane(before, after, result); HeldIsApart(before, after, result); }
    /// <summary>Holds every ball that is still on the table.</summary>
    //@ requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    //@ ensures AllSane(result) && AllApart(result)
    //@ by HeldIsRight(before, after, EachHeld(before, after))
    //@ isolate
    private static Balls HoldAll(in Balls before, in Balls after) => EachHeld(before, after);

    //@ requires AllSane(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    //@ ensures forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])
    private static Balls EachHeld(in Balls before, Balls after)
    {
        //@ invariant AllSane(before) && 0 <= ball <= Count
        //@ ensures forall i :: 0 <= i < Count ==> if i >= ball then HeldOrPotted(before[i], after[i], result[i]) else result[i] == after[i]
        //@ decreases Count - ball
        for (var ball = 0; ball < Count; ball++)
        {
            after[ball] = IsInPlay(after[ball]) ? Held(before[ball]) : after[ball];
        }

        return after;
    }

    //@ requires SaneBall(ball)
    //@ ensures SaneBall(result)
    public static Ball Held(Ball ball) => ball with { Motion = AtRest(ball.Motion) };

    /// <summary>Off the table, or where it was before.</summary>
    public static bool Stayed(Ball before, Ball after) => !IsInPlay(after) || before.Place == after.Place;

    /// <summary>On the table, and no further into another ball than it may be.</summary>
    //@ requires 0 <= number < Count && (forall i :: 0 <= i < Count ==> Cushions.Placed(balls[i].Place))
    //@ ensures result ==> TableArea.Lies(balls[number].Place)
    //@ ensures result ==> forall i :: 0 <= i < number && IsInPlay(balls[i]) ==> Apart(balls[i].Place, balls[number].Place)
    //@ ensures result ==> forall i :: number < i < Count && IsInPlay(balls[i]) ==> Apart(balls[number].Place, balls[i].Place)
    public static bool IsFine(in Balls balls, int number)
    {
        if (!TableArea.Lies(balls[number].Place))
        {
            return false;
        }

        //@ invariant 0 <= number < Count && (forall i :: 0 <= i < Count ==> Cushions.Placed(balls[i].Place)) && 0 <= other <= Count && TableArea.Lies(balls[number].Place)
        //@ invariant forall i :: 0 <= i < other && i < number && IsInPlay(balls[i]) ==> Apart(balls[i].Place, balls[number].Place)
        //@ invariant forall i :: number < i < other && IsInPlay(balls[i]) ==> Apart(balls[number].Place, balls[i].Place)
        //@ ensures result ==> TableArea.Lies(balls[number].Place)
        //@ ensures result ==> forall i :: 0 <= i < number && IsInPlay(balls[i]) ==> Apart(balls[i].Place, balls[number].Place)
        //@ ensures result ==> forall i :: number < i < Count && IsInPlay(balls[i]) ==> Apart(balls[number].Place, balls[i].Place)
        //@ decreases Count - other
        for (var other = 0; other < Count; other++)
        {
            if (other == number || !IsInPlay(balls[other]))
            {
                continue;
            }

            if (!(other < number ? Apart(balls[other].Place, balls[number].Place) : Apart(balls[number].Place, balls[other].Place)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What the contact does to the balls in it. No ball changes place.</summary>
    //@ requires AllSane(balls) && 0 <= boost.Factor <= 3 * Unit && contact.Kind != ContactKind.None && contact.Kind != ContactKind.Pocket
    //@ requires 0 <= contact.Ball < Count && (contact.Kind == ContactKind.Cushion ==> 0 <= contact.Other < CushionTables.Count)
    //@ requires contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < contact.Ball && IsInPlay(balls[contact.Ball]) && IsInPlay(balls[contact.Other]) && Apart(balls[contact.Other].Place, balls[contact.Ball].Place)
    //@ ensures AllSane(result.0) && 0 <= result.1.Factor <= 3 * Unit
    //@ ensures forall i :: 0 <= i < Count ==> result.0[i] == balls[i].(Motion := result.0[i].Motion)
    //@ ensures AllApart(balls) ==> AllApart(result.0)
    public static void Resolve(ref Balls balls, ref Boost boost, Contact contact)
    {
        var ball = balls[contact.Ball];

        if (contact.Kind == ContactKind.Cushion)
        {
            balls[contact.Ball] = ball with { Motion = Bounces.OffCushion(ball.Motion, Cushions.Normal(contact.Other), Cushions.Facing(contact.Other)) };

            return;
        }

        var other = balls[contact.Other];

        if (boost.On && boost.Pending)
        {
            boost = boost with { Pending = false, Factor = Bounces.BoostFor(Vectors.IsZero(other.Motion.Velocity) ? ball.Motion.Velocity : other.Motion.Velocity) };
        }

        var (first, second) = Bounces.Pair(other.Motion, ball.Motion, Vectors.Less(ball.Place, other.Place),
            boost.On && Bounces.InBoost(contact.Other, other.Place), boost.On && Bounces.InBoost(contact.Ball, ball.Place), boost.Factor);
        balls[contact.Other] = other with { Motion = first };
        balls[contact.Ball] = ball with { Motion = second };
    }

    /// <summary>What a tick of friction does to every ball on the table.</summary>
    //@ requires AllSane(balls)
    //@ ensures AllSane(result) && (forall i :: 0 <= i < Count ==> result[i] == Slowed(balls[i]))
    //@ ensures AllApart(balls) ==> AllApart(result)
    public static void Slow(ref Balls balls)
    {
        //@ invariant AllSane(balls) && 0 <= ball <= Count
        //@ ensures AllSane(result) && (forall i :: 0 <= i < Count ==> result[i] == if i < ball then balls[i] else Slowed(balls[i]))
        //@ decreases Count - ball
        for (var ball = 0; ball < Count; ball++)
        {
            balls[ball] = Slowed(balls[ball]);
        }
    }

    //@ requires SaneBall(ball)
    //@ ensures SaneBall(result) && result.Place == ball.Place && result.Pocket == ball.Pocket
    public static Ball Slowed(Ball ball)
    {
        if (!IsInPlay(ball))
        {
            return ball;
        }

        var (motion, slide) = Friction.Tick(ball.Motion, ball.Slide);

        return ball with { Motion = motion, Slide = slide };
    }
}
