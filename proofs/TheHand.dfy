include "Ways.dfy"
include "RulesOfTheControls.dfy"

// T44, how much: by just how much the hand moves the aim, the pull and the spin mark, whatever the controls' state. Ways and lengths are
// exact ones, in real numbers; an angle is given by its sine.
module TheHand {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Controls
  import opened RulesOfTheControls
  import Fix
  import Vectors
  import W = Ways

  const HAIR := 0.000001 // radians, about: a hair of 1/6,000 px at the end of the cue
  function Of(x: int, y: int): W.Way { W.Way(x as real, y as real) }
  function OfVec(v: Vec): W.Way { Of(v.X, v.Y) }
  lemma Whole(a: int, b: int) ensures (a * b) as real == a as real * b as real {}
  lemma MonoReal(a: int, b: int) requires a <= b ensures a as real <= b as real {}

  // ---- the cue lies where the hand is ----

  // The cue points from the ball along (x, y): on that side, and at its end less than 1/30,000 px off that line.
  ghost predicate LiesAlong(cue: Vec, x: int, y: int) { cue.X * x + cue.Y * y > 0 && Size(cue.X * y - cue.Y * x) <= Size(x) + Size(y) }

  lemma CutRest(a: int, b: int) requires b > 0 ensures Size(a - Cut(a, b) * b) < b
  {
    CutBounds(a, b); var q := Cut(a, b);
    assert Size(q) * b == Size(q * b) by { if q < 0 { assert (-q) * b == -(q * b); } }
    assert (Size(q) + 1) * b == Size(q) * b + b;
  }
  lemma IntDivided(a: int, b: int, m: int) requires m > 0 && a * m <= b * m ensures a <= b { if a > b { Mono(b + 1, a, m); assert (b + 1) * m == b * m + m; } }
  lemma OnTheLine(x: int64, y: int64)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000) && (Size(x) >= 1024 || Size(y) >= 1024)
    ensures LiesAlong(CueOf(x, y), x, y)
  {
    ProductWithin(x, x, 0x4000_0000, 0x4000_0000); ProductWithin(y, y, 0x4000_0000, 0x4000_0000);
    SquareMono(1024, if Size(x) >= 1024 then Size(x) else Size(y));
    var n := Fix.WholeRoot(x * x + y * y);
    LongEnough(x, y, n); BroughtTo150(x, y, n);
    var cue := CueOf(x, y);
    assert cue == Vec(Cut(x * CueLength, n), Cut(y * CueLength, n));
    hide CueOf, Fix.WholeRoot, IsCue;
    LiesAsCut(x, y, n, cue.X, cue.Y);
  }
  lemma LiesAsCut(x: int, y: int, n: int, X: int, Y: int)
    requires n >= 1024 && IsRoot(n, x * x + y * y) && X == Cut(x * CueLength, n) && Y == Cut(y * CueLength, n)
    ensures X * x + Y * y > 0 && Size(X * y - Y * x) <= Size(x) + Size(y)
  {
    var L := CueLength as int; assert L >= 4 by { reveal CueLength; }
    CutRest(x * L, n); CutRest(y * L, n);
    hide *; reveal IsRoot;
    var a, b := x * L - X * n, y * L - Y * n;
    ShortSide(x, y, n); ShortSide(y, x, n);
    AcrossIt(x, y, n, X, Y, L, a, b);
    AlongTheWay(x, y, n, X, Y, L, a, b);
  }
  lemma ShortSide(x: int, y: int, n: int) requires IsRoot(n, x * x + y * y) ensures Size(x) <= n
  { if Size(x) > n { SquareMono(n + 1, Size(x)); assert Size(x) * Size(x) == x * x; assert y * y >= 0; } }
  lemma AcrossIt(x: int, y: int, n: int, X: int, Y: int, L: int, a: int, b: int)
    requires n > 0 && a == x * L - X * n && b == y * L - Y * n && Size(a) < n && Size(b) < n
    ensures Size(X * y - Y * x) <= Size(x) + Size(y)
  {
    var c := X * y - Y * x;
    assert c * n == (X * n) * y - (Y * n) * x;
    assert (x * L - a) * y - (y * L - b) * x == b * x - a * y;
    ProductWithin(b, x, n, Size(x)); ProductWithin(a, y, n, Size(y));
    assert Size(c * n) <= n * Size(x) + n * Size(y);
    assert Size(c) * n == Size(c * n) by { if c < 0 { assert (-c) * n == -(c * n); } }
    assert (Size(x) + Size(y)) * n == n * Size(x) + n * Size(y);
    IntDivided(Size(c), Size(x) + Size(y), n);
  }
  lemma AlongTheWay(x: int, y: int, n: int, X: int, Y: int, L: int, a: int, b: int)
    requires n > 0 && L >= 4 && a == x * L - X * n && b == y * L - Y * n && Size(a) < n && Size(b) < n && Size(x) <= n && Size(y) <= n && n * n <= x * x + y * y
    ensures X * x + Y * y > 0
  {
    var d := X * x + Y * y; var N := x * x + y * y;
    AsOne(x, y, n, X, Y, L, a, b);
    ProductWithin(a, x, n, n); ProductWithin(b, y, n, n);
    hide *;
    Mono(4, L, N); Mono(1, n, n);
    assert d * n > 0;
    if d <= 0 { Mono(d, 0, n); assert false; }
  }
  lemma AsOne(x: int, y: int, n: int, X: int, Y: int, L: int, a: int, b: int) requires a == x * L - X * n && b == y * L - Y * n ensures (X * x + Y * y) * n == L * (x * x + y * y) - a * x - b * y
  {
    var p, q := X * n, Y * n;
    assert (X * x + Y * y) * n == p * x + q * y;
    assert p == x * L - a && q == y * L - b;
    assert (x * L - a) * x == L * (x * x) - a * x; assert (y * L - b) * y == L * (y * y) - b * y;
    assert L * (x * x + y * y) == L * (x * x) + L * (y * y);
  }
  lemma CueLiesAlong(x: int64, y: int64, otherwise: Vec)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000) && IsCue(otherwise) && (x != 0 || y != 0)
    ensures LiesAlong(CueAlong(x, y, otherwise), x, y)
  {
    if Size(x) < 0x8_0000 && Size(y) < 0x8_0000 {
      var cue := CueAlong(x, y, otherwise);
      OnTheLine(x * 1024, y * 1024);
      assert cue == CueOf(x * 1024, y * 1024) by { hide CueOf; }
      hide CueAlong, CueOf, IsCue;
      Shorter(cue.X, cue.Y, x, y);
    } else { OnTheLine(x, y); assert CueAlong(x, y, otherwise) == CueOf(x, y) by { hide CueOf; } }
  }
  lemma Shorter(X: int, Y: int, x: int, y: int) requires X * (x * 1024) + Y * (y * 1024) > 0 && Size(X * (y * 1024) - Y * (x * 1024)) <= Size(x * 1024) + Size(y * 1024)
    ensures X * x + Y * y > 0 && Size(X * y - Y * x) <= Size(x) + Size(y)
  { assert X * (x * 1024) + Y * (y * 1024) == 1024 * (X * x + Y * y); assert X * (y * 1024) - Y * (x * 1024) == 1024 * (X * y - Y * x); }

  // The mouse aims with the cue: its end is where the pointer is, seen from the ball.
  lemma T44_PointsAtTheHand(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnAim, i.Hand) && s.OnAim.Grip == Grip.Point
    ensures var n := Next(s, l, b, i).0; var way := Vectors.Less(PlaceOf(i), s.Place); if Vectors.IsZero(way) then n.Cue == s.Cue else LiesAlong(n.Cue, way.X, way.Y)
  {
    NothingNews(s, l, b);
    var at := PlaceOf(i); var x, y := at.X - s.Place.X, at.Y - s.Place.Y;
    if x != 0 || y != 0 { CueLiesAlong(x, y, s.Cue); }
    hide CueOf, LiesAlong, Fix.WholeRoot;
  }
  // The mouse's right button on another ball: the cue lies on the far side of the ball to strike, in line with that one.
  lemma T44_PointsAtABall(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && i.With == HandKind.Right && i.On == Spot.Table
    requires s.Stage == ControlStage.Aiming && s.Carried == NoBall && !IsBusy(s, i.Hand) && s.Ball != NoBall && s.OnAim.Grip == Grip.None && 0 <= i.Ball < 16 && i.Ball != s.Ball && Table.IsInPlay(b[i.Ball])
    ensures var n := Next(s, l, b, i).0; var way := Vectors.Less(s.Place, b[i.Ball].Place); !Vectors.IsZero(way) ==> LiesAlong(n.Cue, way.X, way.Y)
  {
    NothingNews(s, l, b);
    var way := Vectors.Less(s.Place, b[i.Ball].Place);
    if !Vectors.IsZero(way) { CueLiesAlong(way.X, way.Y, s.Cue); }
    hide CueOf, LiesAlong, Fix.WholeRoot;
  }
  // Where the game lays it itself (T44_TheGameLaysTheCue): away from the ball that must be hit first, or from the middle of the table.
  lemma T44_FirstCueIs(l: Lineup, b: Balls, ball: int)
    requires Ready(b) && 0 <= ball < Table.Count && Table.IsInPlay(b[ball])
    ensures var from := if 0 <= l.Target < 16 && l.Target != ball && Table.IsInPlay(b[l.Target]) then b[l.Target].Place else Vec(275 * Unit, 148 * Unit); var way := Vectors.Less(b[ball].Place, from);
      if Vectors.IsZero(way) then FirstCue(l, b, ball) == Vec(-150 * Unit, 0) else LiesAlong(FirstCue(l, b, ball), way.X, way.Y)
  {
    var from := if 0 <= l.Target < 16 && l.Target != ball && Table.IsInPlay(b[l.Target]) then b[l.Target].Place else Vec(275 * Unit, 148 * Unit); var way := Vectors.Less(b[ball].Place, from);
    if !Vectors.IsZero(way) { CueLiesAlong(way.X, way.Y, Vec(-CueLength, 0)); }
    hide CueOf, LiesAlong, Fix.WholeRoot;
  }

  // ---- the cue goes round with the finger ----

  // The same, as an angle.
  lemma AlongIsWithin(cue: Vec, x: int, y: int) requires IsCue(cue) && LiesAlong(cue, x, y) ensures W.Within(OfVec(cue), Of(x, y), 0.0000002)
  {
    var c, S, N := cue.X * y - cue.Y * x, Square(cue), x * x + y * y;
    SidesTogether(c, x, y);
    InReals(cue.X, cue.Y, x, y);
    assert S >= 95_000_000_000_000;
    NoneNegative(x, y);
    var A, B := OfVec(cue), Of(x, y);
    assert W.Dot(A, B) > 0.0; assert W.Square(A) == S as real; assert W.Square(B) == N as real; assert W.Cross(A, B) * W.Cross(A, B) == (c * c) as real;
    hide *; reveal W.Within;
    SmallEnough((c * c) as real, S as real, N as real);
  }
  lemma SmallEnough(c: real, s: real, n: real) requires c <= 2.0 * n && n >= 0.0 && s >= 95_000_000_000_000.0 ensures c <= 0.0000002 * 0.0000002 * (s * n)
  { var o := 0.0000002 * 0.0000002; assert o * s >= 2.0; W.Mono(2.0, o * s, n); W.InTurn(o, s, n); }
  lemma SidesTogether(c: int, x: int, y: int) requires Size(c) <= Size(x) + Size(y) ensures c * c <= 2 * (x * x + y * y)
  {
    var p: int, q: int := Size(x), Size(y);
    SquareMono(Size(c), p + q);
    assert Size(c) * Size(c) == c * c; assert p * p == x * x && q * q == y * y;
    var g := p - q; assert g * g >= 0; assert (p - q) * (p - q) == p * p - 2 * (p * q) + q * q; assert (p + q) * (p + q) == p * p + 2 * (p * q) + q * q;
  }
  lemma NoneNegative(x: int, y: int) ensures (x * x + y * y) as real >= 0.0 { assert x * x >= 0 && y * y >= 0; }
  lemma InReals(a: int, b: int, x: int, y: int)
    ensures W.Cross(Of(a, b), Of(x, y)) == (a * y - b * x) as real && W.Dot(Of(a, b), Of(x, y)) == (a * x + b * y) as real && W.Square(Of(a, b)) == (a * a + b * b) as real && W.Square(Of(x, y)) == (x * x + y * y) as real
    ensures W.Cross(Of(a, b), Of(x, y)) * W.Cross(Of(a, b), Of(x, y)) == ((a * y - b * x) * (a * y - b * x)) as real
  { Whole(a, y); Whole(b, x); Whole(a, x); Whole(b, y); Whole(a, a); Whole(b, b); Whole(x, x); Whole(y, y); Whole(a * y - b * x, a * y - b * x); }

  // The cue turned as (p, q), a long way: the code's rounding is hardly felt.
  lemma TurnedIs(cue: Vec, turn: Vec, exact: W.Way, off: real)
    requires IsCue(cue) && Within(turn.X, 0x4800_0000) && Within(turn.Y, 0x4800_0000) && W.Within(OfVec(turn), exact, off) && 0.0 <= off <= 0.0000006 && W.Square(OfVec(turn)) >= 60_000_000_000_000_000.0
    ensures W.Within(OfVec(Turned(cue, turn)), W.Turn(OfVec(cue), exact), off + 0.0000003)
  {
    CueWithin(cue);
    ProductWithin(cue.X, turn.X, 151 * Unit, 0x4800_0000); ProductWithin(cue.Y, turn.Y, 151 * Unit, 0x4800_0000); ProductWithin(cue.X, turn.Y, 151 * Unit, 0x4800_0000); ProductWithin(cue.Y, turn.X, 151 * Unit, 0x4800_0000);
    var u, v := cue.X * turn.X - cue.Y * turn.Y, cue.X * turn.Y + cue.Y * turn.X;
    var x, y := u / 0x400_0000, v / 0x400_0000;
    assert Turned(cue, turn) == CueAlong(x, y, cue) by { hide CueAlong; }
    var turned := CueAlong(x, y, cue); assert IsCue(turned);
    var long := W.Turn(OfVec(cue), OfVec(turn));
    assert long == Of(u, v) by { Whole(cue.X, turn.X); Whole(cue.Y, turn.Y); Whole(cue.X, turn.Y); Whole(cue.Y, turn.X); }
    W.SquareTurned(OfVec(cue), OfVec(turn));
    assert W.Square(OfVec(cue)) >= 95_000_000_000_000.0 by { InReals(cue.X, cue.Y, 0, 0); }
    Shifted(cue, turn, u, v, x, y, long);
    assert x != 0 || y != 0;
    CueLiesAlong(x, y, cue); AlongIsWithin(turned, x, y);
    hide *;
    W.Swapped(OfVec(cue), OfVec(turn)); W.Swapped(OfVec(cue), exact);
    CueIsLong(cue);
    W.Turned(OfVec(turn), exact, OfVec(cue), off);
    W.Then(Of(x, y), long, W.Turn(OfVec(cue), exact), 0.0000001, off);
    W.Then(OfVec(turned), Of(x, y), W.Turn(OfVec(cue), exact), 0.0000002, 0.0000001 + off);
  }
  lemma CueIsLong(cue: Vec) requires IsCue(cue) ensures W.Square(OfVec(cue)) > 0.0 { InReals(cue.X, cue.Y, 0, 0); }
  lemma Shifted(cue: Vec, turn: Vec, u: int, v: int, x: int, y: int, long: W.Way)
    requires x == u / 0x400_0000 && y == v / 0x400_0000 && long == Of(u, v) && W.Square(long) == W.Square(OfVec(cue)) * W.Square(OfVec(turn)) && W.Square(OfVec(cue)) >= 95_000_000_000_000.0 && W.Square(OfVec(turn)) >= 60_000_000_000_000_000.0
    ensures W.Within(Of(x, y), long, 0.0000001) && (x != 0 || y != 0)
  {
    var k := 1.0 / 67108864.0; var w := W.Longer(long, k);
    W.Both(95_000_000_000_000.0, W.Square(OfVec(cue)), 60_000_000_000_000_000.0, W.Square(OfVec(turn)));
    W.LongerIs(long, long, k);
    assert W.Square(w) == W.Square(long) * (k * k);
    W.Mono(5_700_000_000_000_000_000_000_000_000_000.0, W.Square(long), k * k);
    assert W.Square(w) >= 800_000_000_000_000.0;
    assert -1.0 <= x as real - w.x <= 1.0 && -1.0 <= y as real - w.y <= 1.0;
    W.Rounded(Of(x, y), w, 1.0, 0.0000001);
    W.AnyLength(Of(x, y), w, 67108864.0, 0.0000001);
    assert W.Longer(w, 67108864.0) == long;
    if x == 0 && y == 0 { assert W.Square(Of(x, y)) == 0.0; assert false; }
  }

  // The cue, turned by the angle that goes from one way to the other.
  function RoundFrom(cue: Vec, from: Vec, to: Vec): W.Way { W.Turn(OfVec(cue), W.Turn(W.Back(OfVec(Start(from))), OfVec(to))) }
  lemma SweptIs(cue: Vec, from: Vec, to: Vec)
    requires IsCue(cue) && NearBall(from) && NearBall(to) && !Vectors.IsZero(to)
    ensures W.Within(OfVec(Swept(cue, from, to)), RoundFrom(cue, from, to), HAIR)
  {
    var a, b := FromBall(from), FromBall(to);
    FromTheBall(from); FromTheBall(to); SweptUnfolds(cue, from, to); TurnOfIsLong(a, b);
    hide *;
    StartIsSome(from);
    SweptAdds(cue, a, b, Start(from), to, TurnOf(a, b));
    reveal RoundFrom;
  }
  function Start(from: Vec): Vec { if Vectors.IsZero(from) then Vec(1, 0) else from }
  lemma StartIsSome(from: Vec) ensures !Vectors.IsZero(Start(from)) {}
  lemma SweptAdds(cue: Vec, a: Vec, b: Vec, start: Vec, to: Vec, turn: Vec)
    requires IsCue(cue) && IsCue(a) && IsCue(b) && !Vectors.IsZero(start) && !Vectors.IsZero(to) && Within(turn.X, 0x4800_0000) && Within(turn.Y, 0x4800_0000)
    requires W.Within(OfVec(a), OfVec(start), 0.0000002) && W.Within(OfVec(b), OfVec(to), 0.0000002) && W.Within(OfVec(turn), W.Turn(W.Back(OfVec(a)), OfVec(b)), 0.0000001) && W.Square(OfVec(turn)) >= 60_000_000_000_000_000.0
    ensures W.Within(OfVec(Turned(cue, turn)), W.Turn(OfVec(cue), W.Turn(W.Back(OfVec(start)), OfVec(to))), HAIR)
  {
    hide *;
    var exact := W.Turn(W.Back(OfVec(start)), OfVec(to));
    AddsUp(a, b, start, to, turn, W.Turn(W.Back(OfVec(a)), OfVec(b)), exact);
    TurnedIs(cue, turn, exact, 0.0000005);
    reveal HAIR;
    Wider(OfVec(Turned(cue, turn)), W.Turn(OfVec(cue), exact), 0.0000008, HAIR);
  }
  function FromBall(way: Vec): Vec requires NearBall(way) ensures IsCue(FromBall(way)) { assert IsCue(Vec(CueLength, 0)); CueAlong(way.X, way.Y, Vec(CueLength, 0)) }
  function TurnOf(a: Vec, b: Vec): Vec requires IsCue(a) && IsCue(b) ensures Within(TurnOf(a, b).X, 0x4800_0000) && Within(TurnOf(a, b).Y, 0x4800_0000) { BothCues(a, b); Vec(Dot(a, b) / 0x4_0000, Cross(a, b) / 0x4_0000) }
  lemma SweptUnfolds(cue: Vec, from: Vec, to: Vec) requires IsCue(cue) && NearBall(from) && NearBall(to) ensures Swept(cue, from, to) == Turned(cue, TurnOf(FromBall(from), FromBall(to)))
  { hide CueAlong, Turned; }
  lemma TurnOfIsLong(a: Vec, b: Vec) requires IsCue(a) && IsCue(b) ensures var whole := W.Turn(W.Back(OfVec(a)), OfVec(b)); W.Within(OfVec(TurnOf(a, b)), whole, 0.0000001) && W.Square(OfVec(TurnOf(a, b))) >= 60_000_000_000_000_000.0
  {
    BothCues(a, b); var d, c := Dot(a, b), Cross(a, b);
    Whole(a.X, b.X); Whole(a.Y, b.Y); Whole(a.X, b.Y); Whole(a.Y, b.X);
    TurnIsLong(a, b, d, c, TurnOf(a, b), Of(d, c));
  }
  lemma FromTheBall(way: Vec) requires NearBall(way) ensures W.Within(OfVec(FromBall(way)), OfVec(Start(way)), 0.0000002)
  {
    var right := Vec(CueLength, 0); assert IsCue(right);
    if Vectors.IsZero(way) { assert FromBall(way) == right; assert LiesAlong(right, 1, 0); AlongIsWithin(right, 1, 0); return; }
    CueLiesAlong(way.X, way.Y, right); hide CueAlong, LiesAlong; AlongIsWithin(FromBall(way), way.X, way.Y) by { reveal CueAlong; }
  }
  lemma AddsUp(a: Vec, b: Vec, start: Vec, to: Vec, turn: Vec, whole: W.Way, exact: W.Way)
    requires IsCue(a) && IsCue(b) && !Vectors.IsZero(start) && !Vectors.IsZero(to) && whole == W.Turn(W.Back(OfVec(a)), OfVec(b)) && exact == W.Turn(W.Back(OfVec(start)), OfVec(to))
    requires W.Within(OfVec(a), OfVec(start), 0.0000002) && W.Within(OfVec(b), OfVec(to), 0.0000002) && W.Within(OfVec(turn), whole, 0.0000001)
    ensures W.Within(OfVec(turn), exact, 0.0000005)
  {
    hide *;
    W.BothBack(OfVec(a), OfVec(start), 0.0000002);
    CueIsLong(b); CueIsLong(a); IsLong(start);
    W.Turned(W.Back(OfVec(a)), W.Back(OfVec(start)), OfVec(b), 0.0000002);
    var half := W.Turn(W.Back(OfVec(start)), OfVec(b));
    W.Swapped(W.Back(OfVec(start)), OfVec(b)); W.Swapped(W.Back(OfVec(start)), OfVec(to));
    W.Turned(OfVec(b), OfVec(to), W.Back(OfVec(start)), 0.0000002);
    W.Then(whole, half, exact, 0.0000002, 0.0000002);
    W.Then(OfVec(turn), whole, exact, 0.0000001, 0.0000004);
  }
  lemma Wider(v: W.Way, w: W.Way, a: real, b: real) requires W.Within(v, w, a) && 0.0 <= a <= b ensures W.Within(v, w, b)
  { hide *; reveal W.Within; W.Both(a, b, a, b); W.NotLess(v); W.NotLess(w); W.Both(0.0, W.Square(v), 0.0, W.Square(w)); W.Mono(a * a, b * b, W.Square(v) * W.Square(w)); }
  lemma IsLong(v: Vec) requires !Vectors.IsZero(v) ensures W.Square(W.Back(OfVec(v))) > 0.0 { var x, y := v.X as int, v.Y as int; assert x * x + y * y > 0 by { if x != 0 { assert x * x > 0; } else { assert y * y > 0; } } Whole(x, x); Whole(y, y); }
  lemma TurnIsLong(a: Vec, b: Vec, d: int, c: int, turn: Vec, whole: W.Way)
    requires IsCue(a) && IsCue(b) && whole == Of(d, c) && whole == W.Turn(W.Back(OfVec(a)), OfVec(b)) && Within(d, 2 * (151 * Unit) * (151 * Unit)) && Within(c, 2 * (151 * Unit) * (151 * Unit)) && turn == Vec(d / 0x4_0000, c / 0x4_0000)
    ensures W.Within(OfVec(turn), whole, 0.0000001) && W.Square(OfVec(turn)) >= 60_000_000_000_000_000.0
    ensures Within(turn.X, 0x4800_0000) && Within(turn.Y, 0x4800_0000)
  {
    W.SquareTurned(W.Back(OfVec(a)), OfVec(b));
    AtLeast(a); AtLeast(b);
    assert W.Square(W.Back(OfVec(a))) == W.Square(OfVec(a));
    var x, y := turn.X as real, turn.Y as real;
    assert Of(d, c) == W.Way(d as real, c as real);
    Hides(a, b, d, c, turn, whole);
  }
  lemma AtLeast(a: Vec) requires IsCue(a) ensures W.Square(OfVec(a)) >= 95_000_000_000_000.0 { InReals(a.X, a.Y, 0, 0); }
  lemma Hides(a: Vec, b: Vec, d: int, c: int, turn: Vec, whole: W.Way)
    requires whole == W.Way(d as real, c as real) && turn.X == d / 0x4_0000 && turn.Y == c / 0x4_0000 && W.Square(OfVec(a)) >= 95_000_000_000_000.0 && W.Square(OfVec(b)) >= 95_000_000_000_000.0 && W.Square(whole) == W.Square(OfVec(a)) * W.Square(OfVec(b))
    ensures W.Within(OfVec(turn), whole, 0.0000001) && W.Square(OfVec(turn)) >= 60_000_000_000_000_000.0
  {
    W.Both(95_000_000_000_000.0, W.Square(OfVec(a)), 95_000_000_000_000.0, W.Square(OfVec(b)));
    var k := 1.0 / 262144.0; var w := W.Longer(whole, k);
    W.LongerIs(whole, whole, k);
    W.Mono(9_025_000_000_000_000_000_000_000_000.0, W.Square(whole), k * k);
    assert W.Square(w) >= 130_000_000_000_000_000.0;
    var g := OfVec(turn); assert g.x == turn.X as real && g.y == turn.Y as real; assert w.x == k * (d as real) && w.y == k * (c as real);
    Under4(d, turn.X); Under4(c, turn.Y);
    hide *; 
    W.Rounded(g, w, 1.0, 0.0000001);
    reveal W.Longer;
    W.AnyLength(OfVec(turn), w, 262144.0, 0.0000001);
    assert W.Longer(w, 262144.0) == whole;
  }

  // A finger beside the ball takes the cue round with it: by just the angle it went round the ball itself since the last move. Nearer
  // than 14 px to the ball the cue waits.
  lemma T44_TurnsWithTheFinger(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnAim, i.Hand) && s.OnAim.Grip != Grip.Point
    ensures var n := Next(s, l, b, i).0; var way := Vectors.Less(PlaceOf(i), s.Place);
      if Vectors.Length(way) < 14 * Unit then n.Cue == s.Cue && n.OnAim.Last == s.OnAim.Last else n.OnAim.Last == way && W.Within(OfVec(n.Cue), RoundFrom(s.Cue, s.OnAim.Last, way), HAIR)
  {
    NothingNews(s, l, b);
    var way := Vectors.Less(PlaceOf(i), s.Place);
    if Vectors.Length(way) >= 14 * Unit { SweptIs(s.Cue, s.OnAim.Last, way); }
    hide Swept, RoundFrom, W.Within, Vectors.Length;
  }
  lemma Under4(d: int, q: int) requires q == d / 0x4_0000 ensures -1.0 <= q as real - 1.0 / 262144.0 * (d as real) <= 1.0
  { assert 262144 * q <= d < 262144 * q + 262144; assert 262144.0 * (q as real) <= d as real <= 262144.0 * (q as real) + 262144.0; }
  // A finger that went down on the cue and goes across it (TheGrip.T44_Decides) turns it the same way, from where it went down.
  lemma T44_TurnsFromTheCue(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnTouch, i.Hand) && s.OnTouch.Grip == Grip.OnCue && s.OnAim.Grip == Grip.None
    requires var way := Vectors.Less(PlaceOf(i), s.OnTouch.From); Vectors.Length(way) >= 6 * Unit && !GoesAlong(way, s.Cue)
    ensures var n := Next(s, l, b, i).0; var from, way := Vectors.Less(s.OnTouch.From, s.Place), Vectors.Less(PlaceOf(i), s.Place);
      if Vectors.Length(way) < 14 * Unit then n.Cue == s.Cue && n.OnAim.Last == from else n.OnAim.Last == way && W.Within(OfVec(n.Cue), RoundFrom(s.Cue, from, way), HAIR)
  {
    NothingNews(s, l, b);
    var from, way := Vectors.Less(s.OnTouch.From, s.Place), Vectors.Less(PlaceOf(i), s.Place);
    if Vectors.Length(way) >= 14 * Unit { SweptIs(s.Cue, from, way); }
    hide Swept, RoundFrom, W.Within, Vectors.Length;
  }

  // ---- the arrow keys turn it ----

  // The first terms of the two series, less than 1/20,000,000 from the sine and the cosine of any angle under 0.71.
  function SineOf(a: real): real { a * (1.0 - a * a / 6.0 * (1.0 - a * a / 20.0 * (1.0 - a * a / 42.0))) }
  function CosineOf(a: real): real { 1.0 - a * a / 2.0 * (1.0 - a * a / 12.0 * (1.0 - a * a / 30.0 * (1.0 - a * a / 56.0))) }
  const ONE := 1073741824.0 // 2^30
  function Real(v: int): real { v as real / ONE }
  // A step by the angle a, clockwise or against it. The game's own steps come out a sixteenth shorter: it adds the turned cue to the
  // tip, 10 px from the ball, where that was before.
  function KeyStep(way: int, a: real): W.Way { W.Way(CosineOf(a) + 1.0 / 15.0, way as real * SineOf(a)) }

  // One step of a series: 1 - x p r, for 1 / p of the square and the rest r so far; `off` is how far off they are, in 2^-30.
  lemma NotNegative(v: int) requires 0 <= v ensures 0.0 <= Real(v) {}
  lemma NoneIsNone() ensures Real(0x4000_0000) == 1.0 {}
  lemma RestIs(square: int64, part: int32, rest: int64, x: real, r: real, off: real)
    requires 0 <= square <= 0x2000_0000 && 2 <= part <= 56 && 0 <= rest <= 0x4000_0000 && 0.0 <= off <= 3.0
    requires x - 1.0 / ONE <= Real(square) <= x && 0.0 <= x <= 0.5 && r - off / ONE <= Real(rest) <= r + off / ONE && 0.0 <= r <= 1.0
    ensures var exact := 1.0 - x / (part as real) * r; exact - 3.0 / ONE <= Real(Rest(square, part, rest)) <= exact + 3.0 / ONE && 0.0 <= exact <= 1.0
  {
    hide *; reveal Unit;
    var m := RestCut(square, part, rest); var q := m / part;
    CutReal(m, part, q); NotNegative(square); NotNegative(rest);
    InReal(Real(square), Real(rest), x, r, off, part as real, Real(m), Real(q));
    assert Real(0x4000_0000 - q) == 1.0 - Real(q) by { reveal Real, ONE; }
  }
  lemma InReal(S: real, R: real, x: real, r: real, off: real, p: real, M: real, Q: real)
    requires 0.0 <= S && 0.0 <= R && 0.0 <= off <= 3.0 && x - 1.0 / ONE <= S <= x && 0.0 <= x <= 0.5 && r - off / ONE <= R <= r + off / ONE && 0.0 <= r <= 1.0 && p >= 2.0
    requires S * R - 1.0 / ONE <= M <= S * R && M / p - 1.0 / ONE <= Q <= M / p
    ensures var exact := 1.0 - x / p * r; exact - 3.0 / ONE <= 1.0 - Q <= exact + 3.0 / ONE && 0.0 <= exact <= 1.0
  {
    Product(S, R, x, r, off); W.Both(0.0, x, 0.0, r); W.Both(x, 0.5, r, 1.0); Order(x, r, p);
    var y := x * r;
    LastPart(y, M, Q, p, off); AtMostHalf(y, p);
  }
  lemma LastPart(y: real, M: real, Q: real, p: real, off: real) requires p >= 2.0 && 0.0 <= off <= 3.0 && y - (off * 0.5 + 2.0) / ONE <= M <= y + (off * 0.5) / ONE && M / p - 1.0 / ONE <= Q <= M / p
    ensures y / p - 3.0 / ONE <= Q <= y / p + 3.0 / ONE
  { ByPart(M, y, p, 3.5 / ONE); }
  lemma RestCut(square: int64, part: int32, rest: int64) returns (m: int)
    requires 0 <= square <= 0x2000_0000 && 2 <= part <= 56 && 0 <= rest <= 0x4000_0000
    ensures 0 <= m && Rest(square, part, rest) == 0x4000_0000 - m / part && Real(square) * Real(rest) - 1.0 / ONE <= Real(m) <= Real(square) * Real(rest)
  {
    SeriesStep(square, part, rest); ProductWithin(square, rest, 0x2000_0000, 0x4000_0000); SignOfProduct(square, rest);
    m := square * rest / 0x4000_0000;
    assert Rest(square, part, rest) == 0x4000_0000 - m / part;
    CutDown(square, rest, m);
  }
  // A product of two numbers of 2^-30, cut down to one.
  lemma CutDown(a: int, b: int, m: int) requires m == a * b / 0x4000_0000 ensures Real(a) * Real(b) - 1.0 / ONE <= Real(m) <= Real(a) * Real(b)
  {
    var c := a * b; assert m * 0x4000_0000 <= c < m * 0x4000_0000 + 0x4000_0000;
    Whole(a, b); W.Pairs(Real(a), ONE, Real(b), ONE);
    assert a as real == Real(a) * ONE && b as real == Real(b) * ONE;
    var P := Real(a) * Real(b); assert c as real == P * (ONE * ONE);
    assert (m * 0x4000_0000) as real == m as real * ONE;
    assert m as real * ONE <= P * (ONE * ONE) <= m as real * ONE + ONE;
  }
  lemma Order(x: real, r: real, p: real) requires p > 0.0 ensures x / p * r == x * r / p { var i := 1.0 / p; assert x / p == x * i && (x * r) / p == (x * r) * i; assert (x * i) * r == (x * r) * i; }
  lemma AtMostHalf(a: real, p: real) requires 0.0 <= a <= 0.5 && p >= 2.0 ensures 0.0 <= a / p <= 1.0 { W.Mono(1.0, p, a); if a / p > 1.0 { W.Strict(1.0, a / p, p); } if a / p < 0.0 { W.Strict(a / p, 0.0, p); } }
  lemma Product(S: real, R: real, x: real, r: real, off: real)
    requires x - 1.0 / ONE <= S <= x && 0.0 <= S && 0.0 <= x <= 0.5 && r - off / ONE <= R <= r + off / ONE && 0.0 <= r <= 1.0 && 0.0 <= off <= 3.0 && 0.0 <= R
    ensures x * r - (off * 0.5 + 1.0) / ONE <= S * R <= x * r + (off * 0.5) / ONE
  {
    var e := off / ONE;
    assert S * R <= x * (r + e) by { W.Both(S, x, R, r + e); }
    assert x * (r + e) == x * r + x * e; W.Mono(x, 0.5, e);
    assert S * R == x * r - (x - S) * r - S * (r - R) by { assert (x - S) * r == x * r - S * r; assert S * (r - R) == S * r - S * R; }
    W.Both(x - S, 1.0 / ONE, r, 1.0); W.Mono(S, 0.5, e); W.Mono(r - R, e, S);
    assert S * e <= 0.5 * e;
  }
  lemma CutReal(m: int, part: int, q: int) requires 0 <= m && part >= 2 && q == m / part ensures Real(m) / (part as real) - 1.0 / ONE <= Real(q) <= Real(m) / (part as real)
  {
    assert q * part <= m < q * part + part; Whole(q, part); MonoReal(q * part, m); MonoReal(m, q * part + part);
    var p, Q, M := part as real, q as real, m as real;
    assert (q * part + part) as real == Q * p + p;
    hide *; reveal Real;
    Between(Q, M, p); EitherWay(M, p);
  }
  lemma Between(Q: real, M: real, p: real) requires p > 0.0 && Q * p <= M <= Q * p + p ensures Q <= M / p <= Q + 1.0
  {
    var y := M / p; assert y * p == M;
    if Q > y { W.Strict(y, Q, p); }
    if y > Q + 1.0 { W.Strict(Q + 1.0, y, p); assert (Q + 1.0) * p == Q * p + p; }
  }
  lemma EitherWay(M: real, p: real) requires p > 0.0 ensures M / ONE / p == M / p / ONE { var i, k := 1.0 / p, 1.0 / ONE; assert M / ONE == M * k && M / p == M * i; assert (M * k) / p == (M * k) * i; assert (M * i) / ONE == (M * i) * k; assert (M * k) * i == (M * i) * k; }
  lemma ByPart(M: real, y: real, p: real, e: real) requires p >= 2.0 && y - e <= M <= y + e && e >= 0.0 ensures y / p - e / 2.0 <= M / p <= y / p + e / 2.0
  {
    var i := 1.0 / p; assert 0.0 < i <= 0.5 by { if i > 0.5 { W.Strict(0.5, i, p); } if i <= 0.0 { W.Mono(i, 0.0, p); } }
    assert M / p == M * i && y / p == y * i; W.Mono(y - e, M, i); W.Mono(M, y + e, i);
    assert (y - e) * i == y * i - e * i && (y + e) * i == y * i + e * i; W.Mono(i, 0.5, e);
  }
  // The code's sine and cosine are the series', to less than 4 and 3 parts in 2^30.
  lemma SineIs(angle: int64) requires 0 <= angle <= MostAngle ensures SineOf(Real(angle)) - 4.0 / ONE <= Real(Controls.Sine(angle)) <= SineOf(Real(angle)) + 4.0 / ONE
  {
    hide *; reveal Unit;
    var square, x := SquareFacts(angle); NoneIsNone();
    var r1 := Rest(square, 42, 0x4000_0000); First(square, 42, x);
    var e1 := 1.0 - x / 42.0;
    var r2 := Rest(square, 20, r1); RestIs(square, 20, r1, x, e1, 3.0);
    var e2 := 1.0 - x / 20.0 * e1;
    var r3 := Rest(square, 6, r2); RestIs(square, 6, r2, x, e2, 3.0);
    var e3 := 1.0 - x / 6.0 * e2;
    SineUnfolds(angle);
    TimesAngle(angle, r3, Real(angle), e3);
    assert SineOf(Real(angle)) == Real(angle) * e3 by { reveal SineOf; }
  }
  lemma TimesAngle(angle: int64, r: int64, a: real, e: real) requires 0 <= angle <= MostAngle && 0 <= r <= 0x4000_0000 && a == Real(angle) && 0.0 <= a <= 1.0 && e - 3.0 / ONE <= Real(r) <= e + 3.0 / ONE
    ensures a * e - 4.0 / ONE <= Real(angle * r / 0x4000_0000) <= a * e + 4.0 / ONE
  { CutDown(angle, r, angle * r / 0x4000_0000); Near2(a, Real(r), e); hide Real; }
  lemma First(square: int64, part: int32, x: real) requires 0 <= square <= 0x2000_0000 && 2 <= part <= 56 && x - 1.0 / ONE <= Real(square) <= x && 0.0 <= x <= 0.5
    ensures 1.0 - x / part as real - 3.0 / ONE <= Real(Rest(square, part, 0x4000_0000)) <= 1.0 - x / part as real + 3.0 / ONE && 0.0 <= 1.0 - x / part as real <= 1.0
  { NoneIsNone(); hide Real, Rest; RestIs(square, part, 0x4000_0000, x, 1.0, 0.0); }
  lemma SquareFacts(angle: int64) returns (square: int64, x: real) requires 0 <= angle <= MostAngle
    ensures square == SquareOf(angle) && x == Real(angle) * Real(angle) && 0 <= square <= 0x2000_0000 && x - 1.0 / ONE <= Real(square) <= x && 0.0 <= x <= 0.5 && 0.0 <= Real(angle) <= 0.70000001
  { square := SquareOf(angle); x := Real(angle) * Real(angle); }
  lemma SineUnfolds(angle: int64) requires 0 <= angle <= MostAngle ensures var square := SquareOf(angle); Controls.Sine(angle) == angle * Rest(square, 6, Rest(square, 20, Rest(square, 42, 0x4000_0000))) / 0x4000_0000 { hide Rest, Real; }
  lemma CosineUnfolds(angle: int64) requires 0 <= angle <= MostAngle ensures var square := SquareOf(angle); Controls.Cosine(angle) == Rest(square, 2, Rest(square, 12, Rest(square, 30, Rest(square, 56, 0x4000_0000)))) { hide Rest, Real; }
  lemma Near2(a: real, r: real, e: real) requires 0.0 <= a <= 1.0 && e - 3.0 / ONE <= r <= e + 3.0 / ONE ensures a * e - 3.0 / ONE <= a * r <= a * e + 3.0 / ONE
  { W.Mono(e - 3.0 / ONE, r, a); W.Mono(r, e + 3.0 / ONE, a); W.Mono(a, 1.0, 3.0 / ONE); assert (e - 3.0 / ONE) * a == e * a - a * (3.0 / ONE); assert (e + 3.0 / ONE) * a == e * a + a * (3.0 / ONE); }
  lemma SquareIsSmall(a: real) requires 0.0 <= a <= 0.70000001 ensures 0.0 <= a * a <= 0.5 { W.Both(a, 0.70000001, a, 0.70000001); }
  function SquareOf(angle: int64): int64 requires 0 <= angle <= MostAngle ensures 0 <= SquareOf(angle) <= 0x2000_0000 ensures Real(angle) * Real(angle) - 1.0 / ONE <= Real(SquareOf(angle)) <= Real(angle) * Real(angle) && 0.0 <= Real(angle) <= 0.70000001 && 0.0 <= Real(angle) * Real(angle) <= 0.5
  { ProductWithin(angle, angle, MostAngle, MostAngle); SignOfProduct(angle, angle); CutDown(angle, angle, angle * angle / 0x4000_0000); W.Both(Real(angle), 0.70000001, Real(angle), 0.70000001); angle * angle / 0x4000_0000 }
  lemma CosineIs(angle: int64) requires 0 <= angle <= MostAngle ensures CosineOf(Real(angle)) - 3.0 / ONE <= Real(Controls.Cosine(angle)) <= CosineOf(Real(angle)) + 3.0 / ONE
  {
    hide *; reveal Unit;
    var square, x := SquareFacts(angle);
    var r1 := Rest(square, 56, 0x4000_0000); First(square, 56, x);
    var e1 := 1.0 - x / 56.0;
    var r2 := Rest(square, 30, r1); RestIs(square, 30, r1, x, e1, 3.0);
    var e2 := 1.0 - x / 30.0 * e1;
    var r3 := Rest(square, 12, r2); RestIs(square, 12, r2, x, e2, 3.0);
    var e3 := 1.0 - x / 12.0 * e2;
    RestIs(square, 2, r3, x, e3, 3.0);
    CosineUnfolds(angle);
    assert CosineOf(Real(angle)) == 1.0 - x / 2.0 * e3 by { reveal CosineOf; }
  }

  // How fast a key turns it: by `Tap` units a step at first, and once it has been down for `Delay` milliseconds, evenly up to `Most` in
  // the next `Ramp`. A unit is 1/4,000 of a radian; 20 times that with the fast key held.
  function Kept(low: int, v: int, high: int): int { if v < low then low else if v > high then high else v }
  function Units(speed: TurnSpeed, held: int): real
  {
    var tap := Kept(1, speed.Tap, 40); var most := if speed.Most < tap then tap else Kept(1, speed.Most, 140); var delay, ramp := Kept(0, speed.Delay, 3000), Kept(100, speed.Ramp, 5000);
    if held <= delay then tap as real else if held - delay >= ramp then most as real else tap as real + (most - tap) as real * ((held - delay) as real / ramp as real)
  }
  function TurnOfKey(speed: TurnSpeed, held: int, fast: bool): real { Units(speed, held) * (if fast then 20.0 else 1.0) / 4000.0 }
  lemma AngleIs(speed: TurnSpeed, held: int64, fast: bool) requires 0 <= held ensures TurnOfKey(speed, held, fast) - 0.000001 <= Real(Angle(speed, held, fast)) <= TurnOfKey(speed, held, fast)
  {
    var tap := Fix.Most(1, Fix.Least(speed.Tap, 40)); var most := Fix.Most(tap, Fix.Least(speed.Most, 140));
    var delay, ramp := Fix.Most(0, Fix.Least(speed.Delay, 3000)), Fix.Most(100, Fix.Least(speed.Ramp, 5000));
    assert tap == Kept(1, speed.Tap, 40) && most == (if speed.Most < tap then tap else Kept(1, speed.Most, 140)) && delay == Kept(0, speed.Delay, 3000) && ramp == Kept(100, speed.Ramp, 5000);
    var part := Faster(held, delay, ramp);
    var exact := if held <= delay then 0.0 else if held - delay >= ramp then 1.0 else (held - delay) as real / ramp as real;
    assert exact - 1.0 / 1048576.0 <= part as real / 1048576.0 <= exact && 0.0 <= exact <= 1.0 by { if delay < held < delay + ramp { PartIs(held - delay, ramp); } }
    var units := Controls.Units(tap, most, part);
    assert Angle(speed, held, fast) == units * (if fast then 20 else 1) * 268435456 / 1000 / 0x10_0000 by { hide Faster, Controls.Units; }
    UnitsAre(tap, most, part, exact);
    assert Units(speed, held) == tap as real + (most - tap) as real * exact;
    hide *;
    AngleCut(units, if fast then 20 else 1, units as real / 1048576.0, Units(speed, held));
    reveal TurnOfKey;
  }
  lemma ShareOf(P: real, e: real, n: real) requires e - 1.0 / 1048576.0 <= P <= e && 0.0 <= n <= 139.0 ensures n * e - 140.0 / 1048576.0 <= n * P <= n * e
  { W.Mono(P, e, n); W.Mono(e - 1.0 / 1048576.0, P, n); assert (e - 1.0 / 1048576.0) * n == e * n - n / 1048576.0; }
  lemma UnitsAre(tap: int32, most: int32, part: int64, exact: real)
    requires 1 <= tap <= most <= 140 && 0 <= part <= 0x10_0000 && exact - 1.0 / 1048576.0 <= part as real / 1048576.0 <= exact
    ensures var U := Controls.Units(tap, most, part) as real / 1048576.0; var e := tap as real + (most - tap) as real * exact; e - 140.0 / 1048576.0 <= U <= e && 0 <= Controls.Units(tap, most, part) <= 140 * 0x10_0000
  {
    ProductWithin(most - tap, part, most - tap, 0x10_0000); SignOfProduct(most - tap, part);
    var units := Controls.Units(tap, most, part); assert units == tap * 0x10_0000 + (most - tap) * part;
    var n, P := (most - tap) as real, part as real / 1048576.0;
    Whole(most - tap, part); assert units as real == tap as real * 1048576.0 + n * part as real;
    assert units as real / 1048576.0 == tap as real + n * P;
    ShareOf(P, exact, n);
  }
  lemma PartIs(gone: int, ramp: int) requires 0 < gone < ramp ensures gone as real / ramp as real - 1.0 / 1048576.0 <= (gone * 1048576 / ramp) as real / 1048576.0 <= gone as real / ramp as real && 0.0 <= gone as real / ramp as real <= 1.0
  {
    var q := gone * 1048576 / ramp; var g, r, Q := gone as real, ramp as real, q as real;
    assert q * ramp <= gone * 1048576 < q * ramp + ramp; Whole(q, ramp); MonoReal(q * ramp, gone * 1048576); MonoReal(gone * 1048576, q * ramp + ramp);
    assert (gone * 1048576) as real == g * 1048576.0; assert (q * ramp + ramp) as real == Q * r + r;
    hide *;
    ShareIs(Q, g, r);
  }
  lemma ShareIs(Q: real, g: real, r: real) requires 0.0 < g < r && Q * r <= g * 1048576.0 <= Q * r + r ensures g / r - 1.0 / 1048576.0 <= Q / 1048576.0 <= g / r && 0.0 <= g / r <= 1.0
  {
    Between(Q, g * 1048576.0, r);
    var x := g / r; assert x * r == g;
    assert g * 1048576.0 / r == x * 1048576.0 by { var i := 1.0 / r; assert x == g * i; assert g * 1048576.0 / r == (g * 1048576.0) * i; assert (g * 1048576.0) * i == (g * i) * 1048576.0; }
    if x > 1.0 { W.Strict(1.0, x, r); } if x < 0.0 { W.Strict(x, 0.0, r); }
  }
  lemma AngleCut(units: int, k: int, U: real, exact: real) requires (k == 20 || k == 1) && 0 <= units <= 140 * 0x10_0000 && U == units as real / 1048576.0 && exact - 140.0 / 1048576.0 <= U <= exact
    ensures exact * k as real / 4000.0 - 0.000001 <= Real(units * k * 268435456 / 1000 / 0x10_0000) <= exact * k as real / 4000.0
  {
    var c, K := units * k * 268435456, k as real;
    assert c as real == U * K * 281474976710656.0 by { Whole(units, k); assert units as real == U * 1048576.0; assert (units * k) as real == U * 1048576.0 * K; }
    hide *;
    CutTwice(c, U * K); Within2(U, exact, K, Real(c / 1000 / 0x10_0000));
  }
  lemma Within2(U: real, exact: real, k: real, a: real) requires (k == 20.0 || k == 1.0) && exact - 140.0 / 1048576.0 <= U <= exact && U * k / 4000.0 - 0.0000001 <= a <= U * k / 4000.0 ensures exact * k / 4000.0 - 0.000001 <= a <= exact * k / 4000.0
  { if k == 20.0 { assert U * k == 20.0 * U && exact * k == 20.0 * exact; } else { assert U * k == U && exact * k == exact; } }
  lemma CutTwice(c: int, V: real) requires c as real == V * 281474976710656.0 ensures V / 4000.0 - 0.0000001 <= Real(c / 1000 / 0x10_0000) <= V / 4000.0
  {
    var d := c / 1000; var a := d / 0x10_0000;
    assert 1000 * d <= c < 1000 * d + 1000; assert 0x10_0000 * a <= d < 0x10_0000 * a + 0x10_0000;
    assert 1000.0 * d as real <= c as real <= 1000.0 * d as real + 1000.0; assert 1048576.0 * a as real <= d as real <= 1048576.0 * a as real + 1048576.0;
  }

  // An arrow key turns the cue: the right one clockwise, the left one the other way.
  lemma TurnedByIs(cue: Vec, way: int32, angle: int64) requires IsCue(cue) && (way == 1 || way == -1) && 0 <= angle <= MostAngle
    ensures W.Within(OfVec(TurnedBy(cue, way, angle)), W.Turn(OfVec(cue), KeyStep(way, Real(angle))), HAIR)
  {
    var a := Real(angle); var c, n := Controls.Cosine(angle), Controls.Sine(angle);
    var turn := Vec(c + 71582788, way * n);
    assert TurnedBy(cue, way, angle) == Turned(cue, turn) by { hide Turned, Controls.Cosine, Controls.Sine; }
    var step := KeyStep(way, a);
    KeyIsLong(cue, way, angle, turn, step);
    hide *;
    TurnedIs(cue, turn, step, 0.0000001);
    reveal HAIR; Wider(OfVec(Turned(cue, turn)), W.Turn(OfVec(cue), step), 0.0000004, HAIR);
  }
  lemma KeyIsLong(cue: Vec, way: int32, angle: int64, turn: Vec, step: W.Way) requires (way == 1 || way == -1) && 0 <= angle <= MostAngle && turn == Vec(Controls.Cosine(angle) + 71582788, way * Controls.Sine(angle)) && step == KeyStep(way, Real(angle))
    ensures W.Within(OfVec(turn), step, 0.0000001) && W.Square(OfVec(turn)) >= 60_000_000_000_000_000.0 && Within(turn.X, 0x4800_0000) && Within(turn.Y, 0x4800_0000)
  {
    var a := Real(angle); var c, n := Controls.Cosine(angle), Controls.Sine(angle);
    CosineIs(angle); SineIs(angle); CosineIsOver(a, angle);
    hide Controls.Cosine, Controls.Sine, CosineOf, SineOf;
    ProductWithin(way, n, 1, 0x3000_0000);
    var x, y := turn.X as real, turn.Y as real;
    IsReal(c); IsReal(n); Whole(way, n);
    assert x == Real(c) * ONE + 71582788.0 && y == way as real * (Real(n) * ONE);
    hide *; reveal KeyStep;
    KeyIsLongIn(x, y, way as real, CosineOf(a), SineOf(a), Real(c), Real(n), step);
    assert OfVec(turn) == W.Way(x, y) by { reveal OfVec, Of; }
  }
  lemma IsReal(v: int) ensures v as real == Real(v) * ONE {}
  lemma BothWays(way: real, a: real, b: real) requires (way == 1.0 || way == -1.0) && -8.0 <= a - b <= 8.0 ensures -8.0 <= way * a - way * b <= 8.0 { if way == 1.0 { assert way * a == a && way * b == b; } else { assert way * a == -a && way * b == -b; } }
  lemma KeyIsLongIn(x: real, y: real, way: real, c: real, n: real, C: real, N: real, step: W.Way)
    requires (way == 1.0 || way == -1.0) && c >= 0.75 && c - 3.0 / ONE <= C <= c + 3.0 / ONE && n - 4.0 / ONE <= N <= n + 4.0 / ONE && x == C * ONE + 71582788.0 && y == way * (N * ONE) && step == W.Way(c + 1.0 / 15.0, way * n)
    ensures W.Within(W.Way(x, y), step, 0.0000001) && W.Square(W.Way(x, y)) >= 60_000_000_000_000_000.0
  {
    var t := W.Way(x, y); var w := W.Longer(step, ONE);
    assert w.x == ONE * c + ONE / 15.0 && w.y == ONE * (way * n);
    assert -8.0 <= t.x - w.x <= 8.0; assert w.y == way * (ONE * n) by { W.InTurn(ONE, way, n); W.InTurn(way, ONE, n); } BothWays(way, N * ONE, ONE * n);
    assert w.x >= 750000000.0;
    LongEnoughFor(w);
    hide *; reveal W.Longer, ONE;
    W.Rounded(t, w, 8.0, 0.0000001);
    W.AnyLength(t, w, 1.0 / ONE, 0.0000001);
    assert W.Longer(w, 1.0 / ONE) == step;
  }
  lemma LongEnoughFor(w: W.Way) requires w.x >= 750000000.0 ensures W.Square(w) >= 562_500_000_000_000_000.0 { W.Both(750000000.0, w.x, 750000000.0, w.x); W.SquareIsNone(w.y); }
  lemma CosineIsOver(a: real, angle: int64) requires 0 <= angle <= MostAngle && a == Real(angle) ensures CosineOf(a) >= 0.75
  {
    var s := SquareOf(angle); var x := a * a; SquareIsSmall(a);
    var e1 := 1.0 - x / 56.0; var e2 := 1.0 - x / 30.0 * e1; var e3 := 1.0 - x / 12.0 * e2;
    W.Both(x / 30.0, 1.0, e1, 1.0); W.Both(x / 12.0, 1.0, e2, 1.0); W.Both(x / 2.0, 0.25, e3, 1.0);
    assert CosineOf(a) == 1.0 - x / 2.0 * e3;
  }

  lemma T44_ArrowPressed(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.KeyDown && (i.Key == ControlKey.Left || i.Key == ControlKey.Right) && CueLies(s) && !s.Pulled
    requires var key := if i.Key == ControlKey.Left then 0 else 1; key !in s.Down && key !in s.Stale
    ensures var n := Next(s, l, b, i).0; var key, way := if i.Key == ControlKey.Left then 0 else 1, if i.Key == ControlKey.Left then -1 else 1;
      n == s.(Down := s.Down + {key}, Turning := way, Fast := i.Fast, Since := if i.Now > 0 then i.Now else 0, Cue := n.Cue) && Next(s, l, b, i).1 == Controls.Nothing()
      && exists a: real {:trigger KeyStep(way, a)} :: TurnOfKey(i.Speed, 0, i.Fast) - 0.000001 <= a <= TurnOfKey(i.Speed, 0, i.Fast) && W.Within(OfVec(n.Cue), W.Turn(OfVec(s.Cue), KeyStep(way, a)), HAIR)
  {
    NothingNews(s, l, b);
    var way := if i.Key == ControlKey.Left then -1 else 1; var angle := Angle(i.Speed, 0, i.Fast);
    AngleIs(i.Speed, 0, i.Fast); TurnedByIs(s.Cue, way, angle);
    var step := KeyStep(way, Real(angle));
    hide TurnedBy, Angle, TurnOfKey, W.Within, KeyStep, W.Turn;
  }
  // It goes on turning it as long as it is down, once that has been 220 ms; but not while the cue is pulled or a ball is carried.
  lemma T44_ArrowGoesOn(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Tick
    ensures Next(s, l, b, i).1 == Controls.Nothing()
    ensures var n, held := Next(s, l, b, i).0, i.Now - s.Since;
      if s.Turning == 0 || s.Pulled || s.Carried != NoBall || held < 220 then n == s
      else n == s.(Cue := n.Cue) && exists a: real {:trigger KeyStep(s.Turning, a)} :: TurnOfKey(i.Speed, held, s.Fast) - 0.000001 <= a <= TurnOfKey(i.Speed, held, s.Fast) && W.Within(OfVec(n.Cue), W.Turn(OfVec(s.Cue), KeyStep(s.Turning, a)), HAIR)
  {
    NothingNews(s, l, b); var held := i.Now - s.Since;
    if !(s.Turning == 0 || s.Pulled || s.Carried != NoBall || held < 220) {
      var angle := Angle(i.Speed, held, s.Fast);
      AngleIs(i.Speed, held, s.Fast); TurnedByIs(s.Cue, s.Turning, angle);
      var step := KeyStep(s.Turning, Real(angle));
    }
    hide TurnedBy, Angle, TurnOfKey, W.Within, KeyStep, W.Turn;
  }
}
