include "Kernel.dfy"
include "Passing.dfy"
include "GuardMouths.dfy"
include "GuardCushions.dfy"

// The mouths, joined to the game's table: what the kernel says of each cushion, in the mouths' own lengths.
module WhatItSays {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Lines
  import NC = NoCushionIsCrossed
  import PE = PastTheEnds
  import CM = CornerMouth
  import SM = SideMouth
  import CushionTables
  import Cushions
  import Friction
  import Table

  function Across(ball: Ball): Line { Line(ball.Place.X as real, ball.Motion.Velocity.X as real) }
  function GoesDown(ball: Ball): Line { Line(ball.Place.Y as real, ball.Motion.Velocity.Y as real) }
  function Plus(f: Line, k: real): Line { Line(f.first + k, f.rate) }
  function Less(f: Line, k: real): Line { Line(k - f.first, -f.rate) }

  // The corners: 0 top left, 1 bottom left, 2 bottom right, 3 top right. How far in from the long cushions' lines.
  function A(ball: Ball, corner: int): Line { if corner <= 1 then Plus(Across(ball), -45.0 * K) else Less(Across(ball), 503.0 * K) }
  function B(ball: Ball, corner: int): Line { if corner == 0 || corner == 3 then Plus(GoesDown(ball), -45.0 * K) else Less(GoesDown(ball), 253.0 * K) }
  // The side pockets: how far out, and how far in from the left half's join, or the right half's.
  function E(ball: Ball, top: bool): Line { if top then Less(GoesDown(ball), 45.0 * K) else Plus(GoesDown(ball), -253.0 * K) }
  function P(ball: Ball, left: bool): Line { if left then Plus(Across(ball), -263.0 * K) else Less(Across(ball), 280.0 * K) }

  lemma Shifts(f: Line, k: real, s: real) ensures At(Plus(f, k), s) == At(f, s) + k && At(Less(f, k), s) == k - At(f, s) { reveal At; assert -f.rate * s == -(f.rate * s); }
  lemma Ways(ball: Ball, s: real) ensures NC.X(ball, s) == At(Across(ball), s) && NC.Y(ball, s) == At(GoesDown(ball), s) { reveal At, NC.X, NC.Y; }
  lemma Places(ball: Ball, s: real)
    ensures forall corner :: 0 <= corner < 4 ==> At(A(ball, corner), s) == (if corner <= 1 then At(Across(ball), s) - 45.0 * K else 503.0 * K - At(Across(ball), s))
    ensures forall corner :: 0 <= corner < 4 ==> At(B(ball, corner), s) == (if corner == 0 || corner == 3 then At(GoesDown(ball), s) - 45.0 * K else 253.0 * K - At(GoesDown(ball), s))
    ensures forall top :: At(E(ball, top), s) == if top then 45.0 * K - At(GoesDown(ball), s) else At(GoesDown(ball), s) - 253.0 * K
    ensures forall left :: At(P(ball, left), s) == if left then At(Across(ball), s) - 263.0 * K else 280.0 * K - At(Across(ball), s)
  {
    Shifts(Across(ball), -45.0 * K, s); Shifts(Across(ball), 503.0 * K, s); Shifts(Across(ball), -263.0 * K, s); Shifts(Across(ball), 280.0 * K, s);
    Shifts(GoesDown(ball), -45.0 * K, s); Shifts(GoesDown(ball), 253.0 * K, s); Shifts(GoesDown(ball), 45.0 * K, s); Shifts(GoesDown(ball), -253.0 * K, s);
  }

  // How far in front of cushion c, and how far along it, at the place (x, y).
  function JawOf(corner: int, first: bool): int requires 0 <= corner < 4 { match corner case 0 => (if first then 6 else 7) case 1 => (if first then 8 else 9) case 2 => (if first then 13 else 12) case 3 => (if first then 14 else 15) }
  function FunnelOf(top: bool, left: bool): int { if top then (if left then 21 else 20) else (if left then 18 else 19) }
  function ThroatOf(top: bool, left: bool): int { if top then (if left then 17 else 16) else (if left then 10 else 11) }

