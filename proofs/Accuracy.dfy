include "Reports.dfy"

// How close the game's whole-number sums come to the exact ones. Exact lengths are real numbers: L is the length of (x, y)
// if L >= 0 and L * L == x * x + y * y. Speeds are in 65536ths of a pixel a tick.

module Exactly {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Fix
  import Vectors

  predicate IsLength(L: real, v: Vec) { L >= 0.0 && L * L == (v.X as int * v.X as int + v.Y as int * v.Y as int) as real }

  lemma RealMono(a: real, b: real, m: real) requires a <= b && m >= 0.0 ensures a * m <= b * m {}
  lemma RealSquares(a: real, b: real) requires a >= 0.0 && b >= 0.0 && a * a <= b * b ensures a <= b { if a > b { RealMono(b, a, b); RealLess(b, a, a); } }
  lemma RealLess(a: real, b: real, m: real) requires a < b && m > 0.0 ensures a * m < b * m {}
  lemma Whole(a: int, b: int) ensures (a * b) as real == a as real * b as real {}

  // A length is never over, and under by less than 1/180 px; by less than 1/255 px once it is half a pixel.
  lemma LengthIsClose(v: Vec, L: real)
    requires Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && IsLength(L, v)
    ensures var l := Vectors.Length(v) as int; l as real <= L < l as real + 363.0 && (l >= 32768 ==> L < l as real + 257.0)
  {
    var x, y, l := v.X as int, v.Y as int, Vectors.Length(v) as int;
    var n := x * x / Unit + y * y / Unit;
    var r := l / 256;
    ProductWithin(x, x, 0x1000_0000, 0x1000_0000); ProductWithin(y, y, 0x1000_0000, 0x1000_0000);
    assert Vectors.Norm(v) as int == n by { reveal Fix.Times64(); }
    assert n < 0x400_0000_0000;
    assert IsRoot(r, n);
    LengthIsUnder(x, y, l);
    assert (l + 256) * (l + 256) == Unit * ((r + 1) * (r + 1));
    var far := x * x + y * y;
    assert l * l <= far < (l + 256) * (l + 256) + Unit;
    Whole(l, l);
    assert (l * l) as real <= far as real;
    assert L * L == far as real;
    WholeUnder(l, far, L);
    Under(l, far, L, 363);
    if l >= 32768 { Under(l, far, L, 257); }
  }
  lemma WholeUnder(l: int, far: int, L: real) requires 0 <= l && l * l <= far && L >= 0.0 && L * L == far as real ensures l as real <= L
  { Whole(l, l); var a := l as real; assert a * a <= L * L; RealSquares(a, L); }
  lemma Under(l: int, far: int, L: real, more: int)
    requires 0 <= l && far < (l + 256) * (l + 256) + Unit && L >= 0.0 && L * L == far as real && (more == 363 || (more == 257 && l >= 32768))
    ensures L < l as real + more as real
  {
    var m := l + more;
    assert m * m == (l + 256) * (l + 256) + 2 * (more - 256) * (l + 256) + (more - 256) * (more - 256);
    assert far < m * m;
    Whole(m, m);
    if L >= m as real { RealMono(m as real, L, m as real); RealMono(m as real, L, L); assert false; }
  }

  lemma SideIsShorter(v: Vec, L: real) requires IsLength(L, v) ensures Size(v.X) as real <= L && Size(v.Y) as real <= L
  {
    var x, y := v.X as int, v.Y as int;
    assert Size(x) * Size(x) == x * x && Size(y) * Size(y) == y * y;
    Whole(Size(x), Size(x)); Whole(Size(y), Size(y));
    assert y * y >= 0 && x * x >= 0;
    RealSquares(Size(x) as real, L); RealSquares(Size(y) as real, L);
  }

  // x over l, times m: within m / 65536 + 1 of x * m / l, and no longer than x if m <= l.
  lemma ScaledIsClose(x: int, l: int, m: int)
    requires 0 < l && 0 <= m
    ensures var t := Cut(x * Unit, l) * m / Unit; Size(t * l - x * m) * Unit <= l * (m + Unit) && (m <= l ==> Size(t) <= Size(x))
  {
    var q := Cut(x * Unit, l);
    CutBounds(x * Unit, l);
    var t := q * m / Unit;
    assert Size(x * Unit) == Size(x) * Unit;
    assert Size(q * l - x * Unit) <= l by {
      assert Size(q) * l <= Size(x) * Unit < Size(q) * l + l by { assert (Size(q) + 1) * l == Size(q) * l + l; }
      if x >= 0 { assert q >= 0; } else { assert q <= 0; assert q * l == -(Size(q) * l); }
    }
    ProductWithin(q * l - x * Unit, m, l, m);
    assert (q * l - x * Unit) * m == q * m * l - x * m * Unit by { assert q * l * m == q * m * l; assert x * Unit * m == x * m * Unit; }
    var rest := q * m - t * Unit;
    assert 0 <= rest < Unit;
    ProductWithin(rest, l, Unit, l);
    assert t * l * Unit == q * m * l - rest * l by { assert t * Unit * l == t * l * Unit; }
    assert (t * l - x * m) * Unit == (q * m * l - x * m * Unit) - rest * l;
    assert Size(t * l - x * m) * Unit == Size((t * l - x * m) * Unit);
    assert l * (m + Unit) == l * m + Unit * l;
    if m <= l {
      Mono(m, l, Size(q));
      assert Size(q * m) == Size(q) * m;
      assert Size(q) * m <= Size(q) * l <= Size(x) * Unit;
      DownWithin(q * m, Size(x));
    }
  }

  // What is exactly left of v along one side when its length L is cut by a: nothing if it isn't that long.
  function Slower(x: int, L: real, a: int): real requires a >= 0 { if L <= a as real || L == 0.0 then 0.0 else x as real * (L - a as real) / L }

