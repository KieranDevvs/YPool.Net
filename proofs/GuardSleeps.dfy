include "Kernel.dfy"
include "Movement.dfy"
include "Passing.dfy"
include "GuardMouths.dfy"
include "GuardCushions.dfy"
include "GuardPaths.dfy"
include "GuardPairs.dfy"

// The way is exact; the place a step puts a ball at is rounded down. The two are as good as each other, but for 3.
module ToThePlace {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Lines
  import opened WhatItSays
  import opened OnItsWay
  import CM = CornerMouth
  import SM = SideMouth
  import NC = NoCushionIsCrossed
  import CushionTables
  import Cushions
  import Fix
  import Friction
  import ExactPockets
  import Pockets
  import Table
  import TableArea
  import TheFirst
  import Vectors

  function Part(time: int): real { time as real / 65536.0 }

  // Where the place is, against the way.
  ghost predicate Rounded(from: int, exact: real, to: int, time: int) { exact - 1.0 < to as real <= exact && (exact >= from as real ==> to >= from) && (time == Unit ==> to as real == exact) }
  lemma Floors(from: int, v: int32, time: int32) requires Within(v, 0x40_0000) && 0 <= time <= Unit
    ensures Rounded(from, At(Line(from as real, v as real), Part(time)), from + Fix.Times(v, time), time)
  {
    reveal At, Fix.Times;
    var n := Fix.Times(v, time) as int;
    var m := v as int * time as int;
    assert n * 65536 <= m < n * 65536 + 65536;
    assert m as real == v as real * time as real;
    assert v as real * Part(time) == m as real / 65536.0;
    assert (n * 65536) as real == n as real * 65536.0;
    if m >= 0 { assert n >= 0; }
  }

  lemma Lands(ball: Ball, time: int32) requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit
    ensures var q, z := Table.Along(ball.Place, ball.Motion.Velocity, time), Part(time);
      Rounded(ball.Place.X, At(Across(ball), z), q.X, time) && Rounded(ball.Place.Y, At(GoesDown(ball), z), q.Y, time)
  { Floors(ball.Place.X, ball.Motion.Velocity.X, time); Floors(ball.Place.Y, ball.Motion.Velocity.Y, time); }

  // The pocket of each corner, and of each side.
  function OfCorner(corner: int): int requires 0 <= corner < 4 { match corner case 0 => 0 case 1 => 5 case 2 => 3 case 3 => 2 }
  function OfSide(top: bool): int { if top then 1 else 4 }

  lemma Closer(x: real, y: real, dx: real, dy: real)
    requires x * x + y * y < (14.0 * K - 3.0) * (14.0 * K - 3.0) && -1.0 <= dx <= 1.0 && -1.0 <= dy <= 1.0
    ensures (x + dx) * (x + dx) + (y + dy) * (y + dy) < 14.0 * K * (14.0 * K)
  {
    var r := 14.0 * K - 3.0;
    Bounded(x, y, r); Bounded(y, x, r);
    Nudge(x, dx, r); Nudge(y, dy, r);
    assert (r + 3.0) * (r + 3.0) == r * r + 6.0 * r + 9.0;
  }
  lemma Bounded(x: real, y: real, r: real) requires r > 0.0 && x * x + y * y < r * r ensures -r <= x <= r
  { SquareIs(y); if x > r { Strict(x - r, x + r); assert (x - r) * (x + r) == x * x - r * r; } if x < -r { Strict(-x - r, r - x); assert (-x - r) * (r - x) == x * x - r * r; } }
  lemma SquareIs(y: real) ensures y * y >= 0.0 {}
  lemma Nudge(x: real, d: real, r: real) requires -r <= x <= r && -1.0 <= d <= 1.0 ensures (x + d) * (x + d) <= x * x + 2.0 * r + 1.0
  { assert (x + d) * (x + d) == x * x + 2.0 * (x * d) + d * d; CM.HalfSquare(d, 1.0); Small(x, d, r); }
  lemma Small(x: real, d: real, r: real) requires -r <= x <= r && -1.0 <= d <= 1.0 ensures x * d <= r
  { if d >= 0.0 { Sign(r - x, d); assert (r - x) * d == r * d - x * d; Sign(r, 1.0 - d); assert r * (1.0 - d) == r - r * d; } else { Sign(r + x, -d); assert (r + x) * -d == -(r * d) - x * d; Sign(r, 1.0 + d); assert r * (1.0 + d) == r + r * d; } }