  // The time the kernel gives is no sooner than z for any cushion.
  ghost predicate Unhindered(ball: Ball, z: real) requires Table.SaneBall(ball)
  { 0.0 <= z <= 1.0 && forall c :: 0 <= c < CushionTables.Count ==> z * Unit as real <= Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c) as real }

  lemma Earlier(ball: Ball, y: real, z: real) requires Table.SaneBall(ball) && Unhindered(ball, z) && 0.0 <= y <= z ensures Unhindered(ball, y) {}

  // For one cushion, `f` being how far in front of its line the ball is.
  lemma Tell(ball: Ball, c: int, f: Line, z: real) returns (known: bool, crossed: bool, when: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && Unhindered(ball, z) && forall s: real :: PE.F(ball, c, s) == At(f, s)
    ensures Told(f, z, known, crossed, when) && (!known ==> At(f, 0.0) < -(CushionTables.Behind(c) as real))
    ensures known && crossed ==> PE.Past(ball.Motion.Velocity, c, PE.A(ball, c, when))
  {
    PE.Start(ball, c);
    known, crossed, when := Cushions.InFront(ball.Place, c) >= -CushionTables.Behind(c), false, 0.0;
    if known { crossed, when := PE.Crossing(ball, c, z); }
  }

  lemma Slowly(v: Vec, c: int) requires Friction.SoundVelocity(v) && 0 <= c < CushionTables.Count && PE.Skims(v, c)
    ensures Within(v.X * CushionTables.PastX(c) + v.Y * CushionTables.PastY(c), 4096)
  { assert Within(v.X, 0x40_0000) && Within(v.Y, 0x40_0000); }

  lemma CornerJaw(ball: Ball, corner: int, first: bool, s: real)
    requires 0 <= corner < 4
    ensures var a, b, c := A(ball, corner), B(ball, corner), JawOf(corner, first);
      PE.F(ball, c, s) == At(if first then CM.Front(a, b) else CM.Front(b, a), s) && PE.A(ball, c, s) == if corner <= 1 then At(CM.Sum(a, b), s) + 12.0 * K else 8.0 * K - At(CM.Sum(a, b), s)
  {
    var a, b := A(ball, corner), B(ball, corner);
    Ways(ball, s); Places(ball, s);
    MixAt(1.0, a, -1.0, b, 8.0 * K, s); MixAt(1.0, b, -1.0, a, 8.0 * K, s); MixAt(1.0, a, 1.0, b, 0.0, s);
    reveal NC.Front, NC.Along;
  }
  lemma CornerSays(ball: Ball, corner: int, first: bool, z: real) returns (known: bool, crossed: bool, when: real)
    requires Table.SaneBall(ball) && 0 <= corner < 4 && Unhindered(ball, z)
    ensures var a, b := A(ball, corner), B(ball, corner);
      if first then Told(CM.Front(a, b), z, known, crossed, when) && (known && crossed ==> CM.Past(a, At(CM.Sum(a, b), when))) && (!known ==> At(CM.Front(a, b), 0.0) < -8192.0)
      else Told(CM.Front(b, a), z, known, crossed, when) && (known && crossed ==> CM.Past(b, At(CM.Sum(a, b), when))) && (!known ==> At(CM.Front(b, a), 0.0) < -8192.0)
  {
    var a, b, c := A(ball, corner), B(ball, corner), JawOf(corner, first);
    var f := if first then CM.Front(a, b) else CM.Front(b, a);
    forall s: real ensures PE.F(ball, c, s) == At(f, s) { CornerJaw(ball, corner, first, s); }
    known, crossed, when := Tell(ball, c, f, z);
    if known && crossed { CornerJaw(ball, corner, first, when); CornerPast(ball, corner, first, At(CM.Sum(a, b), when)); }
  }
  lemma CornerPast(ball: Ball, corner: int, first: bool, sum: real)
    requires Table.SaneBall(ball) && 0 <= corner < 4 && PE.Past(ball.Motion.Velocity, JawOf(corner, first), if corner <= 1 then sum + 12.0 * K else 8.0 * K - sum)
    ensures CM.Past(if first then A(ball, corner) else B(ball, corner), sum)
  {
    var v, c := ball.Motion.Velocity, JawOf(corner, first);
    if PE.Skims(v, c) { Slowly(v, c); }
  }

  lemma SideJaw(ball: Ball, top: bool, left: bool, s: real)
    ensures var p, e := P(ball, left), E(ball, top);
      PE.F(ball, FunnelOf(top, left), s) == At(SM.F(p, e), s) && PE.A(ball, FunnelOf(top, left), s) == At(SM.AlongF(p, e), s)
      && PE.F(ball, ThroatOf(top, left), s) == At(SM.T(p, e), s) && PE.A(ball, ThroatOf(top, left), s) == At(SM.AlongT(p, e), s)
  {
    Ways(ball, s); Places(ball, s); SM.Four(P(ball, left), E(ball, top), s);
    reveal NC.Front, NC.Along;
  }
  lemma SideSays(ball: Ball, top: bool, left: bool, z: real) returns (k1: bool, c1: bool, w1: real, k2: bool, c2: bool, w2: real)
    requires Table.SaneBall(ball) && Unhindered(ball, z)
    ensures SM.Facts(P(ball, left), E(ball, top), z, k1, c1, w1, k2, c2, w2)
  {
    var p, e := P(ball, left), E(ball, top);
    forall s: real ensures PE.F(ball, FunnelOf(top, left), s) == At(SM.F(p, e), s) && PE.F(ball, ThroatOf(top, left), s) == At(SM.T(p, e), s) { SideJaw(ball, top, left, s); }
    k1, c1, w1 := Tell(ball, FunnelOf(top, left), SM.F(p, e), z);
    k2, c2, w2 := Tell(ball, ThroatOf(top, left), SM.T(p, e), z);
    if k1 && c1 { SideJaw(ball, top, left, w1); SidePast(ball, top, left, At(SM.AlongF(p, e), w1)); }
    if k2 && c2 { SideJaw(ball, top, left, w2); }
  }
  lemma SidePast(ball: Ball, top: bool, left: bool, along: real)
    requires Table.SaneBall(ball) && PE.Past(ball.Motion.Velocity, FunnelOf(top, left), along)
    ensures SM.PastF(E(ball, top), along)
  {
    var v, c := ball.Motion.Velocity, FunnelOf(top, left);
    if PE.Skims(v, c) { Slowly(v, c); }
  }

  // The long cushions: a ball that gets behind one's line gets there through a door.
  lemma Same(f: Line, z: real, w1: real, w2: real)
    requires Told(f, z, true, true, w1) && Told(f, z, true, true, w2)
    ensures w1 == w2
  { if 0.0 < z { Falls(f, 0.0, z); } if w1 < w2 { Falls(f, w1, w2); } else if w2 < w1 { Falls(f, w2, w1); } }

  lemma LongAcross(ball: Ball, top: bool, right: bool, s: real)
    ensures var c := if top then (if right then 4 else 5) else (if right then 2 else 1);
      PE.F(ball, c, s) == At(Less(E(ball, top), 0.0), s) && PE.A(ball, c, s) == At(Across(ball), s) - (if right then 291.0 else 52.0) * K
  { Ways(ball, s); Places(ball, s); Shifts(E(ball, top), 0.0, s); reveal NC.Front, NC.Along; }

  lemma OutAcross(ball: Ball, top: bool, z: real) returns (t: real)
    requires Table.SaneBall(ball) && Unhindered(ball, z) && At(E(ball, top), 0.0) <= 4832.0 && At(E(ball, top), z) > 0.0 && At(E(ball, top), z) > At(E(ball, top), 0.0)
    ensures 0.0 <= t <= z && (At(E(ball, top), t) == 0.0 || (t == 0.0 && At(E(ball, top), 0.0) >= 0.0))
    ensures var x := At(Across(ball), t); x < 52.0 * K - 1024.0 || 252.0 * K + 1024.0 < x < 291.0 * K - 1024.0 || x > 496.0 * K + 1024.0
  {
    var f, c, d := Less(E(ball, top), 0.0), if top then 5 else 1, if top then 4 else 2;
    forall s: real ensures PE.F(ball, c, s) == At(f, s) && PE.F(ball, d, s) == At(f, s) { LongAcross(ball, top, false, s); LongAcross(ball, top, true, s); }
    Shifts(E(ball, top), 0.0, 0.0); Shifts(E(ball, top), 0.0, z);
    var k1, c1, w1 := Tell(ball, c, f, z);
    var k2, c2, w2 := Tell(ball, d, f, z);
    Same(f, z, w1, w2);
    t := w1;
    Shifts(E(ball, top), 0.0, t);
    LongAcross(ball, top, false, t); LongAcross(ball, top, true, t);
  }

  lemma LongDown(ball: Ball, corner: int, s: real)
    requires corner == 0 || corner == 3
    ensures var c := if corner == 0 then 0 else 3; PE.F(ball, c, s) == At(A(ball, corner), s) && PE.A(ball, c, s) == At(GoesDown(ball), s) - 52.0 * K
  { Ways(ball, s); Places(ball, s); reveal NC.Front, NC.Along; }

  lemma OutDown(ball: Ball, left: bool, z: real) returns (t: real)
    requires var a := A(ball, if left then 0 else 3); Table.SaneBall(ball) && Unhindered(ball, z) && At(a, 0.0) >= -4832.0 && At(a, z) < 0.0 && At(a, z) < At(a, 0.0)
    ensures var a := A(ball, if left then 0 else 3); 0.0 <= t <= z && (At(a, t) == 0.0 || (t == 0.0 && At(a, 0.0) <= 0.0))
    ensures var y := At(GoesDown(ball), t); y < 52.0 * K - 1024.0 || y > 246.0 * K + 1024.0
  {
    var corner := if left then 0 else 3;
    var a, c := A(ball, corner), if left then 0 else 3;
    forall s: real ensures PE.F(ball, c, s) == At(a, s) { LongDown(ball, corner, s); }
    var k, c1, w := Tell(ball, c, a, z);
    t := w;
    LongDown(ball, corner, t);
  }
}

