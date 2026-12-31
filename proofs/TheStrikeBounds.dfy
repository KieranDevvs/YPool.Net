include "Speed.dfy"
include "Movement.dfy"
include "Reports.dfy"
include "TableContacts.dfy"

// T7: no ball gets faster than the strike allows, over a whole shot. A tick of friction, a cushion, and a contact with a ball at rest
// add next to nothing. Four things add more: two moving balls that meet (one can take the other's speed as well as its own), the break's
// extra power, side spin that a cushion turns into speed, and the roll of a ball that has all but stopped, which the sliding formula can
// lengthen.

// What a tick of friction does to a roll.
module RollsStayUnder {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened TheTurn
  import opened OffTheCushion
  import opened FrictionAddsNone
  import Fix
  import Friction
  import Vectors

  // The slide has turned the roll to lie along the speed, and gives it the speed's direction.
  predicate LinesUp(v: Vec, r: Vec) requires Friction.Sound(Motion(v, r, 0, true))
  {
    !Vectors.SameDirection(v, r) && !Vectors.OppositeDirection(v, r) && Vectors.Length(r) != 0
    && 4 * Vectors.Norm(TheStep(v, r)) < Vectors.Norm(Vectors.Less(v, r)) && Vectors.SameDirection(Vectors.Less(r, TheStep(v, r)), v)
  }
  function TheStep(v: Vec, r: Vec): Vec requires Friction.Sound(Motion(v, r, 0, true)) { Vectors.Less(Friction.Traded(r), Friction.Traded(v)) }

  // Under 0.11 px a tick (7168 / 65536), the direction the game works out can be too long by over a twentieth.
  const Creeping: int := 7168
  predicate Leaps(ball: Motion) requires Friction.Sound(ball) { ball.Sliding && LinesUp(ball.Velocity, ball.Roll) && Vectors.Length(ball.Velocity) < Creeping }
  function Grown(ball: Motion, M: real): real requires Friction.Sound(ball) { if Leaps(ball) then 2.42 * (M + 375.0) else M + 375.0 }

  // What the roll keeps of itself, and what it gets of the speed.
  lemma Keeps(r: Vec, M: real) returns (k: real)
    requires Within(r.X, Friction.FastestRoll) && Within(r.Y, Friction.FastestRoll) && AtMost(r, M)
    ensures var taken := Friction.Traded(r); Shorter((r.X as int - taken.X as int) as real, (r.Y as int - taken.Y as int) as real, k) && (k == 265384.0 || k == (1.0 - Share) * M + 2.25)
  {
    var taken := Friction.Traded(r);
    if IsShort(Vectors.Length(r)) {
      TradedShort(r);
      NearItsLength(r);
      Longer(r.X as real, r.Y as real, (Vectors.Length(r) + 363) as real, 218814.0);
      var back := Vec(-taken.X, -taken.Y);
      NoLonger(back, taken, 46570.0);
      Together(r.X as real, r.Y as real, 218814.0, back.X as real, back.Y as real, 46570.0);
      assert (r.X as int - taken.X as int) as real == r.X as real + back.X as real && (r.Y as int - taken.Y as int) as real == r.Y as real + back.Y as real;
      k := 265384.0;
    } else { TradedLong(r, M); k := (1.0 - Share) * M + 2.25; }
  }
  // l is the game's length of the speed.
  lemma Gets(v: Vec, l: int, M: real) returns (g: real)
    requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && AtMost(v, M) && l == Vectors.Length(v) as int && l >= Creeping
    ensures AtMost(Friction.Traded(v), g)
    ensures (l <= 218451 && g == 20236.0) || (l >= 218440 && (g == Share * M + 2.25 || ((l + 363) as real <= M && g == Share * (l + 363) as real + 2.25)))
    ensures g != 20236.0 && g == Share * M + 2.25 ==> M <= (l + 363) as real
  {
    TransferIs(l as int32);
    if IsShort(l) { TradedShort(v); TradedSlow(v); g := 20236.0; }
    else {
      CutBounds(4294967296, l);
      if l < 218440 { Mono(l, 218440, 19661); Mono(Cut(4294967296, l) + 1, 19661, l); assert false; }
      NearItsLength(v);
      if (l + 363) as real <= M && (l + 363) as real != M { TradedLong(v, (l + 363) as real); g := Share * (l + 363) as real + 2.25; }
      else { TradedLong(v, M); g := Share * M + 2.25; }
    }
  }
  lemma TradedSlow(v: Vec) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && IsShort(Vectors.Length(v)) && Vectors.Length(v) >= 7168 ensures AtMost(Friction.Traded(v), 20236.0)
  {
    var l := Vectors.Length(v);
    var t := Friction.Traded(v);
    TransferIs(l);
    TheUnit(v);
    var d := Vectors.Direction(v);
    assert UnitIs(l) <= 68856.0;
    Longer(d.X as real, d.Y as real, UnitIs(l), 68856.0);
    PartOf(d, Friction.Linear, 68856.0, 19258.0 / 65536.0 * 68856.0);
    assert t == Vectors.Scale(d, Friction.Linear);
    Longer(t.X as real, t.Y as real, 19258.0 / 65536.0 * 68856.0 + 1.5, 20236.0);
  }

  // T of the direction of v: T pixels long, but for how far the direction is out.
  opaque function Drawn(T: int, l: int): real requires l > 0 { T as real + 363.0 / l as real * T as real + 1.5 }
  lemma AlongIt(v: Vec, T: int32) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && 0 <= T <= 0x200_0000 && Vectors.Length(v) > 0
    ensures AtMost(Vectors.Scale(Vectors.Direction(v), T), Drawn(T, Vectors.Length(v)))
  {
    var l := Vectors.Length(v);
    var d := Vectors.Direction(v);
    TheUnit(v);
    var R, k := UnitIs(l), T as real / 65536.0;
    var a, b := k * d.X as real, k * d.Y as real;
    var S := k * R;
    Multiplied(d.X as real, d.Y as real, R, k, a, b, S);
    var w := Vectors.Scale(d, T);
    assert w.X as int == d.X as int * T as int / Unit && w.Y as int == d.Y as int * T as int / Unit by { reveal Fix.Times(); }
    Floored(d.X, T); Floored(d.Y, T);
    TimesTheUnit(T, l);
    var most := Drawn(T, l);
    hide *; reveal AtMost;
    NearlyAsLong(a, b, S, w.X as real, w.Y as real, 1.0);
    assert S + 1.5 * 1.0 == most;
    assert AtMost(w, most);
  }
  lemma TimesTheUnit(T: int, l: int) requires l > 0 ensures T as real / 65536.0 * UnitIs(l) + 1.5 == Drawn(T, l)
  {
    reveal Drawn;
    var k, e, n := T as real / 65536.0, 363.0 / l as real, l as real;
    assert e * n == 363.0;
    SameOver(23789568.0, n, 65536.0 * e);
    Opens(k, e, T as real);
  }
  lemma SameOver(a: real, n: real, q: real) requires n > 0.0 && q * n == a ensures a / n == q {}
  lemma Opens(k: real, e: real, t: real) requires k * 65536.0 == t ensures k * (65536.0 + 65536.0 * e) == t + e * t
  { assert k * (65536.0 * e) == k * 65536.0 * e; }

  lemma LinedUp(v: Vec, r: Vec, M: real)
    requires Friction.Sound(Motion(v, r, 0, true)) && AtMost(v, M) && AtMost(r, M) && M >= Slowish && Vectors.Length(v) > 0
    ensures var w := Vectors.Scale(Vectors.Direction(v), Vectors.Length(Vectors.Less(r, TheStep(v, r)))); AtMost(w, if Vectors.Length(v) < Creeping then 2.42 * (M + 375.0) else M + 375.0)
  {
    var given, taken, l := Friction.Traded(v), Friction.Traded(r), Vectors.Length(v) as int;
    var turned := Vectors.Less(r, TheStep(v, r));
    var T := Vectors.Length(turned);
    assert turned.X as int == r.X as int - taken.X as int + given.X as int && turned.Y as int == r.Y as int - taken.Y as int + given.Y as int;
    AfterTheTrade(r, v, M);
    LengthIsNoMore(turned, M + 4.5);
    AlongIt(v, T);
    var w := Vectors.Scale(Vectors.Direction(v), T);
    if l < Creeping {
      FarTooLong(T, l, M);
      Longer(w.X as real, w.Y as real, Drawn(T, l), 2.42 * (M + 375.0));
    } else {
      var k := Keeps(r, M);
      var g := Gets(v, l, M);
      Together((r.X as int - taken.X as int) as real, (r.Y as int - taken.Y as int) as real, k, given.X as real, given.Y as real, g);
      assert turned.X as real == (r.X as int - taken.X as int) as real + given.X as real && turned.Y as real == (r.Y as int - taken.Y as int) as real + given.Y as real;
      LengthIsNoMore(turned, k + g);
      hide *; reveal Creeping, Slowish, AtMost;
      HardlyTooLong(T, l, k, g, M);
      Longer(w.X as real, w.Y as real, Drawn(T, l), M + 375.0);
    }
  }
  lemma FarTooLong(T: int, l: int, M: real) requires l >= 256 && 0 <= T && T as real <= M + 4.5 && M >= Slowish ensures Drawn(T, l) <= 2.42 * (M + 375.0)
  { reveal Drawn; var e := 363.0 / l as real; assert e * l as real == 363.0; UnderOver(e, l, 256, 1.418); RealMono(e, 1.418, T as real); }
  lemma UnderOver(e: real, l: int, least: int, most: real) requires 0 < least <= l && e * l as real == 363.0 && most * least as real >= 363.0 ensures 0.0 <= e <= most
  { if e > most { RealLess(most, e, l as real); RealMono(least as real, l as real, most); assert false; } if e < 0.0 { RealLess(e, 0.0, l as real); assert false; } }

  lemma HardlyTooLong(T: int, l: int, k: real, g: real, M: real)
    requires l >= Creeping && M >= Slowish && 0 <= T && T as real <= k + g && T as real <= M + 4.5 && (k == 265384.0 || k == (1.0 - Share) * M + 2.25)
    requires (l <= 218451 && g == 20236.0) || (l >= 218440 && ((g == Share * M + 2.25 && M <= (l + 363) as real) || ((l + 363) as real <= M && g == Share * (l + 363) as real + 2.25)))
    ensures Drawn(T, l) <= M + 375.0
  {
    var e, t := 363.0 / l as real, T as real;
    var more := e * t;
    assert Drawn(T, l) == t + more + 1.5 by { reveal Drawn; }
    assert e * l as real == 363.0;
    KeptAtMost(k, M);
    if g == 20236.0 && l <= 218451 { UnderOver(e, l, 7168, 0.05065); RealMono(e, 0.05065, t); LittleSlow(t, more, M); }
    else {
      UnderOver(e, l, 218440, 0.001662);
      var n := l as real + 367.5;
      Opened3(l as real, e);
      if M <= (l + 363) as real { RealMono(t, n, e); SumOfIt(t, more, M, 0.0, e); }
      else {
        var far := M - (l + 363) as real;
        RealMono(t, n + far, e);
        assert (n + far) * e == n * e + far * e;
        RealMono(e, 0.001662, far);
        ShareLess(M, (l + 363) as real, far);
        if k == 265384.0 { RealMono(e, 0.001662, t); LittleOfIt(t, more, M); } else { assert (1.0 - Share) * M == M - Share * M; SumOfIt(t, more, M, far, e); }
      }
    }
  }
  lemma KeptAtMost(k: real, M: real) requires M >= Slowish && (k == 265384.0 || k == (1.0 - Share) * M + 2.25) ensures k <= 0.9119 * M + 2.25
  { assert 0.0881 <= Share <= 0.0882; RealMono(1.0 - Share, 0.9119, M); }
  lemma Opened3(l: real, e: real) requires e * l == 363.0 ensures (l + 367.5) * e == 363.0 + 367.5 * e { assert l * e == e * l; }
  lemma ShareLess(M: real, n: real, far: real) requires far == M - n && far >= 0.0 && M >= 0.0 ensures Share * n == Share * M - Share * far && Share * far >= 0.0881 * far && Share * n <= 0.0882 * M
  { assert 0.0881 <= Share <= 0.0882; assert Share * (M - far) == Share * M - Share * far; RealMono(0.0881, Share, far); RealMono(Share, 0.0882, M); }
  lemma LittleSlow(t: real, more: real, M: real) requires M >= Slowish && t <= 0.9119 * M + 20238.25 && more <= 0.05065 * t ensures t + more + 1.5 <= M + 375.0 {}
  lemma LittleOfIt(t: real, more: real, M: real) requires M >= Slowish && t <= 265386.25 + 0.0882 * M && more <= 0.001662 * t ensures t + more + 1.5 <= M + 375.0 {}
  lemma SumOfIt(t: real, more: real, M: real, far: real, e: real) requires far >= 0.0 && e <= 0.001662 && t <= M + 4.5 - 0.0881 * far && more <= 363.0 + 367.5 * e + 0.001662 * far ensures t + more + 1.5 <= M + 375.0 {}

  lemma CapOnRoll(r: Vec, R: real, S: real) requires AtMost(r, R) && R <= S ensures AtMost(Vec(Friction.Keep(r.X, Friction.FastestRoll), Friction.Keep(r.Y, Friction.FastestRoll)), S)
  { var c := Vec(Friction.Keep(r.X, Friction.FastestRoll), Friction.Keep(r.Y, Friction.FastestRoll)); FromShorter(r.X, r.Y, R); Longer(r.X as real, r.Y as real, R, S); NoLonger(c, r, S); }

