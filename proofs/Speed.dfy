include "CushionEnergy.dfy"

// T7: what a tick of friction can do to a speed. The spin turns into speed, and never into more than the ball had of either: it
// ends no faster than the faster of its speed and its roll. (Below 8.5 px a tick the game's rounding, which is part of how it
// feels, can give a little more than that, but never past 8.5.)
module FrictionAddsNone {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened TheTurn
  import opened OffTheCushion
  import Fix
  import Friction
  import Vectors

  const Slowish: real := 557056.0

  // A vector and the length the game has for it.
  lemma NearItsLength(v: Vec) requires Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000) ensures AtMost(v, (Vectors.Length(v) + 363) as real)
  {
    var x, y, l := v.X as int, v.Y as int, Vectors.Length(v) as int;
    var r := l / 256;
    ProductWithin(x, x, 0x1000_0000, 0x1000_0000); ProductWithin(y, y, 0x1000_0000, 0x1000_0000);
    assert Vectors.Norm(v) as int == x * x / Unit + y * y / Unit by { reveal Fix.Times64(); }
    var n := x * x / Unit + y * y / Unit;
    assert IsRoot(r, n);
    LengthIsUnder(x, y, l);
    assert (l + 256) * (l + 256) == Unit * ((r + 1) * (r + 1));
    assert n + 1 <= (r + 1) * (r + 1);
    assert x * x + y * y < Unit * n + 2 * Unit;
    assert (l + 363) * (l + 363) == (l + 256) * (l + 256) + 214 * (l + 256) + 11449;
    assert Far(x, y) <= (l + 363) * (l + 363) by { reveal Far; }
    Whole(l + 363, l + 363);
    AsShorter(x, y, (l + 363) as real);
  }
  lemma LengthIsNoMore(v: Vec, R: real) requires Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000) && AtMost(v, R) ensures Vectors.Length(v) as real <= R
  {
    var x, y, l := v.X as int, v.Y as int, Vectors.Length(v) as int;
    ProductWithin(x, x, 0x1000_0000, 0x1000_0000); ProductWithin(y, y, 0x1000_0000, 0x1000_0000);
    assert Vectors.Norm(v) as int == x * x / Unit + y * y / Unit by { reveal Fix.Times64(); }
    LengthIsUnder(x, y, l);
    FromShorter(x, y, R);
    assert l * l <= Far(x, y) by { reveal Far; }
    Whole(l, l);
    RealSquares(l as real, R);
  }

  // The unit vector the game has for a short vector can be longer than 1.
  function UnitIs(l: int): real requires l > 0 { 65536.0 + 23789568.0 / l as real }
  lemma TheUnit(v: Vec) requires Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000)
    ensures var l := Vectors.Length(v); if l == 0 then Vectors.Direction(v) == Vec(0, 0) else AtMost(Vectors.Direction(v), UnitIs(l))
  {
    var l := Vectors.Length(v);
    if l > 0 {
      NearItsLength(v);
      var d := Vectors.Direction(v);
      TheDirectionIs(v, l);
      hide *;
      ByOneOver(v.X, v.Y, l, d.X, d.Y);
    }
  }
  lemma TheDirectionIs(t: Vec, l: int32) requires Within(t.X, 0x200_0000) && Within(t.Y, 0x200_0000) && l == Vectors.Length(t) && l > 0
    ensures var d := Vectors.Direction(t); d.X as int == Cut(t.X * Unit, l) && d.Y as int == Cut(t.Y * Unit, l)
  { reveal Fix.Over(); FitsOver(t.X, l); FitsOver(t.Y, l); }
  lemma ByOneOver(x: int, y: int, l: int, dx: int, dy: int) requires l > 0 && Shorter(x as real, y as real, (l + 363) as real) && dx == Cut(x * Unit, l) && dy == Cut(y * Unit, l) ensures Shorter(dx as real, dy as real, UnitIs(l))
  {
    var k := 65536.0 / l as real;
    var a, b, R := k * x as real, k * y as real, k * (l + 363) as real;
    Positive(l, k);
    Multiplied(x as real, y as real, (l + 363) as real, k, a, b, R);
    AUnit(l, k);
    CutIsLess(x, l, k); CutIsLess(y, l, k);
    hide *;
    Smaller(a, b, dx as real, dy as real, R);
  }
  lemma AUnit(l: int, k: real) requires l > 0 && k == 65536.0 / l as real ensures k * (l + 363) as real == UnitIs(l)
  { assert k * l as real == 65536.0; assert k * 363.0 == 23789568.0 / l as real; assert k * (l + 363) as real == k * l as real + k * 363.0; }
  lemma AtMostTwoAndABit(l: int) requires l >= 256 ensures 0.0 <= UnitIs(l) <= 158464.0 && (l >= 1024 ==> UnitIs(l) <= 88768.0) {}

  // A vector times a fraction, rounded down.
  lemma PartOf(d: Vec, g: int32, R: real, S: real) requires AtMost(d, R) && 0 <= g <= Unit && Within(d.X, 0x80_0000) && Within(d.Y, 0x80_0000) && S == g as real / 65536.0 * R ensures AtMost(Vectors.Scale(d, g), S + 1.5)
  {
    var k := g as real / 65536.0;
    var a, b := k * d.X as real, k * d.Y as real;
    Multiplied(d.X as real, d.Y as real, R, k, a, b, S);
    var w := Vectors.Scale(d, g);
    assert w.X as int == d.X as int * g as int / Unit && w.Y as int == d.Y as int * g as int / Unit by { reveal Fix.Times(); }
    Floored(d.X, g); Floored(d.Y, g);
    hide *;
    NearlyAsLong(a, b, S, w.X as real, w.Y as real, 1.0);
  }

  // What a tick trades between speed and roll: 0.088 of a fast one, and about 0.3 px a tick of a slow one.
  const Share: real := 378612280.0 / 4294967296.0
  predicate IsShort(l: int) { l == 0 || Friction.SpinTransfer < Cut(4294967296, l) }

  // Of one that is slower than 3.33 px a tick.
  lemma TradedShort(v: Vec) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && IsShort(Vectors.Length(v))
    ensures Vectors.Length(v) <= 218451 && AtMost(Friction.Traded(v), 46570.0)
  {
    var l := Vectors.Length(v);
    var t := Friction.Traded(v);
    TransferIs(l);
    if l == 0 { TradedNothing(v); NoneAtAll(46570.0); }
    else {
      CutBounds(4294967296, l);
      if l > 218451 { Mono(218452, l, 19661); Mono(19661, Cut(4294967296, l), l); assert false; }
      TheUnit(v);
      AtMostTwoAndABit(l);
      var d := Vectors.Direction(v);
      Longer(d.X as real, d.Y as real, UnitIs(l), 158464.0);
      PartOf(d, Friction.Linear, 158464.0, 19258.0 / 65536.0 * 158464.0);
      Longer(t.X as real, t.Y as real, 19258.0 / 65536.0 * 158464.0 + 1.5, 46570.0);
    }
  }
  lemma TradedNothing(v: Vec) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && Vectors.Length(v) == 0 ensures Friction.Traded(v) == Vec(0, 0)
  {
    NothingOfNothing(Friction.Linear);
    var part := Vectors.Over(v, 0);
    assert part == Vec(0, 0);
    calc { Friction.Traded(v); == Vectors.Scale(part, Friction.Linear); == Vectors.Scale(Vec(0, 0), Friction.Linear); }
  }
  lemma NothingOfNothing(g: int32) requires 0 <= g <= Unit ensures Vectors.Scale(Vec(0, 0), g) == Vec(0, 0) { reveal Fix.Times(); assert 0 * g == 0; }
  lemma TransferIs(l: int32) requires 0 <= l <= 0x2000_0000 ensures l > 0 ==> Fix.Over(65536, l) as int == Cut(4294967296, l) || l < 4
  { reveal Fix.Over(); if l >= 4 { CutBounds(4294967296, l); assert Within(Cut(4294967296, l), 0x4000_0000); } }

  // Of a faster one: what it keeps, and what the other gets.
  lemma TradedLong(v: Vec, A: real) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && !IsShort(Vectors.Length(v)) && AtMost(v, A)
    ensures var t := Friction.Traded(v); AtMost(t, Share * A + 2.25) && Shorter((v.X as int - t.X as int) as real, (v.Y as int - t.Y as int) as real, (1.0 - Share) * A + 2.25)
  {
    var l := Vectors.Length(v);
    var t := Friction.Traded(v);
    TransferIs(l);
    ShareOf(v.X); ShareOf(v.Y);
    assert t.X as int == v.X as int * 19660 / Unit * 19258 / Unit && t.Y as int == v.Y as int * 19660 / Unit * 19258 / Unit by { reveal Fix.Times(); }
    FromShorter(v.X, v.Y, A);
    hide *;
    Shared(v.X, v.Y, t.X, t.Y, A);
  }
  lemma ShareOf(x: int) ensures var t := x * 19660 / Unit * 19258 / Unit; Near(t, Share * x as real, 1.5)
  {
    var a := x * 19660 / Unit;
    var t := a * 19258 / Unit;
    assert 0 <= x * 19660 - a * Unit < Unit;
    assert 0 <= a * 19258 - t * Unit < Unit;
    assert 0 <= x * 378612280 - t * 4294967296 < 4294967296 + 19258 * 65536;
  }
  lemma Shared(x: int, y: int, p: int, q: int, A: real) requires Shorter(x as real, y as real, A) && Near(p, Share * x as real, 1.5) && Near(q, Share * y as real, 1.5)
    ensures Shorter(p as real, q as real, Share * A + 2.25) && Shorter((x - p) as real, (y - q) as real, (1.0 - Share) * A + 2.25)
  {
    var X, Y, R := Share * x as real, Share * y as real, Share * A;
    Multiplied(x as real, y as real, A, Share, X, Y, R);
    NearlyAsLong(X, Y, R, p as real, q as real, 1.5);
    var X', Y', R' := (1.0 - Share) * x as real, (1.0 - Share) * y as real, (1.0 - Share) * A;
    Multiplied(x as real, y as real, A, 1.0 - Share, X', Y', R');
    assert X' == x as real - X && Y' == y as real - Y;
    NearlyAsLong(X', Y', R', (x - p) as real, (y - q) as real, 1.5);
  }

  // One of the two after the trade: it gives and takes. M is the faster of the two.
  lemma AfterTheTrade(v: Vec, r: Vec, M: real)
    requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && Within(r.X, Friction.FastestRoll) && Within(r.Y, Friction.FastestRoll)
    requires AtMost(v, M) && AtMost(r, M) && M >= Slowish
    ensures var given, taken := Friction.Traded(v), Friction.Traded(r); Shorter((v.X as int - given.X as int + taken.X as int) as real, (v.Y as int - given.Y as int + taken.Y as int) as real, M + 4.5)
  {
    var given, taken := Friction.Traded(v), Friction.Traded(r);
    var a, b := v.X as int - given.X as int, v.Y as int - given.Y as int;
    var keeps, gets: real;
    if IsShort(Vectors.Length(v)) {
      TradedShort(v);
      NearItsLength(v);
      Longer(v.X as real, v.Y as real, (Vectors.Length(v) + 363) as real, 218814.0);
      var back := Vec(-given.X, -given.Y);
      NoLonger(back, given, 46570.0);
      Together(v.X as real, v.Y as real, 218814.0, back.X as real, back.Y as real, 46570.0);
      assert a as real == v.X as real + back.X as real && b as real == v.Y as real + back.Y as real;
      keeps := 218814.0 + 46570.0;
    } else { TradedLong(v, M); keeps := (1.0 - Share) * M + 2.25; }
    if IsShort(Vectors.Length(r)) { TradedShort(r); gets := 46570.0; } else { TradedLong(r, M); gets := Share * M + 2.25; }
    Together(a as real, b as real, keeps, taken.X as real, taken.Y as real, gets);
    NeverMore(M, keeps, gets);
    Longer(a as real + taken.X as real, b as real + taken.Y as real, keeps + gets, M + 4.5);
  }
  lemma NeverMore(M: real, keeps: real, gets: real) requires M >= Slowish && (keeps == 265384.0 || keeps == (1.0 - Share) * M + 2.25) && (gets == 46570.0 || gets == Share * M + 2.25) ensures keeps + gets <= M + 4.5
  { assert 0.0881 <= Share <= 0.0882; RealMono(Share, 0.0882, M); RealMono(0.0881, Share, M); assert (1.0 - Share) * M == M - Share * M; }

  // Shortened, it is no longer.
  lemma ShorterStill(v: Vec, amount: int32, R: real) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && 0 <= amount && AtMost(v, R) ensures AtMost(Vectors.Shorten(v, amount), R)
  {
    var l := Vectors.Length(v);
    FromShorter(v.X, v.Y, R);
    if l <= amount { NoneAtAll(R); }
    else {
      ScaledIsClose(v.X, l, l - amount); ScaledIsClose(v.Y, l, l - amount);
      var after := Vectors.Shorten(v, amount);
      assert NoBigger(after, v) by { reveal Fix.Over(), Fix.Times(); FitsOver(v.X, l); FitsOver(v.Y, l); }
      NoLonger(after, v, R);
    }
  }

  // Lengthened by up to 0.3 px a tick.
  lemma LengthenedBy(v: Vec, amount: int32, R: real) requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && 0 <= amount <= 19258 && AtMost(v, R)
    ensures AtMost(Friction.Lengthened(v, amount), R + amount as real * 2.418 + 1.5) && (Vectors.Length(v) >= 1024 ==> AtMost(Friction.Lengthened(v, amount), R + amount as real * 1.3545 + 1.5))
  {
    var l := Vectors.Length(v);
    var d, w := Vectors.Direction(v), Friction.Lengthened(v, amount);
    var more := Vectors.Scale(d, amount);
    TheUnit(v);
    assert w.X as int == v.X as int + more.X as int && w.Y as int == v.Y as int + more.Y as int;
    if l == 0 { NothingOfNothing(amount); assert w == v; FromShorter(v.X, v.Y, R); Longer(w.X as real, w.Y as real, R, R + amount as real * 2.418 + 1.5); }
    else {
      AtMostTwoAndABit(l);
      Longer(d.X as real, d.Y as real, UnitIs(l), 158464.0);
      GivenMore(v, d, more, w, amount, R, 158464.0, 2.418);
      if l >= 1024 { Longer(d.X as real, d.Y as real, UnitIs(l), 88768.0); GivenMore(v, d, more, w, amount, R, 88768.0, 1.3545); }
    }
  }
  lemma GivenMore(v: Vec, d: Vec, more: Vec, w: Vec, amount: int32, R: real, unit: real, k: real)
    requires AtMost(v, R) && AtMost(d, unit) && Within(d.X, 2 * Unit) && Within(d.Y, 2 * Unit) && 0 <= amount <= 19258 && more == Vectors.Scale(d, amount) && 0.0 <= unit <= 65536.0 * k
    requires w.X as int == v.X as int + more.X as int && w.Y as int == v.Y as int + more.Y as int
    ensures AtMost(w, R + amount as real * k + 1.5)
  {
    var S := amount as real / 65536.0 * unit;
    PartOf(d, amount, unit, S);
    RealMono(unit, 65536.0 * k, amount as real / 65536.0);
    assert amount as real / 65536.0 * (65536.0 * k) == amount as real * k;
    Together(v.X as real, v.Y as real, R, more.X as real, more.Y as real, S + 1.5);
    Longer(v.X as real + more.X as real, v.Y as real + more.Y as real, R + (S + 1.5), R + amount as real * k + 1.5);
  }

  // The two along one line.
  lemma AlongOneLine(v: Vec, r: Vec, M: real)
    requires Friction.Sound(Motion(v, r, 0, true)) && AtMost(v, M) && AtMost(r, M) && M >= Slowish
    ensures var after := Friction.SlideAlong(v, r, Vectors.Length(r) - Vectors.Length(v)); AtMost(after.0, M) && AtMost(after.1, M)
  {
    var lv, lr := Vectors.Length(v), Vectors.Length(r);
    var excess := lr - lv;
    ShorterStill(v, Friction.Linear, M); ShorterStill(v, Friction.Reduced, M); ShorterStill(r, Friction.Linear, M);
    if excess < -26961 {
      LengthIsNoMore(v, M);
      if Vectors.IsZero(r) { FromNothing(Vectors.Shorten(v, Friction.Reduced), M); }
      else {
        NearItsLength(r);
        LengthenedBy(r, Friction.Linear, (lr + 363) as real);
        var w := Friction.Lengthened(r, Friction.Linear);
        if lr >= 1024 { Longer(w.X as real, w.Y as real, (lr + 363) as real + 19258.0 * 1.3545 + 1.5, M); }
        else { Longer(w.X as real, w.Y as real, (lr + 363) as real + 19258.0 * 2.418 + 1.5, M); }
      }
    } else if excess > 26961 {
      LengthIsNoMore(r, M);
      NearItsLength(v);
      LengthenedBy(v, Friction.Reduced, (lv + 363) as real);
      var w := Friction.Lengthened(v, Friction.Reduced);
      Longer(w.X as real, w.Y as real, (lv + 363) as real + 7703.0 * 2.418 + 1.5, M);
    }
  }
  lemma FromNothing(slower: Vec, M: real) requires Within(slower.X, Friction.FastestRoll) && Within(slower.Y, Friction.FastestRoll) && M >= Slowish ensures AtMost(Friction.Lengthened(Vectors.Direction(slower), Friction.Linear), M)
  {
    var d := Vectors.Direction(slower);
    TheUnit(slower);
    var l := Vectors.Length(slower);
    if l == 0 { NoneAtAll(158464.0); } else { AtMostTwoAndABit(l); Longer(d.X as real, d.Y as real, UnitIs(l), 158464.0); }
    LengthenedBy(d, Friction.Linear, 158464.0);
    var w := Friction.Lengthened(d, Friction.Linear);
    Longer(w.X as real, w.Y as real, 158464.0 + 19258.0 * 2.418 + 1.5, M);
  }

  // One tick of a slide. The speed ends no faster than M, the faster of the two, but for 4.5 of 65536 to a pixel.
  lemma SlideAddsNone(v: Vec, r: Vec, spin: int32, M: real)
    requires Friction.Sound(Motion(v, r, spin, true)) && AtMost(v, M) && AtMost(r, M) && M >= Slowish
    ensures AtMost(Friction.SlideStep(v, r, spin).Velocity, M + 4.5)
  {
    var after := Friction.SlideStep(v, r, spin);
    var opposite := Vectors.OppositeDirection(v, r);
    if Vectors.SameDirection(v, r) || opposite || Vectors.Length(r) == 0 {
      var (along, rollAlong) := if opposite then (Vectors.Shorten(v, Friction.Reduced), Vectors.Shorten(r, Friction.Linear)) else Friction.SlideAlong(v, r, Vectors.Length(r) - Vectors.Length(v));
      if opposite { ShorterStill(v, Friction.Reduced, M); } else { AlongOneLine(v, r, M); }
      CapIsNoLonger(along, M, M + 4.5);
      assert after.Velocity == Friction.KeptVelocity(along);
    } else {
      var given, taken := Friction.Traded(v), Friction.Traded(r);
      var step := Vectors.Less(taken, given);
      if 4 * Vectors.Norm(step) >= Vectors.Norm(Vectors.Less(v, r)) {
        var middle := Vectors.Scale(Vectors.Add(v, r), 32768);
        TheMiddle(v, r, M);
        CapIsNoLonger(middle, M + 1.5, M + 4.5);
        assert after.Velocity == Friction.KeptVelocity(middle);
      } else {
        AfterTheTrade(v, r, M);
        var gone := Vectors.Add(v, step);
        assert gone.X as int == v.X as int - given.X as int + taken.X as int && gone.Y as int == v.Y as int - given.Y as int + taken.Y as int;
        CapIsNoLonger(gone, M + 4.5, M + 4.5);
        CapIsNoLonger(v, M, M + 4.5);
        assert after.Velocity == Friction.KeptVelocity(gone) || after.Velocity == Friction.KeptVelocity(v);
      }
    }
  }
  lemma CapIsNoLonger(v: Vec, R: real, S: real) requires AtMost(v, R) && R <= S ensures AtMost(Friction.KeptVelocity(v), S)
  { FromShorter(v.X, v.Y, R); Longer(v.X as real, v.Y as real, R, S); NoLonger(Friction.KeptVelocity(v), v, S); }
  lemma TheMiddle(v: Vec, r: Vec, M: real) requires Within(v.X, 0x80_0000) && Within(v.Y, 0x80_0000) && Within(r.X, 0x80_0000) && Within(r.Y, 0x80_0000) && AtMost(v, M) && AtMost(r, M)
    ensures AtMost(Vectors.Scale(Vectors.Add(v, r), 32768), M + 1.5)
  {
    var both, w := Vectors.Add(v, r), Vectors.Scale(Vectors.Add(v, r), 32768);
    Together(v.X as real, v.Y as real, M, r.X as real, r.Y as real, M);
    var X, Y := 0.5 * (v.X as real + r.X as real), 0.5 * (v.Y as real + r.Y as real);
    Multiplied(v.X as real + r.X as real, v.Y as real + r.Y as real, M + M, 0.5, X, Y, M);
    assert w.X as int == both.X as int * 32768 / Unit && w.Y as int == both.Y as int * 32768 / Unit by { reveal Fix.Times(); }
    NearlyAsLong(X, Y, M, w.X as real, w.Y as real, 1.0);
  }

  // THE THEOREM: a tick of friction, rolling or sliding, leaves a ball no faster than the faster of its speed and its roll.
  lemma FrictionAddsNone(ball: Motion, slide: Slide, M: real)
    requires Friction.Sound(ball) && Friction.SoundSlide(slide) && AtMost(ball.Velocity, M) && AtMost(ball.Roll, M) && M >= Slowish
    ensures AtMost(Friction.Tick(ball, slide).0.Velocity, M + 4.5)
  {
    var v := ball.Velocity;
    if !Friction.IsGoing(ball) { Longer(v.X as real, v.Y as real, M, M + 4.5); }
    else if !ball.Sliding { ShorterStill(v, Friction.Rotation, M); CapIsNoLonger(Vectors.Shorten(v, Friction.Rotation), M, M + 4.5); }
    else {
      var spin := Friction.LessSpin(ball.Spin, Friction.Side);
      SlideAddsNone(v, ball.Roll, spin, M);
      assert Friction.Tick(ball, slide).0.Velocity == Friction.SlideStep(v, ball.Roll, spin).Velocity;
    }
  }

  // A rolling ball only slows.
  lemma RollingOnlySlows(ball: Motion, slide: Slide, M: real) requires Friction.Sound(ball) && Friction.SoundSlide(slide) && !ball.Sliding && AtMost(ball.Velocity, M) ensures AtMost(Friction.Tick(ball, slide).0.Velocity, M)
  { if Friction.IsGoing(ball) { ShorterStill(ball.Velocity, Friction.Rotation, M); CapIsNoLonger(Vectors.Shorten(ball.Velocity, Friction.Rotation), M, M); } }
}