  // m / l against (L - a) / L, for m = l - a.
  predicate Among(x: real, most: real) { -most <= x <= most }
  lemma TwoLengths(d: real, most: real, here: real, there: real, x: int, l: int, L: real, a: int, gap: real)
    requires d == here - there && most == gap * a as real
    requires 0 <= a < l && l as real <= L < l as real + gap && Size(x) as real <= L && 0.0 <= gap && here == x as real * (l - a) as real / l as real && there == Slower(x, L, a)
    ensures Among(d * l as real, most)
  {
    var X, l', a' := x as real, l as real, a as real;
    assert (l - a) as real == l' - a';
    assert here * l' == X * (l' - a');
    var part := X / L;
    PartIsSmall(X, L);
    Times(X, L - a', L);
    assert there == part * (L - a');
    assert X == part * L;
    Expand(part, L, l', a');
    var off := part * (l' - L) * a';
    calc {
      d * l';
      == { Taken(here, there, l'); } here * l' - there * l';
      == part * L * (l' - a') - part * (L - a') * l';
      == off;
    }
    Capped3(part, l' - L, a', gap);
    assert Among(off, gap * a');
  }
  lemma Times(a: real, b: real, L: real) requires L > 0.0 ensures a * b / L == a / L * b {}
  lemma Taken(a: real, b: real, l: real) ensures (a - b) * l == a * l - b * l {}
  lemma PartIsSmall(x: real, L: real) requires L > 0.0 && -L <= x <= L ensures -1.0 <= x / L <= 1.0 {}
  lemma Expand(p: real, L: real, l: real, a: real) ensures p * L * (l - a) - p * (L - a) * l == p * (l - L) * a
  { assert p * L * (l - a) == p * L * l - p * L * a; assert p * (L - a) * l == p * L * l - p * a * l; assert p * (l - L) * a == p * l * a - p * L * a; assert p * a * l == p * l * a; }
  lemma NegateFirst(p: real, d: real) ensures (-p) * d == -(p * d) {}
  lemma Negate(p: real, d: real) ensures p * (-d) == -(p * d) {}
  lemma PartOfIt(p: real, d: real) requires -1.0 <= p <= 1.0 && d >= 0.0 ensures Among(p * d, d) { RealMono(p, 1.0, d); RealMono(-p, 1.0, d); NegateFirst(p, d); }
  lemma Capped3(p: real, d: real, a: real, gap: real) requires -1.0 <= p <= 1.0 && -gap <= d <= 0.0 && a >= 0.0 && gap >= 0.0 ensures Among(p * d * a, gap * a)
  {
    PartOfIt(p, -d);
    Negate(p, d);
    var off := p * d;
    assert off == -(p * (-d));
    assert -d <= gap;
    assert off <= gap;
    assert -off <= gap;
    RealMono(off, gap, a);
    RealMono(-off, gap, a);
    NegateFirst(off, a);
  }

  // A side of a vector shortened by a: within e of exact, where e is the rounding and what the length was out by.
  lemma ShortenIsClose(v: Vec, L: real, a: int32)
    requires Within(v.X, 0x80_0000) && Within(v.Y, 0x80_0000) && IsLength(L, v) && 0 <= a <= Unit
    ensures var w := Vectors.Shorten(v, a); Size(w.X) <= Size(v.X) && Size(w.Y) <= Size(v.Y)
    ensures a <= 20000 ==> var w := Vectors.Shorten(v, a); Near(w.X, Slower(v.X, L, a), 512.0) && Near(w.Y, Slower(v.Y, L, a), 512.0)
  {
    LengthIsClose(v, L);
    SideIsShorter(v, L);
    var l := Vectors.Length(v);
    if l <= a {
      if L > a as real { Remains(v.X, L, a); Remains(v.Y, L, a); }
    } else {
      OneSide(v.X, l, L, a);
      OneSide(v.Y, l, L, a);
      reveal Fix.Over(), Fix.Times();
      CutWithin(v.X * Unit, l, 2 * Unit); CutWithin(v.Y * Unit, l, 2 * Unit);
    }
  }
  predicate Near(x: int, exact: real, e: real) { -e <= x as real - exact <= e }

  lemma Remains(x: int, L: real, a: int) requires a >= 0 && a as real < L < a as real + 363.0 && Size(x) as real <= L ensures -363.0 <= Slower(x, L, a) <= 363.0
  {
    PartIsSmall(x as real, L);
    var part := x as real / L;
    Times(x as real, L - a as real, L);
    assert Slower(x, L, a) == part * (L - a as real);
    PartOfFew(part, L - a as real, 363.0);
  }

  lemma OneSide(x: int, l: int, L: real, a: int)
    requires 0 <= a < l <= 0x100_0000 && l as real <= L < l as real + 363.0 && (l >= 32768 ==> L < l as real + 257.0) && Size(x) as real <= L
    ensures var t := Cut(x * Unit, l) * (l - a) / Unit; Size(t) <= Size(x) && (a <= 20000 ==> Near(t, Slower(x, L, a), 512.0))
  {
    var m := l - a;
    var t := Cut(x * Unit, l) * m / Unit;
    ScaledIsClose(x, l, m);
    if a <= 20000 {
      var here := x as real * m as real / l as real;
      var there := Slower(x, L, a);
      if l >= 32768 { Long(here, there, x, l, L, a); FromWhole(t, x, l, m); }
      else { Short(here, there, x, l, L, a); FromWholeSmall(t, x, l, m); }
    }
  }
  lemma Long(here: real, there: real, x: int, l: int, L: real, a: int)
    requires 0 <= a < l && 32768 <= l && a <= 20000 && l as real <= L < l as real + 257.0 && Size(x) as real <= L && here == x as real * (l - a) as real / l as real && there == Slower(x, L, a)
    ensures Among(here - there, 157.0)
  {
    var d, most := here - there, 257.0 * a as real;
    TwoLengths(d, most, here, there, x, l, L, a, 257.0);
    Fits257(a, l);
    Settle(d, l as real, most, 157.0);
  }
  lemma Short(here: real, there: real, x: int, l: int, L: real, a: int)
    requires 0 <= a < l && l as real <= L < l as real + 363.0 && Size(x) as real <= L && here == x as real * (l - a) as real / l as real && there == Slower(x, L, a)
    ensures Among(here - there, 363.0)
  {
    var d, most := here - there, 363.0 * a as real;
    TwoLengths(d, most, here, there, x, l, L, a, 363.0);
    Fits363(a, l);
    Settle(d, l as real, most, 363.0);
  }
  lemma Settle(d: real, l: real, most: real, e: real) requires l > 0.0 && Among(d * l, most) && most <= e * l ensures Among(d, e) { Divide(d, e, l); }
  lemma PartOfFew(p: real, d: real, most: real) requires -1.0 <= p <= 1.0 && 0.0 <= d <= most ensures -most <= p * d <= most { PartOfIt(p, d); }
  lemma Fits257(a: int, l: int) requires 0 <= a <= 20000 && 32768 <= l ensures 257.0 * a as real <= 157.0 * l as real {}
  lemma Fits363(a: int, l: int) requires 0 <= a <= l ensures 363.0 * a as real <= 363.0 * l as real {}
  lemma Divide(d: real, e: real, l: real) requires l > 0.0 && Among(d * l, e * l) ensures Among(d, e)
  { if d > e { RealLess(e, d, l); assert false; } if -d > e { RealLess(e, -d, l); NegateFirst(d, l); assert false; } }

  lemma FromWhole(t: int, x: int, l: int, m: int)
    requires 0 < l && 0 <= m <= 0x100_0000 && Size(t * l - x * m) * Unit <= l * (m + Unit)
    ensures Near(t, x as real * m as real / l as real, 257.0)
  {
    ScaleDown(t, x, l, m, 257);
  }
  lemma FromWholeSmall(t: int, x: int, l: int, m: int)
    requires 0 < l && 0 <= m <= 32768 && Size(t * l - x * m) * Unit <= l * (m + Unit)
    ensures Near(t, x as real * m as real / l as real, 2.0)
  { ScaleDown(t, x, l, m, 2); }
  lemma ScaleDown(t: int, x: int, l: int, m: int, k: int)
    requires 0 < l && 0 <= m && m + Unit <= k * Unit && Size(t * l - x * m) * Unit <= l * (m + Unit)
    ensures Near(t, x as real * m as real / l as real, k as real)
  {
    Mono(m + Unit, k * Unit, l);
    assert l * (k * Unit) == k * l * Unit;
    var d := t * l - x * m;
    assert Size(d) <= k * l;
    var here := x as real * m as real / l as real;
    Whole(t, l); Whole(x, m); Whole(k, l);
    assert here * l as real == x as real * m as real;
    assert (t as real - here) * l as real == d as real;
    Divide(t as real - here, k as real, l as real);
  }
}

// T30, one tick of friction on a rolling ball: it keeps to its line and is slower by the friction, to 1/128 px a tick.
module ARollingBall {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import Friction
  import Vectors

  lemma SlowsByTheFriction(ball: Motion, slide: Slide, L: real)
    requires Friction.Sound(ball) && Friction.SoundSlide(slide) && !ball.Sliding && IsLength(L, ball.Velocity)
    ensures var after := Friction.Tick(ball, slide).0;
      Near(after.Velocity.X, Slower(ball.Velocity.X, L, Friction.Rotation), 512.0) && Near(after.Velocity.Y, Slower(ball.Velocity.Y, L, Friction.Rotation), 512.0)
      && Size(after.Velocity.X) <= Size(ball.Velocity.X) && Size(after.Velocity.Y) <= Size(ball.Velocity.Y)
      && !after.Sliding && (Friction.IsGoing(ball) ==> after.Roll == after.Velocity)
  {
    if Friction.IsGoing(ball) { ShortenIsClose(ball.Velocity, L, Friction.Rotation); }
    else { assert IsNone(ball.Velocity); Nothing(L, Friction.Rotation); }
  }
  predicate IsNone(v: Vec) { v.X == 0 && v.Y == 0 }
  lemma Nothing(L: real, a: int) requires a >= 0 ensures Slower(0, L, a) == 0.0 {}
}

// T30: between contacts a ball covers the distance its speed gives, to 1/65536 px for each part the tick is cut into, and
// nothing else about it changes until the tick's friction.
module OnlyFriction {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened TheShotsReport
  import Bounces
  import CushionTables
  import Fix
  import Friction
  import Pockets
  import Table
  import Vectors

  // How far one part of a tick takes a ball along one side, rounded down.
  predicate Covers(from: int, to: int, speed: int, time: int, parts: int) { 0 <= speed * time - (to - from) * Unit <= parts * Unit }

  lemma GoneCovers(ball: Ball, step: int32)
    requires Table.SaneBall(ball) && 0 <= step <= Unit && Table.IsInPlay(Table.Gone(ball, step))
    ensures var after := Table.Gone(ball, step); after == ball.(Place := after.Place) && Covers(ball.Place.X, after.Place.X, ball.Motion.Velocity.X, step, 1) && Covers(ball.Place.Y, after.Place.Y, ball.Motion.Velocity.Y, step, 1)
  {
    reveal Fix.Times();
    if !Vectors.IsZero(ball.Motion.Velocity) { Down(ball.Motion.Velocity.X, step); Down(ball.Motion.Velocity.Y, step); }
  }
  lemma Down(v: int, t: int) ensures 0 <= v * t - v * t / Unit * Unit < Unit {}

  // The guards leave this ball alone (they never act unless it, or one it is with, would be off the table or too far into another).
  ghost predicate LeftAlone(balls: Balls, left: int32, i: int) requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && 0 <= i < Table.Count
  { var moved := Table.Move(balls, Table.First(balls, left).Time); Table.Guard(balls, moved).1[i] == moved[i] }

  predicate Involves(contact: Contact, i: int) { contact.Ball == i || (contact.Kind == ContactKind.Ball && contact.Other == i) }
  predicate NoneInvolves(seen: seq<Contact>, i: int) { forall k :: 0 <= k < |seen| ==> !Involves(seen[k], i) }

  lemma NotLast(seen: seq<Contact>, last: Contact, i: int) requires NoneInvolves(seen + [last], i) ensures !Involves(last, i) { assert (seen + [last])[|seen|] == last; }

  // One part of the tick.
  lemma {:isolate_assertions} StepLeaves(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= logged <= Table.LogSize
    requires 0 <= i < Table.Count && NoneInvolves(StepLog(balls, left), i)
    ensures Table.Step(balls, boost, log, logged, left).1[i] == Table.Guard(balls, Table.Move(balls, Table.First(balls, left).Time)).1[i]
    ensures Table.Step(balls, boost, log, logged, left).0 == left - Table.First(balls, left).Time
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    var (next, count) := Table.LogPotted(balls, after, log, logged);
    FirstIsResolvable(balls, left);
    StepLogUnfolds(balls, left);
    StepUnfolds(balls, boost, log, logged, left);
    if !held && Table.Stands(after, first.Contact) {
      NotLast(Dropped(balls, after, 0), first.Contact, i);
      ResolveLeaves(after, boost, first.Contact, i);
    }
  }

  lemma NotDropped(before: Balls, after: Balls, i: int, tail: seq<Contact>)
    requires 0 <= i < Table.Count && Table.IsInPlay(before[i]) && NoneInvolves(Dropped(before, after, 0) + tail, i)
    ensures Table.IsInPlay(after[i])
  {
    if !Table.IsInPlay(after[i]) {
      IsDropped(before, after, 0, i);
      var dropped := Dropped(before, after, 0);
      var k :| 0 <= k < |dropped| && dropped[k].Ball == i;
      assert (dropped + tail)[k] == dropped[k];
      assert Involves((dropped + tail)[k], i);
      assert false;
    }
  }

  lemma StaysOnTable(balls: Balls, left: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && 0 <= i < Table.Count && Table.IsInPlay(balls[i]) && NoneInvolves(StepLog(balls, left), i)
    ensures Table.IsInPlay(Table.Guard(balls, Table.Move(balls, Table.First(balls, left).Time)).1[i])
  {
    FirstIsResolvable(balls, left);
    StepLogUnfolds(balls, left);
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    NotDropped(balls, after, i, ContactLogged(after, first.Contact));
  }

  lemma AStep(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= logged <= Table.LogSize
    requires 0 <= i < Table.Count && Table.IsInPlay(balls[i]) && LeftAlone(balls, left, i) && NoneInvolves(StepLog(balls, left), i)
    ensures var time := Table.First(balls, left).Time; var after := Table.Step(balls, boost, log, logged, left).1[i];
      after == balls[i].(Place := after.Place)
      && Covers(balls[i].Place.X, after.Place.X, balls[i].Motion.Velocity.X, time, 1) && Covers(balls[i].Place.Y, after.Place.Y, balls[i].Motion.Velocity.Y, time, 1)
  {
    var time := Table.First(balls, left).Time;
    StepLeaves(balls, boost, log, logged, left, i);
    StaysOnTable(balls, left, i);
    var moved := Table.Move(balls, time);
    assert moved[i] == Table.Gone(balls[i], time);
    GoneCovers(balls[i], time);
  }

  lemma IsDropped(before: Balls, after: Balls, ball: nat, i: int)
    requires ball <= i < Table.Count && Table.IsInPlay(before[i]) && !Table.IsInPlay(after[i])
    ensures exists k :: 0 <= k < |Dropped(before, after, ball)| && Dropped(before, after, ball)[k].Ball == i
    decreases Table.Count - ball
  {
    var all := Dropped(before, after, ball);
    if ball == i { assert all[0].Ball == i; }
    else {
      IsDropped(before, after, ball + 1, i);
      var rest := Dropped(before, after, ball + 1);
      var k :| 0 <= k < |rest| && rest[k].Ball == i;
      assert all[|all| - |rest| + k] == rest[k];
    }
  }

  lemma ResolveLeaves(balls: Balls, boost: Boost, contact: Contact, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && Resolvable(contact) && Table.Stands(balls, contact) && 0 <= i < Table.Count && !Involves(contact, i)
    ensures Table.Resolve(balls, boost, contact).0[i] == balls[i]
  {}

  // The whole tick: this ball's part of it, when nothing touches it and the guards leave it alone.
  ghost predicate {:isolate_assertions} Undisturbed(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= i < Table.Count
    decreases Table.MostContacts - steps
  {
    steps < Table.MostContacts && left > 0 ==>
      LeftAlone(balls, left, i) && NoneInvolves(StepLog(balls, left), i)
      && var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left); Undisturbed(after, next, blank, rest, steps + 1, i)
  }

  // How many parts the tick was cut into, and how much of it was left when they ran out (none, but for a pile-up of 256).
  ghost function {:isolate_assertions} Parts(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32): (result: (nat, int))
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    ensures result.0 <= Table.MostContacts - steps && 0 <= result.1 <= left
    decreases Table.MostContacts - steps
  {
    if steps < Table.MostContacts && left > 0 then
      var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
      var (more, over) := Parts(after, next, blank, rest, steps + 1); (more + 1, over)
    else (0, left)
  }

  // What the tick does to this ball, in a predicate that the steps can be joined by.
  opaque predicate Travels(before: Ball, after: Ball, time: int, parts: int)
  {
    after == before.(Place := after.Place)
    && Covers(before.Place.X, after.Place.X, before.Motion.Velocity.X, time, parts) && Covers(before.Place.Y, after.Place.Y, before.Motion.Velocity.Y, time, parts)
  }
  lemma Further(a: Ball, b: Ball, c: Ball, s: int, t: int, m: int)
    requires Travels(a, b, s, 1) && Travels(b, c, t, m)
    ensures Travels(a, c, s + t, m + 1)
  {
    reveal Travels;
    Sum(a.Motion.Velocity.X, s, t); Sum(a.Motion.Velocity.Y, s, t);
  }
  lemma Sum(v: int, s: int, t: int) ensures v * (s + t) == v * s + v * t {}
  lemma NoTime(a: Ball) ensures Travels(a, a, 0, 0) { reveal Travels; }

  // The balls just before the tick's friction.
  ghost function {:isolate_assertions} Unslowed(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    ensures Table.AllSane(result)
    decreases Table.MostContacts - steps
  {
    if steps < Table.MostContacts && left > 0 then
      var next := Table.Step(balls, boost, blank, 0, left); Unslowed(next.1, next.2, blank, next.0, steps + 1)
    else balls
  }

  lemma {:isolate_assertions} TickSlowsThem(balls: Balls, boost: Boost, blank: ContactLog, log: ContactLog, logged: int32, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= logged <= Table.LogSize
    ensures Table.Tick_Loop1(balls, boost, log, logged, left, steps).0 == Table.Slow(Unslowed(balls, boost, blank, left, steps))
    decreases Table.MostContacts - steps
  {
    if steps < Table.MostContacts && left > 0 {
      var next := Table.Step(balls, boost, log, logged, left);
      StepIgnoresLog(balls, boost, log, blank, logged, 0, left);
      TickSlowsThem(next.1, next.2, blank, next.3, next.4, next.0, steps + 1);
      assert Table.Tick_Loop1(balls, boost, log, logged, left, steps) == Table.Tick_Loop1(next.1, next.2, next.3, next.4, next.0, steps + 1);
    }
  }

  lemma TheStep(balls: Balls, boost: Boost, log: ContactLog, left: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit
    requires 0 <= i < Table.Count && Table.IsInPlay(balls[i]) && LeftAlone(balls, left, i) && NoneInvolves(StepLog(balls, left), i)
    ensures var next := Table.Step(balls, boost, log, 0, left); Travels(balls[i], next.1[i], left - next.0, 1) && Table.IsInPlay(next.1[i])
  {
    AStep(balls, boost, log, 0, left, i);
    StepLeaves(balls, boost, log, 0, left, i);
    var next := Table.Step(balls, boost, log, 0, left);
    var before, after := balls[i], next.1[i];
    hide *;
    reveal Travels, Table.IsInPlay;
  }

  // One step of each of those, by itself.
  lemma {:isolate_assertions} UnslowedStep(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && steps < Table.MostContacts && left > 0
    ensures var next := Table.Step(balls, boost, blank, 0, left); Unslowed(balls, boost, blank, left, steps) == Unslowed(next.1, next.2, blank, next.0, steps + 1)
  { assert Table.LogSize == 272; hide *; reveal Unslowed; }
  lemma {:isolate_assertions} PartsStep(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && steps < Table.MostContacts && left > 0
    ensures var next := Table.Step(balls, boost, blank, 0, left); var parts := Parts(next.1, next.2, blank, next.0, steps + 1); Parts(balls, boost, blank, left, steps) == (parts.0 + 1, parts.1)
  { assert Table.LogSize == 272; hide *; reveal Parts; }
  lemma {:isolate_assertions} UndisturbedStep(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && steps < Table.MostContacts && left > 0 && 0 <= i < Table.Count && Undisturbed(balls, boost, blank, left, steps, i)
    ensures var next := Table.Step(balls, boost, blank, 0, left); LeftAlone(balls, left, i) && NoneInvolves(StepLog(balls, left), i) && Undisturbed(next.1, next.2, blank, next.0, steps + 1, i)
  { assert Table.LogSize == 272; hide *; reveal Undisturbed; }
  lemma AtTheEnd(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && !(steps < Table.MostContacts && left > 0)
    ensures Unslowed(balls, boost, blank, left, steps) == balls && Parts(balls, boost, blank, left, steps) == (0, left as int)
  { hide *; reveal Unslowed, Parts; }

  lemma {:isolate_assertions} TickCovers(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    requires 0 <= i < Table.Count && Table.IsInPlay(balls[i]) && Undisturbed(balls, boost, blank, left, steps, i)
    ensures var parts := Parts(balls, boost, blank, left, steps); Travels(balls[i], Unslowed(balls, boost, blank, left, steps)[i], left - parts.1, parts.0)
    decreases Table.MostContacts - steps
  {
    assert Table.Count == 16 && Table.LogSize == 272;
    hide *;
    if steps < Table.MostContacts && left > 0 {
      var next := Table.Step(balls, boost, blank, 0, left);
      UnslowedStep(balls, boost, blank, left, steps);
      PartsStep(balls, boost, blank, left, steps);
      UndisturbedStep(balls, boost, blank, left, steps, i);
      TheStep(balls, boost, blank, left, i);
      TickCovers(next.1, next.2, blank, next.0, steps + 1, i);
      var parts := Parts(next.1, next.2, blank, next.0, steps + 1);
      Further(balls[i], next.1[i], Unslowed(next.1, next.2, blank, next.0, steps + 1)[i], left - next.0, next.0 - parts.1, parts.0);
    } else { AtTheEnd(balls, boost, blank, left, steps); NoTime(balls[i]); }
  }

  // THE THEOREM: a ball nothing touches in a tick goes as far as its speed says, then friction acts on it once.
  lemma GoesAsFarAsItsSpeed(balls: Balls, boost: Boost, log: ContactLog, i: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= i < Table.Count && Table.IsInPlay(balls[i]) && Undisturbed(balls, boost, log, Unit, 0, i)
    ensures var parts := Parts(balls, boost, log, Unit, 0); var after := Table.Tick(balls, boost, log, 0).0[i]; var slowed := Friction.Tick(balls[i].Motion, balls[i].Slide);
      after.Pocket == balls[i].Pocket && after.Motion == slowed.0 && after.Slide == slowed.1
      && Covers(balls[i].Place.X, after.Place.X, balls[i].Motion.Velocity.X, Unit - parts.1, parts.0) && Covers(balls[i].Place.Y, after.Place.Y, balls[i].Motion.Velocity.Y, Unit - parts.1, parts.0)
  {
    TickCovers(balls, boost, log, Unit, 0, i);
    TickSlowsThem(balls, boost, log, log, 0, Unit, 0);
    var amid := Unslowed(balls, boost, log, Unit, 0);
    assert Table.Tick(balls, boost, log, 0) == Table.Tick_Loop1(balls, boost, log, 0, Unit, 0);
    var before, after := balls[i], amid[i];
    assert Table.Slow(amid)[i] == Table.Slowed(after);
    hide *;
    reveal Travels, Table.Slowed, Table.IsInPlay;
  }
}

// T29: a struck ball leaves directly away from the cue's tip, at the speed the strike's formula gives, to 1/64 px a tick and
// 1/256 of it.
module TheStrike {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import Fix
  import Friction
  import Strike
  import Vectors

  // The formula: a pull of `power` gives power * 30 * 65 / 10289 (0.0010 / 0.157, as the game has them), times the root of
  // 1 - part^2 for a tip that is `part` of the way from the middle of the ball to its edge.
  opaque function FullSpeed(power: int): real { (power * 1950) as real / 10289.0 }
  predicate IsShare(share: real, part: int) { 0.0 <= share && share * share == (Unit * Unit - part * part) as real }

  lemma ShareIsClose(part: int32, share: real)
    requires 0 <= part <= Unit && IsShare(share, part)
    ensures Near(Strike.Share(part), share, 256.0)
  {
    ProductWithin(part, part, Unit, Unit);
    var square := part as int * part as int;
    var value := Unit - square / Unit;
    var got := Strike.Share(part) as int;
    var r := got / 256;
    assert Fix.Times(part, part) as int == square / Unit by { reveal Fix.Times(); }
    if value > 0 { RootOfShare(square, r, share); }
    else { assert square / Unit == Unit; assert square == Unit * Unit; assert share * share == 0.0; if share > 0.0 { RealLess(0.0, share, share); } }
  }
  lemma RootOfShare(square: int, r: int, share: real)
    requires 0 <= square <= Unit * Unit && IsRoot(r, Unit - square / Unit) && 0.0 <= share && share * share == (Unit * Unit - square) as real
    ensures Near(256 * r, share, 256.0)
  {
    var value := Unit - square / Unit;
    var far := Unit * Unit - square;
    assert far <= value * Unit < far + Unit;
    var got := 256 * r;
    assert got * got == Unit * (r * r);
    assert (got + 256) * (got + 256) == Unit * ((r + 1) * (r + 1));
    assert got * got < far + Unit;
    assert far <= (got + 256) * (got + 256);
    Whole(got, got); Whole(got + 256, got + 256);
    var g := got as real;
    assert (got + 256) as real == g + 256.0;
    assert share * share <= (g + 256.0) * (g + 256.0);
    RealSquares(share, g + 256.0);
    assert g * g <= share * share + 65536.0;
    Longer(share);
    RealSquares(g, share + 256.0);
  }
  lemma Longer(share: real) requires share >= 0.0 ensures share * share + 65536.0 <= (share + 256.0) * (share + 256.0) { assert (share + 256.0) * (share + 256.0) == share * share + 512.0 * share + 65536.0; }

  // A tip in the middle: at most 8 / 65536 px a tick under the formula, and never over.
  function Base(power: int32): int requires 0 < power <= Strike.LongestPull { Strike.Speed(power, 0) as int }
  lemma BaseIsClose(power: int32)
    requires 0 < power <= Strike.LongestPull
    ensures 0 <= Base(power) <= 36 * Unit && FullSpeed(power) - 8.0 <= Base(power) as real <= FullSpeed(power)
  {
    var whole := power as int * 1950;
    var cut := whole / Unit;
    reveal FullSpeed;
    var got := Base(power);
    assert got * 10289 <= cut * Unit < got * 10289 + 10289;
    assert cut * Unit <= whole < cut * Unit + Unit;
    assert got * 10289 <= whole < (got + 8) * 10289;
    Divided(whole, 10289, got, 8);
  }
  lemma Divided(whole: int, d: int, got: int, slack: int) requires d > 0 && got * d <= whole < (got + slack) * d ensures whole as real / d as real - slack as real <= got as real <= whole as real / d as real
  {
    var q, D := whole as real / d as real, d as real;
    assert q * D == whole as real;
    Whole(got, d); Whole(got + slack, d);
    if got as real > q { RealLess(q, got as real, D); assert false; }
    if (got + slack) as real < q { RealLess((got + slack) as real, q, D); assert false; }
  }

  // The speed itself, for a tip anywhere on the ball.
  opaque function ExactSpeed(power: int, share: real): real { FullSpeed(power) * share / 65536.0 }

  lemma SpeedIsClose(power: int32, part: int32, share: real)
    requires 0 < power <= Strike.LongestPull && 0 <= part <= Unit && IsShare(share, part)
    ensures 0.0 <= FullSpeed(power) && Near(Strike.Speed(power, part), ExactSpeed(power, share), FullSpeed(power) / 256.0 + 9.0)
  {
    BaseIsClose(power);
    var F, base, got := FullSpeed(power), Base(power), Strike.Speed(power, part) as int;
    if part == 0 {
      Whole(Unit, Unit);
      RealSquares(share, 65536.0); RealSquares(65536.0, share);
      WholeShare(F, share);
      reveal ExactSpeed;
    } else {
      ShareIsClose(part, share);
      ShareIsPart(part, share);
      var h := Strike.Share(part) as int;
      assert got == base * h / Unit by { reveal Fix.Times(); }
      Whole(base, h);
      Products(F, base as real, h as real, share);
      var exact, rough := F * share, base as real * h as real;
      assert got * Unit <= base * h < got * Unit + Unit;
      assert ExactSpeed(power, share) == exact / 65536.0 by { reveal ExactSpeed; }
      Narrow(got, rough, exact, F);
    }
  }
  lemma WholeShare(F: real, share: real) requires share == 65536.0 ensures F * share / 65536.0 == F {}
  lemma ShareIsPart(part: int, share: real) requires 0 <= part <= Unit && IsShare(share, part) ensures share <= 65536.0
  { ProductWithin(part, part, Unit, Unit); assert part * part >= 0; Whole(Unit, Unit); RealSquares(share, 65536.0); }
  // base * h against F * share, when base is up to 8 under F and h within 256 of share.
  lemma Products(F: real, base: real, h: real, share: real)
    requires 0.0 <= base <= F <= base + 8.0 && 0.0 <= share <= 65536.0 && -256.0 <= h - share <= 256.0
    ensures Among(base * h - F * share, F * 256.0 + 8.0 * 65536.0)
  {
    var a, b := base * (h - share), (F - base) * share;
    assert base * h - F * share == a - b;
    PartOfFew2(h - share, base, 256.0);
    assert Among(a, base * 256.0);
    RealMono(base, F, 256.0);
    RealMono(F - base, 8.0, share); RealMono(0.0, F - base, share);
    assert 0.0 <= b <= 8.0 * share;
  }
  lemma PartOfFew2(d: real, base: real, most: real) requires base >= 0.0 && -most <= d <= most ensures Among(base * d, base * most) { RealMono(d, most, base); RealMono(-most, d, base); }
  lemma Narrow(got: int, rough: real, exact: real, F: real)
    requires got as real * 65536.0 <= rough < got as real * 65536.0 + 65536.0 && Among(rough - exact, F * 256.0 + 8.0 * 65536.0)
    ensures Near(got, exact / 65536.0, F / 256.0 + 9.0)
  {}

  // The side of a speed along the way whose side is x and length L.
  opaque function Aimed(x: real, speed: real, L: real): real requires L > 0.0 { x * speed / L }

  // One side of the velocity against the exact one: x / L of the exact speed, x being the side of the way it goes.
  lemma SideIsClose(x: int, l: int, L: real, speed: int, exact: real, off: real)
    requires 10 * Unit <= l && l as real <= L < l as real + 257.0 && Size(x) as real <= L && 0 <= speed <= 36 * Unit && 0.0 <= exact && Near(speed, exact, off)
    ensures Near(Cut(x * Unit, l) * speed / Unit, Aimed(x as real, exact, L), 963.0 + off) && Within(Cut(x * Unit, l) * speed / Unit, 37 * Unit)
  {
    var t := Cut(x * Unit, l) * speed / Unit;
    var rough := x as real * speed as real / l as real;
    ScaledIsClose(x, l, speed);
    ScaleDown(t, x, l, speed, 37);
    RoughIsClose(x as real, l as real, L, speed as real, exact, off, rough);
    assert Near(t, rough, 37.0);
  }
  lemma AimedIsPart(X: real, exact: real, L: real) requires L > 0.0 ensures Aimed(X, exact, L) == X / L * exact { reveal Aimed; Times(X, exact, L); }
  lemma RoughIsClose(X: real, l: real, L: real, s: real, exact: real, off: real, rough: real)
    requires 655360.0 <= l <= L < l + 257.0 && -L <= X <= L && 0.0 <= s <= 2359296.0 && Among(s - exact, off) && rough == X * s / l
    ensures Among(rough - Aimed(X, exact, L), 926.0 + off) && Among(rough, 2360222.0)
  {
    var p, long := X / L, L / l * s;
    PartIsSmall(X, L);
    Stretch(L, l, s);
    Regroup(X, L, l, s);
    AimedIsPart(X, exact, L);
    PartOfFew(p, long, 2360222.0);
    OfPart(p, long, exact, 926.0 + off);
  }
  lemma Stretch(L: real, l: real, s: real) requires 655360.0 <= l <= L < l + 257.0 && 0.0 <= s <= 2359296.0 ensures s <= L / l * s <= s + 926.0
  {
    var m := (L - l) / l;
    assert m * l == L - l;
    if m < 0.0 { RealLess(m, 0.0, l); assert false; }
    RealMono(655360.0, l, m);
    TimesLess(m, l, L);
    RealMono(s, 2359296.0, m);
    RealMono(0.0, m, s);
    assert L / l == 1.0 + m by { assert (1.0 + m) * l == L; SameQuotient(L, l, 1.0 + m); }
    assert (1.0 + m) * s == s + m * s;
  }
  lemma TimesLess(m: real, l: real, L: real) requires m >= 0.0 && 655360.0 * m <= l * m && m * l == L - l && L - l < 257.0 ensures 2359296.0 * m < 926.0 { assert l * m == m * l; }
  lemma SameQuotient(L: real, l: real, k: real) requires l > 0.0 && k * l == L ensures L / l == k {}
  lemma Regroup(X: real, L: real, l: real, s: real) requires L > 0.0 && l > 0.0 ensures X * s / l == X / L * (L / l * s)
  { assert X / L * (L / l * s) == X / L * L * (s / l) by { assert L / l * s == L * (s / l); } assert X / L * L == X; assert X * (s / l) == X * s / l; }
  lemma OfPart(p: real, a: real, b: real, most: real) requires -1.0 <= p <= 1.0 && Among(a - b, most) ensures Among(p * a - p * b, most)
  {
    var d := a - b;
    PartOfAny(p, d, most);
    Apart(p, a, b);
  }
  lemma PartOfAny(p: real, d: real, most: real) requires -1.0 <= p <= 1.0 && Among(d, most) ensures Among(p * d, most)
  { if d >= 0.0 { PartOfFew(p, d, most); } else { PartOfLess(p, d, most); } }
  lemma Apart(p: real, a: real, b: real) ensures p * a - p * b == p * (a - b) {}
  lemma PartOfLess(p: real, d: real, most: real) requires -1.0 <= p <= 1.0 && -most <= d <= 0.0 ensures Among(p * d, most) { var e := -d; PartOfFew(p, e, most); assert p * d == -(p * e); }

  // THE THEOREM.
  lemma LeavesAsAimed(tip: Vec, offset: Vec, L: real, share: real)
    requires Strike.IsLegal(tip, offset) && IsLength(L, tip) && Vectors.Length(tip) > Strike.Radius && IsShare(share, Fix.Over(Vectors.Length(offset), Strike.Radius))
    ensures L > 0.0
    ensures var power := Vectors.Length(tip) - Strike.Radius; var speed := ExactSpeed(power, share); var off := 963.0 + (FullSpeed(power) / 256.0 + 9.0); var v := Strike.Struck(tip, offset).Velocity;
      Near(v.X, Aimed((-tip.X) as real, speed, L), off) && Near(v.Y, Aimed((-tip.Y) as real, speed, L), off)
  {
    var l := Vectors.Length(tip);
    var power, part, back := l - Strike.Radius, Fix.Over(Vectors.Length(offset), Strike.Radius), Vectors.Back(tip);
    LengthIsClose(tip, L);
    SideIsShorter(tip, L);
    AsLongBack(tip);
    var speed := Strike.Speed(power, part);
    Goes(back, l, speed);
    var velocity := Vectors.Scale(Vectors.Direction(back), speed);
    SpeedIsClose(power, part, share);
    ExactIsReal(power, share);
    SidesAreClose(back, velocity, l, L, speed, ExactSpeed(power, share), FullSpeed(power) / 256.0 + 9.0);
    StruckGoes(tip, offset, velocity);
  }
  lemma SidesAreClose(back: Vec, velocity: Vec, l: int32, L: real, speed: int32, exact: real, off: real)
    requires 10 * Unit <= l && l as real <= L < l as real + 257.0 && Size(back.X) as real <= L && Size(back.Y) as real <= L && 0 <= speed <= 36 * Unit && 0.0 <= exact && Near(speed, exact, off)
    requires velocity.X as int == Cut(back.X * Unit, l) * speed / Unit && velocity.Y as int == Cut(back.Y * Unit, l) * speed / Unit
    ensures Near(velocity.X, Aimed(back.X as real, exact, L), 963.0 + off) && Near(velocity.Y, Aimed(back.Y as real, exact, L), 963.0 + off)
    ensures Within(velocity.X, 37 * Unit) && Within(velocity.Y, 37 * Unit)
  { SideIsClose(back.X, l, L, speed, exact, off); SideIsClose(back.Y, l, L, speed, exact, off); }

  lemma Goes(back: Vec, l: int32, speed: int32)
    requires Vectors.Bounded(back) && Vectors.Length(back) == l && 10 * Unit <= l && 0 <= speed <= 36 * Unit
    ensures var velocity := Vectors.Scale(Vectors.Direction(back), speed); velocity.X as int == Cut(back.X * Unit, l) * speed / Unit && velocity.Y as int == Cut(back.Y * Unit, l) * speed / Unit
  { OverIsCut(back.X, l); OverIsCut(back.Y, l); reveal Fix.Times(); }

  lemma StruckGoes(tip: Vec, offset: Vec, velocity: Vec)
    requires Strike.IsLegal(tip, offset) && Vectors.Length(tip) > Strike.Radius && Within(velocity.X, 37 * Unit) && Within(velocity.Y, 37 * Unit)
    requires velocity == Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), Strike.Speed(Vectors.Length(tip) - Strike.Radius, Fix.Over(Vectors.Length(offset), Strike.Radius)))
    ensures Strike.Struck(tip, offset).Velocity == velocity
  {}

  lemma AsLongBack(tip: Vec) requires Vectors.Bounded(tip) ensures Vectors.Length(Vectors.Back(tip)) == Vectors.Length(tip)
  {
    var back := Vectors.Back(tip);
    Squares(tip.X); Squares(tip.Y);
    assert Vectors.Norm(back) == Vectors.Norm(tip) by { reveal Fix.Times64(); }
  }
  lemma Squares(x: int) ensures (-x) * (-x) == x * x {}
  lemma ExactIsReal(power: int, share: real) requires power >= 0 && share >= 0.0 ensures ExactSpeed(power, share) >= 0.0 { reveal ExactSpeed, FullSpeed; }
  lemma OverIsCut(x: int32, l: int32) requires 0 < l && Size(x) <= 2 * l ensures Fix.Over(x, l) as int == Cut(x * Unit, l)
  { reveal Fix.Over(); CutWithin(x * Unit, l, 2 * Unit); }
}
