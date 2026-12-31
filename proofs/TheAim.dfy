include "Kernel.dfy"
include "Movement.dfy"

// T29: the strike does what was aimed. The tip that is sent lies on the line the screen shows, the server takes it, and the ball
// it names is the first one that the struck ball touches on that line.
module TheAim {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened TheFirst
  import AtRest
  import Aiming
  import Contacts
  import Controls
  import CushionTables
  import Cushions
  import Fix
  import Friction
  import Pockets
  import Strike
  import Table
  import TableArea
  import Vectors
  import WholeShot

  // ---- the tip ----

  // `far` px along the cue, each side cut towards the ball's centre.
  ghost predicate OnTheLine(cue: Vec, far: int, tip: Vec, length: int) { IsRoot(length, Controls.Square(cue)) && length > 0 && tip.X == Cut(cue.X * far, length) && tip.Y == Cut(cue.Y * far, length) }
  ghost predicate LiesOnTheLine(cue: Vec, far: int, tip: Vec) { exists length :: OnTheLine(cue, far, tip, length) }
  lemma T29_TipLiesOnTheLine(cue: Vec, pull: int32)
    requires Controls.IsCue(cue) && 0 <= pull <= Aiming.FullPull
    ensures LiesOnTheLine(cue, 10 * Unit + pull, Controls.TipOf(cue, pull))
  {
    Controls.CueWithin(cue);
    var length := Fix.WholeRoot(Controls.Dot(cue, cue));
    Controls.AtLeastOne(cue, length);
    TipIs(cue, pull, length);
    assert OnTheLine(cue, 10 * Unit + pull, Controls.TipOf(cue, pull), length) by { hide Controls.TipOf, Controls.IsCue; }
  }
  lemma TipIs(cue: Vec, pull: int32, length: int64)
    requires Controls.IsCue(cue) && 0 <= pull <= Aiming.FullPull && Within(cue.X, 151 * Unit) && Within(cue.Y, 151 * Unit) && length == Fix.WholeRoot(Controls.Dot(cue, cue)) && length >= 1
    ensures var far := 10 * Unit + pull; Controls.TipOf(cue, pull) == Vec(Cut(cue.X * far, length), Cut(cue.Y * far, length))
  { hide Controls.Dot, Controls.IsCue; }

  // The tip's distance from the centre is `far`, within 1/64 px.
  lemma TipIsFar(x: int, y: int, n: int, far: int)
    requires 149 * Unit - 1 <= n && IsRoot(n, x * x + y * y) && 10 * Unit <= far <= 130 * Unit
    ensures var X, Y := Cut(x * far, n), Cut(y * far, n); (far - 4) * (far - 4) <= X * X + Y * Y < (far + 1) * (far + 1)
  {
    var X, Y := Size(Cut(x * far, n)), Size(Cut(y * far, n));
    var a, b, m := Size(x), Size(y), n * n;
    CutBounds(x * far, n); CutBounds(y * far, n);
    SizeOfScaled(x, far); SizeOfScaled(y, far);
    SquaresOver(X, n, a, far); SquaresOver(Y, n, b, far);
    assert a * a == x * x && b * b == y * y;
    assert Cut(x * far, n) * Cut(x * far, n) == X * X && Cut(y * far, n) * Cut(y * far, n) == Y * Y;
    NotTooFar(X, Y, a, b, n, far);
    FarEnough(X, Y, a, b, n, far);
  }
  lemma SizeOfScaled(x: int, far: int) requires far >= 0 ensures Size(x * far) == Size(x) * far { if x < 0 { assert (-x) * far == -(x * far); Mono(0, -x, far); } else { Mono(0, x, far); } }
  lemma NotTooFar(X: int, Y: int, a: int, b: int, n: int, far: int)
    requires 149 * Unit - 1 <= n && 10 * Unit <= far <= 130 * Unit && a * a + b * b < (n + 1) * (n + 1) && (X * X) * (n * n) <= (a * a) * (far * far) && (Y * Y) * (n * n) <= (b * b) * (far * far)
    ensures X * X + Y * Y < (far + 1) * (far + 1)
  {
    var s, m := X * X + Y * Y, n * n;
    assert s * m == (X * X) * m + (Y * Y) * m;
    assert (a * a + b * b) * (far * far) == (a * a) * (far * far) + (b * b) * (far * far);
    Mono(a * a + b * b, (n + 1) * (n + 1), far * far);
    assert (n + 1) * far <= n * (far + 1) by { assert (n + 1) * far == n * far + far && n * (far + 1) == n * far + n; }
    SquareMono((n + 1) * far, n * (far + 1));
    assert ((n + 1) * far) * ((n + 1) * far) == ((n + 1) * (n + 1)) * (far * far);
    assert (n * (far + 1)) * (n * (far + 1)) == m * ((far + 1) * (far + 1));
    assert a * a + b * b <= (n + 1) * (n + 1) - 1;
    Mono(a * a + b * b, (n + 1) * (n + 1) - 1, far * far);
    assert ((n + 1) * (n + 1) - 1) * (far * far) == ((n + 1) * (n + 1)) * (far * far) - far * far;
    assert far * far > 0 by { SquareMono(1, far); }
    assert s * m < m * ((far + 1) * (far + 1));
    if s >= (far + 1) * (far + 1) { Mono((far + 1) * (far + 1), s, m); assert false; }
  }
  lemma FarEnough(X: int, Y: int, a: int, b: int, n: int, far: int)
    requires 1 <= n && 10 * Unit <= far <= 130 * Unit && n * n <= a * a + b * b && 0 <= X && 0 <= Y && X * X + Y * Y < (far + 1) * (far + 1)
    requires ((X + 1) * (X + 1)) * (n * n) >= (a * a) * (far * far) && ((Y + 1) * (Y + 1)) * (n * n) >= (b * b) * (far * far)
    ensures (far - 4) * (far - 4) <= X * X + Y * Y
  {
    var s, m := (X + 1) * (X + 1) + (Y + 1) * (Y + 1), n * n;
    assert s * m == ((X + 1) * (X + 1)) * m + ((Y + 1) * (Y + 1)) * m;
    assert (a * a + b * b) * (far * far) == (a * a) * (far * far) + (b * b) * (far * far);
    Mono(m, a * a + b * b, far * far);
    assert s * m >= (far * far) * m;
    if s < far * far { Mono(s + 1, far * far, m); assert (s + 1) * m == s * m + m; assert m >= 1 by { SquareMono(1, n); } assert false; }
    assert (far + 1) * (far + 1) <= (far + 2) * (far + 2);
    SideWithin(X, Y, far + 1); SideWithin(Y, X, far + 1);
    assert (X + 1) * (X + 1) == X * X + 2 * X + 1 && (Y + 1) * (Y + 1) == Y * Y + 2 * Y + 1;
    assert X + Y <= 2 * far + 2;
    assert (far - 4) * (far - 4) == far * far - 8 * far + 16;
  }