  lemma RollOfASlide(v: Vec, r: Vec, spin: int32, M: real)
    requires Friction.Sound(Motion(v, r, spin, true)) && AtMost(v, M) && AtMost(r, M) && M >= Slowish
    ensures AtMost(Friction.SlideStep(v, r, spin).Roll, if LinesUp(v, r) && Vectors.Length(v) < Creeping then 2.42 * (M + 375.0) else M + 375.0)
  {
    var after := Friction.SlideStep(v, r, spin);
    var most := if LinesUp(v, r) && Vectors.Length(v) < Creeping then 2.42 * (M + 375.0) else M + 375.0;
    var opposite := Vectors.OppositeDirection(v, r);
    if Vectors.SameDirection(v, r) || opposite || Vectors.Length(r) == 0 {
      var (along, rollAlong) := if opposite then (Vectors.Shorten(v, Friction.Reduced), Vectors.Shorten(r, Friction.Linear)) else Friction.SlideAlong(v, r, Vectors.Length(r) - Vectors.Length(v));
      if opposite { ShorterStill(r, Friction.Linear, M); } else { AlongOneLine(v, r, M); }
      CapOnRoll(rollAlong, M, most);
      assert after.Roll == Vec(Friction.Keep(rollAlong.X, Friction.FastestRoll), Friction.Keep(rollAlong.Y, Friction.FastestRoll));
    } else {
      var step := TheStep(v, r);
      if 4 * Vectors.Norm(step) >= Vectors.Norm(Vectors.Less(v, r)) {
        var middle := Vectors.Scale(Vectors.Add(v, r), 32768);
        TheMiddle(v, r, M);
        CapOnRoll(middle, M + 1.5, most);
      } else {
        var turned := Vectors.Less(r, step);
        if Vectors.SameDirection(turned, v) {
          var w := Vectors.Scale(Vectors.Direction(v), Vectors.Length(turned));
          if Vectors.Length(v) == 0 { NothingOfNothing2(Vectors.Length(turned)); NoneAtAll(most); } else { LinedUp(v, r, M); }
          CapOnRoll(w, most, most);
          assert after.Roll == Vec(Friction.Keep(w.X, Friction.FastestRoll), Friction.Keep(w.Y, Friction.FastestRoll));
        } else {
          AfterTheTrade(r, v, M);
          CapOnRoll(turned, M + 4.5, most);
          assert after.Roll == Vec(Friction.Keep(turned.X, Friction.FastestRoll), Friction.Keep(turned.Y, Friction.FastestRoll));
        }
      }
    }
  }
  lemma NothingOfNothing2(g: int32) requires 0 <= g <= 0x1fff_ff00 ensures Vectors.Scale(Vec(0, 0), g) == Vec(0, 0) { reveal Fix.Times(); assert 0 * g == 0; }

  // THE THEOREM: a tick of friction, rolling or sliding, leaves the roll no faster than the faster of the two was, but for 0.006 px a
  // tick; or, if the ball had all but stopped and its roll lines up with what is left of its speed, 2.42 times that.
  lemma RollAfterFriction(ball: Motion, slide: Slide, M: real)
    requires Friction.Sound(ball) && Friction.SoundSlide(slide) && AtMost(ball.Velocity, M) && AtMost(ball.Roll, M) && M >= Slowish
    ensures AtMost(Friction.Tick(ball, slide).0.Roll, Grown(ball, M))
  {
    var v, r := ball.Velocity, ball.Roll;
    var after := Friction.Tick(ball, slide).0;
    if !Friction.IsGoing(ball) { Longer(r.X as real, r.Y as real, M, Grown(ball, M)); }
    else if !ball.Sliding {
      ShorterStill(v, Friction.Rotation, M);
      CapOnRoll(Vectors.Shorten(v, Friction.Rotation), M, Grown(ball, M));
    } else {
      var spin := Friction.LessSpin(ball.Spin, Friction.Side);
      var next := Friction.SlideStep(v, r, spin);
      RollOfASlide(v, r, spin, M);
      SlideAddsNone(v, r, spin, M);
      Longer(next.Velocity.X as real, next.Velocity.Y as real, M + 4.5, Grown(ball, M));
      assert after.Roll == next.Roll || after.Roll == next.Velocity by { hide Friction.SlideStep; }
    }
  }
}

// What a contact of two balls does to their speeds. Nothing here needs their exact distance: the numbers are whole or fractions.
module ContactsStayUnder {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened OffTheCushion
  import FN = FrictionAddsNone
  import TP = ThePush
  import OB = OneBall
  import BB = BothBalls
  import TC = TheTablesContacts
  import FT = FoundTouching
  import TheStrike
  import Bounces
  import Friction
  import Pockets
  import Table
  import Vectors

  // The most a ball's speed may be for any of this: 45 px a tick, where nothing yet meets the 64 px limit.
  const Fastest: real := 2949120.0

  // ---- one ball, after the push ----

  // The square of how long that can leave it.
  opaque function LongSquared(A: real, P: real, Q: real): real { A * A + (Q + 2.0) * (Q + 2.0) + 0.00062 * ((P + Q + 2.0) * (P + Q + 2.0)) }
  // n is the direction of the line between the two, 65536 long; N1, N2 the same, 1 long; p and q how far v and w go along it.
  lemma Bent(vx: real, vy: real, N1: real, N2: real, p: real, q: real, a: real, A: real, P: real, Q: real)
    requires vx * vx + vy * vy <= A * A && N1 * N1 + N2 * N2 <= 1.00062 && p == vx * N1 + vy * N2 && Among(p, P) && Among(q, Q) && Among(a - (p - q), 2.0) && A >= 0.0
    ensures var x, y := vx - a * N1, vy - a * N2; x * x + y * y <= LongSquared(A, P, Q)
  {
    reveal LongSquared;
    var nn, x, y := N1 * N1 + N2 * N2, vx - a * N1, vy - a * N2;
    assert x * x == vx * vx - 2.0 * (a * (vx * N1)) + a * a * (N1 * N1) by { SquareOfLess(vx, a, N1); }
    assert y * y == vy * vy - 2.0 * (a * (vy * N2)) + a * a * (N2 * N2) by { SquareOfLess(vy, a, N2); }
    assert a * (vx * N1) + a * (vy * N2) == a * p;
    assert a * a * (N1 * N1) + a * a * (N2 * N2) == a * a * nn;
    assert a * a >= 0.0;
    RealMono(nn, 1.00062, a * a);
    SquareWithin(a - p, Q + 2.0); SquareWithin(a, P + Q + 2.0);
    assert (a - p) * (a - p) == a * a - 2.0 * (a * p) + p * p;
    assert p * p >= 0.0;
  }
  lemma SquareOfLess(v: real, a: real, n: real) ensures (v - a * n) * (v - a * n) == v * v - 2.0 * (a * (v * n)) + a * a * (n * n)
  { var t := a * n; assert (v - t) * (v - t) == v * v - 2.0 * (v * t) + t * t; assert v * t == a * (v * n); assert t * t == a * a * (n * n); }
  lemma SquareWithin(e: real, D: real) requires Among(e, D) ensures e * e <= D * D { var s := if e >= 0.0 then e else -e; assert s * s == e * e; RealMono(s, D, s); RealMono(s, D, D); }

  // How far a vector no longer than A goes along the direction.
  lemma Goes(vx: real, vy: real, N1: real, N2: real, A: real) requires vx * vx + vy * vy <= A * A && A >= 0.0 && N1 * N1 + N2 * N2 <= 1.00062 ensures Among(vx * N1 + vy * N2, 1.00031 * A)
  {
    var p, vv, nn := vx * N1 + vy * N2, vx * vx + vy * vy, N1 * N1 + N2 * N2;
    Lengths.Cauchy(vx, vy, N1, N2);
    NotBelow(vx, vy); NotBelow(N1, N2);
    RealMono(vv, A * A, nn); RealMono(nn, 1.00062, A * A);
    assert 1.00062 * (A * A) <= 1.00031 * A * (1.00031 * A);
    var s := if p >= 0.0 then p else -p;
    assert s * s == p * p;
    RealSquares(s, 1.00031 * A);
  }
  lemma NotBelow(a: real, b: real) ensures a * a + b * b >= 0.0 { assert a * a >= 0.0 && b * b >= 0.0; }

  // How long that leaves it: M is the faster of the two. If one was at rest, hardly over M; if both moved, up to 1.416 M.
  function Left(M: real, both: bool): real { if both then 1.416 * M + 3.0 else 1.0007 * M + 3.0 }
  lemma HowLong(A: real, B: real, M: real, both: bool)
    requires M >= 0.0 && ((A == M && B == M && both) || (!both && ((A == M && B == 0.0) || (A == 0.0 && B == M))))
    ensures LongSquared(A, 1.00031 * A, 1.00031 * B) <= Left(M, both) * Left(M, both)
  {
    reveal LongSquared;
    var m := M * M;
    assert m >= 0.0;
    var P, Q, S := 1.00031 * A, 1.00031 * B, Left(M, both);
    var c := 1.00031;
    assert (c * M + 2.0) * (c * M + 2.0) == c * c * m + 4.0 * c * M + 4.0;
    if both {
      assert (2.0 * c * M + 2.0) * (2.0 * c * M + 2.0) == 4.0 * c * c * m + 8.0 * c * M + 4.0;
      assert P + Q + 2.0 == 2.0 * c * M + 2.0;
      assert S * S == 1.416 * 1.416 * m + 8.496 * M + 9.0;
    } else {
      assert P + Q + 2.0 == c * M + 2.0;
      assert S * S == 1.0007 * 1.0007 * m + 6.0042 * M + 9.0;
    }
  }

  // A side of a direction, 1 long.
  opaque function Unit1(n: int): real { n as real / 65536.0 }
  // What the game has for the direction of the line between two balls.
  lemma TheLine(d: Vec) requires Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit
    ensures var n := Vectors.Direction(d); var N1, N2 := Unit1(n.X), Unit1(n.Y); N1 * N1 + N2 * N2 <= 1.00062 && Within(n.X, 2 * Unit) && Within(n.Y, 2 * Unit)
  {
    var l, n := Vectors.Length(d), Vectors.Direction(d);
    FN.TheUnit(d);
    assert FN.UnitIs(l) <= 65556.0;
    Longer(n.X as real, n.Y as real, FN.UnitIs(l), 65556.0);
    var N1, N2 := Unit1(n.X), Unit1(n.Y);
    reveal Shorter, Unit1;
    assert n.X as real * n.X as real == N1 * N1 * 4294967296.0 && n.Y as real * n.Y as real == N2 * N2 * 4294967296.0;
  }

  // One side of a speed, times that side of the direction.
  opaque function By(x: int, n: int): real { x as real * Unit1(n) }
  function Way(v: Vec, n: Vec): real { By(v.X, n.X) + By(v.Y, n.Y) }
  // The number the push is worked out from, against what it would be exactly.
  lemma Rounded(v: Vec, w: Vec, n: Vec) ensures Among(TP.AlphaOf(v, w, n) as real - (Way(v, n) - Way(w, n)), 2.0)
  {
    OneFloor(v.X, n.X); OneFloor(w.X, n.X); OneFloor(v.Y, n.Y); OneFloor(w.Y, n.Y);
    var a, b, c, d := v.X as int * n.X as int / Unit, w.X as int * n.X as int / Unit, v.Y as int * n.Y as int / Unit, w.Y as int * n.Y as int / Unit;
    assert TP.AlphaOf(v, w, n) == (a - b) + (c - d);
    FourFloors(a, b, c, d, By(v.X, n.X), By(w.X, n.X), By(v.Y, n.Y), By(w.Y, n.Y));
  }
  lemma FourFloors(a: int, b: int, c: int, d: int, A: real, B: real, C: real, D: real) requires 0.0 <= A - a as real < 1.0 && 0.0 <= B - b as real < 1.0 && 0.0 <= C - c as real < 1.0 && 0.0 <= D - d as real < 1.0
    ensures Among(((a - b) + (c - d)) as real - ((A + C) - (B + D)), 2.0) {}
  lemma OneFloor(x: int, n: int) ensures 0.0 <= By(x, n) - (x * n / Unit) as real < 1.0
  { reveal By, Unit1; Whole(x, n); var r := x * n - x * n / Unit * Unit; assert 0 <= r < Unit; assert x as real * (n as real / 65536.0) == (x * n) as real / 65536.0; }

  // k: the speed less the push.
  lemma LessThePush(v: Vec, w: Vec, d: Vec, M: real, both: bool)
    requires Friction.SoundVelocity(v) && Friction.SoundVelocity(w) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit
    requires AtMost(v, M) && AtMost(w, M) && (both || v == Vec(0, 0) || w == Vec(0, 0))
    ensures var push := TP.PushOf(v, w, d); Shorter((v.X as int - push.X as int) as real, (v.Y as int - push.Y as int) as real, Left(M, both) + 1.5)
  {
    var n, push := Vectors.Direction(d), TP.PushOf(v, w, d);
    var alpha := TP.AlphaOf(v, w, n);
    TP.PushIsScaled(v, w, d, n, alpha);
    TheLine(d);
    Rounded(v, w, n);
    hide *; reveal AtMost;
    Worked(v.X, v.Y, w.X, w.Y, n.X, n.Y, alpha, push.X, push.Y, M, both);
  }
  lemma Worked(vx: int, vy: int, wx: int, wy: int, nx: int, ny: int, alpha: int, px: int, py: int, M: real, both: bool)
    requires Shorter(vx as real, vy as real, M) && Shorter(wx as real, wy as real, M) && (both || (vx == 0 && vy == 0) || (wx == 0 && wy == 0))
    requires var N1, N2 := Unit1(nx), Unit1(ny); N1 * N1 + N2 * N2 <= 1.00062 && Among(alpha as real - ((By(vx, nx) + By(vy, ny)) - (By(wx, nx) + By(wy, ny))), 2.0)
    requires px == nx * alpha / Unit && py == ny * alpha / Unit
    ensures Shorter((vx - px) as real, (vy - py) as real, Left(M, both) + 1.5)
  {
    hide *;
    var N1, N2 := Unit1(nx), Unit1(ny);
    var still := wx == 0 && wy == 0;
    var A, B := if both || still then M else 0.0, if both || !still then M else 0.0;
    InSquares(vx, vy, M); InSquares(wx, wy, M);
    var p, q, x, y := By(vx, nx) + By(vy, ny), By(wx, nx) + By(wy, ny), vx as real - By(alpha, nx), vy as real - By(alpha, ny);
    var kx, ky := (vx - px) as real, (vy - py) as real;
    SidePushed(vx, px, alpha, nx); SidePushed(vy, py, alpha, ny);
    Is(vx, nx); Is(vy, ny); Is(wx, nx); Is(wy, ny); Is(alpha, nx); Is(alpha, ny);
    WorkedOut(vx as real, vy as real, wx as real, wy as real, N1, N2, alpha as real, p, q, x, y, kx, ky, A, B, M, both);
  }
  lemma SidePushed(v: int, p: int, alpha: int, n: int) requires p == n * alpha / Unit ensures Among((v - p) as real - (v as real - By(alpha, n)), 1.0)
  { OneFloor(alpha, n); Swap(alpha, n); var f := alpha * n / Unit; assert p == f; hide *; reveal Among; assert (v - p) as real == v as real - p as real; }
  lemma Swap(a: int, b: int) ensures a * b == b * a {}
  lemma Is(x: int, n: int) ensures By(x, n) == x as real * Unit1(n) { reveal By; }
  lemma InSquares(x: int, y: int, M: real) requires Shorter(x as real, y as real, M) 
    ensures M >= 0.0 && x as real * x as real + y as real * y as real <= M * M && (x == 0 && y == 0 ==> x as real * x as real + y as real * y as real <= 0.0 * 0.0) { reveal Shorter; }
  lemma WorkedOut(vx: real, vy: real, wx: real, wy: real, N1: real, N2: real, a: real, p: real, q: real, x: real, y: real, kx: real, ky: real, A: real, B: real, M: real, both: bool)
    requires p == vx * N1 + vy * N2 && q == wx * N1 + wy * N2 && x == vx - a * N1 && y == vy - a * N2
    requires vx * vx + vy * vy <= A * A && wx * wx + wy * wy <= B * B && N1 * N1 + N2 * N2 <= 1.00062 && Among(a - (p - q), 2.0)
    requires M >= 0.0 && ((A == M && B == M && both) || (!both && ((A == M && B == 0.0) || (A == 0.0 && B == M))))
    requires Among(kx - x, 1.0) && Among(ky - y, 1.0)
    ensures Shorter(kx, ky, Left(M, both) + 1.5)
  {
    var S := Left(M, both);
    Goes(vx, vy, N1, N2, A); Goes(wx, wy, N1, N2, B);
    HowLong(A, B, M, both);
    assert S >= 0.0;
    hide *;
    Bent(vx, vy, N1, N2, p, q, a, A, 1.00031 * A, 1.00031 * B);
    TheTurn.IsShorter(x, y, S);
    NearlyAsLong(x, y, S, kx, ky, 1.0);
  }
  import TheTurn