// A ball that no cushion stops and no pocket takes stays on the table, or in a mouth, as good as it was.
module OnItsWay {
  import opened Arithmetic
  import opened KernelTypes
  import opened Lines
  import opened WhatItSays
  import CM = CornerMouth
  import SM = SideMouth
  import Table

  // In the long cushions' lines; or no further out of one than the ball that starts there, 4,832 (0.074 px) at most.
  ghost predicate In(f: Line, z: real) { At(f, z) >= -4821.0 || (At(f, z) >= At(f, 0.0) && At(f, 0.0) >= -4832.0) }
  ghost predicate Inside(ball: Ball, z: real) { In(A(ball, 0), z) && In(A(ball, 3), z) && In(B(ball, 0), z) && In(B(ball, 1), z) }
  ghost predicate StartsInside(ball: Ball) { At(A(ball, 0), 0.0) >= -4832.0 && At(A(ball, 3), 0.0) >= -4832.0 && At(B(ball, 0), 0.0) >= -4832.0 && At(B(ball, 1), 0.0) >= -4832.0 }
  ghost predicate Within0(ball: Ball, s: real) { At(A(ball, 0), s) >= 0.0 && At(A(ball, 3), s) >= 0.0 && At(B(ball, 0), s) >= 0.0 && At(B(ball, 1), s) >= 0.0 }