  // The kernel's straight path to the rounded place is within 1 of the way, each way.
  lemma AlongIt(from: int, v: int32, to: int, time: int32, s: real) returns (share: real)
    requires 0 <= time <= Unit && 0.0 <= s <= Part(time) && Rounded(from, At(Line(from as real, v as real), Part(time)), to, time)
    ensures share == (if time == 0 then 0.0 else s / Part(time)) && 0.0 <= share <= 1.0
    ensures var there := from as real + share * (to - from) as real; At(Line(from as real, v as real), s) - 1.0 <= there <= At(Line(from as real, v as real), s)
  {
    var z, far := Part(time), (to - from) as real;
    share := if time == 0 then 0.0 else s / z;
    if time == 0 { assert z == 0.0 && s == 0.0; reveal At; return; }
    ShareOf(s, z, share);
    InShare(v as real, z, s, share, far) by { reveal At; }
    reveal At;
  }
  lemma ShareOf(s: real, z: real, share: real) requires 0.0 <= s <= z && z > 0.0 && share == s / z ensures share * z == s && 0.0 <= share <= 1.0
  {
    assert share * z == s;
    if share > 1.0 { Strict(share - 1.0, z); assert (share - 1.0) * z == share * z - z; }
    if share < 0.0 { Strict(share, z); }
  }
  lemma InShare(v: real, z: real, s: real, share: real, far: real) requires share * z == s && 0.0 <= share <= 1.0 && 0.0 <= v * z - far < 1.0 ensures v * s - 1.0 <= share * far <= v * s
  {
    var short := v * z - far;
    Sign(short, share); Times2(short, share, 1.0);
    assert share * far == share * (v * z) - short * share;
    assert share * (v * z) == v * (share * z);
  }

  // Out of a pocket's reach (but for the 3).
  opaque predicate Clear(x: real, y: real) { x * x + y * y >= (14.0 * K - 3.0) * (14.0 * K - 3.0) }