  // Pulled back by nothing, a strike isn't sent; by 1/64 px or more, it is, however the cue lies.
  lemma T29_PulledIsSent(cue: Vec, pull: int32)
    requires Controls.IsCue(cue) && 0 <= pull <= Aiming.FullPull
    ensures pull == 0 ==> !Aiming.IsPulled(Controls.TipOf(cue, pull))
    ensures pull >= 1024 ==> Aiming.IsPulled(Controls.TipOf(cue, pull))
    ensures Vectors.Length(Controls.TipOf(cue, pull)) <= 10 * Unit + pull
  {
    var far, tip := 10 * Unit + pull, Controls.TipOf(cue, pull);
    Controls.CueWithin(cue);
    var length := Fix.WholeRoot(Controls.Dot(cue, cue));
    LongRoot(cue, length);
    TipIs(cue, pull, length);
    TipIsFar(cue.X, cue.Y, length, far);
    LengthIs(tip, far);
  }
  lemma LongRoot(cue: Vec, length: int) requires Controls.IsCue(cue) && IsRoot(length, Controls.Square(cue)) ensures length >= 149 * Unit - 1 { if length < 149 * Unit { SquareMono(length + 1, 149 * Unit); assert false; } }
  lemma LengthIs(v: Vec, far: int)
    requires Vectors.Bounded(v) && 10 * Unit <= far <= 130 * Unit && (far - 4) * (far - 4) <= Controls.Square(v) < (far + 1) * (far + 1)
    ensures far - 1000 <= Vectors.Length(v) <= far
  {
    var x, y, n := v.X as int, v.Y as int, Vectors.Length(v) as int;
    SideWithin(x, y, far + 1); SideWithin(y, x, far + 1);
    ProductWithin(x, x, 131 * Unit, 131 * Unit); ProductWithin(y, y, 131 * Unit, 131 * Unit);
    reveal Fix.Times64();
    var norm := x * x / Unit + y * y / Unit;
    assert norm == Vectors.Norm(v);
    LengthIsUnder(x, y, n);
    if n > far { SquareMono(far + 1, n); assert false; }
    var r := n / 256;
    assert IsRoot(r, norm);
    assert x * x + y * y < Unit * norm + 2 * Unit;
    assert (256 * (r + 1)) * (256 * (r + 1)) == Unit * ((r + 1) * (r + 1));
    if n < far - 1000 {
      assert 256 * (r + 1) <= far - 744;
      SquareMono(256 * (r + 1), far - 744);
      assert (far - 744) * (far - 744) == far * far - 1488 * far + 744 * 744;
      assert (far - 4) * (far - 4) == far * far - 8 * far + 16;
      assert false;
    }
  }

  // The spin sent is the mark's distance from the centre, halved, and cut to whole pixels: one the server takes.
  lemma T29_SpinIsFair(mark: Vec)
    requires Controls.IsMark(mark)
    ensures Controls.SpinOf(mark) == Vec(Cut(mark.X, 4) * Unit, Cut(mark.Y, 4) * Unit) && Aiming.IsSpin(Controls.SpinOf(mark))
  {
    QuarterIsCut(mark.X); QuarterIsCut(mark.Y);
    hide *; reveal Controls.SpinOf, Controls.IsMark, Within;
  }
  lemma QuarterIsCut(side: int32) requires Within(side, Controls.Reach) ensures -6 <= Cut(side, 4) <= 6 && Div32(side, 4) == Cut(side, 4) as int32 && Mul32(Div32(side, 4), 65536) == (Cut(side, 4) * Unit) as int32
  { CutBounds(side, 4); }