  // In a corner's mouth, no more than l behind a jaw; the pocket not reached.
  ghost predicate InCorner(ball: Ball, corner: int, z: real, l: real) requires 0 <= corner < 4
  { var a, b := A(ball, corner), B(ball, corner); At(CM.Front(a, b), z) >= -l && At(CM.Front(b, a), z) >= -l && -6.0 * K <= At(CM.Sum(a, b), z) <= 20.0 * K }
  // In a side pocket's.
  ghost predicate Half(p: Line, e: Line, z: real, l: real) { At(SM.F(p, e), z) >= -8.0 * l || At(SM.T(p, e), z) >= -13.0 * l }
  ghost predicate InSide(ball: Ball, top: bool, z: real, l: real)
  { var e := E(ball, top); 0.0 <= At(e, z) <= 14.5 * K && Half(P(ball, true), e, z, l) && Half(P(ball, false), e, z, l) }

  ghost predicate Good(ball: Ball, z: real, l: real) { Inside(ball, z) || (exists corner :: 0 <= corner < 4 && InCorner(ball, corner, z, l)) || InSide(ball, true, z, l) || InSide(ball, false, z, l) }

  // No pocket has it, up to z.
  ghost predicate Free(ball: Ball, z: real)
  {
    && (forall corner: int, s: real :: 0 <= corner < 4 && 0.0 <= s <= z ==> !CM.Taken(At(A(ball, corner), s), At(B(ball, corner), s)))
    && (forall top: bool, s: real :: 0.0 <= s <= z ==> !TakenAside(At(P(ball, true), s), At(E(ball, top), s)))
  }
  predicate TakenAside(p: real, e: real) { (p - 9.0 * K) * (p - 9.0 * K) + (e - 25.0 * K) * (e - 25.0 * K) < (14.0 * K - 3.0) * (14.0 * K - 3.0) }

  ghost predicate Ready(ball: Ball, z: real, l: real) requires Table.SaneBall(ball) { Unhindered(ball, z) && Free(ball, z) && 5620.0 <= l <= 6700.0 }

  lemma Speeds(ball: Ball) requires Table.SaneBall(ball)
    ensures -64.0 * K <= Across(ball).rate <= 64.0 * K && -64.0 * K <= GoesDown(ball).rate <= 64.0 * K {}

  lemma Near(ball: Ball, s: real, t: real) requires Table.SaneBall(ball) && 0.0 <= s <= t <= 1.0
    ensures -64.0 * K <= At(Across(ball), t) - At(Across(ball), s) <= 64.0 * K && -64.0 * K <= At(GoesDown(ball), t) - At(GoesDown(ball), s) <= 64.0 * K
  { Speeds(ball); NotFar(Across(ball), s, t, 64.0 * K); NotFar(GoesDown(ball), s, t, 64.0 * K); }