  lemma BesideTheWay(ball: Ball, time: int32, s: real) returns (share: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit && 0.0 <= s <= Part(time)
    ensures 0.0 <= share <= 1.0
    ensures var p, q := ball.Place, Table.Along(ball.Place, ball.Motion.Velocity, time);
      At(Across(ball), s) - 1.0 <= p.X as real + share * (q.X - p.X) as real <= At(Across(ball), s) && At(GoesDown(ball), s) - 1.0 <= p.Y as real + share * (q.Y - p.Y) as real <= At(GoesDown(ball), s)
  {
    var p, v, q := ball.Place, ball.Motion.Velocity, Table.Along(ball.Place, ball.Motion.Velocity, time);
    Lands(ball, time);
    share := AlongIt(p.X, v.X, q.X, time, s);
    var same := AlongIt(p.Y, v.Y, q.Y, time, s);
  }
  lemma {:isolate_assertions} NotTaken(ball: Ball, time: int32, pocket: int, s: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit && 0 <= pocket < Pockets.Count && 0.0 <= s <= Part(time)
    requires !Pockets.Catches(pocket, ball.Place, Table.Along(ball.Place, ball.Motion.Velocity, time))
    ensures Clear(At(Across(ball), s) - Pockets.Centre(pocket).X as real, At(GoesDown(ball), s) - Pockets.Centre(pocket).Y as real)
  {
    var p, q := ball.Place, Table.Along(ball.Place, ball.Motion.Velocity, time);
    assert Cushions.Placed(p) && Cushions.Placed(q);
    hide *;
    reveal Pockets.Count;
    var share := BesideTheWay(ball, time, s);
    NotHit(pocket, p, q, share, At(Across(ball), s), At(GoesDown(ball), s));
  }
  lemma NotHit(pocket: int, p: Vec, q: Vec, share: real, x: real, y: real)
    requires Cushions.Placed(p) && Cushions.Placed(q) && 0 <= pocket < Pockets.Count && !Pockets.Catches(pocket, p, q) && 0.0 <= share <= 1.0
    requires x - 1.0 <= p.X as real + share * (q.X - p.X) as real <= x && y - 1.0 <= p.Y as real + share * (q.Y - p.Y) as real <= y
    ensures Clear(x - Pockets.Centre(pocket).X as real, y - Pockets.Centre(pocket).Y as real)
  {
    ExactPockets.CatchesExactly(pocket, p, q);
    hide Pockets.Centre, Pockets.Catches, ExactPockets.Passes;
    var c := Pockets.Centre(pocket);
    if !Clear(x - c.X as real, y - c.Y as real) { Hits(pocket, p, q, share, x - c.X as real, y - c.Y as real); }
  }
  lemma {:isolate_assertions} Hits(pocket: int, p: Vec, q: Vec, share: real, x: real, y: real)
    requires 0 <= pocket < Pockets.Count && 0.0 <= share <= 1.0 && !Clear(x, y)
    requires -1.0 <= p.X as real + share * (q.X - p.X) as real - Pockets.Centre(pocket).X as real - x <= 0.0 && -1.0 <= p.Y as real + share * (q.Y - p.Y) as real - Pockets.Centre(pocket).Y as real - y <= 0.0
    ensures ExactPockets.Passes(pocket, p, q)
  {
    reveal Clear;
    hide Pockets.Centre;
    var c := Pockets.Centre(pocket);
    var there, down := p.X as real + share * (q.X - p.X) as real - c.X as real, p.Y as real + share * (q.Y - p.Y) as real - c.Y as real;
    var dx, dy := there - x, down - y;
    Closer(x, y, dx, dy);
    assert x + dx == there && y + dy == down;
    assert ExactPockets.FarSquared(pocket, p, q, share) == there * there + down * down;
    assert ExactPockets.Reach * ExactPockets.Reach == 14.0 * K * (14.0 * K);
  }

  lemma NoneHasIt(ball: Ball, time: int32)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit
    requires forall pocket :: 0 <= pocket < Pockets.Count ==> !Pockets.Catches(pocket, ball.Place, Table.Along(ball.Place, ball.Motion.Velocity, time))
    ensures Free(ball, Part(time))
  {
    forall corner: int, s: real | 0 <= corner < 4 && 0.0 <= s <= Part(time) ensures !CM.Taken(At(A(ball, corner), s), At(B(ball, corner), s))
    { NotTaken(ball, time, OfCorner(corner), s); TurnsAt(ball, corner, s); }
    forall top: bool, s: real | 0.0 <= s <= Part(time) ensures !TakenAside(At(P(ball, true), s), At(E(ball, top), s))
    { NotTaken(ball, time, OfSide(top), s); TurnAside(ball, top, s); }
  }
  lemma Minus(x: real) ensures -x * -x == x * x {}
  lemma TurnsAt(ball: Ball, corner: int, s: real) requires 0 <= corner < 4
    ensures Clear(At(Across(ball), s) - Pockets.Centre(OfCorner(corner)).X as real, At(GoesDown(ball), s) - Pockets.Centre(OfCorner(corner)).Y as real) <==> !CM.Taken(At(A(ball, corner), s), At(B(ball, corner), s))
  {
    Places(ball, s);
    var c := Pockets.Centre(OfCorner(corner));
    Either(At(Across(ball), s) - c.X as real, At(GoesDown(ball), s) - c.Y as real, At(A(ball, corner), s) + 12.0 * K, At(B(ball, corner), s) + 12.0 * K);
  }
  lemma TurnAside(ball: Ball, top: bool, s: real)
    ensures Clear(At(Across(ball), s) - Pockets.Centre(OfSide(top)).X as real, At(GoesDown(ball), s) - Pockets.Centre(OfSide(top)).Y as real) <==> !TakenAside(At(P(ball, true), s), At(E(ball, top), s))
  {
    Places(ball, s);
    var c := Pockets.Centre(OfSide(top));
    Either(At(Across(ball), s) - c.X as real, At(GoesDown(ball), s) - c.Y as real, At(P(ball, true), s) - 9.0 * K, At(E(ball, top), s) - 25.0 * K);
  }
  lemma Either(x: real, y: real, a: real, b: real) requires (a == x || a == -x) && (b == y || b == -y) ensures Clear(x, y) <==> a * a + b * b >= (14.0 * K - 3.0) * (14.0 * K - 3.0)
  { reveal Clear; Minus(x); Minus(y); }

  // A place next to a good one is good.
  lemma Next(ball: Ball, after: Ball, time: int32, l: real, m: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit && Good(ball, Part(time), l) && Free(after, 0.0)
    requires Rounded(ball.Place.X, At(Across(ball), Part(time)), after.Place.X, time) && Rounded(ball.Place.Y, At(GoesDown(ball), Part(time)), after.Place.Y, time)
    requires 5620.0 <= l <= m <= 6700.0 && (time == Unit || m == l + 3.0)
    ensures Good(after, 0.0, m)
  {
    var z := Part(time);
    Places(ball, z); Places(ball, 0.0); Places(after, 0.0);
    AtStart(Across(ball)); AtStart(GoesDown(ball)); AtStart(Across(after)); AtStart(GoesDown(after));
    if Inside(ball, z) { assert Inside(after, 0.0); return; }
    if top: bool :| InSide(ball, top, z, l) { NextInSide(ball, after, top, time, l, m); return; }
    var corner :| 0 <= corner < 4 && InCorner(ball, corner, z, l);
    NextInCorner(ball, after, corner, time, l, m);
  }
  lemma NextInCorner(ball: Ball, after: Ball, corner: int, time: int32, l: real, m: real)
    requires 0 <= time <= Unit && 0 <= corner < 4 && InCorner(ball, corner, Part(time), l) && Free(after, 0.0)
    requires Rounded(ball.Place.X, At(Across(ball), Part(time)), after.Place.X, time) && Rounded(ball.Place.Y, At(GoesDown(ball), Part(time)), after.Place.Y, time)
    requires 5620.0 <= l <= m <= 6700.0 && (time == Unit || m == l + 3.0)
    ensures Good(after, 0.0, m)
  {
    var z := Part(time);
    var a, b := A(after, corner), B(after, corner);
    Places(ball, z); Places(after, 0.0); AtStart(Across(after)); AtStart(GoesDown(after));
    InAndOut(ball, corner, z); InAndOut(after, corner, 0.0);
    assert At(CM.Front(a, b), 0.0) >= -m && At(CM.Front(b, a), 0.0) >= -m;
    if At(CM.Sum(a, b), 0.0) > 20.0 * K { assert At(a, 0.0) > 5.0 * K && At(b, 0.0) > 5.0 * K && At(a, 0.0) < 15.0 * K && At(b, 0.0) < 15.0 * K; assert Inside(after, 0.0); }
    else if At(CM.Sum(a, b), 0.0) < -6.0 * K { ReachedToo(At(a, 0.0), At(b, 0.0)); assert false; }
    else { assert InCorner(after, corner, 0.0, m); }
  }
  lemma ReachedToo(a: real, b: real) requires -6.0 * K - 2.0 <= a + b <= -6.0 * K && -8.0 * K - 8192.0 <= a - b <= 8.0 * K + 8192.0 ensures CM.Taken(a, b)
  {
    var n, d := (a + b) / 2.0 + 12.0 * K, (a - b) / 2.0;
    assert a + 12.0 * K == n + d && b + 12.0 * K == n - d;
    CM.TwoSquares(n, d); CM.HalfSquare(d, 4.0 * K + 4096.0); CM.HalfSquare(n, 9.0 * K);
  }
  lemma NextInSide(ball: Ball, after: Ball, top: bool, time: int32, l: real, m: real)
    requires 0 <= time <= Unit && InSide(ball, top, Part(time), l) && Free(after, 0.0)
    requires Rounded(ball.Place.X, At(Across(ball), Part(time)), after.Place.X, time) && Rounded(ball.Place.Y, At(GoesDown(ball), Part(time)), after.Place.Y, time)
    requires 5620.0 <= l <= m <= 6700.0 && (time == Unit || m == l + 3.0)
    ensures Good(after, 0.0, m)
  {
    var z := Part(time);
    var e, f := E(ball, top), E(after, top);
    Places(ball, z); Places(after, 0.0); AtStart(Across(after)); AtStart(GoesDown(after));
    SM.Four(P(ball, true), e, z); SM.Four(P(ball, false), e, z); SM.Four(P(after, true), f, 0.0); SM.Four(P(after, false), f, 0.0);
    assert Half(P(after, true), f, 0.0, m) && Half(P(after, false), f, 0.0, m);
    if At(f, 0.0) < 0.0 { assert Inside(after, 0.0); }
    else if At(f, 0.0) > 14.5 * K {
      var p := At(P(after, true), 0.0);
      assert K - 6700.0 <= p <= 16.0 * K + 6700.0;
      CM.HalfSquare(p - 9.0 * K, 8.0 * K + 6700.0); CM.HalfSquare(At(f, 0.0) - 25.0 * K, 10.5 * K);
      assert TakenAside(p, At(f, 0.0));
      assert false;
    } else { assert InSide(after, top, 0.0, m); }
  }
}

// THE THEOREM: the guard sleeps. A step from a table where no ball is more than 0.1 px behind a jaw, and no two are more than
// 0.87 px into one another, leaves the guard nothing to do. A step adds 3/65,536 px at most to the first, and 184 (1/350 px) at most
// to the second once that is over 0.08 px.
module GuardSleeps {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened OnItsWay
  import opened PairsStayOff
  import opened ToThePlace
  import CushionTables
  import Cushions
  import Lines
  import NC = NoCushionIsCrossed
  import NoTeleports
  import Pockets
  import SM = SideMouth
  import CM = CornerMouth
  import Table
  import TableArea
  import TheFirst
  import Vectors
  import WhatItSays

  // Where a ball's place is, by this measure.
  ghost predicate Fair(ball: Ball, l: int) { Good(ball, 0.0, l as real) }

  // One ball, one step.
  lemma OneBall(ball: Ball, time: int32, l: int, m: int)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit && TheFirst.NoCushionBefore(ball, time) && Fair(ball, l)
    requires 5620 <= l <= m <= 6700 && (time == Unit || m == l + 3)
    requires Table.IsInPlay(Table.Gone(ball, time))
    ensures Fair(Table.Gone(ball, time), m) && TableArea.Lies(Table.Gone(ball, time).Place)
  {
    var after := Table.Gone(ball, time);
    if Vectors.IsZero(ball.Motion.Velocity) { More(ball, l as real, m as real); return; }
    var q := Table.Along(ball.Place, ball.Motion.Velocity, time);
    assert after.Place == q && Pockets.Catching(ball.Place, q) == Pockets.None;
    NoneHasIt(ball, time);
    Lands(ball, time);
    FreeThere(ball, after, time);
    WayIsGood(ball, time, l as real);
    Next(ball, after, time, l as real, m as real);
    ClearThere(ball.Place, q);
    ItLies(after, m as real);
  }
  lemma More(ball: Ball, l: real, m: real) requires Good(ball, 0.0, l) && l <= m ensures Good(ball, 0.0, m)
  {
    if corner :| 0 <= corner < 4 && InCorner(ball, corner, 0.0, l) { assert InCorner(ball, corner, 0.0, m); }
    if top: bool :| InSide(ball, top, 0.0, l) { assert InSide(ball, top, 0.0, m); }
  }

  lemma WayIsGood(ball: Ball, time: int32, l: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit && TheFirst.NoCushionBefore(ball, time) && Good(ball, 0.0, l) && 5620.0 <= l <= 6700.0 && Free(ball, Part(time))
    ensures Good(ball, Part(time), l)
  {
    var z := Part(time);
    if TheFirst.Inside(ball) {
      NC.StaysAmid(ball, z);
      WhatItSays.Ways(ball, z); WhatItSays.Places(ball, z);
      assert Inside(ball, z);
    } else {
      assert WhatItSays.Unhindered(ball, z);
      StaysGood(ball, z, l);
    }
  }

  // No pocket takes it where it lands either.
  lemma FreeThere(ball: Ball, after: Ball, time: int32)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= time <= Unit && after.Place == Table.Along(ball.Place, ball.Motion.Velocity, time)
    requires Pockets.Catching(ball.Place, after.Place) == Pockets.None
    ensures Free(after, 0.0)
  {
    ClearThere(ball.Place, after.Place);
    var across, down := WhatItSays.Across(after), WhatItSays.GoesDown(after);
    Lines.AtStart(across); Lines.AtStart(down);
    forall corner: int, s: real | 0 <= corner < 4 && 0.0 <= s <= 0.0 ensures !CM.Taken(Lines.At(WhatItSays.A(after, corner), s), Lines.At(WhatItSays.B(after, corner), s))
    { FarThere(after.Place, OfCorner(corner)); TurnsAt(after, corner, 0.0); }
    forall top: bool, s: real | 0.0 <= s <= 0.0 ensures !TakenAside(Lines.At(WhatItSays.P(after, true), s), Lines.At(WhatItSays.E(after, top), s))
    { FarThere(after.Place, OfSide(top)); TurnAside(after, top, 0.0); }
  }
  lemma ClearThere(from: Vec, to: Vec)
    requires Cushions.Placed(from) && Cushions.Placed(to) && Pockets.Catching(from, to) == Pockets.None
    ensures Pockets.Clear(to)
  {
    forall pocket | 0 <= pocket < Pockets.Count ensures !Pockets.Takes(pocket, to)
    {
      ExactPockets.CatchesExactly(pocket, from, to);
      if Pockets.Takes(pocket, to) { AtTheEnd(pocket, from, to); }
    }
  }
  lemma AtTheEnd(pocket: int, from: Vec, to: Vec)
    requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Pockets.Count && Pockets.Takes(pocket, to)
    ensures ExactPockets.Passes(pocket, from, to)
  {
    var c := Pockets.Centre(pocket);
    var x: int, y: int := c.X - to.X, c.Y - to.Y;
    assert x * x + y * y < 917504 * 917504;
    ExactPockets.Real(x, x); ExactPockets.Real(y, y);
    Minus(x as real); Minus(y as real);
    assert from.X as real + 1.0 * (to.X - from.X) as real - c.X as real == -(x as real);
    assert from.Y as real + 1.0 * (to.Y - from.Y) as real - c.Y as real == -(y as real);
    assert ExactPockets.FarSquared(pocket, from, to, 1.0) == (x * x + y * y) as real;
  }
  lemma FarThere(place: Vec, pocket: int)
    requires Cushions.Placed(place) && 0 <= pocket < Pockets.Count && Pockets.Clear(place)
    ensures Clear(place.X as real - Pockets.Centre(pocket).X as real, place.Y as real - Pockets.Centre(pocket).Y as real)
  {
    var c := Pockets.Centre(pocket);
    assert !Pockets.Takes(pocket, place);
    var x: int, y: int := c.X - place.X, c.Y - place.Y;
    assert x * x + y * y >= 917504 * 917504;
    InReals(x, y);
    assert place.X as real - c.X as real == -(x as real) && place.Y as real - c.Y as real == -(y as real);
  }
  lemma InReals(x: int, y: int) requires x * x + y * y >= 917504 * 917504 ensures Clear(-(x as real), -(y as real))
  {
    reveal Clear;
    ExactPockets.Real(x, x); ExactPockets.Real(y, y); Minus(x as real); Minus(y as real);
    assert (x * x + y * y) as real >= (917504 * 917504) as real;
  }

  // By this measure it lies on the table, as the kernel's own test has it.
  lemma ItLies(ball: Ball, l: real)
    requires Cushions.Placed(ball.Place) && Pockets.Clear(ball.Place) && Good(ball, 0.0, l) && 0.0 <= l <= 8192.0
    ensures TableArea.Lies(ball.Place)
  {
    WhatItSays.Places(ball, 0.0); Lines.AtStart(WhatItSays.Across(ball)); Lines.AtStart(WhatItSays.GoesDown(ball));
    if Inside(ball, 0.0) { return; }
    if top: bool :| InSide(ball, top, 0.0, l) { LiesInSide(ball, top, l); return; }
    var corner :| 0 <= corner < 4 && InCorner(ball, corner, 0.0, l);
    LiesInCorner(ball, corner, l);
  }
  lemma LiesInCorner(ball: Ball, corner: int, l: real)
    requires Cushions.Placed(ball.Place) && Pockets.Clear(ball.Place) && 0 <= corner < 4 && InCorner(ball, corner, 0.0, l) && 0.0 <= l <= 8192.0
    ensures TableArea.Lies(ball.Place)
  {
    WhatItSays.Places(ball, 0.0); Lines.AtStart(WhatItSays.Across(ball)); Lines.AtStart(WhatItSays.GoesDown(ball));
    InAndOut(ball, corner, 0.0);
  }
  lemma LiesInSide(ball: Ball, top: bool, l: real)
    requires Cushions.Placed(ball.Place) && Pockets.Clear(ball.Place) && InSide(ball, top, 0.0, l) && 0.0 <= l <= 8192.0
    ensures TableArea.Lies(ball.Place)
  {
    WhatItSays.Places(ball, 0.0); Lines.AtStart(WhatItSays.Across(ball)); Lines.AtStart(WhatItSays.GoesDown(ball));
    SM.Four(WhatItSays.P(ball, true), WhatItSays.E(ball, top), 0.0); SM.Four(WhatItSays.P(ball, false), WhatItSays.E(ball, top), 0.0);
  }

  // The whole table.
  ghost predicate AllFair(balls: Balls, l: int) { forall i :: 0 <= i < Table.Count && Table.IsInPlay(balls[i]) ==> Fair(balls[i], l) }

  lemma Moved(balls: Balls, left: int32, gap: int, l: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && AllBy(balls, gap) && 1253376 + 184 <= gap <= PairsStayOff.Ball && AllFair(balls, l) && 5620 <= l <= 6697
    ensures var moved := Table.Move(balls, Table.First(balls, left).Time);
      AllBy(moved, GapLeft(gap)) && AllFair(moved, l + 3) && (forall i :: 0 <= i < Table.Count && Table.IsInPlay(moved[i]) ==> TableArea.Lies(moved[i].Place))
  {
    var time := Table.First(balls, left).Time;
    StillBy(balls, left, gap);
    TheFirst.FirstIsFirst(balls, left);
    var moved := Table.Move(balls, time);
    hide AllBy, AllFair, Fair, Table.First, Table.Move, TableArea.Lies;
    forall i | 0 <= i < Table.Count && Table.IsInPlay(moved[i]) ensures Fair(moved[i], l + 3) && TableArea.Lies(moved[i].Place) { OneOfThem(balls, moved, time, i, l); }
    reveal AllFair;
  }
  lemma OneOfThem(balls: Balls, moved: Balls, time: int32, i: int, l: int)
    requires Table.AllSane(balls) && 0 <= time <= Unit && AllFair(balls, l) && 5620 <= l <= 6697 && moved == Table.Move(balls, time) && 0 <= i < Table.Count && Table.IsInPlay(moved[i])
    requires Table.IsInPlay(balls[i]) ==> TheFirst.NoCushionBefore(balls[i], time)
    ensures Fair(moved[i], l + 3) && TableArea.Lies(moved[i].Place)
  {
    NoTeleports.MovedTo(balls, time, moved, i);
    var ball := balls[i];
    assert Table.SaneBall(ball);
    hide Fair, Table.Move, TableArea.Lies, TheFirst.NoCushionBefore, Table.SaneBall;
    assert Table.IsInPlay(ball);
    OneBall(ball, time, l, l + 3);
  }

  // The guard finds every ball in order, and holds none.
  lemma NothingToHold(before: Balls, after: Balls, gap: int)
    requires Table.AllSane(before) && Table.AllApart(before) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i]))
    requires AllBy(after, gap) && gap >= 1253376 && (forall i :: 0 <= i < Table.Count && Table.IsInPlay(after[i]) ==> TableArea.Lies(after[i].Place))
    ensures Table.Guard(before, after) == (false, after)
  {
    assert forall i :: 0 <= i < Table.Count ==> Cushions.Placed(after[i].Place) by { forall i | 0 <= i < Table.Count ensures Cushions.Placed(after[i].Place) { assert Table.MovedBall(before[i], after[i]); } }
    forall i, j | 0 <= j < i < Table.Count && Table.IsInPlay(after[i]) && Table.IsInPlay(after[j]) ensures Table.Apart(after[j].Place, after[i].Place) { Enough(after, i, j, gap); }
    forall i | 0 <= i < Table.Count && Table.IsInPlay(after[i]) ensures Table.IsFine(after, i) { FineLoop(after, i, 0); }
    HoldsNone(before, after, 0);
  }
  lemma Enough(balls: Balls, i: int, j: int, gap: int)
    requires AllBy(balls, gap) && gap >= 1253376 && 0 <= j < i < Table.Count && Table.IsInPlay(balls[i]) && Table.IsInPlay(balls[j]) && Cushions.Placed(balls[i].Place) && Cushions.Placed(balls[j].Place)
    ensures Table.Apart(balls[j].Place, balls[i].Place)
  { assert Square(balls[i].Place, balls[j].Place) >= gap * gap; SquareMono(1253376, gap); }
  lemma FineLoop(balls: Balls, number: int, other: int)
    requires 0 <= number < Table.Count && (forall i :: 0 <= i < Table.Count ==> Cushions.Placed(balls[i].Place)) && 0 <= other <= Table.Count && TableArea.Lies(balls[number].Place) && Table.IsInPlay(balls[number])
    requires forall i, j :: 0 <= j < i < Table.Count && Table.IsInPlay(balls[i]) && Table.IsInPlay(balls[j]) ==> Table.Apart(balls[j].Place, balls[i].Place)
    ensures Table.IsFine_Loop1(balls, number, other)
    decreases Table.Count - other
  { if other < Table.Count { FineLoop(balls, number, other + 1); } }
  lemma HoldsNone(before: Balls, after: Balls, ball: int)
    requires Table.AllSane(before) && Table.AllApart(before) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i])) && 0 <= ball <= Table.Count
    requires (forall k :: 0 <= k < Table.Count ==> Cushions.Placed(after[k].Place)) && forall i :: 0 <= i < Table.Count && Table.IsInPlay(after[i]) ==> Table.IsFine(after, i)
    ensures Table.HoldBad_Loop1(before, after, false, ball) == (false, after)
    decreases Table.Count - ball
  { if ball < Table.Count { HoldsNone(before, after, ball + 1); } }

  // A step from there: no ball is held, and the table is as good after it, but for the 3 and the 184.
  lemma StepSleeps(balls: Balls, boost: Boost, log: ContactLog, logged: int, left: int, gap: int, l: int)
    requires NoTeleports.Ready(balls, boost, logged, left) && AllBy(balls, gap) && 1253376 + 184 <= gap <= PairsStayOff.Ball && AllFair(balls, l) && 5620 <= l <= 6697
    ensures var moved := Table.Move(balls, Table.First(balls, left).Time); (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], moved[i])) && Table.Guard(balls, moved) == (false, moved)
    ensures var after := Table.Step(balls, boost, log, logged, left).1; AllBy(after, GapLeft(gap)) && AllFair(after, l + 3)
  {
    hide Table.Step, Table.Meet, Table.First, Table.Move, Table.Guard, AllBy, AllFair, Fair, Table.AllSane, Table.AllApart, Table.MovedBall, TableArea.Lies, Table.SaneContact;
    var first, moved, held, checked, noted, count := NoTeleports.InParts(balls, boost, log, logged, left);
    Moved(balls, left, gap, l);
    NothingToHold(balls, moved, GapLeft(gap));
    assert !held && checked == moved;
    var after := Table.Step(balls, boost, log, logged, left).1;
    assert after == Table.Meet(checked, boost, first.Contact, noted, count).0;
    forall i | 0 <= i < Table.Count ensures after[i].Place == moved[i].Place && after[i].Pocket == moved[i].Pocket { NoTeleports.MeetingMovesNothing(checked, boost, first.Contact, noted, count, i); }
    SamePlaces(moved, after, GapLeft(gap), l + 3);
  }
  lemma SamePlaces(balls: Balls, after: Balls, gap: int, l: int)
    requires AllBy(balls, gap) && AllFair(balls, l) && forall i :: 0 <= i < Table.Count ==> after[i].Place == balls[i].Place && after[i].Pocket == balls[i].Pocket
    ensures AllBy(after, gap) && AllFair(after, l)
  {
    forall i, j | 0 <= j < i < Table.Count && Table.IsInPlay(after[i]) && Table.IsInPlay(after[j]) ensures Square(after[i].Place, after[j].Place) >= gap * gap { assert Square(balls[i].Place, balls[j].Place) >= gap * gap; }
    forall i | 0 <= i < Table.Count && Table.IsInPlay(after[i]) ensures Fair(after[i], l) { SamePlace(balls[i], after[i], l as real); }
  }
  // The measure asks only for the place.
  lemma SamePlace(ball: Ball, after: Ball, l: real) requires after.Place == ball.Place && Good(ball, 0.0, l) ensures Good(after, 0.0, l)
  {
    forall f: Lines.Line, g: Lines.Line | f.first == g.first ensures Lines.At(f, 0.0) == Lines.At(g, 0.0) { Lines.AtStart(f); Lines.AtStart(g); }
    if corner :| 0 <= corner < 4 && InCorner(ball, corner, 0.0, l) { assert InCorner(after, corner, 0.0, l); }
    if top: bool :| InSide(ball, top, 0.0, l) { assert InSide(after, top, 0.0, l); }
  }

  // Not one ball held in what is left of a tick, however many contacts it has. (It goes as Table.Tick_Loop1 does.)
  ghost predicate NoneHeld(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    decreases Table.MostContacts - steps
  {
    steps < Table.MostContacts && left > 0 ==>
      var moved := Table.Move(balls, Table.First(balls, left).Time);
      (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], moved[i])) && !Table.Guard(balls, moved).0
      && var next := Table.Step(balls, boost, log, logged, left); NoneHeld(next.1, next.2, next.3, next.4, next.0, steps + 1)
  }

  // THE THEOREM for a tick: if no two balls are more than 5/32 px into one another when it starts, and no ball more than 0.09 px behind
  // a jaw (0.07 px behind a long cushion), the guard holds none in all of it.
  lemma TickSleeps(balls: Balls, boost: Boost, log: ContactLog, logged: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize
    requires AllBy(balls, PairsStayOff.Ball - 10240) && AllFair(balls, 5900)
    ensures NoneHeld(balls, boost, log, logged, Unit, 0)
  { OnFrom(balls, boost, log, logged, Unit, 0); }
  lemma {:isolate_assertions} OnFrom(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    requires AllBy(balls, PairsStayOff.Ball - 10240 - 184 * steps) && AllFair(balls, 5900 + 3 * steps)
    ensures NoneHeld(balls, boost, log, logged, left, steps)
    decreases Table.MostContacts - steps
  {
    if steps < Table.MostContacts && left > 0 {
      var gap, l := PairsStayOff.Ball - 10240 - 184 * steps, 5900 + 3 * steps;
      StepSleeps(balls, boost, log, logged, left, gap, l);
      assert GapLeft(gap) == gap - 184;
      hide Table.Step, Table.First, Table.Move, Table.Guard, AllBy, AllFair, Table.AllSane, Table.AllApart, Table.MovedBall;
      var next := Table.Step(balls, boost, log, logged, left);
      OnFrom(next.1, next.2, next.3, next.4, next.0, steps + 1);
    }
  }
}