  // What it is left with after the loss, before anything is taken off for still closing.
  ghost predicate AfterLoss(ball: Motion, w: Vec, d: Vec, factor: int32, k: Vec, s: Vec)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Vectors.Bounded(d) && 0 <= factor <= 3 * Unit
  {
    var push := TP.PushOf(ball.Velocity, w, d);
    k.X as int == ball.Velocity.X as int - push.X as int && k.Y as int == ball.Velocity.Y as int - push.Y as int && Within(k.X, 0x40_0000) && Within(k.Y, 0x40_0000)
    && s.X as int == k.X as int * 55536 / Unit && s.Y as int == k.Y as int * 55536 / Unit
    && Bounces.OffBall(ball, d, w, false, factor).Velocity == if Vectors.Norm(s) < 5 then Vec(0, 0) else s
  }
  lemma {:isolate_assertions} WhatIsLeft(ball: Motion, w: Vec, d: Vec, factor: int32, M: real, both: bool) returns (k: Vec, s: Vec)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && 0 <= factor <= 3 * Unit
    requires AtMost(ball.Velocity, M) && AtMost(w, M) && (both || ball.Velocity == Vec(0, 0) || w == Vec(0, 0)) && M <= Fastest
    ensures AfterLoss(ball, w, d, factor, k, s) && AtMost(Bounces.OffBall(ball, d, w, false, factor).Velocity, 0.84742 * Left(M, both) + 2.8)
  {
    var v := ball.Velocity;
    var push := TP.PushOf(v, w, d);
    LessThePush(v, w, d, M, both);
    var kx, ky, R := v.X as int - push.X as int, v.Y as int - push.Y as int, Left(M, both) + 1.5;
    assert M >= 0.0 by { reveal Shorter; }
    assert 0.0 <= R <= 4194304.0;
    OneSideFits(kx, ky, R); OneSideFits2(kx, ky, R);
    k := Vec(kx as int32, ky as int32);
    s := Vectors.Scale(k, 55536);
    assert s.X as int == k.X as int * 55536 / Unit && s.Y as int == k.Y as int * 55536 / Unit by { reveal Fix.Times(); }
    FN.PartOf(k, 55536, R, 55536.0 / 65536.0 * R);
    OB.OffBallGoes(ball, d, w, factor, push, k, s);
    var most := 0.84742 * Left(M, both) + 2.8;
    assert 55536.0 / 65536.0 * R + 1.5 <= most;
    Longer(s.X as real, s.Y as real, 55536.0 / 65536.0 * R + 1.5, most);
    NoneAtAll(most);
  }
  import Fix
  lemma OneSideFits(x: int, y: int, R: real) requires Shorter(x as real, y as real, R) && R <= 4194304.0 ensures Within(x, 0x40_0000) { OneSideUnder(x, y, R); }
  lemma OneSideFits2(x: int, y: int, R: real) requires Shorter(x as real, y as real, R) && R <= 4194304.0 ensures Within(y, 0x40_0000) { assert Shorter(y as real, x as real, R) by { reveal Shorter; } OneSideUnder(y, x, R); }
  import opened NoEnergyFromCushions

  // ---- how much the rounding leaves them closing ----

  // l is the game's length of the line d between them, D its square exactly, C how fast they close times that line, a and b the numbers
  // their pushes are worked out from, and P and Q how far those pushes go along the line.
  lemma {:isolate_assertions} HardlyCloses(C: int, a: int, b: int, D: int, l: int, span: int, P: int, Q: int)
    requires l >= 1245184 && l * l <= D && 10000 * D <= 10006 * (l * l) && l <= span
    requires a * l >= C - 258 * l && b * l >= C - 258 * l && P * l >= a * D - 514 * (l * span) && Q * l <= -(b * D) + 514 * (l * span) && -C <= 1760 * l
    ensures C - P + Q <= 3400 * span
  {
    var g, ll, r := C - P + Q, l * l, l * span;
    assert g * l == C * l - P * l + Q * l;
    assert g * l <= C * l - (a * D + b * D) + 1028 * r;
    var both := a * D + b * D;
    Mono(g * l, C * l - both + 1028 * r, l);
    assert g * l * l == g * ll;
    assert (C * l - both + 1028 * r) * l == C * ll - both * l + 1028 * (r * l) by { assert C * l * l == C * ll; }
    assert both * l == (a * l + b * l) * D by { assert a * D * l == a * l * D; assert b * D * l == b * l * D; }
    Mono(2 * C - 516 * l, a * l + b * l, D);
    assert (2 * C - 516 * l) * D == 2 * (C * D) - 516 * (l * D);
    var q := span * ll;
    assert r * l == q by { assert l * span * l == span * (l * l); }
    Mono(l, span, ll);
    assert l * ll <= q;
    Mono(10000 * D, 10006 * ll, l);
    assert 10000 * D * l == 10000 * (l * D); assert 10006 * ll * l == 10006 * (l * ll);
    assert g * ll <= C * ll - 2 * (C * D) + 516 * (l * D) + 1028 * q;
    assert ll > 0;
    if C >= 0 { Mono(ll, D, C); assert C * ll == ll * C && C * D == D * C; }
    else { Mono(ll, 2 * D, -C); NearlyAll(-C, l, D, ll, span); }
    assert 10000 * (C * ll - 2 * (C * D)) <= 1760 * 10012 * q;
    assert q >= 0;
    assert g * ll <= 3400 * span * ll by { assert 3400 * span * ll == 3400 * q; }
    if g > 3400 * span { Mono(3400 * span + 1, g, ll); assert (3400 * span + 1) * ll == 3400 * span * ll + ll; assert false; }
  }
  lemma NearlyAll(m: int, l: int, D: int, ll: int, span: int) requires 0 < m <= 1760 * l && 0 < l <= span && ll == l * l && ll <= D && 10000 * D <= 10006 * ll
    ensures 10000 * (-m * ll - 2 * (-m * D)) <= 1760 * 10012 * (span * ll)
  {
    var over := 2 * D - ll;
    assert -m * ll - 2 * (-m * D) == m * over by { assert m * (2 * D - ll) == 2 * (m * D) - m * ll; assert -m * ll == -(m * ll); assert -m * D == -(m * D); }
    Mono(m, 1760 * l, over);
    assert 1760 * l * over == 1760 * (l * over);
    Mono(10000 * over, 10012 * ll, l);
    assert 10000 * over * l == 10000 * (l * over); assert 10012 * ll * l == 10012 * (l * ll);
    Mono(l, span, ll); assert l * ll <= span * ll;
  }

  lemma AlphaIsSmall(v: Vec, w: Vec, n: Vec) requires Friction.SoundVelocity(v) && Friction.SoundVelocity(w) && Within(n.X, 2 * Unit) && Within(n.Y, 2 * Unit) ensures Within(TP.AlphaOf(v, w, n), 513 * Unit)
  { AxisIsSmall(v.X, w.X, n.X); AxisIsSmall(v.Y, w.Y, n.Y); }
  lemma AxisIsSmall(v: int, w: int, n: int) requires Within(v, 0x40_0000) && Within(w, 0x40_0000) && Within(n, 2 * Unit) ensures Within(v * n / Unit - w * n / Unit, 256 * Unit + 1)
  { ProductWithin(v - w, n, 0x80_0000, 2 * Unit); assert (v - w) * n == v * n - w * n; }

  // One axis of a push, times that axis of the line.
  lemma AlongTheLine(push: int, x: int, alpha: int, l: int) requires l > 0 && Within(alpha, 513 * Unit) && Size(push * l - x * alpha) * Unit <= l * (Size(alpha) + Unit)
    ensures Within(push * x * l - alpha * (x * x), 514 * (l * Size(x)))
  {
    var e := push * l - x * alpha;
    Mono(Size(alpha) + Unit, 514 * Unit, l);
    assert Size(e) * Unit <= 514 * l * Unit;
    ProductWithin(e, x, 514 * l, Size(x));
    assert e * x == push * x * l - alpha * (x * x) by { assert e * x == push * l * x - x * alpha * x; assert push * l * x == push * x * l; assert x * alpha * x == alpha * (x * x); }
    assert 514 * l * Size(x) == 514 * (l * Size(x));
  }
  lemma TheTwoAxes(px: int, py: int, x: int, y: int, alpha: int, l: int) requires l > 0 && Within(alpha, 513 * Unit) && Size(px * l - x * alpha) * Unit <= l * (Size(alpha) + Unit) && Size(py * l - y * alpha) * Unit <= l * (Size(alpha) + Unit)
    ensures Within((px * x + py * y) * l - alpha * (x * x + y * y), 514 * (l * (Size(x) + Size(y))))
  { AlongTheLine(px, x, alpha, l); AlongTheLine(py, y, alpha, l); assert (px * x + py * y) * l == px * x * l + py * y * l; assert alpha * (x * x + y * y) == alpha * (x * x) + alpha * (y * y); assert l * (Size(x) + Size(y)) == l * Size(x) + l * Size(y); }

  function Sides(v: Vec, w: Vec): int { Size(v.X as int - w.X as int) + Size(v.Y as int - w.Y as int) }
  // The two are found still closing, but for a hair.
  predicate StillMeeting(v: Vec, w: Vec, d: Vec) { -TP.Closing(v, w, d) * Unit <= 4 * Unit * Unit + TC.SpeedSquared(v, w) + Sides(v, w) * Unit }