  // On from the moment w, in a corner's mouth or at its door.
  ghost predicate AtCorner(ball: Ball, corner: int, w: real, z: real, l: real) requires 0 <= corner < 4
  {
    var a, b := A(ball, corner), B(ball, corner);
    && 0.0 <= w <= z && CM.NotBack(a, b, w, z) && At(CM.Sum(a, b), w) >= -6.0 * K
    && ((At(CM.Front(a, b), w) > 0.0 && At(CM.Front(b, a), w) > 0.0 && At(CM.Sum(a, b), w) <= 14.0 * K)
      || (w == 0.0 && InCorner(ball, corner, 0.0, l) && (At(a, 0.0) < -4832.0 || At(b, 0.0) < -4832.0)))
  }

  lemma BothJaws(ball: Ball, corner: int, w: real, y: real, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && 0 <= corner < 4 && AtCorner(ball, corner, w, z, l) && w <= y <= z
    requires At(CM.Sum(A(ball, corner), B(ball, corner)), y) >= -6.0 * K
    ensures var a, b := A(ball, corner), B(ball, corner); (At(CM.Front(a, b), y) >= -l && At(CM.Front(b, a), y) >= -l) || (At(a, y) >= -4821.0 && At(b, y) >= -4821.0)
  {
    Earlier(ball, y, z);
    var a, b := A(ball, corner), B(ball, corner);
    var k1, c1, w1 := CornerSays(ball, corner, true, y);
    var k2, c2, w2 := CornerSays(ball, corner, false, y);
    CM.Jaws(a, b, w, y, l, k1, c1, w1, k2, c2, w2);
  }

  lemma InAndOut(ball: Ball, corner: int, s: real) requires 0 <= corner < 4
    ensures var a, b := A(ball, corner), B(ball, corner);
      At(CM.Front(a, b), s) == At(a, s) - At(b, s) + 8.0 * K && At(CM.Front(b, a), s) == At(b, s) - At(a, s) + 8.0 * K && At(CM.Sum(a, b), s) == At(a, s) + At(b, s)
  { var a, b := A(ball, corner), B(ball, corner); MixAt(1.0, a, -1.0, b, 8.0 * K, s); MixAt(1.0, b, -1.0, a, 8.0 * K, s); MixAt(1.0, a, 1.0, b, 0.0, s); }

  lemma FromCorner(ball: Ball, corner: int, w: real, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && 0 <= corner < 4 && AtCorner(ball, corner, w, z, l)
    ensures Good(ball, z, l)
  {
    var a, b := A(ball, corner), B(ball, corner);
    InAndOut(ball, corner, z); InAndOut(ball, corner, w);
    if At(CM.Sum(a, b), z) >= -6.0 * K {
      BothJaws(ball, corner, w, z, z, l);
      if At(CM.Front(a, b), z) >= -l && At(CM.Front(b, a), z) >= -l && At(CM.Sum(a, b), z) <= 20.0 * K { assert InCorner(ball, corner, z, l); }
      else { InsideByCorner(ball, corner, w, z); }
    } else {
      var y := Finds(CM.Sum(a, b), w, z, -6.0 * K);
      BothJaws(ball, corner, w, y, z, l);
      InAndOut(ball, corner, y);
      CM.Reached(At(a, y), At(b, y));
      assert false;
    }
  }
  lemma InsideByCorner(ball: Ball, corner: int, w: real, z: real)
    requires Table.SaneBall(ball) && 0 <= corner < 4 && 0.0 <= w <= z <= 1.0 && At(A(ball, corner), z) >= -4821.0 && At(B(ball, corner), z) >= -4821.0
    requires At(A(ball, corner), w) <= 15.0 * K && At(B(ball, corner), w) <= 15.0 * K
    ensures Inside(ball, z)
  { Near(ball, w, z); Places(ball, w); Places(ball, z); }

  // On from the moment w, in a side pocket's mouth or at its door.
  lemma BothHalves(ball: Ball, top: bool, w: real, y: real, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && AtSide(ball, top, w, l) && w <= y <= z && 0.0 <= At(E(ball, top), y) <= 14.5 * K
    ensures SM.Kept(P(ball, true), E(ball, top), y, l) && SM.Kept(P(ball, false), E(ball, top), y, l)
  {
    Earlier(ball, y, z);
    OneHalf(ball, top, true, w, y, l); OneHalf(ball, top, false, w, y, l);
  }
  lemma OneHalf(ball: Ball, top: bool, left: bool, w: real, y: real, l: real)
    requires Table.SaneBall(ball) && Unhindered(ball, y) && 5620.0 <= l <= 6700.0 && AtSide(ball, top, w, l) && w <= y && 0.0 <= At(E(ball, top), y) <= 14.5 * K
    ensures SM.Kept(P(ball, left), E(ball, top), y, l)
  {
    var p, e := P(ball, left), E(ball, top);
    var k1, c1, w1, k2, c2, w2 := SideSays(ball, top, left, y);
    SM.Four(p, e, 0.0); SM.Four(p, e, w);
    SM.Side(p, e, w, y, l, k1, c1, w1, k2, c2, w2);
  }
  ghost predicate AtSide(ball: Ball, top: bool, w: real, l: real)
  {
    var e := E(ball, top);
    || (w == 0.0 && 4832.0 < At(e, 0.0) && InSide(ball, top, 0.0, l))
    || (0.0 <= w && 252.0 * K + 1024.0 <= At(Across(ball), w) <= 291.0 * K - 1024.0 && AtP(ball, w) && 0.0 <= At(e, w) <= 4832.0 && (w == 0.0 || At(e, w) == 0.0))
  }
  ghost predicate AtP(ball: Ball, w: real) { At(P(ball, true), w) == At(Across(ball), w) - 263.0 * K && At(P(ball, false), w) == 280.0 * K - At(Across(ball), w) }

  lemma FromSide(ball: Ball, top: bool, w: real, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && AtSide(ball, top, w, l) && w <= z && At(E(ball, top), z) >= 0.0
    ensures Good(ball, z, l)
  {
    var e := E(ball, top);
    Places(ball, w); Places(ball, z);
    SM.Four(P(ball, true), e, w); SM.Four(P(ball, false), e, w);
    if At(e, z) <= 14.5 * K {
      BothHalves(ball, top, w, z, z, l);
      if Half(P(ball, true), e, z, l) && Half(P(ball, false), e, z, l) { assert InSide(ball, top, z, l); }
      else { Near(ball, w, z); assert Inside(ball, z); }
    } else {
      var y := Finds(e, w, z, 14.5 * K);
      BothHalves(ball, top, w, y, z, l);
      Places(ball, y); SM.Four(P(ball, true), e, y); SM.Four(P(ball, false), e, y);
      var p := At(P(ball, true), y);
      assert K - l <= p <= 16.0 * K + l;
      Aside(p);
      assert false;
    }
  }
  lemma Aside(p: real) requires K - 6700.0 <= p <= 16.0 * K + 6700.0 ensures TakenAside(p, 14.5 * K) { CM.HalfSquare(p - 9.0 * K, 8.0 * K + 6700.0); }

  // On from the moment w, when it is inside the long cushions.
  lemma FromInside(ball: Ball, w: real, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && 0.0 <= w <= z && (Within0(ball, w) || (w == 0.0 && StartsInside(ball)))
    ensures Good(ball, z, l)
  {
    if Inside(ball, z) { return; }
    var outAcross, top, t := AcrossOut(ball, w, z);
    var outDown, left, u := DownOut(ball, w, z);
    assert outAcross || outDown;
    Places(ball, w); Places(ball, z); Near(ball, w, z);
    if outAcross && (!outDown || t <= u) { ThroughAcross(ball, w, z, l, top, t, outDown, left, u); }
    else { ThroughDown(ball, w, z, l, left, u, outAcross, top, t); }
  }

  // Which of the lines above and below it gets behind, and when.
  ghost predicate Leaves(f: Line, w: real, z: real, t: real) { w <= t <= z && At(f, z) < -4821.0 && f.rate < 0.0 && -4832.0 <= At(f, t) <= 0.0 && (t == 0.0 || At(f, t) == 0.0) }
  lemma LeavesIt(f: Line, w: real, z: real, t: real)
    requires 0.0 <= w <= z && 0.0 <= t <= z && !In(f, z) && (At(f, w) >= 0.0 || (w == 0.0 && At(f, 0.0) >= -4832.0)) && (At(f, t) == 0.0 || (t == 0.0 && At(f, 0.0) <= 0.0 && At(f, 0.0) >= -4832.0))
    ensures Leaves(f, w, z, t)
  { Goes(f, w, z); if t < w { Falls(f, t, w); } }
  lemma Goes(f: Line, w: real, z: real)
    requires 0.0 <= w <= z && !In(f, z) && (At(f, w) >= 0.0 || (w == 0.0 && At(f, 0.0) >= -4832.0))
    ensures f.rate < 0.0 && At(f, z) < At(f, 0.0) && At(f, 0.0) >= -4832.0
  { if w == z { assert false; } Falls(f, w, z); Mid(f, 0.0, w, z); if 0.0 < z { Falls(f, 0.0, z); } }

  lemma AcrossOut(ball: Ball, w: real, z: real) returns (out: bool, top: bool, t: real)
    requires Table.SaneBall(ball) && Unhindered(ball, z) && 0.0 <= w <= z && (Within0(ball, w) || (w == 0.0 && StartsInside(ball)))
    ensures !out ==> In(B(ball, 0), z) && In(B(ball, 1), z)
    ensures out ==> Leaves(B(ball, if top then 0 else 1), w, z, t) && var x := At(Across(ball), t); x < 52.0 * K - 1024.0 || 252.0 * K + 1024.0 < x < 291.0 * K - 1024.0 || x > 496.0 * K + 1024.0
  {
    out, top, t := false, true, 0.0;
    if In(B(ball, 0), z) && In(B(ball, 1), z) { return; }
    out, top := true, !In(B(ball, 0), z);
    var b := B(ball, if top then 0 else 1);
    Goes(b, w, z);
    Places(ball, 0.0); Places(ball, z);
    t := OutAcross(ball, top, z);
    Places(ball, t);
    LeavesIt(b, w, z, t);
  }
  lemma DownOut(ball: Ball, w: real, z: real) returns (out: bool, left: bool, t: real)
    requires Table.SaneBall(ball) && Unhindered(ball, z) && 0.0 <= w <= z && (Within0(ball, w) || (w == 0.0 && StartsInside(ball)))
    ensures !out ==> In(A(ball, 0), z) && In(A(ball, 3), z)
    ensures out ==> Leaves(A(ball, if left then 0 else 3), w, z, t) && var y := At(GoesDown(ball), t); y < 52.0 * K - 1024.0 || y > 246.0 * K + 1024.0
  {
    out, left, t := false, true, 0.0;
    if In(A(ball, 0), z) && In(A(ball, 3), z) { return; }
    out, left := true, !In(A(ball, 0), z);
    var a := A(ball, if left then 0 else 3);
    Goes(a, w, z);
    t := OutDown(ball, left, z);
    LeavesIt(a, w, z, t);
  }

  // At t it is still in the line f, whether it leaves that later or not at all.
  lemma StillIn(f: Line, w: real, t: real, z: real, out: bool, u: real)
    requires 0.0 <= w <= t <= z && (At(f, w) >= 0.0 || (w == 0.0 && At(f, 0.0) >= -4832.0)) && (if out then Leaves(f, w, z, u) && t <= u else In(f, z))
    ensures At(f, t) >= -4832.0
  { if out { Mid(f, w, t, u); } else { Mid(f, w, t, z); Mid(f, 0.0, t, z); } }

  lemma AtItsDoor(ball: Ball, corner: int, w: real, t: real, z: real, l: real)
    requires 0 <= corner < 4 && 0.0 <= w <= t <= z && 5620.0 <= l
    requires -4832.0 <= At(A(ball, corner), t) <= 7.0 * K - 1024.0 && -4832.0 <= At(B(ball, corner), t) <= 7.0 * K - 1024.0
    requires (At(A(ball, corner), t) <= 0.0 && A(ball, corner).rate < 0.0) || (At(B(ball, corner), t) <= 0.0 && B(ball, corner).rate < 0.0)
    ensures AtCorner(ball, corner, t, z, l)
  {
    var a, b := A(ball, corner), B(ball, corner);
    InAndOut(ball, corner, t);
    forall s: real | t < s <= z ensures At(a, s) < 0.0 || At(b, s) < 0.0 { Falls(a, t, s); Falls(b, t, s); }
  }

  lemma ThroughAcross(ball: Ball, w: real, z: real, l: real, top: bool, t: real, outDown: bool, left: bool, u: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && 0.0 <= w <= z && (Within0(ball, w) || (w == 0.0 && StartsInside(ball)))
    requires Leaves(B(ball, if top then 0 else 1), w, z, t) && var x := At(Across(ball), t); x < 52.0 * K - 1024.0 || 252.0 * K + 1024.0 < x < 291.0 * K - 1024.0 || x > 496.0 * K + 1024.0
    requires if outDown then Leaves(A(ball, if left then 0 else 3), w, z, u) && t <= u else In(A(ball, 0), z) && In(A(ball, 3), z)
    ensures Good(ball, z, l)
  {
    var x := At(Across(ball), t);
    Places(ball, t); Places(ball, z);
    if x < 52.0 * K - 1024.0 {
      Near(ball, t, z);
      var corner := if top then 0 else 1;
      StillIn(A(ball, 0), w, t, z, outDown, u);
      assert A(ball, corner) == A(ball, 0);
      AtItsDoor(ball, corner, w, t, z, l);
      FromCorner(ball, corner, t, z, l);
    } else if x > 496.0 * K + 1024.0 {
      Near(ball, t, z);
      var corner := if top then 3 else 2;
      StillIn(A(ball, 3), w, t, z, outDown, u);
      assert A(ball, corner) == A(ball, 3) && B(ball, corner) == B(ball, if top then 0 else 1);
      AtItsDoor(ball, corner, w, t, z, l);
      FromCorner(ball, corner, t, z, l);
    } else {
      FromSide(ball, top, t, z, l);
    }
  }

  lemma ThroughDown(ball: Ball, w: real, z: real, l: real, left: bool, t: real, outAcross: bool, top: bool, u: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && 0.0 <= w <= z && (Within0(ball, w) || (w == 0.0 && StartsInside(ball)))
    requires Leaves(A(ball, if left then 0 else 3), w, z, t) && var y := At(GoesDown(ball), t); y < 52.0 * K - 1024.0 || y > 246.0 * K + 1024.0
    requires if outAcross then Leaves(B(ball, if top then 0 else 1), w, z, u) && t <= u else In(B(ball, 0), z) && In(B(ball, 1), z)
    ensures Good(ball, z, l)
  {
    Places(ball, t); Places(ball, z); Near(ball, t, z);
    var up := At(GoesDown(ball), t) < 52.0 * K - 1024.0;
    var corner := if up then (if left then 0 else 3) else (if left then 1 else 2);
    assert A(ball, corner) == A(ball, if left then 0 else 3) && B(ball, corner) == B(ball, if up then 0 else 1);
    StillIn(B(ball, if up then 0 else 1), w, t, z, outAcross, u);
    AtItsDoor(ball, corner, w, t, z, l);
    FromCorner(ball, corner, t, z, l);
  }

  // THE THEOREM for its way: from any good place to a good place.
  lemma StaysGood(ball: Ball, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && Good(ball, 0.0, l)
    ensures Good(ball, z, l)
  {
    Places(ball, 0.0); Places(ball, z);
    if StartsInside(ball) { FromInside(ball, 0.0, z, l); return; }
    assert !Inside(ball, 0.0);
    if InSide(ball, true, 0.0, l) { OutOfSide(ball, true, z, l); return; }
    if InSide(ball, false, 0.0, l) { OutOfSide(ball, false, z, l); return; }
    var corner :| 0 <= corner < 4 && InCorner(ball, corner, 0.0, l);
    OutOfCorner(ball, corner, z, l);
  }
  lemma OutOfSide(ball: Ball, top: bool, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && InSide(ball, top, 0.0, l) && !StartsInside(ball)
    ensures Good(ball, z, l)
  {
    var e := E(ball, top);
    Places(ball, 0.0); Places(ball, z);
    SM.Four(P(ball, true), e, 0.0); SM.Four(P(ball, false), e, 0.0);
    assert At(e, 0.0) > 4832.0;
    if At(e, z) >= 0.0 { FromSide(ball, top, 0.0, z, l); return; }
    var y := Finds(e, 0.0, z, 0.0);
    Near(ball, 0.0, y); Places(ball, y);
    FromInside(ball, y, z, l);
  }
  lemma OutOfCorner(ball: Ball, corner: int, z: real, l: real)
    requires Table.SaneBall(ball) && Ready(ball, z, l) && 0 <= corner < 4 && InCorner(ball, corner, 0.0, l) && !StartsInside(ball)
    ensures Good(ball, z, l)
  {
    var a, b := A(ball, corner), B(ball, corner);
    InAndOut(ball, corner, 0.0); Places(ball, 0.0);
    assert At(a, 0.0) < -4832.0 || At(b, 0.0) < -4832.0;
    if s: real :| 0.0 < s <= z && At(a, s) >= 0.0 && At(b, s) >= 0.0 {
      Near(ball, 0.0, s); Places(ball, s);
      FromInside(ball, s, z, l);
    } else {
      assert CM.NotBack(a, b, 0.0, z);
      FromCorner(ball, corner, 0.0, z, l);
    }
  }
}