  // What the controls send, the server takes: the same code works out the same ball (T19).
  lemma T29_SentIsFair(balls: Balls, ball: int32, cue: Vec, pull: int32, mark: Vec)
    requires Controls.Ready(balls) && 0 <= ball < Table.Count && Controls.IsCue(cue) && 0 <= pull <= Aiming.FullPull && Controls.IsMark(mark)
    ensures var tip := Controls.TipOf(cue, pull); Aiming.IsPulled(tip) ==> Aiming.IsFair(balls, ball, tip, Controls.SpinOf(mark), Aiming.Ahead(balls, ball, tip).Ball)
  { T29_SpinIsFair(mark); hide Aiming.IsSpin, Controls.SpinOf, Controls.TipOf, Aiming.Ahead, Aiming.IsPulled; }

  // ---- the first ball on the line ----

  // A tick on with nothing in the way: `number` goes its way, the others stay.
  ghost function Later(balls: Balls, number: int, ticks: nat): Balls
    requires 0 <= number < Table.Count
    decreases ticks
  {
    if ticks == 0 then balls else (var b := Later(balls, number, ticks - 1); if Table.SaneBall(b[number]) then b[number := Table.Gone(b[number], Unit)] else b)
  }

  // Nothing on the table touches anything before `time`: by T41's own times of touching.
  ghost predicate Clear(balls: Balls, time: int) requires Table.AllSane(balls)
  {
    (forall i :: 0 <= i < Table.Count && Table.IsInPlay(balls[i]) ==> NoCushionBefore(balls[i], time)) && (forall i :: 0 <= i < Table.Count ==> NoBallBefore(balls, i, time))
  }
  // On its line after so many ticks, still on the table: straight on, at the same speed, with the others at rest where they were.
  ghost predicate OnItsWay(start: Balls, balls: Balls, number: int, ticks: int) requires 0 <= number < Table.Count
  {
    Aiming.Ready(balls, number) && balls[number].Motion == start[number].Motion
    && balls[number].Place.X as int == start[number].Place.X + ticks * start[number].Motion.Velocity.X && balls[number].Place.Y as int == start[number].Place.Y + ticks * start[number].Motion.Velocity.Y
    && forall i :: 0 <= i < Table.Count && i != number ==> balls[i] == start[i]
  }
  ghost predicate NothingYet(balls: Balls) { Table.AllSane(balls) && Clear(balls, Unit) }
  // What the line comes to in the tick after `ticks`: the ball `hint`, or, when it is no ball, a cushion or a jaw, or a pocket.
  ghost predicate ComesTo(balls: Balls, number: int, hint: int) requires 0 <= number < Table.Count
  {
    Table.AllSane(balls) && Clear(balls, Table.First(balls, Unit).Time) && if hint == Aiming.NoBall then NoBallThere(balls, number, Table.First(balls, Unit)) else TouchesIt(balls, number, hint, Table.First(balls, Unit))
  }
  predicate TouchesIt(balls: Balls, number: int, hint: int, first: Meeting) requires Table.AllSane(balls) && 0 <= number < Table.Count && 0 <= first.Time <= Unit
  {
    0 <= hint < Table.Count && hint != number && Table.IsInPlay(balls[hint]) && Table.IsInPlay(Table.Gone(balls[number], first.Time))
    && first.Contact.Kind == ContactKind.Ball && first.Time == Table.TimeBetween(balls[if hint < number then number else hint], balls[if hint < number then hint else number])
  }
  predicate NoBallThere(balls: Balls, number: int, first: Meeting) requires Table.AllSane(balls) && 0 <= number < Table.Count && 0 <= first.Time <= Unit
  {
    first.Contact.Kind == ContactKind.Cushion || !Table.IsInPlay(Table.Gone(balls[number], first.Time)) || !TableArea.Lies(Table.Gone(balls[number], first.Time).Place)
  }
  ghost predicate FirstOnTheLine(start: Balls, number: int, from: nat, hint: int) requires 0 <= number < Table.Count
  {
    exists ticks: nat :: from <= ticks < 64 && EndsAt(start, number, from, ticks, hint)
  }
  ghost predicate EndsAt(start: Balls, number: int, from: nat, ticks: nat, hint: int) requires 0 <= number < Table.Count
  {
    (forall t: nat :: from <= t <= ticks ==> OnItsWay(start, Later(start, number, t), number, t))
    && (forall t: nat :: from <= t < ticks ==> NothingYet(Later(start, number, t)))
    && ComesTo(Later(start, number, ticks), number, hint)
  }