  lemma SquareIsNear(d: Vec) requires Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) ensures var R := Vectors.Length(d) as int + 363; d.X as int * d.X as int + d.Y as int * d.Y as int <= R * R
  {
    var R := Vectors.Length(d) as int + 363;
    FN.NearItsLength(d);
    TheTurn.FromShorter(d.X, d.Y, R as real);
    hide *; reveal TheTurn.Far;
    Whole(R, R);
  }
  lemma SquareOfSum(x: int, y: int) requires x >= 0 && y >= 0 ensures x * x + y * y <= (x + y) * (x + y) { assert (x + y) * (x + y) == x * x + 2 * (x * y) + y * y; Mono(0, x, y); }
  lemma TheLineIs(d: Vec) requires Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit
    ensures var l, D, span := Vectors.Length(d) as int, d.X as int * d.X as int + d.Y as int * d.Y as int, Size(d.X) + Size(d.Y); l >= 1245184 && l * l <= D && 10000 * D <= 10006 * (l * l) && l <= span
  {
    var l, D := Vectors.Length(d) as int, d.X as int * d.X as int + d.Y as int * d.Y as int;
    var span: int := Size(d.X) + Size(d.Y);
    LengthIsUnder(d.X, d.Y, l) by { ProductWithin(d.X, d.X, 0x200_0000, 0x200_0000); ProductWithin(d.Y, d.Y, 0x200_0000, 0x200_0000); reveal Fix.Times64(); }
    SquareIsNear(d);
    assert (l + 363) * (l + 363) == l * l + 726 * l + 131769;
    Mono(1245184, l, l);
    var x: int, y: int := Size(d.X), Size(d.Y);
    SquareOfSum(x, y);
    assert x * x == d.X as int * d.X as int && y * y == d.Y as int * d.Y as int;
    if l > span { SquareMono(span + 1, l); assert (span + 1) * (span + 1) == span * span + 2 * span + 1; assert false; }
  }

  lemma {:isolate_assertions} HardlyClosing(v: Vec, w: Vec, d: Vec)
    requires Friction.SoundVelocity(v) && Friction.SoundVelocity(w) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && StillMeeting(v, w, d)
    ensures var P, Q := TP.PushOf(v, w, d), TP.PushOf(w, v, Vectors.Back(d));
      (v.X as int - P.X as int - w.X as int + Q.X as int) * d.X as int + (v.Y as int - P.Y as int - w.Y as int + Q.Y as int) * d.Y as int <= 3400 * (Size(d.X) + Size(d.Y))
  {
    var back, l := Vectors.Back(d), Vectors.Length(d);
    TheStrike.AsLongBack(d);
    TheLineIs(d);
    TheLine(d); TheLine(back);
    var n, m := Vectors.Direction(d), Vectors.Direction(back);
    var a, b := TP.AlphaOf(v, w, n), TP.AlphaOf(w, v, m);
    var P, Q := TP.PushOf(v, w, d), TP.PushOf(w, v, back);
    TP.DirectionIsCut(d, l); TP.DirectionIsCut(back, l);
    TP.AlphaIsClose(v, w, d, l, n); TP.AlphaIsClose(w, v, back, l, m);
    TP.PushIsScaled(v, w, d, n, a); TP.PushIsScaled(w, v, back, m, b);
    TP.ScaledEitherWay(d.X, l, a); TP.ScaledEitherWay(d.Y, l, a); TP.ScaledEitherWay(back.X, l, b); TP.ScaledEitherWay(back.Y, l, b);
    AlphaIsSmall(v, w, n); AlphaIsSmall(w, v, m);
    var x, y, C := d.X as int, d.Y as int, TP.Closing(v, w, d);
    SameClosing(v, w, d);
    assert back.X as int == -x && back.Y as int == -y;
    assert Size(P.X as int * l as int - x * a) * Unit <= l as int * (Size(a) + Unit) && Size(P.Y as int * l as int - y * a) * Unit <= l as int * (Size(a) + Unit);
    assert Size(Q.X as int * l as int - -x * b) * Unit <= l as int * (Size(b) + Unit) && Size(Q.Y as int * l as int - -y * b) * Unit <= l as int * (Size(b) + Unit);
    hide *; reveal Sides, StillMeeting, TC.SpeedSquared, Friction.SoundVelocity, Within, Size, Unit;
    TheTwoAxes(P.X, P.Y, x, y, a, l); TheTwoAxes(Q.X, Q.Y, -x, -y, b, l);
    var span, D := Size(x) + Size(y), x * x + y * y;
    assert (-x) * (-x) == x * x && (-y) * (-y) == y * y && Size(-x) == Size(x) && Size(-y) == Size(y);
    TheNumber(v, w, a, l, C); TheNumber(w, v, b, l, C);
    NotFarOff(v, w, C, l);
    var p, q := P.X as int * x + P.Y as int * y, Q.X as int * x + Q.Y as int * y;
    assert Q.X as int * -x + Q.Y as int * -y == -q;
    assert -q * l == -(q * l);
    HardlyCloses(C, a, b, D, l, span, p, q);
    assert C == (v.X as int - w.X as int) * x + (v.Y as int - w.Y as int) * y by { reveal TP.Closing; }
    Sorted(v.X, w.X, P.X, Q.X, x); Sorted(v.Y, w.Y, P.Y, Q.Y, y);
  }
  lemma Sorted(v: int, w: int, p: int, q: int, x: int) ensures (v - p - w + q) * x == (v - w) * x - p * x + q * x {}
  lemma SameClosing(v: Vec, w: Vec, d: Vec) requires Vectors.Bounded(d) ensures TP.Closing(w, v, Vectors.Back(d)) == TP.Closing(v, w, d)
  { BB.Opposites(v.X as int - w.X as int, d.X); BB.Opposites(v.Y as int - w.Y as int, d.Y); }
  lemma TheNumber(v: Vec, w: Vec, a: int, l: int, C: int) requires l > 0 && Friction.SoundVelocity(v) && Friction.SoundVelocity(w) && Size(a * l - C) * Unit <= (Size(v.X as int - w.X as int) + Size(v.Y as int - w.Y as int) + 2 * Unit) * l ensures a * l >= C - 258 * l
  { Mono(Size(v.X as int - w.X as int) + Size(v.Y as int - w.Y as int) + 2 * Unit, 258 * Unit, l); assert 258 * Unit * l == 258 * l * Unit; }
  lemma NotFarOff(v: Vec, w: Vec, C: int, l: int) requires Friction.SoundVelocity(v) && Friction.SoundVelocity(w) && l >= 1245184 && -C * Unit <= 4 * Unit * Unit + TC.SpeedSquared(v, w) + Sides(v, w) * Unit ensures -C <= 1760 * l
  { var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int; ProductWithin(a, a, 0x80_0000, 0x80_0000); ProductWithin(b, b, 0x80_0000, 0x80_0000); }

  // ---- the two together ----

  lemma OneAxisKept(k: int, s: int, got: int) requires s == k * 55536 / Unit && (got == s || (got == 0 && Within(s, 572))) ensures Within(got * Unit - k * 55536, 573 * Unit) {}
  // What still closes once each has lost its part.
  lemma LeftClosing(ax: int, ay: int, bx: int, by': int, kax: int, kay: int, kbx: int, kby: int, x: int, y: int)
    requires Within(ax * Unit - kax * 55536, 573 * Unit) && Within(ay * Unit - kay * 55536, 573 * Unit) && Within(bx * Unit - kbx * 55536, 573 * Unit) && Within(by' * Unit - kby * 55536, 573 * Unit)
    requires (kax - kbx) * x + (kay - kby) * y <= 3400 * (Size(x) + Size(y))
    ensures (ax - bx) * x + (ay - by') * y <= 4028 * (Size(x) + Size(y))
  {
    var e, f := (ax - bx) * Unit - (kax - kbx) * 55536, (ay - by') * Unit - (kay - kby) * 55536;
    ProductWithin(e, x, 1146 * Unit, Size(x)); ProductWithin(f, y, 1146 * Unit, Size(y));
    assert e * x == (ax - bx) * x * Unit - (kax - kbx) * x * 55536; assert f * y == (ay - by') * y * Unit - (kay - kby) * y * 55536;
  }

  function Faster(M: real, both: bool): real { if both then 1.22 * M else M }
  lemma Settles(M: real, both: bool) requires M >= FN.Slowish ensures 0.84742 * Left(M, both) + 2.8 + 1.5 * 4028.0 <= Faster(M, both) {}

  lemma {:isolate_assertions} OneTakenOff(v: Vec, way: Vec, excess: int64, span: int, R: real)
    requires Within(v.X, 0x3F_0000) && Within(v.Y, 0x3F_0000) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && span == Size(way.X) + Size(way.Y) && span > 0 && 0 < excess as int <= 4028 * span && AtMost(v, R)
    ensures excess <= 0x80_0000 * Bounces.Span(way) && var held := Bounces.Held(v, way, excess); Friction.SoundVelocity(held) && AtMost(held, R + 1.5 * 4028.0)
  {
    var hairs := (excess as int + Size(way.X) + Size(way.Y) - 1) / (Size(way.X) + Size(way.Y));
    FewHairs(excess as int, span, hairs);
    BB.TakenOff(v, way, excess, hairs);
    var held := Bounces.Held(v, way, excess);
    hide *; reveal AtMost, Within, Among;
    NearlyAsLong(v.X as real, v.Y as real, R, held.X as real, held.Y as real, 4028.0);
  }
  lemma FewHairs(excess: int, span: int, hairs: int) requires span > 0 && 0 < excess <= 4028 * span && hairs == (excess + span - 1) / span ensures 0 <= hairs <= 4028
  { assert hairs * span <= excess + span - 1; if hairs > 4028 { Mono(4029, hairs, span); assert false; } if hairs < 0 { Mono(hairs, -1, span); assert false; } }

  lemma {:isolate_assertions} PartedStaysUnder(a: Vec, b: Vec, d: Vec, R: real)
    requires Within(a.X, 0x3F_0000) && Within(a.Y, 0x3F_0000) && Within(b.X, 0x3F_0000) && Within(b.Y, 0x3F_0000) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && !Vectors.IsZero(d)
    requires AtMost(a, R) && AtMost(b, R) && (a.X as int - b.X as int) * d.X as int + (a.Y as int - b.Y as int) * d.Y as int <= 4028 * (Size(d.X) + Size(d.Y))
    ensures var (p, q) := Bounces.Parted(a, b, d); AtMost(p, R + 1.5 * 4028.0) && AtMost(q, R + 1.5 * 4028.0)
  {
    var S := R + 1.5 * 4028.0;
    var span := Size(d.X) + Size(d.Y);
    Longer(a.X as real, a.Y as real, R, S); Longer(b.X as real, b.Y as real, R, S);
    assert R >= 0.0 by { reveal Shorter; }
    NoneAtAll(S);
    var closing := Bounces.Going(Vectors.Less(a, b), d);
    if closing > 0 { if Vectors.IsZero(a) { OneTakenOff(b, Vectors.Back(d), closing, span, R); } else { OneTakenOff(a, d, closing, span, R); } }
  }

  // THE THEOREM: two balls that meet leave no faster than M, the faster of them, if one was at rest; than 1.22 M if both moved.
  lemma {:isolate_assertions} PairStaysUnder(a: Motion, b: Motion, d: Vec, factor: int32, M: real, both: bool)
    requires Friction.Sound(a) && Friction.Sound(b) && 0 <= factor <= 3 * Unit && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && StillMeeting(a.Velocity, b.Velocity, d)
    requires AtMost(a.Velocity, M) && AtMost(b.Velocity, M) && (both || a.Velocity == Vec(0, 0) || b.Velocity == Vec(0, 0)) && FN.Slowish <= M <= Fastest
    ensures var (p, q) := Bounces.Pair(a, b, d, false, false, factor); AtMost(p.Velocity, Faster(M, both)) && AtMost(q.Velocity, Faster(M, both))
  {
    var v, w, back := a.Velocity, b.Velocity, Vectors.Back(d);
    TheStrike.AsLongBack(d);
    var ka, sa := WhatIsLeft(a, w, d, factor, M, both);
    var kb, sb := WhatIsLeft(b, v, back, factor, M, both);
    var A, B := Bounces.OffBall(a, d, w, false, factor).Velocity, Bounces.OffBall(b, back, v, false, factor).Velocity;
    if Vectors.Norm(sa) < 5 { OB.TooSlow(sa); } if Vectors.Norm(sb) < 5 { OB.TooSlow(sb); }
    OneAxisKept(ka.X, sa.X, A.X); OneAxisKept(ka.Y, sa.Y, A.Y); OneAxisKept(kb.X, sb.X, B.X); OneAxisKept(kb.Y, sb.Y, B.Y);
    HardlyClosing(v, w, d);
    LeftClosing(A.X, A.Y, B.X, B.Y, ka.X, ka.Y, kb.X, kb.Y, d.X, d.Y);
    var R := 0.84742 * Left(M, both) + 2.8;
    Settles(M, both);
    assert R <= 4128768.0;
    Inside63(A, R); Inside63(B, R);
    PartedStaysUnder(A, B, d, R);
    var (p, q) := Bounces.Parted(A, B, d);
    var S, T := R + 1.5 * 4028.0, Faster(M, both);
    Longer(p.X as real, p.Y as real, S, T); Longer(q.X as real, q.Y as real, S, T);
  }
  lemma Inside63(v: Vec, R: real) requires AtMost(v, R) && R <= 4128768.0 && Friction.SoundVelocity(v) ensures Within(v.X, 0x3F_0000) && Within(v.Y, 0x3F_0000)
  { TheTurn.FromShorter(v.X, v.Y, R); reveal TheTurn.Far; RealMono(R, 4128768.0, R); RealMono(R, 4128768.0, 4128768.0); OneInside(v.X, v.Y); OneInside(v.Y, v.X); }
  lemma OneInside(x: int, y: int) requires x * x + y * y <= 4128768 * 4128768 ensures Within(x, 0x3F_0000) { assert y * y >= 0; if Size(x) > 4128768 { SquareMono(4128769, Size(x)); assert Size(x) * Size(x) == x * x; assert false; } }

  // ---- the break's extra power ----

  // The most of it, for a ball no faster than Fastest.
  const MostPower: int := 88696
  lemma ThePower(v: Vec, M: real) requires Friction.SoundVelocity(v) && AtMost(v, M) && M <= Fastest ensures Unit <= Bounces.BoostFor(v) <= MostPower
  { FN.LengthIsNoMore(v, M); assert Vectors.Length(v) <= 2949120; }

  lemma Scaled(v: Vec, g: int32, R: real) requires Friction.SoundVelocity(v) && 0 <= g <= 0x20_0000 && AtMost(v, R) ensures AtMost(Vectors.Scale(v, g), g as real / 65536.0 * R + 1.5)
  {
    var k := g as real / 65536.0;
    var a, b, S := k * v.X as real, k * v.Y as real, k * R;
    Multiplied(v.X as real, v.Y as real, R, k, a, b, S);
    var w := Vectors.Scale(v, g);
    assert w.X as int == v.X as int * g as int / Unit && w.Y as int == v.Y as int * g as int / Unit by { reveal Fix.Times(); }
    Floored(v.X, g); Floored(v.Y, g);
    hide *; reveal AtMost;
    NearlyAsLong(a, b, S, w.X as real, w.Y as real, 1.0);
  }
  // How much faster the extra power makes a ball that leaves at k.
  function Powered(k: Vec, factor: int32): Vec requires Friction.SoundVelocity(k) && 0 <= factor <= 3 * Unit
  { Friction.KeptVelocity(Vectors.Scale(k, if Vectors.Norm(k) >= 65536 then factor else factor * Bounces.SlowPart(k))) }
  lemma PoweredStaysUnder(k: Vec, factor: int32, R: real)
    requires Friction.SoundVelocity(k) && 0 <= factor <= MostPower && AtMost(k, R) && R >= FN.Slowish
    ensures AtMost(Powered(k, factor), 1.3534 * R + 1.5) && Friction.SoundVelocity(Powered(k, factor))
  {
    var g := if Vectors.Norm(k) >= 65536 then factor else factor * Bounces.SlowPart(k);
    var S := 1.3534 * R + 1.5;
    assert Bounces.SlowPart(k) <= 5 && 0 <= g <= 5 * MostPower;
    TimesWithin(k.X, g, 0x40_0000, 5 * MostPower, 0x200_0000); TimesWithin(k.Y, g, 0x40_0000, 5 * MostPower, 0x200_0000);
    var w := Vectors.Scale(k, g);
    if Vectors.Norm(k) >= 65536 {
      Scaled(k, factor, R);
      AtThePower(factor, R);
      Longer(w.X as real, w.Y as real, factor as real / 65536.0 * R + 1.5, S);
    } else {
      var l := Vectors.Length(k);
      FN.NearItsLength(k);
      var part, grown := Bounces.SlowPart(k), g as real / 65536.0 * (l + 363) as real;
      assert part == (if l * 5 / Unit >= 5 then 0 else 5 - l * 5 / Unit);
      Scaled(k, g, (l + 363) as real);
      SlowOnes(l, part, factor, g);
      assert grown <= 170000.0;
      assert R >= 557056.0;
      Longer(w.X as real, w.Y as real, grown + 1.5, S) by { hide *; }
    }
    NoLonger(Friction.KeptVelocity(w), w, S);
  }
  lemma AtThePower(factor: int, R: real) requires 0 <= factor <= MostPower && R >= 0.0 ensures factor as real / 65536.0 * R <= 1.3534 * R { RealMono(factor as real / 65536.0, 1.3534, R); }
  lemma SlowOnes(l: int, part: int, factor: int, g: int)
    requires 0 <= l && 0 <= factor <= MostPower && g == factor * part && part == (if l * 5 / Unit >= 5 then 0 else 5 - l * 5 / Unit)
    ensures g as real / 65536.0 * (l + 363) as real <= 170000.0
  {
    if part == 0 { assert g == 0; return; }
    var q := l * 5 / Unit;
    assert 5 * l < (q + 1) * Unit;
    var n := l + 363;
    assert part * n <= 120000 by { if q == 0 { } else if q == 1 { } else if q == 2 { } else if q == 3 { } else { assert q == 4; } }
    Mono(part * n, 120000, factor); Mono(factor, MostPower, 120000);
    assert g * n == factor * (part * n);
    assert g as real * n as real == (g * n) as real;
    assert g as real / 65536.0 * n as real == (g * n) as real / 65536.0;
  }

  lemma OffBallUnfolds(ball: Motion, d: Vec, w: Vec, factor: int32, k: Vec)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Vectors.Bounded(d) && 0 <= factor <= 3 * Unit && Friction.SoundVelocity(k)
    requires var push := TP.PushOf(ball.Velocity, w, d); k.X as int == ball.Velocity.X as int - push.X as int && k.Y as int == ball.Velocity.Y as int - push.Y as int
    ensures var got := Bounces.OffBall(ball, d, w, true, factor).Velocity; var c := Friction.KeptVelocity(Vectors.Scale(Powered(k, factor), 55536)); got == Vec(0, 0) || got == c || got == Friction.KeptVelocity(Vectors.Scale(k, 55536))
  { assert Vectors.Less(ball.Velocity, TP.PushOf(ball.Velocity, w, d)) == k; assert Friction.KeptVelocity(k) == k; }

  lemma BoostedStaysUnder(ball: Motion, w: Vec, d: Vec, factor: int32, M: real, both: bool)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && 0 <= factor <= MostPower
    requires AtMost(ball.Velocity, M) && AtMost(w, M) && (both || ball.Velocity == Vec(0, 0) || w == Vec(0, 0)) && FN.Slowish <= M <= Fastest
    ensures AtMost(Bounces.OffBall(ball, d, w, true, factor).Velocity, 1.36 * Faster(M, both))
  {
    var k, s := WhatIsLeft(ball, w, d, factor, M, both);
    var R, T := Left(M, both) + 1.5, 1.36 * Faster(M, both);
    LessThePush(ball.Velocity, w, d, M, both);
    PoweredStaysUnder(k, factor, R);
    OffBallUnfolds(ball, d, w, factor, k);
    var P := Powered(k, factor);
    var a, b := Vectors.Scale(P, 55536), Vectors.Scale(k, 55536);
    Scaled(P, 55536, 1.3534 * R + 1.5); Scaled(k, 55536, R);
    TheLoss(M, both);
    Longer(a.X as real, a.Y as real, 55536.0 / 65536.0 * (1.3534 * R + 1.5) + 1.5, T); Longer(b.X as real, b.Y as real, 55536.0 / 65536.0 * R + 1.5, T);
    NoLonger(Friction.KeptVelocity(a), a, T); NoLonger(Friction.KeptVelocity(b), b, T);
    NoneAtAll(T);
  }
  lemma TheLoss(M: real, both: bool) requires M >= FN.Slowish ensures var R, T := Left(M, both) + 1.5, 1.36 * Faster(M, both); 55536.0 / 65536.0 * (1.3534 * R + 1.5) + 1.5 <= T && 55536.0 / 65536.0 * R + 1.5 <= T && T >= 0.0 && R >= FN.Slowish {}

  // THE THEOREM for the first contacts of a break, where the extra power acts on one of the two or both: 1.36 times that at most.
  lemma BoostedPairStaysUnder(a: Motion, b: Motion, d: Vec, boostA: bool, boostB: bool, factor: int32, M: real, both: bool)
    requires Friction.Sound(a) && Friction.Sound(b) && 0 <= factor <= MostPower && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && (boostA || boostB)
    requires AtMost(a.Velocity, M) && AtMost(b.Velocity, M) && (both || a.Velocity == Vec(0, 0) || b.Velocity == Vec(0, 0)) && FN.Slowish <= M <= Fastest
    ensures var (p, q) := Bounces.Pair(a, b, d, boostA, boostB, factor); AtMost(p.Velocity, 1.36 * Faster(M, both)) && AtMost(q.Velocity, 1.36 * Faster(M, both))
  {
    TheStrike.AsLongBack(d);
    OneOfThem(a, b.Velocity, d, boostA, factor, M, both);
    OneOfThem(b, a.Velocity, Vectors.Back(d), boostB, factor, M, both);
  }
  lemma OneOfThem(ball: Motion, w: Vec, d: Vec, boosted: bool, factor: int32, M: real, both: bool)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && 0 <= factor <= MostPower
    requires AtMost(ball.Velocity, M) && AtMost(w, M) && (both || ball.Velocity == Vec(0, 0) || w == Vec(0, 0)) && FN.Slowish <= M <= Fastest
    ensures AtMost(Bounces.OffBall(ball, d, w, boosted, factor).Velocity, 1.36 * Faster(M, both))
  {
    if boosted { BoostedStaysUnder(ball, w, d, factor, M, both); }
    else {
      var k, s := WhatIsLeft(ball, w, d, factor, M, both);
      Settles(M, both);
      var got := Bounces.OffBall(ball, d, w, false, factor).Velocity;
      Longer(got.X as real, got.Y as real, 0.84742 * Left(M, both) + 2.8, 1.36 * Faster(M, both));
    }
  }

  // The roll and the side spin only ever get less.
  lemma TheRest(ball: Motion, d: Vec, w: Vec, boosted: bool, factor: int32, M: real)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Vectors.Bounded(d) && 0 <= factor <= 3 * Unit && AtMost(ball.Roll, M)
    ensures var got := Bounces.OffBall(ball, d, w, boosted, factor); AtMost(got.Roll, M) && Size(got.Spin) <= Size(ball.Spin)
  {
    var r := ball.Roll;
    var got := Bounces.OffBall(ball, d, w, boosted, factor);
    assert M >= 0.0 by { reveal Shorter; }
    NoneAtAll(M);
    var loss := LossOf(ball, d, w, boosted, factor);
    if got.Roll != Vec(0, 0) {
      if loss > 0 { FN.ShorterStill(r, loss, M); RollsStayUnder.CapOnRoll(Vectors.Shorten(r, loss), M, M); } else { RollsStayUnder.CapOnRoll(r, M, M); }
    }
  }
  import RollsStayUnder
  lemma LossOf(ball: Motion, d: Vec, w: Vec, boosted: bool, factor: int32) returns (loss: int32)
    requires Friction.Sound(ball) && Friction.SoundVelocity(w) && Vectors.Bounded(d) && 0 <= factor <= 3 * Unit
    ensures var got := Bounces.OffBall(ball, d, w, boosted, factor); var r := if loss > 0 then Vectors.Shorten(ball.Roll, loss) else ball.Roll;
      (got.Roll == Vec(0, 0) || got.Roll == Vec(Friction.Keep(r.X, Friction.FastestRoll), Friction.Keep(r.Y, Friction.FastestRoll))) && Size(got.Spin) <= Size(ball.Spin)
  {
    var direction := Vectors.Direction(d);
    var push := Vectors.Scale(direction, To32(Sub64(Vectors.Dot(ball.Velocity, direction), Vectors.Dot(w, direction))));
    var v := Friction.KeptVelocity(Vectors.Less(ball.Velocity, push));
    var u := if boosted && (Vectors.Norm(ball.Velocity) < 5 || Vectors.Cosine(ball.Velocity, v) <= Bounces.EighthTurn) then Powered(v, factor) else v;
    var impulse := Fix.Abs(Vectors.Along(u, push));
    var normal := Vectors.Direction(Vectors.Direction(push));
    loss := Vectors.Along(Vectors.Scale(normal, Fix.Times(impulse, Bounces.Half)), ball.Roll);
  }
}

// The limit on every ball's speed, from the strike and what has happened since.
module TheLimit {
  import opened Arithmetic
  import opened Exactly
  import FN = FrictionAddsNone

  // Clashes: contacts of two balls that both moved. Boosted: contacts the break's extra power acted on. Jaws and Bounces: bounces off a
  // pocket's jaws, and off any cushion. Leaps: ticks in which a ball that had all but stopped got a longer roll from the sliding formula.
  datatype Happened = Happened(Clashes: nat, Boosted: nat, Jaws: nat, Leaps: nat, Bounces: nat, Ticks: nat)
  const NothingYet: Happened := Happened(0, 0, 0, 0, 0, 0)

  opaque function Power(f: real, n: nat): real { if n == 0 then 1.0 else f * Power(f, n - 1) }
  lemma Once(f: real, n: nat) ensures Power(f, n + 1) == f * Power(f, n) { reveal Power; }
  lemma AtLeastOne(f: real, n: nat) requires f >= 1.0 ensures Power(f, n) >= 1.0 { reveal Power; if n > 0 { AtLeastOne(f, n - 1); RealMono(1.0, f, Power(f, n - 1)); } }

  // How many times over: 1.22 for two moving balls that meet, 1.36 for the break's extra power, 2.42 for a roll that leaps.
  opaque function Times(h: Happened): real { Power(1.22, h.Clashes) * Power(1.36, h.Boosted) * Power(1.0013, h.Jaws) * Power(2.42, h.Leaps) }
  // Start is what the strike gave. A cushion adds 134 at most and a tick 375, in 65536ths of a pixel a tick.
  opaque function Level(start: real, h: Happened): real { Times(h) * (start + 134.0 * h.Bounces as real + 375.0 * h.Ticks as real) }

  lemma TimesIsMore(h: Happened) ensures Times(h) >= 1.0
  {
    reveal Times;
    AtLeastOne(1.22, h.Clashes); AtLeastOne(1.36, h.Boosted); AtLeastOne(1.0013, h.Jaws); AtLeastOne(2.42, h.Leaps);
    var a, b, c, d := Power(1.22, h.Clashes), Power(1.36, h.Boosted), Power(1.0013, h.Jaws), Power(2.42, h.Leaps);
    Both(a, b); Both(a * b, c); Both(a * b * c, d);
  }
  lemma Both(a: real, b: real) requires a >= 1.0 && b >= 1.0 ensures a * b >= 1.0 { RealMono(1.0, a, b); }
  lemma Front(f: real, a: real, b: real, c: real, d: real)
    ensures (f * a) * b * c * d == f * (a * b * c * d) && a * (f * b) * c * d == f * (a * b * c * d) && a * b * (f * c) * d == f * (a * b * c * d) && a * b * c * (f * d) == f * (a * b * c * d)
  { assert (f * a) * b == f * (a * b) && a * (f * b) == f * (a * b); assert f * (a * b) * c == f * (a * b * c) && a * b * (f * c) == f * (a * b * c); assert f * (a * b * c) * d == f * (a * b * c * d) && a * b * c * (f * d) == f * (a * b * c * d); }

  lemma LevelTimes(start: real, h: Happened, next: Happened, f: real) requires Times(next) == f * Times(h) && next.Bounces == h.Bounces && next.Ticks == h.Ticks ensures Level(start, next) == f * Level(start, h)
  { reveal Level; var x := start + 134.0 * h.Bounces as real + 375.0 * h.Ticks as real; assert f * Times(h) * x == f * (Times(h) * x); }
  lemma LevelMore(start: real, h: Happened, next: Happened, e: real)
    requires Times(next) == Times(h) && e >= 0.0 && e == 134.0 * (next.Bounces - h.Bounces) as real + 375.0 * (next.Ticks - h.Ticks) as real
    ensures Level(start, next) >= Level(start, h) + e
  { reveal Level; TimesIsMore(h); var t, x := Times(h), start + 134.0 * h.Bounces as real + 375.0 * h.Ticks as real; assert t * (x + e) == t * x + t * e; RealMono(1.0, t, e); assert next.Bounces as real - h.Bounces as real == (next.Bounces - h.Bounces) as real; assert next.Ticks as real - h.Ticks as real == (next.Ticks - h.Ticks) as real; }

  lemma AClash(start: real, h: Happened) ensures Level(start, h.(Clashes := h.Clashes + 1)) == 1.22 * Level(start, h)
  { reveal Times; Once(1.22, h.Clashes); Front(1.22, Power(1.22, h.Clashes), Power(1.36, h.Boosted), Power(1.0013, h.Jaws), Power(2.42, h.Leaps)); LevelTimes(start, h, h.(Clashes := h.Clashes + 1), 1.22); }
  lemma ABoost(start: real, h: Happened) ensures Level(start, h.(Boosted := h.Boosted + 1)) == 1.36 * Level(start, h)
  { reveal Times; Once(1.36, h.Boosted); Front(1.36, Power(1.22, h.Clashes), Power(1.36, h.Boosted), Power(1.0013, h.Jaws), Power(2.42, h.Leaps)); LevelTimes(start, h, h.(Boosted := h.Boosted + 1), 1.36); }
  lemma AJaw(start: real, h: Happened) ensures Level(start, h.(Jaws := h.Jaws + 1)) == 1.0013 * Level(start, h)
  { reveal Times; Once(1.0013, h.Jaws); Front(1.0013, Power(1.22, h.Clashes), Power(1.36, h.Boosted), Power(1.0013, h.Jaws), Power(2.42, h.Leaps)); LevelTimes(start, h, h.(Jaws := h.Jaws + 1), 1.0013); }
  lemma ALeap(start: real, h: Happened) ensures Level(start, h.(Leaps := h.Leaps + 1)) == 2.42 * Level(start, h)
  { reveal Times; Once(2.42, h.Leaps); Front(2.42, Power(1.22, h.Clashes), Power(1.36, h.Boosted), Power(1.0013, h.Jaws), Power(2.42, h.Leaps)); LevelTimes(start, h, h.(Leaps := h.Leaps + 1), 2.42); }
  lemma ABounce(start: real, h: Happened) ensures Level(start, h.(Bounces := h.Bounces + 1)) >= Level(start, h) + 134.0
  { assert Times(h.(Bounces := h.Bounces + 1)) == Times(h) by { reveal Times; } LevelMore(start, h, h.(Bounces := h.Bounces + 1), 134.0); }
  lemma ATick(start: real, h: Happened) ensures Level(start, h.(Ticks := h.Ticks + 1)) >= Level(start, h) + 375.0
  { assert Times(h.(Ticks := h.Ticks + 1)) == Times(h) by { reveal Times; } LevelMore(start, h, h.(Ticks := h.Ticks + 1), 375.0); }
  lemma AtFirst(start: real) ensures Level(start, NothingYet) == start { reveal Level, Times, Power; }
}

// A tick, a step at a time, and a shot, a tick at a time.
module TheWholeShotStaysUnder {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened OffTheCushion
  import opened TheLimit
  import opened WhatHappened
  import opened NoEnergyFromCushions
  import CushionTables
  import TableArea
  import CU = ContactsStayUnder
  import FN = FrictionAddsNone
  import TC = TheTablesContacts
  import RollsStayUnder
  import NoTeleports
  import Bounces
  import Cushions
  import Friction
  import Strike
  import Table
  import Vectors
  import WholeShot

  // The side spin of the struck ball that is left. No other ball ever has any.
  function SpinLeft(balls: Balls, struck: int): real requires 0 <= struck < Table.Count { Size(balls[struck].Motion.Spin) as real }
  predicate BallUnder(ball: Ball, V: real) { AtMost(ball.Motion.Velocity, V) && AtMost(ball.Motion.Roll, V) }
  // No ball's speed or roll is over L, less what the side spin that is left can still add.
  ghost predicate Under(balls: Balls, struck: int, L: real)
  {
    0 <= struck < Table.Count && L - 1.01 * SpinLeft(balls, struck) >= FN.Slowish
    && (forall i :: 0 <= i < Table.Count ==> BallUnder(balls[i], L - 1.01 * SpinLeft(balls, struck)))
    && (forall i :: 0 <= i < Table.Count && i != struck ==> balls[i].Motion.Spin == 0)
  }
  // The break's extra power is not yet set, or not over what a ball of 45 px a tick gives.
  predicate Moderate(boost: Boost) { 0 <= boost.Factor <= 3 * Unit && (boost.On && !boost.Pending ==> boost.Factor <= CU.MostPower) }

  // ---- what happens in a contact ----

  predicate Moves(ball: Ball) { !Vectors.IsZero(ball.Motion.Velocity) }
  ghost function Counted(balls: Balls, boost: Boost, contact: Contact, h: Happened): Happened requires Table.AllSane(balls) && Resolvable(contact) && Table.Stands(balls, contact)
  {
    if contact.Kind == ContactKind.Cushion then h.(Bounces := h.Bounces + 1, Jaws := if contact.Other < 6 then h.Jaws else h.Jaws + 1)
    else
      var a, b := balls[contact.Other], balls[contact.Ball];
      h.(Clashes := if Moves(a) && Moves(b) then h.Clashes + 1 else h.Clashes, Boosted := if IsBoosted(boost, contact.Other, a) || IsBoosted(boost, contact.Ball, b) then h.Boosted + 1 else h.Boosted)
  }
  predicate IsBoosted(boost: Boost, number: int32, ball: Ball) requires Table.SaneBall(ball) { boost.On && Bounces.InBoost(number, ball.Place) }

  lemma Raised(balls: Balls, after: Balls, struck: int, L: real, M: real, i: int, j: int)
    requires Under(balls, struck, L) && 0 <= i < Table.Count && 0 <= j < Table.Count && M - 1.01 * SpinLeft(after, struck) >= L - 1.01 * SpinLeft(balls, struck)
    requires forall k :: 0 <= k < Table.Count && k != i && k != j ==> after[k] == balls[k]
    requires BallUnder(after[i], M - 1.01 * SpinLeft(after, struck)) && BallUnder(after[j], M - 1.01 * SpinLeft(after, struck)) && (i != struck ==> after[i].Motion.Spin == 0) && (j != struck ==> after[j].Motion.Spin == 0)
    ensures Under(after, struck, M)
  {
    var V, W := L - 1.01 * SpinLeft(balls, struck), M - 1.01 * SpinLeft(after, struck);
    forall k | 0 <= k < Table.Count ensures BallUnder(after[k], W) {
      if k != i && k != j { var m := balls[k].Motion; assert BallUnder(balls[k], V); Longer(m.Velocity.X as real, m.Velocity.Y as real, V, W); Longer(m.Roll.X as real, m.Roll.Y as real, V, W); }
    }
  }

  // The cushion.
  lemma SpentIsLost(ball: Motion, n: Vec) requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) ensures Size(ball.Spin - SpinSpent(ball, n)) == Size(ball.Spin) - Size(SpinSpent(ball, n))
  { reveal SpinSpent; Fits8(Into(ball, n)); }
  // What the cushion takes off the roll.
  function Pressed(ball: Motion, n: Vec): (w: Vec) requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) ensures Within(w.X, 0x300_0000) && Within(w.Y, 0x300_0000)
  {
    TimesWithin(Into(ball, n), Bounces.RollLoss, 0x80_0000, Bounces.RollLoss, 0x300_0000);
    reveal Fix.Times();
    var much := Fix.Times(Into(ball, n), Bounces.RollLoss);
    TimesWithin(n.X, much, Unit, 0x300_0000, 0x300_0000); TimesWithin(n.Y, much, Unit, 0x300_0000, 0x300_0000);
    Vectors.Scale(n, much)
  }
  function RollLost(ball: Motion, n: Vec): (loss: int32) requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) ensures loss >= 0
  { if Vectors.IsZero(ball.Roll) then 0 else Fix.Abs(Vectors.Along(Pressed(ball, n), ball.Roll)) }
  function RollKept(r: Vec): Vec { Vec(Friction.Keep(r.X, Friction.FastestRoll), Friction.Keep(r.Y, Friction.FastestRoll)) }
  lemma RollUnfolds(ball: Motion, n: Vec, f: Vec)
    requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) && Within(f.X, Unit) && Within(f.Y, Unit) && !Vectors.IsZero(f)
    ensures Bounces.OffCushion(ball, n, f).Roll == RollKept(if RollLost(ball, n) > 0 then Vectors.Shorten(ball.Roll, RollLost(ball, n)) else ball.Roll)
  {
    hide *;
    reveal Bounces.OffCushion, RollLost, Pressed, Into, RollKept, Friction.Kept, Friction.Keep, Friction.SoundVelocity, Friction.Sound, Friction.FastestRoll, Friction.FastestVelocity, Within, Size, Fits, Add32, Sub32, Vectors.Bounded, Vectors.IsZero, Fix.Abs, Neg32;
  }
  lemma RollOffCushion(ball: Motion, n: Vec, f: Vec, V: real)
    requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) && Within(f.X, Unit) && Within(f.Y, Unit) && !Vectors.IsZero(f) && AtMost(ball.Roll, V)
    ensures AtMost(Bounces.OffCushion(ball, n, f).Roll, V)
  {
    var r, loss := ball.Roll, RollLost(ball, n);
    RollUnfolds(ball, n, f);
    if loss > 0 { FN.ShorterStill(r, loss, V); RollsStayUnder.CapOnRoll(Vectors.Shorten(r, loss), V, V); } else { RollsStayUnder.CapOnRoll(r, V, V); }
  }
  import Fix
  lemma OneBounce(ball: Motion, c: int32, V: real, s: real, L: real, M: real)
    requires Friction.Sound(ball) && 0 <= c < 22 && AtMost(ball.Velocity, V) && AtMost(ball.Roll, V) && V >= FN.Slowish && Size(ball.Spin) as real <= s && V == L - 1.01 * s && L <= CU.Fastest
    requires M >= if c < 6 then L + 134.0 else 1.0013 * (L + 134.0)
    ensures var n := Cushions.Normal(c); var after := Bounces.OffCushion(ball, n, Cushions.Facing(c)); var left := s - Size(ball.Spin) as real + Size(after.Spin) as real;
      Size(after.Spin) <= Size(ball.Spin) && M - 1.01 * left >= V && AtMost(after.Velocity, M - 1.01 * left) && AtMost(after.Roll, M - 1.01 * left)
  {
    var n, f := Cushions.Normal(c), Cushions.Facing(c);
    var after := Bounces.OffCushion(ball, n, f);
    var G := Size(SpinSpent(ball, n)) as real;
    SpentIsLost(ball, n);
    TheBounceIs(ball, c);
    CushionsAddNone(ball, c, V, G);
    RollOffCushion(ball, n, f, V);
    var left := s - Size(ball.Spin) as real + Size(after.Spin) as real;
    assert left == s - G && 0.0 <= G <= s && Size(after.Spin) <= Size(ball.Spin);
    hide *; reveal AtMost;
    Enough(c, V, G, s, L, M);
    Longer(after.Velocity.X as real, after.Velocity.Y as real, Most(c, V, G), M - 1.01 * left);
    Longer(after.Roll.X as real, after.Roll.Y as real, V, M - 1.01 * left);
  }
  lemma Enough(c: int, V: real, G: real, s: real, L: real, M: real)
    requires 0 <= c < 22 && V == L - 1.01 * s && 0.0 <= G <= s && L <= CU.Fastest && V >= FN.Slowish && M >= if c < 6 then L + 134.0 else 1.0013 * (L + 134.0)
    ensures Most(c, V, G) <= M - 1.01 * (s - G) && M - 1.01 * (s - G) >= V
  { reveal Most; }

  lemma {:isolate_assertions} AtTheCushion(balls: Balls, boost: Boost, contact: Contact, struck: int, start: real, h: Happened)
    requires Table.AllSane(balls) && Resolvable(contact) && Table.Stands(balls, contact) && contact.Kind == ContactKind.Cushion && Moderate(boost)
    requires Under(balls, struck, Level(start, h)) && Level(start, h) <= CU.Fastest
    ensures var next := Counted(balls, boost, contact, h); Under(Table.Resolve(balls, boost, contact).0, struck, Level(start, next)) && Level(start, next) >= Level(start, h) && Table.Resolve(balls, boost, contact).1 == boost
  {
    hide Table.Resolve, Bounces.OffCushion, Counted, Cushions.Normal, Cushions.Facing, TableArea.Lies, Cushions.Placed;
    var L, M, j, c := Level(start, h), Level(start, Counted(balls, boost, contact, h)), contact.Ball, contact.Other;
    CountedCushion(balls, boost, contact, start, h);
    var s := SpinLeft(balls, struck);
    var V := L - 1.01 * s;
    var after := Table.Resolve(balls, boost, contact).0;
    Unmoved(balls, boost, contact);
    var ball := balls[j].Motion;
    assert Table.SaneBall(balls[j]) && BallUnder(balls[j], V);
    assert Friction.Sound(ball) && 0 <= c < 22;
    assert s >= 0.0 && L >= FN.Slowish + 1.01 * s && L >= 0.0 && M >= L;
    assert (j == struck ==> Size(ball.Spin) as real == s) && (j != struck ==> ball.Spin == 0);
    hide *; reveal Under, SpinLeft, BallUnder, Size, Resolvable;
    OneBounce(ball, c, V, s, L, M);
    Raised(balls, after, struck, L, M, j, j);
  }
  lemma CountedCushion(balls: Balls, boost: Boost, contact: Contact, start: real, h: Happened)
    requires Table.AllSane(balls) && Resolvable(contact) && Table.Stands(balls, contact) && contact.Kind == ContactKind.Cushion
    ensures Level(start, Counted(balls, boost, contact, h)) >= if contact.Other < 6 then Level(start, h) + 134.0 else 1.0013 * (Level(start, h) + 134.0)
  { ABounce(start, h); if contact.Other >= 6 { AJaw(start, h.(Bounces := h.Bounces + 1)); } }
  // What a cushion leaves of every ball.
  lemma Unmoved(balls: Balls, boost: Boost, contact: Contact)
    requires Table.AllSane(balls) && Resolvable(contact) && Table.Stands(balls, contact) && contact.Kind == ContactKind.Cushion && Moderate(boost)
    ensures var (after, next) := Table.Resolve(balls, boost, contact); next == boost && after[contact.Ball].Motion == Bounces.OffCushion(balls[contact.Ball].Motion, Cushions.Normal(contact.Other), Cushions.Facing(contact.Other)) && forall k :: 0 <= k < Table.Count && k != contact.Ball ==> after[k] == balls[k]
  { hide Bounces.OffCushion; }

  // Two balls.
  function Between(balls: Balls, contact: Contact): Vec requires Table.AllSane(balls) && Resolvable(contact) && contact.Kind == ContactKind.Ball { Vectors.Less(balls[contact.Ball].Place, balls[contact.Other].Place) }
  // They are just touching, and still meeting but for a hair.
  ghost predicate Touching(balls: Balls, contact: Contact) requires Table.AllSane(balls) && Resolvable(contact) && contact.Kind == ContactKind.Ball
  { var d := Between(balls, contact); Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && CU.StillMeeting(balls[contact.Other].Motion.Velocity, balls[contact.Ball].Motion.Velocity, d) }
  function Set(boost: Boost, a: Vec, b: Vec): Boost requires Friction.SoundVelocity(a) && Friction.SoundVelocity(b) { if boost.On && boost.Pending then boost.(Pending := false, Factor := Bounces.BoostFor(if Vectors.IsZero(a) then b else a)) else boost }

  lemma PairResolved(balls: Balls, boost: Boost, contact: Contact)
    requires Table.AllSane(balls) && Table.AllApart(balls) && Resolvable(contact) && Table.Stands(balls, contact) && contact.Kind == ContactKind.Ball && Moderate(boost)
    ensures var a, b, d := balls[contact.Other], balls[contact.Ball], Between(balls, contact); var ready := Set(boost, a.Motion.Velocity, b.Motion.Velocity); var (after, next) := Table.Resolve(balls, boost, contact);
      0 <= ready.Factor <= 3 * Unit && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && !Vectors.IsZero(d) && next == ready
      && (after[contact.Other].Motion, after[contact.Ball].Motion) == Bounces.Pair(a.Motion, b.Motion, d, IsBoosted(boost, contact.Other, a), IsBoosted(boost, contact.Ball, b), ready.Factor)
      && forall k :: 0 <= k < Table.Count && k != contact.Ball && k != contact.Other ==> after[k] == balls[k]
  { hide Bounces.Pair, Bounces.BoostFor; assert Table.PairApart(balls[contact.Other], balls[contact.Ball]); }
  lemma SetIsModerate(boost: Boost, a: Vec, b: Vec, M: real) requires Friction.SoundVelocity(a) && Friction.SoundVelocity(b) && AtMost(a, M) && AtMost(b, M) && M <= CU.Fastest && Moderate(boost)
    ensures var ready := Set(boost, a, b); Moderate(ready) && (boost.On ==> ready.On && !ready.Pending && ready.Factor <= CU.MostPower)
  { CU.ThePower(a, M); CU.ThePower(b, M); }

  function Factor(both: bool, boosted: bool): real { (if both then 1.22 else 1.0) * (if boosted then 1.36 else 1.0) }
  lemma PairUnfolds(a: Motion, b: Motion, d: Vec, boostA: bool, boostB: bool, factor: int32)
    requires Friction.Sound(a) && Friction.Sound(b) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && !Vectors.IsZero(d) && 0 <= factor <= 3 * Unit
    ensures var (p, q) := Bounces.Pair(a, b, d, boostA, boostB, factor); var x, y := Bounces.OffBall(a, d, b.Velocity, boostA, factor), Bounces.OffBall(b, Vectors.Back(d), a.Velocity, boostB, factor);
      p.Roll == x.Roll && p.Spin == x.Spin && q.Roll == y.Roll && q.Spin == y.Spin
  { hide Bounces.OffBall, Bounces.Parted; }
  lemma TwoMeet(a: Motion, b: Motion, d: Vec, boostA: bool, boostB: bool, factor: int32, V: real, both: bool)
    requires Friction.Sound(a) && Friction.Sound(b) && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && !Vectors.IsZero(d) && Vectors.Length(d) >= 19 * Unit && CU.StillMeeting(a.Velocity, b.Velocity, d)
    requires 0 <= factor <= 3 * Unit && (boostA || boostB ==> factor <= CU.MostPower) && AtMost(a.Velocity, V) && AtMost(a.Roll, V) && AtMost(b.Velocity, V) && AtMost(b.Roll, V) && FN.Slowish <= V <= CU.Fastest
    requires both || a.Velocity == Vec(0, 0) || b.Velocity == Vec(0, 0)
    ensures var (p, q) := Bounces.Pair(a, b, d, boostA, boostB, factor); var W := Factor(both, boostA || boostB) * V;
      AtMost(p.Velocity, W) && AtMost(p.Roll, W) && AtMost(q.Velocity, W) && AtMost(q.Roll, W) && Size(p.Spin) <= Size(a.Spin) && Size(q.Spin) <= Size(b.Spin)
  {
    var W := Factor(both, boostA || boostB) * V;
    var (p, q) := Bounces.Pair(a, b, d, boostA, boostB, factor);
    if boostA || boostB { CU.BoostedPairStaysUnder(a, b, d, boostA, boostB, factor, V, both); } else { CU.PairStaysUnder(a, b, d, factor, V, both); }
    CU.TheRest(a, d, b.Velocity, boostA, factor, V); CU.TheRest(b, Vectors.Back(d), a.Velocity, boostB, factor, V);
    PairUnfolds(a, b, d, boostA, boostB, factor);
    hide *; reveal Factor, CU.Faster, FN.Slowish, AtMost;
    Longer(p.Roll.X as real, p.Roll.Y as real, V, W); Longer(q.Roll.X as real, q.Roll.Y as real, V, W);
  }

  lemma CountedPair(balls: Balls, boost: Boost, contact: Contact, start: real, h: Happened)
    requires Table.AllSane(balls) && Resolvable(contact) && Table.Stands(balls, contact) && contact.Kind == ContactKind.Ball
    ensures var a, b := balls[contact.Other], balls[contact.Ball];
      Level(start, Counted(balls, boost, contact, h)) == Factor(Moves(a) && Moves(b), IsBoosted(boost, contact.Other, a) || IsBoosted(boost, contact.Ball, b)) * Level(start, h)
  { AClash(start, h); ABoost(start, h); ABoost(start, h.(Clashes := h.Clashes + 1)); }

  lemma AtTheBalls(balls: Balls, boost: Boost, contact: Contact, struck: int, start: real, h: Happened)
    requires Table.AllSane(balls) && Table.AllApart(balls) && Resolvable(contact) && Table.Stands(balls, contact) && contact.Kind == ContactKind.Ball && Moderate(boost) && Touching(balls, contact)
    requires Under(balls, struck, Level(start, h)) && Level(start, h) <= CU.Fastest
    ensures var next := Counted(balls, boost, contact, h); Under(Table.Resolve(balls, boost, contact).0, struck, Level(start, next)) && Level(start, next) >= Level(start, h) && Moderate(Table.Resolve(balls, boost, contact).1)
  {
    var L, M := Level(start, h), Level(start, Counted(balls, boost, contact, h));
    var i, j, d := contact.Other, contact.Ball, Between(balls, contact);
    var a, b, s := balls[i], balls[j], SpinLeft(balls, struck);
    var V := L - 1.01 * s;
    var both, x, y := Moves(a) && Moves(b), IsBoosted(boost, i, a), IsBoosted(boost, j, b);
    var ready := Set(boost, a.Motion.Velocity, b.Motion.Velocity);
    var after := Table.Resolve(balls, boost, contact).0;
    PairResolved(balls, boost, contact);
    assert BallUnder(a, V) && BallUnder(b, V);
    SetIsModerate(boost, a.Motion.Velocity, b.Motion.Velocity, V);
    TwoMeet(a.Motion, b.Motion, d, x, y, ready.Factor, V, both);
    CountedPair(balls, boost, contact, start, h);
    var left, W, f := SpinLeft(after, struck), Factor(both, x || y) * V, Factor(both, x || y);
    assert 0.0 <= left <= s;
    More(f, V, L, s, left);
    var p, q := after[i].Motion, after[j].Motion;
    hide *; reveal Under, SpinLeft, BallUnder, Size;
    Longer(p.Velocity.X as real, p.Velocity.Y as real, W, M - 1.01 * left); Longer(p.Roll.X as real, p.Roll.Y as real, W, M - 1.01 * left);
    Longer(q.Velocity.X as real, q.Velocity.Y as real, W, M - 1.01 * left); Longer(q.Roll.X as real, q.Roll.Y as real, W, M - 1.01 * left);
    Raised(balls, after, struck, L, M, i, j);
  }
  lemma More(f: real, V: real, L: real, s: real, left: real) requires (f == Factor(true, true) || f == Factor(true, false) || f == Factor(false, true) || f == Factor(false, false)) && V == L - 1.01 * s && V >= FN.Slowish && 0.0 <= left <= s
    ensures f * V <= f * L - 1.01 * left && f * L - 1.01 * left >= V && f * L >= L
  { if f == Factor(true, true) { } else if f == Factor(true, false) { } else if f == Factor(false, true) { } else { } }

  // A step finds them so.
  lemma {:isolate_assertions} FoundTouching2(balls: Balls, left: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && TC.EndsTouching(balls, left)
    ensures var first := Table.First(balls, left); Resolvable(first.Contact) && Touching(Table.Move(balls, first.Time), first.Contact)
  {
    var first := Table.First(balls, left);
    var after := Table.Move(balls, first.Time);
    FirstIsResolvable(balls, left);
    FT.FirstIsTimely(balls, left);
    var i, j, t := first.Contact.Other, first.Contact.Ball, first.Time;
    assert after[i] == Table.Gone(balls[i], t) && after[j] == Table.Gone(balls[j], t);
    assert Table.AllApart(after) && Table.AllSane(after);
    assert Table.PairApart(after[i], after[j]);
    TwoGone(balls[j], balls[i], after[j], after[i], t);
  }
  import FT = FoundTouching
  import Pockets
  lemma {:isolate_assertions} TwoGone(ball: Ball, other: Ball, b: Ball, a: Ball, t: int32)
    requires Table.SaneBall(ball) && Table.SaneBall(other) && 0 <= t <= Unit && b == Table.Gone(ball, t) && a == Table.Gone(other, t) && Table.IsInPlay(a) && Table.IsInPlay(b)
    requires t == Table.TimeBetween(ball, other) && Table.SaneBall(a) && Table.SaneBall(b) && Table.PairApart(a, b)
    ensures var d := Vectors.Less(b.Place, a.Place); Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && CU.StillMeeting(a.Motion.Velocity, b.Motion.Velocity, d)
  {
    var v, w, d := ball.Motion.Velocity, other.Motion.Velocity, Vectors.Less(b.Place, a.Place);
    assert a.Motion.Velocity == w && b.Motion.Velocity == v;
    LongEnough(d);
    var apart, closing := Vectors.Less(ball.Place, other.Place), Vectors.Less(v, w);
    FT.NotYetParting(apart, closing, t);
    TC.GoesTo(ball, t); TC.GoesTo(other, t);
    TC.OneSideMoved(ball.Place.X, other.Place.X, v.X, w.X, t, d.X);
    TC.OneSideMoved(ball.Place.Y, other.Place.Y, v.Y, w.Y, t, d.Y);
    TC.StillClosing(apart.X, apart.Y, closing.X, closing.Y, t, d.X, d.Y);
    TC.Reversed(v.X as int, w.X as int, d.X as int); TC.Reversed(v.Y as int, w.Y as int, d.Y as int);
    var ux, uy := closing.X as int, closing.Y as int;
    EitherWay(v.X, w.X); EitherWay(v.Y, w.Y);
  }
  lemma EitherWay(v: int, w: int) ensures (w - v) * (w - v) == (v - w) * (v - w) && Size(w - v) == Size(v - w) {}
  lemma LongEnough(d: Vec) requires Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Pockets.LengthSquared(d) >= Table.ClosestSquared ensures Vectors.Length(d) >= 19 * Unit
  {
    var l, D := Vectors.Length(d) as int, d.X as int * d.X as int + d.Y as int * d.Y as int;
    CU.SquareIsNear(d);
    assert Pockets.LengthSquared(d) as int == D;
    assert Table.ClosestSquared as int == 1253376 * 1253376;
    hide *;
    LongIs(D, l);
  }
  lemma LongIs(D: int, l: int) requires l >= 0 && 1253376 * 1253376 <= D <= (l + 363) * (l + 363) ensures l >= 19 * Unit { if l < 1245184 { SquareMono(l + 363, 1245547); assert false; } }

  // ---- a step ----

  // What happens in a step: the first contact, unless the guard holds a ball there or it no longer stands.
  ghost function StepCounted(balls: Balls, boost: Boost, left: int32, h: Happened): Happened requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit
  {
    FirstIsResolvable(balls, left);
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    if !held && Table.Stands(after, first.Contact) then Counted(after, boost, first.Contact, h) else h
  }

  // Up to the contact, a ball goes on as it was, stops, or drops.
  lemma OnTheWay(balls: Balls, step: int32, struck: int, L: real)
    requires WholeShot.Legal(balls) && 0 <= step <= Unit && Under(balls, struck, L)
    ensures Under(Table.Guard(balls, Table.Move(balls, step)).1, struck, L)
  {
    var moved := Table.Move(balls, step);
    GuardOnlyHolds(balls, moved);
    reveal AllKeptOrHeld;
    var after := Table.Guard(balls, moved).1;
    var V := L - 1.01 * SpinLeft(balls, struck);
    forall i | 0 <= i < Table.Count ensures BallUnder(after[i], V) && Size(after[i].Motion.Spin) <= Size(balls[i].Motion.Spin) {
      assert KeptOrHeld(balls[i], moved[i], after[i]) && moved[i] == Table.Gone(balls[i], step) by { hide Table.Guard, Table.Move; }
      NoTeleports.GoneIsShort(balls[i], step);
      NoneAtAll(V);
      assert after[i].Motion == balls[i].Motion || after[i].Motion == Table.AtRest(balls[i].Motion);
      assert BallUnder(balls[i], V);
    }
    hide *; reveal Under, SpinLeft, BallUnder, Size;
    var W := L - 1.01 * SpinLeft(after, struck);
    forall i | 0 <= i < Table.Count ensures BallUnder(after[i], W) {
      var m := after[i].Motion; assert BallUnder(after[i], V);
      Longer(m.Velocity.X as real, m.Velocity.Y as real, V, W); Longer(m.Roll.X as real, m.Roll.Y as real, V, W);
    }
    forall i | 0 <= i < Table.Count && i != struck ensures after[i].Motion.Spin == 0 { assert balls[i].Motion.Spin == 0; assert Size(after[i].Motion.Spin) <= Size(balls[i].Motion.Spin); }
  }

  lemma OneStep(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, struck: int, start: real, h: Happened)
    requires WholeShot.Legal(balls) && Moderate(boost) && 0 <= logged <= Table.LogSize && 0 < left <= Unit && Under(balls, struck, Level(start, h)) && Level(start, h) <= CU.Fastest
    ensures var next := StepCounted(balls, boost, left, h); var (_, after, set', _, _) := Table.Step(balls, boost, log, logged, left);
      Level(start, next) >= Level(start, h) && Under(after, struck, Level(start, next)) && Moderate(set')
  {
    var first, moved, held, checked, noted, count := NoTeleports.InParts(balls, boost, log, logged, left);
    FirstIsResolvable(balls, left);
    OnTheWay(balls, first.Time, struck, Level(start, h));
    if !held && Table.Stands(checked, first.Contact) {
      if first.Contact.Kind == ContactKind.Ball {
        GuardLeaves(balls, moved);
        assert TC.EndsTouching(balls, left) by { hide Table.Guard, Table.Move, Table.First, Table.Step; }
        FoundTouching2(balls, left);
        AtTheBalls(checked, boost, first.Contact, struck, start, h);
      } else { AtTheCushion(checked, boost, first.Contact, struck, start, h); }
      hide Table.Step, Table.First, Table.Move, Table.Guard, Table.LogPotted, Table.Resolve, Under, Counted;
    }
  }
  lemma GuardLeaves(before: Balls, after: Balls) requires Table.AllSane(before) && Table.AllApart(before) && forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i]) ensures !Table.Guard(before, after).0 ==> Table.Guard(before, after) == (false, after) {}

  // ---- a tick ----

  // The balls of which the sliding formula lengthens the roll.
  ghost predicate AnyLeaps(balls: Balls) requires Table.AllSane(balls) { exists i :: 0 <= i < Table.Count && Table.IsInPlay(balls[i]) && RollsStayUnder.Leaps(balls[i].Motion) }
  ghost function SlowCounted(balls: Balls, h: Happened): Happened requires Table.AllSane(balls) { h.(Ticks := h.Ticks + 1, Leaps := if AnyLeaps(balls) then h.Leaps + 1 else h.Leaps) }
  ghost function TickCounted(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, h: Happened): Happened
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    decreases Table.MostContacts - steps
  {
    hide Table.Step, StepCounted;
    if steps < Table.MostContacts && left > 0 then
      var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
      TickCounted(after, next, blank, rest, steps + 1, StepCounted(balls, boost, left, h))
    else SlowCounted(balls, h)
  }

  lemma SlowSpin(ball: Motion, slide: Slide) requires Friction.Sound(ball) && Friction.SoundSlide(slide) ensures Size(Friction.Tick(ball, slide).0.Spin) <= Size(ball.Spin)
  {
    if Friction.IsGoing(ball) && ball.Sliding {
      var spin := Friction.LessSpin(ball.Spin, Friction.Side);
      assert Friction.SlideStep(ball.Velocity, ball.Roll, spin).Spin == spin by { hide Vectors.Scale, Vectors.Direction, Vectors.Shorten, Vectors.SameDirection, Vectors.OppositeDirection, Friction.Traded; }
      hide Friction.SlideStep;
    }
  }
  lemma Slows(balls: Balls, struck: int, start: real, h: Happened)
    requires WholeShot.Legal(balls) && Under(balls, struck, Level(start, h))
    ensures var next := SlowCounted(balls, h); Level(start, next) >= Level(start, h) && Under(Table.Slow(balls), struck, Level(start, next))
  {
    var L, next, after := Level(start, h), SlowCounted(balls, h), Table.Slow(balls);
    var M, leaps, s := Level(start, next), AnyLeaps(balls), SpinLeft(balls, struck);
    var V := L - 1.01 * s;
    ATick(start, h);
    if leaps { ALeap(start, h.(Ticks := h.Ticks + 1)); }
    var most := if leaps then 2.42 * (V + 375.0) else V + 375.0;
    forall i | 0 <= i < Table.Count ensures AtMost(after[i].Motion.Velocity, most) && AtMost(after[i].Motion.Roll, most) && Size(after[i].Motion.Spin) <= Size(balls[i].Motion.Spin) {
      assert after[i] == Table.Slowed(balls[i]) && Table.SaneBall(balls[i]) && BallUnder(balls[i], V);
      var m := balls[i].Motion;
      if Table.IsInPlay(balls[i]) { OneSlowed(balls[i], V, leaps, most); }
      else { Longer(m.Velocity.X as real, m.Velocity.Y as real, V, most); Longer(m.Roll.X as real, m.Roll.Y as real, V, most); }
    }
    hide *; reveal Under, SpinLeft, BallUnder, Size;
    var left := SpinLeft(after, struck);
    assert 0.0 <= left <= s;
    var W := M - 1.01 * left;
    assert most <= W && W >= V;
    forall i | 0 <= i < Table.Count ensures BallUnder(after[i], W) { var m := after[i].Motion; Longer(m.Velocity.X as real, m.Velocity.Y as real, most, W); Longer(m.Roll.X as real, m.Roll.Y as real, most, W); }
    forall i | 0 <= i < Table.Count && i != struck ensures after[i].Motion.Spin == 0 { assert balls[i].Motion.Spin == 0; }
  }
  lemma OneSlowed(ball: Ball, V: real, leaps: bool, most: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && BallUnder(ball, V) && V >= FN.Slowish && (RollsStayUnder.Leaps(ball.Motion) ==> leaps) && most == if leaps then 2.42 * (V + 375.0) else V + 375.0
    ensures var after := Table.Slowed(ball); AtMost(after.Motion.Velocity, most) && AtMost(after.Motion.Roll, most) && Size(after.Motion.Spin) <= Size(ball.Motion.Spin)
  {
    var m, slide := ball.Motion, ball.Slide;
    var got := Friction.Tick(m, slide).0;
    FN.FrictionAddsNone(m, slide, V);
    RollsStayUnder.RollAfterFriction(m, slide, V);
    SlowSpin(m, slide);
    assert Table.Slowed(ball).Motion == got by { hide Friction.Tick; }
    var grown := RollsStayUnder.Grown(m, V);
    assert grown <= most;
    hide *; reveal AtMost, FN.Slowish;
    Longer(got.Velocity.X as real, got.Velocity.Y as real, V + 4.5, most); Longer(got.Roll.X as real, got.Roll.Y as real, grown, most);
  }

  // What happens only ever raises the level.
  lemma FactorIsMore(both: bool, boosted: bool, L: real) requires L >= 0.0 ensures Factor(both, boosted) * L >= L { RealMono(1.0, Factor(both, boosted), L); }
  lemma {:isolate_assertions} StepMore(balls: Balls, boost: Boost, left: int32, start: real, h: Happened) requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && Level(start, h) >= 0.0 ensures Level(start, StepCounted(balls, boost, left, h)) >= Level(start, h)
  {
    FirstIsResolvable(balls, left);
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    assert Table.AllSane(after) by { hide Table.First, Table.Move, Table.Guard; }
    hide *; reveal StepCounted, Resolvable, Table.Stands, Table.AllSane, Table.Count;
    if !held && Table.Stands(after, first.Contact) {
      if first.Contact.Kind == ContactKind.Cushion { CountedCushion(after, boost, first.Contact, start, h); }
      else { var a, b := after[first.Contact.Other], after[first.Contact.Ball]; CountedPair(after, boost, first.Contact, start, h); FactorIsMore(Moves(a) && Moves(b), IsBoosted(boost, first.Contact.Other, a) || IsBoosted(boost, first.Contact.Ball, b), Level(start, h)); }
    }
  }
  lemma SlowMore(balls: Balls, start: real, h: Happened) requires Table.AllSane(balls) && Level(start, h) >= 0.0 ensures Level(start, SlowCounted(balls, h)) >= Level(start, h)
  { ATick(start, h); ALeap(start, h.(Ticks := h.Ticks + 1)); }
  lemma TickMore(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, start: real, h: Happened)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && Level(start, h) >= 0.0
    ensures Level(start, TickCounted(balls, boost, blank, left, steps, h)) >= Level(start, h)
    decreases Table.MostContacts - steps
  {
    hide Table.Step, StepCounted, SlowCounted;
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
      StepMore(balls, boost, left, start, h);
      TickMore(after, next, blank, rest, steps + 1, start, StepCounted(balls, boost, left, h));
    } else { SlowMore(balls, start, h); }
  }

  // Every step of a tick keeps under the level that what has happened by then gives.
  lemma Steps(balls: Balls, boost: Boost, blank: ContactLog, log: ContactLog, logged: int32, left: int32, steps: int32, struck: int, start: real, h: Happened)
    requires WholeShot.Legal(balls) && Moderate(boost) && 0 <= logged <= Table.LogSize && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && Under(balls, struck, Level(start, h))
    requires Level(start, TickCounted(balls, boost, blank, left, steps, h)) <= CU.Fastest
    ensures var got := Table.Tick_Loop1(balls, boost, log, logged, left, steps); Under(got.0, struck, Level(start, TickCounted(balls, boost, blank, left, steps, h))) && Moderate(got.1)
    decreases Table.MostContacts - steps
  {
    hide Table.Step, StepCounted, Table.Slow, SlowCounted;
    assert Level(start, h) >= 0.0;
    hide Under;
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, now, count) := Table.Step(balls, boost, log, logged, left);
      StepIgnoresLog(balls, boost, log, blank, logged, 0, left);
      var here := StepCounted(balls, boost, left, h);
      StepMore(balls, boost, left, start, h);
      TickMore(after, next, blank, rest, steps + 1, start, here);
      OneStep(balls, boost, log, logged, left, struck, start, h);
      Steps(after, next, blank, now, count, rest, steps + 1, struck, start, here);
    } else { Slows(balls, struck, start, h); }
  }

  // ---- the shot ----

  // The balls after so many ticks, and what has happened by then. When the shot is over, nothing more does.
  ghost function Later(balls: Balls, boost: Boost, log: ContactLog, tick: int32, ticks: nat): Balls
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks
    decreases ticks
  {
    if ticks == 0 then balls else
      var (goesOn, after, next, now, _) := WholeShot.Next(balls, boost, log, 0, tick);
      if goesOn then Later(after, next, now, tick + 1, ticks - 1) else after
  }
  ghost function ShotCounted(balls: Balls, boost: Boost, log: ContactLog, tick: int32, ticks: nat, h: Happened): Happened
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks
    decreases ticks
  {
    if ticks == 0 then h else
      var (goesOn, after, next, now, _) := WholeShot.Next(balls, boost, log, 0, tick);
      var here := TickCounted(balls, boost, log, Unit, 0, h);
      if goesOn then ShotCounted(after, next, now, tick + 1, ticks - 1, here) else here
  }
  lemma ShotMore(balls: Balls, boost: Boost, log: ContactLog, tick: int32, ticks: nat, start: real, h: Happened)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && Level(start, h) >= 0.0
    ensures Level(start, ShotCounted(balls, boost, log, tick, ticks, h)) >= Level(start, h)
    decreases ticks
  {
    hide WholeShot.Next, TickCounted;
    if ticks > 0 {
      var (goesOn, after, next, now, _) := WholeShot.Next(balls, boost, log, 0, tick);
      TickMore(balls, boost, log, Unit, 0, start, h);
      if goesOn { ShotMore(after, next, now, tick + 1, ticks - 1, start, TickCounted(balls, boost, log, Unit, 0, h)); }
    }
  }
  lemma StillIsUnder(balls: Balls, struck: int, L: real) requires WholeShot.AllStill(balls) && 0 <= struck < Table.Count && L >= FN.Slowish ensures Under(balls, struck, L)
  { NoneAtAll(L); }
  lemma TheNextTick(balls: Balls, boost: Boost, log: ContactLog, tick: int32, struck: int, start: real, h: Happened)
    requires WholeShot.Legal(balls) && Moderate(boost) && 0 <= tick < WholeShot.MostTicks && Under(balls, struck, Level(start, h)) && Level(start, TickCounted(balls, boost, log, Unit, 0, h)) <= CU.Fastest
    ensures var got := WholeShot.Next(balls, boost, log, 0, tick); Under(got.1, struck, Level(start, TickCounted(balls, boost, log, Unit, 0, h))) && (got.0 ==> Moderate(got.2))
  {
    var next := Level(start, TickCounted(balls, boost, log, Unit, 0, h));
    assert Level(start, h) >= FN.Slowish;
    TickMore(balls, boost, log, Unit, 0, start, h);
    Steps(balls, boost, log, log, 0, Unit, 0, struck, start, h);
    var got := WholeShot.Next(balls, boost, log, 0, tick);
    if !got.0 { StillIsUnder(got.1, struck, next); }
    else { assert (got.1, got.2) == (Table.Tick(balls, boost, log, 0).0, Table.Tick(balls, boost, log, 0).1) by { hide Table.Tick; } }
  }
  lemma {:isolate_assertions} AllTheShot(balls: Balls, boost: Boost, log: ContactLog, tick: int32, ticks: nat, struck: int, start: real, h: Happened)
    requires WholeShot.Legal(balls) && Moderate(boost) && 0 <= tick < WholeShot.MostTicks && Under(balls, struck, Level(start, h)) && Level(start, ShotCounted(balls, boost, log, tick, ticks, h)) <= CU.Fastest
    ensures Under(Later(balls, boost, log, tick, ticks), struck, Level(start, ShotCounted(balls, boost, log, tick, ticks, h)))
    decreases ticks
  {
    assert Level(start, h) >= 0.0;
    hide *; reveal WholeShot.Legal, Moderate, ShotCounted, Later, Unit, Table.MostContacts;
    if ticks > 0 {
      var (goesOn, after, next, now, _) := WholeShot.Next(balls, boost, log, 0, tick);
      var here := TickCounted(balls, boost, log, Unit, 0, h);
      TickMore(balls, boost, log, Unit, 0, start, h);
      if goesOn { ShotMore(after, next, now, tick + 1, ticks - 1, start, here); }
      TheNextTick(balls, boost, log, tick, struck, start, h);
      if goesOn { AllTheShot(after, next, now, tick + 1, ticks - 1, struck, start, here); }
    }
  }

  // What the strike gives: the faster of the speed and the roll, and all that the side spin can still add. (Never less than 8.5 px a
  // tick: under that, the slide's own steps are what is left.)
  function Given(m: Motion): real requires Friction.Sound(m)
  { Greater(FN.Slowish, Greater((Vectors.Length(m.Velocity) + 363) as real, (Vectors.Length(m.Roll) + 363) as real)) + 1.01 * Size(m.Spin) as real }
  function Greater(a: real, b: real): real { if a >= b then a else b }
  lemma AtTheStrike(balls: Balls, struck: int32, tip: Vec, offset: Vec)
    requires WholeShot.Legal(balls) && WholeShot.AllStill(balls) && 0 <= struck < Table.Count && Strike.IsLegal(tip, offset)
    ensures Under(WholeShot.Begin(balls, struck, tip, offset), struck, Given(Strike.Struck(tip, offset)))
  {
    var m, after := Strike.Struck(tip, offset), WholeShot.Begin(balls, struck, tip, offset);
    var V := Given(m) - 1.01 * Size(m.Spin) as real;
    FN.NearItsLength(m.Velocity); FN.NearItsLength(m.Roll);
    NoneAtAll(V);
    Longer(m.Velocity.X as real, m.Velocity.Y as real, (Vectors.Length(m.Velocity) + 363) as real, V); Longer(m.Roll.X as real, m.Roll.Y as real, (Vectors.Length(m.Roll) + 363) as real, V);
    hide Strike.Struck, Given;
    forall i | 0 <= i < Table.Count ensures BallUnder(after[i], V) { assert WholeShot.Still(balls[i]); }
  }
  // The break's extra power as a shot begins: off, or waiting for the first contact.
  predicate Fresh(boost: Boost) { boost.On == boost.Pending && 0 <= boost.Factor <= 3 * Unit }

  // THE THEOREM: from the strike on, no ball is ever faster than the strike's own level, times what the contacts since can have made of it.
  // It holds as long as that comes to no more than 45 px a tick. Past that the kernel's own limit is what is left: 64 px a tick each way.
  lemma {:isolate_assertions} T7_BoundedByTheStrike(balls: Balls, struck: int32, tip: Vec, offset: Vec, boost: Boost, log: ContactLog, ticks: nat)
    requires WholeShot.Legal(balls) && WholeShot.AllStill(balls) && 0 <= struck < Table.Count && Strike.IsLegal(tip, offset) && Fresh(boost)
    ensures var begun := WholeShot.Begin(balls, struck, tip, offset); var most := Level(Given(Strike.Struck(tip, offset)), ShotCounted(begun, boost, log, 0, ticks, NothingYet));
      most <= CU.Fastest ==> forall i :: 0 <= i < Table.Count ==> AtMost(Later(begun, boost, log, 0, ticks)[i].Motion.Velocity, most)
  {
    var begun, start := WholeShot.Begin(balls, struck, tip, offset), Given(Strike.Struck(tip, offset));
    var most := Level(start, ShotCounted(begun, boost, log, 0, ticks, NothingYet));
    AtFirst(start);
    AtTheStrike(balls, struck, tip, offset);
    assert WholeShot.Legal(begun) && Moderate(boost) && 0 < WholeShot.MostTicks;
    hide *;
    if most <= CU.Fastest {
      AllTheShot(begun, boost, log, 0, ticks, struck, start, NothingYet);
      var end := Later(begun, boost, log, 0, ticks);
      reveal Under, SpinLeft, BallUnder, Size, Table.Count, AtMost;
      forall i | 0 <= i < Table.Count ensures AtMost(end[i].Motion.Velocity, most) { var v := end[i].Motion.Velocity; assert BallUnder(end[i], most - 1.01 * SpinLeft(end, struck)); Longer(v.X as real, v.Y as real, most - 1.01 * SpinLeft(end, struck), most); }
    }
  }
}