  // Two balls at rest never touch, so the first contact is the moving ball's.
  lemma ItIsTheirs(balls: Balls, number: int)
    requires Aiming.Ready(balls, number)
    ensures Theirs(balls, number, Table.First(balls, Unit))
  {
    var none := Meeting(Unit, Contact(ContactKind.None, 0, 0));
    assert Table.SaneContact(balls, none.Contact) && Theirs(balls, number, none);
    assert Table.First(balls, Unit) == Table.First_Loop1(balls, Unit, none, none, 0) by { hide Theirs, Table.First_Loop1; }
    assert 0 <= 0 <= Table.Count && 0 <= none.Time <= Unit && none.Contact.Kind == ContactKind.None;
    assert BothTheirs(balls, number, none, none);
    hide *;
    ItIsTheirsLoop(balls, number, none, none, 0);
  }
  ghost predicate Theirs(balls: Balls, number: int, m: Meeting) requires Table.AllSane(balls) && Table.SaneContact(balls, m.Contact)
  {
    (m.Contact.Kind == ContactKind.Ball ==> (m.Contact.Ball == number || m.Contact.Other == number) && m.Time == Table.TimeBetween(balls[m.Contact.Ball], balls[m.Contact.Other]))
    && (m.Contact.Kind == ContactKind.None ==> m.Time == Unit)
  }
  ghost predicate BothTheirs(balls: Balls, number: int, cushion: Meeting, pair: Meeting) requires Table.AllSane(balls)
  {
    0 <= cushion.Time <= Unit && Table.SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= Unit && Table.SaneContact(balls, pair.Contact)
    && Theirs(balls, number, cushion) && Theirs(balls, number, pair) && cushion.Contact.Kind != ContactKind.Ball && pair.Contact.Kind != ContactKind.Cushion
  }
  lemma ItIsTheirsLoop(balls: Balls, number: int, cushion: Meeting, pair: Meeting, ball: int)
    requires Aiming.Ready(balls, number) && 0 <= ball <= Table.Count && BothTheirs(balls, number, cushion, pair)
    ensures Theirs(balls, number, Table.First_Loop1(balls, Unit, cushion, pair, ball))
    decreases Table.Count - ball
  {
    assert Table.Count == 16;
    hide *; reveal Table.Count;
    if ball == Table.Count { AtTheEnd(balls, number, cushion, pair); }
    else if IsThere(balls, ball) {
      var nextCushion, nextPair := Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair);
      NextTwo(balls, number, cushion, pair, ball);
      WithIt(balls, number, cushion, pair, ball);
      ItIsTheirsLoop(balls, number, nextCushion, nextPair, ball + 1);
    } else {
      WithoutIt(balls, number, cushion, pair, ball);
      ItIsTheirsLoop(balls, number, cushion, pair, ball + 1);
    }
  }
  predicate IsThere(balls: Balls, ball: int) requires 0 <= ball < Table.Count { Table.IsInPlay(balls[ball]) }
  lemma AtTheEnd(balls: Balls, number: int, cushion: Meeting, pair: Meeting)
    requires Table.AllSane(balls) && BothTheirs(balls, number, cushion, pair)
    ensures Theirs(balls, number, Table.First_Loop1(balls, Unit, cushion, pair, Table.Count))
  { hide Table.TimeBetween, Table.AllSane, Table.IsInPlay; }
  lemma WithIt(balls: Balls, number: int, cushion: Meeting, pair: Meeting, ball: int)
    requires Table.AllSane(balls) && BothTheirs(balls, number, cushion, pair) && 0 <= ball < Table.Count && IsThere(balls, ball)
    ensures var c, p := Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair); Table.First_Loop1(balls, Unit, cushion, pair, ball) == Table.First_Loop1(balls, Unit, c, p, ball + 1)
  { hide Theirs, Table.FirstCushion, Table.FirstPair, Table.TimeBetween; }
  lemma WithoutIt(balls: Balls, number: int, cushion: Meeting, pair: Meeting, ball: int)
    requires Table.AllSane(balls) && BothTheirs(balls, number, cushion, pair) && 0 <= ball < Table.Count && !IsThere(balls, ball)
    ensures Table.First_Loop1(balls, Unit, cushion, pair, ball) == Table.First_Loop1(balls, Unit, cushion, pair, ball + 1)
  { hide Theirs, Table.FirstCushion, Table.FirstPair, Table.TimeBetween; }
  lemma NextTwo(balls: Balls, number: int, cushion: Meeting, pair: Meeting, ball: int)
    requires Aiming.Ready(balls, number) && 0 <= ball < Table.Count && IsThere(balls, ball) && BothTheirs(balls, number, cushion, pair)
    ensures BothTheirs(balls, number, Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair))
  {
    NextCushion(balls, number, cushion, ball);
    PairIsTheirs(balls, number, ball, pair, pair, 0);
    SamePair(balls, ball, pair);
    hide *; reveal BothTheirs;
  }
  lemma SamePair(balls: Balls, ball: int, pair: Meeting) requires Table.AllSane(balls) && 0 <= ball < Table.Count && Table.IsInPlay(balls[ball]) && 0 <= pair.Time <= Unit
    ensures Table.FirstPair(balls, ball, pair) == Table.FirstPair_Loop1(balls, ball, pair, pair, 0) && 0 <= Table.FirstPair(balls, ball, pair).Time <= Unit { hide Table.FirstPair_Loop1; }
  lemma NextCushion(balls: Balls, number: int, cushion: Meeting, ball: int)
    requires Aiming.Ready(balls, number) && 0 <= ball < Table.Count && Table.IsInPlay(balls[ball])
    requires 0 <= cushion.Time <= Unit && Table.SaneContact(balls, cushion.Contact) && Theirs(balls, number, cushion) && cushion.Contact.Kind != ContactKind.Ball
    ensures var m := Table.FirstCushion(balls[ball], ball, cushion); 0 <= m.Time <= Unit && Table.SaneContact(balls, m.Contact) && Theirs(balls, number, m) && m.Contact.Kind != ContactKind.Ball
  { hide Table.FirstCushion; }
  lemma PairIsTheirs(balls: Balls, number: int, ball: int, first: Meeting, best: Meeting, other: int)
    requires Aiming.Ready(balls, number) && 0 <= ball < Table.Count && Table.IsInPlay(balls[ball]) && 0 <= other <= ball && 0 <= best.Time <= first.Time <= Unit
    requires best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == ball && 0 <= best.Contact.Other < ball && Table.IsInPlay(balls[best.Contact.Other]))
    requires Table.SaneContact(balls, best.Contact) && Theirs(balls, number, best) && best.Contact.Kind != ContactKind.Cushion
    ensures var m := Table.FirstPair_Loop1(balls, ball, first, best, other); Table.SaneContact(balls, m.Contact) && Theirs(balls, number, m) && m.Contact.Kind != ContactKind.Cushion
    decreases ball - other
  {
    if other < ball {
      if !Table.IsInPlay(balls[other]) { PairIsTheirs(balls, number, ball, first, best, other + 1); }
      else {
        var time := Table.TimeBetween(balls[ball], balls[other]);
        if ball != number && other != number { assert balls[ball].Motion.Velocity == Vec(0, 0) == balls[other].Motion.Velocity; assert time == Contacts.Never; }
        var next := if time <= best.Time then Meeting(time, Contact(ContactKind.Ball, ball, other)) else best;
        PairIsTheirs(balls, number, ball, first, next, other + 1);
      }
    }
  }

  lemma IsClear(balls: Balls) requires Table.AllSane(balls) ensures Clear(balls, Table.First(balls, Unit).Time) { FirstIsFirst(balls, Unit); }

  // One way or the other it goes at more than 9 px a tick: so 64 ticks take it off any table.
  predicate IsFast(v: Vec) { Size(v.X) >= 9 * Unit || Size(v.Y) >= 9 * Unit }
  lemma BackIsAsLong(v: Vec) requires Vectors.Bounded(v) ensures Vectors.Length(Vectors.Back(v)) == Vectors.Length(v)
  {
    reveal Fix.Times64();
    var x, y := v.X as int, v.Y as int;
    assert (-x) * (-x) == x * x && (-y) * (-y) == y * y;
    assert Vectors.Norm(Vectors.Back(v)) == Vectors.Norm(v);
  }
  lemma SentIsFast(tip: Vec) requires Vectors.Bounded(tip) && Vectors.Length(tip) > 0 ensures IsFast(Aiming.Sent(tip).Velocity)
  {
    BackIsAsLong(tip);
    var v := Vectors.Back(tip); var n := Vectors.Length(v) as int;
    assert 2 * Size(v.X) >= n || 2 * Size(v.Y) >= n;
    SideIsFast(v.X, n); SideIsFast(v.Y, n);
    var d := Vectors.Direction(v);
    assert d.X as int == Cut(v.X * Unit, n) && d.Y as int == Cut(v.Y * Unit, n) by { reveal Fix.Over(); CutWithin(v.X * Unit, n, 2 * Unit); CutWithin(v.Y * Unit, n, 2 * Unit); }
    assert Aiming.Sent(tip).Velocity == Vectors.Scale(d, 20 * Unit);
    TwentyTimes(d);
  }
  lemma TwentyTimes(d: Vec) requires Within(d.X, 2 * Unit) && Within(d.Y, 2 * Unit) ensures Vectors.Scale(d, 20 * Unit) == Vec(20 * d.X, 20 * d.Y) { reveal Fix.Times(); assert d.X * (20 * Unit) == (20 * d.X) * Unit && d.Y * (20 * Unit) == (20 * d.Y) * Unit; }
  lemma SideIsFast(x: int, n: int) requires n > 0 ensures 2 * Size(x) >= n ==> Size(Cut(x * Unit, n)) >= Unit / 2 - 1
  {
    CutBounds(x * Unit, n);
    var q := Size(Cut(x * Unit, n));
    if 2 * Size(x) >= n && q < Unit / 2 - 1 {
      assert Size(x * Unit) == Size(x) * Unit;
      Mono(q + 1, Unit / 2, n);
      assert Size(x) * Unit < (Unit / 2) * n;
      assert false;
    }
  }

  lemma GoesOn(start: Balls, balls: Balls, number: int, ticks: nat)
    requires 0 <= number < Table.Count && balls == Later(start, number, ticks) && OnItsWay(start, balls, number, ticks)
    requires var moved := Table.Gone(balls[number], Unit); Table.IsInPlay(moved) && TableArea.Lies(moved.Place) && !Vectors.IsZero(start[number].Motion.Velocity)
    ensures var next := balls[number := Table.Gone(balls[number], Unit)]; next == Later(start, number, ticks + 1) && OnItsWay(start, next, number, ticks + 1)
  {
    var ball, moved := balls[number], Table.Gone(balls[number], Unit);
    var next := balls[number := moved];
    assert Table.SaneBall(ball);
    assert next == Later(start, number, ticks + 1) by { hide Table.Gone, OnItsWay, Table.SaneBall; }
    assert Table.MovedBall(ball, moved);
    StillReady(balls, next, number);
    OneTick(ball);
    hide *; reveal OnItsWay;
    OneFurther(start, balls, next, number, ticks);
  }
  lemma OneFurther(start: Balls, balls: Balls, next: Balls, number: int, ticks: nat)
    requires 0 <= number < Table.Count && OnItsWay(start, balls, number, ticks) && Aiming.Ready(next, number)
    requires next == balls[number := balls[number].(Place := next[number].Place)] && next[number].Place.X as int == balls[number].Place.X + balls[number].Motion.Velocity.X && next[number].Place.Y as int == balls[number].Place.Y + balls[number].Motion.Velocity.Y
    ensures OnItsWay(start, next, number, ticks + 1)
  {
    var v := start[number].Motion.Velocity;
    assert balls[number].Motion == start[number].Motion && next[number].Motion == balls[number].Motion;
    assert balls[number].Place.X as int == start[number].Place.X + ticks * v.X && balls[number].Place.Y as int == start[number].Place.Y + ticks * v.Y;
    assert forall i :: 0 <= i < Table.Count && i != number ==> balls[i] == start[i];
    OneMore(ticks, v.X); OneMore(ticks, v.Y);
    hide *; reveal OnItsWay;
    assert forall i :: 0 <= i < Table.Count && i != number ==> next[i] == start[i];
  }
  lemma OneMore(ticks: int, v: int) ensures (ticks + 1) * v == ticks * v + v {}
  lemma OneTick(ball: Ball) requires Table.SaneBall(ball) && Table.IsInPlay(ball) && !Vectors.IsZero(ball.Motion.Velocity) && Table.IsInPlay(Table.Gone(ball, Unit))
    ensures Table.Gone(ball, Unit) == ball.(Place := Table.Gone(ball, Unit).Place) && Table.Gone(ball, Unit).Place.X as int == ball.Place.X + ball.Motion.Velocity.X && Table.Gone(ball, Unit).Place.Y as int == ball.Place.Y + ball.Motion.Velocity.Y
  {
    reveal Fix.Times();
    var v := ball.Motion.Velocity;
    assert v.X * Unit / Unit == v.X as int && v.Y * Unit / Unit == v.Y as int;
    assert Vectors.Scale(v, Unit) == v;
    hide TableArea.Lies, Friction.Sound, Pockets.Catching;
  }
  lemma StillReady(balls: Balls, next: Balls, number: int)
    requires Aiming.Ready(balls, number) && Table.IsInPlay(next[number]) && TableArea.Lies(next[number].Place) && Table.MovedBall(balls[number], next[number]) && forall i :: 0 <= i < Table.Count && i != number ==> next[i] == balls[i]
    ensures Aiming.Ready(next, number)
  {
    forall i | 0 <= i < Table.Count ensures Table.SaneBall(next[i]) { assert Table.SaneBall(balls[i]); }
  }

  lemma FollowSees(start: Balls, balls: Balls, number: int, from: nat)
    requires 0 <= number < Table.Count && from <= 64 && balls == Later(start, number, from) && OnItsWay(start, balls, number, from) && OnItsWay(start, start, number, 0) && IsFast(start[number].Motion.Velocity)
    ensures FirstOnTheLine(start, number, from, Aiming.Follow(balls, number, from).Ball)
    decreases 64 - from
  {
    hide *; reveal Table.Count, Aiming.MostTicks, Unit;
    assert Aiming.Ready(balls, number) by { reveal OnItsWay; }
    if from == 64 { OffTheTable(start, balls, number); return; }
    if Ends(balls, number) { ItEnds(start, balls, number, from); }
    else {
      GoesFurther(start, balls, number, from);
      GoneOnce(balls, number);
      var next := balls[number := Table.Gone(balls[number], Unit)];
      FollowSees(start, next, number, from + 1);
      Longer(start, balls, number, from, Aiming.Follow(next, number, from + 1).Ball);
    }
  }
  lemma GoneOnce(balls: Balls, number: int) requires Aiming.Ready(balls, number) ensures Table.SaneBall(balls[number]) {}
  // The search ends in this tick.
  ghost predicate Ends(balls: Balls, number: int) requires Aiming.Ready(balls, number)
  {
    var first := Table.First(balls, Unit); var moved := Table.Gone(balls[number], first.Time); first.Contact.Kind != ContactKind.None || !Table.IsInPlay(moved) || !TableArea.Lies(moved.Place)
  }
  lemma ItEnds(start: Balls, balls: Balls, number: int, from: nat)
    requires 0 <= number < Table.Count && from < 64 && balls == Later(start, number, from) && OnItsWay(start, balls, number, from) && Aiming.Ready(balls, number) && Ends(balls, number)
    ensures FirstOnTheLine(start, number, from, Aiming.Follow(balls, number, from).Ball)
  {
    var hint := Aiming.Follow(balls, number, from).Ball;
    ComesToIt(balls, number, from);
    hide *; reveal FirstOnTheLine, EndsAt;
    assert EndsAt(start, number, from, from, hint);
  }
  lemma ComesToIt(balls: Balls, number: int, from: nat)
    requires Aiming.Ready(balls, number) && from < 64 && Ends(balls, number)
    ensures ComesTo(balls, number, Aiming.Follow(balls, number, from).Ball)
  {
    OneStep(balls, number, from);
    IsClear(balls);
    var first, hint := Table.First(balls, Unit), Aiming.Follow(balls, number, from).Ball;
    ItIsTheirs(balls, number);
    var moved := Table.Gone(balls[number], first.Time);
    hide Table.First, Table.Gone, Aiming.Follow, Clear, TableArea.Lies, Table.TimeBetween, Table.AllSane;
    if first.Contact.Kind == ContactKind.Ball && Table.IsInPlay(moved) { ItTouches(balls, number, hint, first); } else { assert hint == Aiming.NoBall; assert NoBallThere(balls, number, first); }
  }
  lemma ItTouches(balls: Balls, number: int, hint: int, first: Meeting)
    requires Aiming.Ready(balls, number) && 0 <= first.Time <= Unit && Table.SaneContact(balls, first.Contact) && Theirs(balls, number, first)
    requires first.Contact.Kind == ContactKind.Ball && Table.IsInPlay(Table.Gone(balls[number], first.Time)) && hint == (if first.Contact.Ball == number then first.Contact.Other else first.Contact.Ball)
    ensures TouchesIt(balls, number, hint, first) && hint != Aiming.NoBall
  { hide Table.Gone, Table.TimeBetween;}
  lemma GoesFurther(start: Balls, balls: Balls, number: int, from: nat)
    requires 0 <= number < Table.Count && from < 64 && balls == Later(start, number, from) && OnItsWay(start, balls, number, from) && Aiming.Ready(balls, number) && !Ends(balls, number) && IsFast(start[number].Motion.Velocity)
    ensures var next := balls[number := Table.Gone(balls[number], Unit)]; Clear(balls, Unit) && Aiming.Ready(next, number) && next == Later(start, number, from + 1) && OnItsWay(start, next, number, from + 1) && Aiming.Follow(balls, number, from).Ball == Aiming.Follow(next, number, from + 1).Ball
  {
    OneStep(balls, number, from);
    IsClear(balls);
    ItIsTheirs(balls, number);
    NotZero(start[number].Motion.Velocity);
    hide *; reveal Ends, Theirs;
    assert Table.First(balls, Unit).Time == Unit;
    GoesOn(start, balls, number, from);
    IsReady(start, balls[number := Table.Gone(balls[number], Unit)], number, from + 1);
  }
  lemma NotZero(v: Vec) requires IsFast(v) ensures !Vectors.IsZero(v) {}
  lemma IsReady(start: Balls, balls: Balls, number: int, ticks: int) requires 0 <= number < Table.Count && OnItsWay(start, balls, number, ticks) ensures Aiming.Ready(balls, number) {}

  // One step of the code's own search.
  lemma {:isolate_assertions} OneStep(balls: Balls, number: int, from: nat)
    requires Aiming.Ready(balls, number) && from < 64
    ensures var first := Table.First(balls, Unit); var moved := Table.Gone(balls[number], first.Time); var hint := Aiming.Follow(balls, number, from).Ball; if first.Contact.Kind == ContactKind.Ball && Table.IsInPlay(moved) then hint == (if first.Contact.Ball == number then first.Contact.Other else first.Contact.Ball)
      else if first.Contact.Kind != ContactKind.None || !Table.IsInPlay(moved) || !TableArea.Lies(moved.Place) then hint == Aiming.NoBall
      else Aiming.Ready(balls[number := moved], number) && hint == Aiming.Follow(balls[number := moved], number, from + 1).Ball
  {
    if !Ends(balls, number) { StillReady(balls, balls[number := Table.Gone(balls[number], Table.First(balls, Unit).Time)], number); }
    LoopOnce(balls, number, from);
    hide *; reveal Aiming.Follow, Aiming.MostTicks, Ends, Unit;
  }
  lemma LoopOnce(balls: Balls, number: int, from: nat)
    requires Aiming.Ready(balls, number) && from < 64 && (!Ends(balls, number) ==> Aiming.Ready(balls[number := Table.Gone(balls[number], Table.First(balls, Unit).Time)], number))
    ensures var first := Table.First(balls, Unit); var moved := Table.Gone(balls[number], first.Time); var hint := Aiming.Follow_Loop1(balls, number, from).Ball; if first.Contact.Kind == ContactKind.Ball && Table.IsInPlay(moved) then hint == (if first.Contact.Ball == number then first.Contact.Other else first.Contact.Ball)
      else if first.Contact.Kind != ContactKind.None || !Table.IsInPlay(moved) || !TableArea.Lies(moved.Place) then hint == Aiming.NoBall
      else Aiming.Ready(balls[number := moved], number) && hint == Aiming.Follow_Loop1(balls[number := moved], number, from + 1).Ball
  { hide Table.First, Table.Gone, TableArea.Lies, Aiming.Ready; }
  lemma Longer(start: Balls, balls: Balls, number: int, from: nat, hint: int)
    requires 0 <= number < Table.Count && balls == Later(start, number, from) && OnItsWay(start, balls, number, from) && Clear(balls, Unit) && FirstOnTheLine(start, number, from + 1, hint)
    ensures FirstOnTheLine(start, number, from, hint)
  {
    var ticks: nat :| from + 1 <= ticks < 64 && EndsAt(start, number, from + 1, ticks, hint);
    assert EndsAt(start, number, from, ticks, hint) by { hide ComesTo, OnItsWay, Clear, Later; }
  }
  lemma OffTheTable(start: Balls, balls: Balls, number: int)
    requires 0 <= number < Table.Count && OnItsWay(start, start, number, 0) && OnItsWay(start, balls, number, 64) && IsFast(start[number].Motion.Velocity)
    ensures false
  {
    var v, a, b := start[number].Motion.Velocity, start[number].Place, balls[number].Place;
    assert Table.SaneBall(start[number]) && Table.SaneBall(balls[number]);
    assert TableArea.Lies(a) && TableArea.Lies(b);
    assert b.X as int == a.X + 64 * v.X && b.Y as int == a.Y + 64 * v.Y;
    assert Within(b.X - a.X, 511 * Unit) && Within(b.Y - a.Y, 261 * Unit) by { hide OnItsWay, IsFast; }
    assert Within(64 * v.X, 511 * Unit) && Within(64 * v.Y, 261 * Unit);
    hide *; reveal IsFast;
  }

  // The ball the strike names is the first one that the struck ball touches on its line: before a cushion, a jaw or a pocket; and
  // it names none only if one of those comes first. (Nothing else moves, so nothing else can get in the way.)
  lemma T29_HintIsFirst(balls: Balls, number: int32, tip: Vec)
    requires Controls.Ready(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && Aiming.IsPulled(tip)
    ensures FirstOnTheLine(balls[number := balls[number].(Motion := Aiming.Sent(tip))], number, 0, Aiming.Ahead(balls, number, tip).Ball)
  {
    var start := balls[number := balls[number].(Motion := Aiming.Sent(tip))];
    SentIsFast(tip);
    assert OnItsWay(start, start, number, 0);
    FollowSees(start, start, number, 0);
  }

  function Away(tip: Vec): Vec requires Vectors.Bounded(tip) { Vectors.Direction(Vectors.Back(tip)) }
  predicate AtSpeed(velocity: Vec, away: Vec, speed: int32) requires Within(away.X, 2 * Unit) && Within(away.Y, 2 * Unit) { 0 <= speed <= 36 * Unit && velocity == Vectors.Scale(away, speed) }
  // That line is the way the strike sends it: both go directly away from the tip.
  lemma T29_SameLine(tip: Vec, offset: Vec)
    requires Strike.IsLegal(tip, offset) && Vectors.Length(tip) > 10 * Unit
    ensures Aiming.Sent(tip).Velocity == Vectors.Scale(Away(tip), 20 * Unit) && exists speed: int32 :: AtSpeed(Strike.Struck(tip, offset).Velocity, Away(tip), speed)
  {
    var power := (Vectors.Length(tip) - 10 * Unit) as int32;
    var away := Vectors.Length(offset);
    var part := Fix.Over(away, 10 * Unit);
    assert 0 < power <= Strike.LongestPull && 0 <= part <= Unit;
    TheSpeed(tip, offset, power, part);
    var speed := Strike.Speed(power, part);
    hide *; reveal AtSpeed;
    assert AtSpeed(Strike.Struck(tip, offset).Velocity, Away(tip), speed);
  }
  lemma TheSpeed(tip: Vec, offset: Vec, power: int32, part: int32)
    requires Strike.IsLegal(tip, offset) && 0 < power <= Strike.LongestPull && power == Vectors.Length(tip) - 10 * Unit && 0 <= part <= Unit && part == Fix.Over(Vectors.Length(offset), 10 * Unit)
    ensures Within(Away(tip).X, 2 * Unit) && Within(Away(tip).Y, 2 * Unit) && 0 <= Strike.Speed(power, part) <= 36 * Unit && Strike.Struck(tip, offset).Velocity == Vectors.Scale(Away(tip), Strike.Speed(power, part))
  {
    var velocity := Vectors.Scale(Away(tip), Strike.Speed(power, part));
    NotTooFast(tip, Strike.Speed(power, part));
    KeepsIt(velocity);
    hide Strike.Speed, Vectors.Direction, Vectors.Length, Vectors.Scale;
  }
  lemma KeepsIt(velocity: Vec) requires Within(velocity.X, 37 * Unit) && Within(velocity.Y, 37 * Unit) ensures Friction.KeptVelocity(velocity) == velocity {}
  lemma NotTooFast(tip: Vec, speed: int32)
    requires Vectors.Bounded(tip) && Vectors.Length(tip) > 10 * Unit && 0 <= speed <= 36 * Unit
    ensures Within(Vectors.Scale(Away(tip), speed).X, 37 * Unit) && Within(Vectors.Scale(Away(tip), speed).Y, 37 * Unit)
  {
    BackIsAsLong(tip);
    var v, n := Vectors.Back(tip), Vectors.Length(tip) as int;
    CutWithin(v.X * Unit, n, Unit + 26); CutWithin(v.Y * Unit, n, Unit + 26);
    reveal Fix.Over(), Fix.Times();
    var a := Away(tip);
    assert Within(a.X, Unit + 26) && Within(a.Y, Unit + 26);
    ProductWithin(a.X, speed, Unit + 26, 36 * Unit); ProductWithin(a.Y, speed, Unit + 26, 36 * Unit);
  }
}
