include "Speed.dfy"

// T25: how a break's power varies. The game draws a number from 1 to 65536 (0 leaves the strike as it is).
module TheBreaksDraw {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened TheTurn
  import opened OffTheCushion
  import opened FrictionAddsNone
  import Aiming
  import Fix
  import Friction
  import Strike
  import Vectors

  // How far the cue was pulled, before any boost: from the ball's centre, and from its edge, which is what counts.
  function Back(tip: Vec, boosted: bool): (pulled: int32) requires Vectors.Bounded(tip) && Vectors.Length(tip) <= 12189696
    ensures 0 <= pulled <= Vectors.Length(tip)
  {
    var length := Vectors.Length(tip);
    assert 0 <= Fix.Over(length, Strike.BreakStretch) <= length by { reveal Fix.Over(); Stretched(length); }
    if boosted then Fix.Over(length, Strike.BreakStretch) else length
  }
  function Pull(tip: Vec, boosted: bool): int32 requires Vectors.Bounded(tip) && Vectors.Length(tip) <= 12189696 { Back(tip, boosted) - Strike.Radius }

  lemma Stretched(l: int) requires 0 <= l <= 0x100_0000 ensures 0 <= Cut(l * Unit, 91750) <= l
  { CutBounds(l * Unit, 91750); Mono(65536, 91750, l); var q := Cut(l * Unit, 91750); if q > l { Mono(l + 1, q, 91750); assert false; } }

  // The shortest pull that is varied: 1 px, less what rounding can take off it.
  const Enough: int32 := Unit - Strike.BreakHair

  function Least(power: int32): int32 requires Enough <= power <= Strike.FullPower { Fix.Most(power - Strike.BreakSpread, Unit) + Strike.BreakHair }
  function MostOf(power: int32): int32 requires Enough <= power <= Strike.FullPower { Fix.Least(power + Strike.BreakSpread, Strike.FullPower) - Strike.BreakHair }

  // What is drawn.
  function Drawn(power: int32, draw: int32): (played: int32) requires Enough <= power <= Strike.FullPower && 0 <= draw <= Unit
    ensures Least(power) <= played <= MostOf(power)
  {
    Steps(MostOf(power) - Least(power), draw);
    Least(power) + Fix.Times(MostOf(power) - Least(power), draw)
  }
  lemma Steps(width: int32, draw: int32) requires 0 <= width <= 20 * Unit && 0 <= draw <= Unit
    ensures Fits(width, draw) && Fix.Times(width, draw) as int == width * draw / Unit && 0 <= Fix.Times(width, draw) <= width
  { reveal Fix.Times(); ProductWithin(width, draw, width, Unit); Mono(draw, Unit, width); }

  // The range is at least 8.9 px wide. Each of the 65,536 draws gives a pull of its own, and they lie evenly over it, to
  // 1/65536 px. So every part of the range is as likely as any other of its size.
  lemma EvenlySpread(power: int32, draw: int32) requires Enough <= power <= Strike.FullPower && 0 <= draw < Unit
    ensures var width := MostOf(power) - Least(power); 583270 <= width <= 20 * Unit && Drawn(power, draw) as int == Least(power) + width * draw / Unit
    ensures Drawn(power, draw + 1) > Drawn(power, draw) && Drawn(power, 0) == Least(power) && Drawn(power, Unit) == MostOf(power)
  {
    var width := MostOf(power) - Least(power);
    Steps(width, draw); Steps(width, draw + 1); Steps(width, 0); Steps(width, Unit);
    assert width * (draw + 1) == width * draw + width;
    assert width * Unit / Unit == width;
  }

  // How much longer a pull is made: nothing, or 1.4 times (as the game has it).
  function Times14(boosted: bool): real { if boosted then 91750.0 / 65536.0 else 1.0 }
  lemma BackIs(tip: Vec, boosted: bool) requires Vectors.Bounded(tip) && Vectors.Length(tip) <= 12189696
    ensures var s, l, B := Times14(boosted), Vectors.Length(tip) as real, Back(tip, boosted) as real; B * s <= l <= (B + 1.0) * s
  {
    var l, B := Vectors.Length(tip) as int, Back(tip, boosted) as int;
    if boosted {
      assert B == Cut(l * Unit, 91750) by { reveal Fix.Over(); Stretched(l); }
      CutBounds(l * Unit, 91750);
      assert B * 91750 <= l * Unit < (B + 1) * 91750;
    }
  }

  // Where the tip is put: k is how much further out, in 65536ths, and it moves along its own line.
  function K(tip: Vec, boosted: bool, draw: int32): (k: int) requires Vectors.Bounded(tip) && Vectors.Length(tip) <= 12189696 && 0 <= draw <= Unit && Enough <= Pull(tip, boosted)
  { Cut((Drawn(Fix.Least(Pull(tip, boosted), Strike.FullPower), draw) + Strike.Radius) * Unit, Back(tip, boosted)) }

  lemma MovedOut(tip: Vec, offset: Vec, boosted: bool, draw: int32) requires Strike.IsLegal(tip, offset) && 0 < draw <= Unit && Enough <= Pull(tip, boosted)
    ensures var after, k := Strike.Varied(tip, offset, boosted, draw), K(tip, boosted, draw); 0 < k <= 12 * Unit && after.X as int == tip.X as int * k / Unit && after.Y as int == tip.Y as int * k / Unit
  {
    var power, B := Fix.Least(Pull(tip, boosted), Strike.FullPower), Back(tip, boosted);
    var played := Drawn(power, draw) + Strike.Radius;
    var k := K(tip, boosted, draw);
    Steps(MostOf(power) - Least(power), draw);
    Between12(played, B);
    var c := Fix.Over(played, B);
    assert c as int == k by { reveal Fix.Over(); }
    Reach(tip, boosted, k, played);
    var after := Strike.Varied(tip, offset, boosted, draw);
    assert after == Vectors.Scale(tip, c);
    SideTimes(tip.X, c); SideTimes(tip.Y, c);
  }
  lemma Between12(p: int, B: int) requires 11 * Unit <= p <= 130 * Unit && Strike.Radius + Enough <= B <= 12189696 ensures 0 < Cut(p * Unit, B) <= 12 * Unit
  { CutBounds(p * Unit, B); var q := Cut(p * Unit, B); if q > 12 * Unit { Mono(Strike.Radius + Enough, B, 12 * Unit); Mono(12 * Unit, q, B); assert false; } if q <= 0 { Mono(q, 0, B); assert false; } }
  // No product overflows: a tip past 128 px is never moved to twice as far out.
  lemma Reach(tip: Vec, boosted: bool, k: int, played: int) requires Vectors.Bounded(tip) && Vectors.Length(tip) <= 12189696 && 11 * Unit <= played <= 130 * Unit && Strike.Radius + Enough <= Back(tip, boosted) && k == Cut(played * Unit, Back(tip, boosted)) && 0 < k <= 12 * Unit
    ensures Fits(tip.X, k) && Fits(tip.Y, k)
  {
    var B := Back(tip, boosted);
    if !(Within(tip.X, 0x80_0000) && Within(tip.Y, 0x80_0000)) {
      BackIs(tip, boosted);
      assert B >= 5900000;
      CutBounds(played * Unit, B);
      assert k * B <= played * Unit;
      if k > 2 * Unit { Mono(5900000, B, 2 * Unit); Mono(2 * Unit, k, B); assert false; }
    }
  }
  lemma SideTimes(x: int32, c: int32) requires Fits(x, c) && Within(x, 0x1000_0000) && 0 <= c <= 12 * Unit ensures Fix.Times(x, c) as int == x as int * c as int / Unit
  { reveal Fix.Times(); TimesBounds(x, c); }

  // THE THEOREM: what counts of the pull played is within 10 px of what was pulled, not under 1 px and not past full power.
  lemma AsAgreed(tip: Vec, offset: Vec, boosted: bool, draw: int32) requires Strike.IsLegal(tip, offset) && 0 <= draw <= Unit
    ensures var after := Strike.Varied(tip, offset, boosted, draw); Vectors.Length(after) <= 12189696
    ensures var after := Strike.Varied(tip, offset, boosted, draw); draw == 0 || Pull(tip, boosted) < Enough ==> after == tip
    ensures draw != 0 && Pull(tip, boosted) >= Enough ==> Agreed(Strike.Varied(tip, offset, boosted, draw), Fix.Least(Pull(tip, boosted), Strike.FullPower), boosted, draw)
  {
    if draw != 0 && Pull(tip, boosted) >= Enough { ItIsAgreed(tip, offset, boosted, draw); }
  }
  predicate Agreed(after: Vec, power: int32, boosted: bool, draw: int32) requires Vectors.Bounded(after) && Vectors.Length(after) <= 12189696 && Enough <= power <= Strike.FullPower && 0 <= draw <= Unit
  {
    var now := Pull(after, boosted);
    Unit <= now <= Strike.FullPower && Within(now - power, 10 * Unit) && Within(now - Drawn(power, draw), Strike.BreakHair)
  }
  lemma ItIsAgreed(tip: Vec, offset: Vec, boosted: bool, draw: int32) requires Strike.IsLegal(tip, offset) && 0 < draw <= Unit && Enough <= Pull(tip, boosted)
    ensures var after := Strike.Varied(tip, offset, boosted, draw); Vectors.Length(after) <= 12189696 && Agreed(after, Fix.Least(Pull(tip, boosted), Strike.FullPower), boosted, draw)
  {
    var after, k := Strike.Varied(tip, offset, boosted, draw), K(tip, boosted, draw);
    var power := Fix.Least(Pull(tip, boosted), Strike.FullPower);
    var played, B, s := Drawn(power, draw) + Strike.Radius, Back(tip, boosted), Times14(boosted);
    MovedOut(tip, offset, boosted, draw);
    SidesFit(tip, after, k);
    ItsLength(tip, after, k);
    BackIs(tip, boosted);
    CutBounds(played * Unit, B);
    TheEnd(tip, after, k, B, played, s, boosted, power, draw);
  }
  lemma SidesFit(tip: Vec, after: Vec, k: int) requires Vectors.Bounded(tip) && Vectors.Length(tip) <= 12189696 && Vectors.Bounded(after) ensures Within(tip.X, 0x100_0000) && Within(tip.Y, 0x100_0000) {}
  lemma TheEnd(tip: Vec, after: Vec, k: int, B: int, played: int, s: real, boosted: bool, power: int32, draw: int32)
    requires Vectors.Bounded(tip) && Vectors.Bounded(after) && s == Times14(boosted) && 0 < draw <= Unit && Enough <= power <= Strike.FullPower && power <= B - Strike.Radius && played == Drawn(power, draw) + Strike.Radius
    requires Strike.Radius + Enough <= B <= 12189696 && k * B <= played * Unit < (k + 1) * B && k > 0
    requires var l, m, c := Vectors.Length(tip) as real, Vectors.Length(after) as real, k as real / 65536.0; B as real * s <= l <= (B as real + 1.0) * s && m <= c * (l + 363.0) + 1.5 && c * l <= m + 364.5
    ensures Vectors.Length(after) <= 12189696 && Agreed(after, power, boosted, draw)
  {
    var m := Vectors.Length(after);
    OutTo(Vectors.Length(tip) as real, m as real, k, B, played, s);
    NotPast(m, played, s);
    BackIs(after, boosted);
    AndBack(m as real, Back(after, boosted) as real, played as real, s);
  }
  lemma NotPast(m: int, played: int, s: real) requires m as real <= s * played as real + 700.0 && (s == 1.0 || s == 91750.0 / 65536.0) && 0 <= played <= 130 * Unit ensures m <= 12189696 { if s == 1.0 { } else { } }

  // The new length: k times the old, but for what the rounding of a length and of the move can make.
  lemma {:isolate_assertions} ItsLength(tip: Vec, after: Vec, k: int) requires Within(tip.X, 0x100_0000) && Within(tip.Y, 0x100_0000) && 0 < k <= 12 * Unit && after.X as int == tip.X as int * k / Unit && after.Y as int == tip.Y as int * k / Unit && Within(after.X, 0x200_0000) && Within(after.Y, 0x200_0000)
    ensures var l, m, c := Vectors.Length(tip) as real, Vectors.Length(after) as real, k as real / 65536.0; m <= c * (l + 363.0) + 1.5 && c * l <= m + 364.5
  {
    var l, m, c := Vectors.Length(tip) as real, Vectors.Length(after) as real, k as real / 65536.0;
    var X, Y := c * tip.X as real, c * tip.Y as real;
    var S, T := c * (l + 363.0), 1.0 / c * (m + 364.5);
    NearItsLength(tip); NearItsLength(after);
    Floored(tip.X, k); Floored(tip.Y, k);
    assert Near(after.X, X, 1.0) && Near(after.Y, Y, 1.0);
    ThereAndBack(tip, after, l, m, c, X, Y, S, T);
    LengthIsNoMore(after, S + 1.5);
    LengthIsNoMore(tip, T);
    RealMono(l, T, c);
    OverAndOver(c, m + 364.5);
    TheSame(l, m, c, S, T);
  }
  lemma TheSame(l: real, m: real, c: real, S: real, T: real)
    requires c > 0.0 && S == c * (l + 363.0) && m <= S + 1.5 && T == 1.0 / c * (m + 364.5) && c * (1.0 / c * (m + 364.5)) == m + 364.5 && l * c <= T * c ensures m <= c * (l + 363.0) + 1.5 && c * l <= m + 364.5
  { assert T * c == c * T; assert c * T == m + 364.5; assert l * c == c * l; }
  lemma OverAndOver(c: real, x: real) requires c > 0.0 ensures c * (1.0 / c * x) == x { assert c * (1.0 / c) == 1.0; Undo(1.0 / c, c, x); }
  lemma ThereAndBack(tip: Vec, after: Vec, l: real, m: real, c: real, X: real, Y: real, S: real, T: real)
    requires c > 0.0 && AtMost(tip, l + 363.0) && AtMost(after, m + 363.0) && X == c * tip.X as real && Y == c * tip.Y as real && Near(after.X, X, 1.0) && Near(after.Y, Y, 1.0) && S == c * (l + 363.0) && T == 1.0 / c * (m + 364.5)
    ensures AtMost(after, S + 1.5) && AtMost(tip, T)
  {
    Multiplied(tip.X as real, tip.Y as real, l + 363.0, c, X, Y, S);
    NearlyAsLong(X, Y, S, after.X as real, after.Y as real, 1.0);
    NearlyAsLong(after.X as real, after.Y as real, m + 363.0, X, Y, 1.0);
    Longer(X, Y, m + 363.0 + 1.5, m + 364.5);
    var u := 1.0 / c;
    Undo(c, u, tip.X as real); Undo(c, u, tip.Y as real);
    Multiplied(X, Y, m + 364.5, u, tip.X as real, tip.Y as real, T);
  }
  lemma Undo(c: real, u: real, x: real) requires c * u == 1.0 ensures u * (c * x) == x { assert u * (c * x) == c * u * x; }

  lemma OutTo(l: real, m: real, k: int, B: int, p: int, s: real)
    requires (s == 1.0 || s == 91750.0 / 65536.0) && Strike.Radius + Enough <= B <= 12189696 && 11 * Unit <= p <= 130 * Unit && p <= B + 10 * Unit && k * B <= p * Unit < (k + 1) * B && k > 0
    requires B as real * s <= l <= (B as real + 1.0) * s && var c := k as real / 65536.0; m <= c * (l + 363.0) + 1.5 && c * l <= m + 364.5
    ensures s * p as real - 630.0 <= m <= s * p as real + 700.0
  {
    var c, b, P := k as real / 65536.0, B as real, p as real;
    Whole(k, B);
    assert c * b == (k * B) as real / 65536.0;
    assert (k + 1) * B == k * B + B;
    var gone := c * b;
    assert P - b / 65536.0 <= gone <= P;
    if c > 1.9105 { RealLess(1.9105, c, b); assert false; }
    NoFurther(l, m, c, b, P, s, gone);
    NoNearer(l, m, c, b, P, s, gone);
  }
  lemma NoFurther(l: real, m: real, c: real, b: real, P: real, s: real, gone: real)
    requires (s == 1.0 || s == 91750.0 / 65536.0) && 0.0 <= c <= 1.9105 && gone == c * b && gone <= P && 0.0 <= l <= (b + 1.0) * s && m <= c * (l + 363.0) + 1.5 ensures m <= s * P + 700.0
  {
    RealMono(l, (b + 1.0) * s, c);
    assert c * ((b + 1.0) * s) == gone * s + c * s;
    RealMono(gone, P, s);
    RealMono(c, 1.9105, s);
    assert c * (l + 363.0) == c * l + c * 363.0;
  }
  lemma NoNearer(l: real, m: real, c: real, b: real, P: real, s: real, gone: real)
    requires (s == 1.0 || s == 91750.0 / 65536.0) && 0.0 <= c && 0.0 <= b <= 12189696.0 && gone == c * b && P - b / 65536.0 <= gone && b * s <= l && c * l <= m + 364.5 ensures s * P - 630.0 <= m
  {
    RealMono(b * s, l, c);
    assert c * (b * s) == gone * s;
    RealMono(P - 186.0, gone, s);
    assert (P - 186.0) * s == P * s - 186.0 * s;
    assert c * l == l * c;
  }
  // So a pull of 1 px is always varied, a break's too: a length comes out up to 363 parts of 65536 short, and so may the pull that a
  // break's longer one is worked back to.
  lemma OnePixelVaries(tip: Vec) requires Vectors.Bounded(tip) && 11 * Unit - 370 <= Vectors.Length(tip) <= 130 * Unit
    ensures Pull(tip, false) >= Enough
    ensures var longer := Vectors.Scale(tip, Strike.BreakStretch); Vectors.Bounded(longer) && (Vectors.Length(longer) <= 12189696 ==> Pull(longer, true) >= Enough)
  {
    var longer := Vectors.Scale(tip, Strike.BreakStretch);
    SidesFit(tip, tip, 0);
    SideTimes(tip.X, Strike.BreakStretch); SideTimes(tip.Y, Strike.BreakStretch);
    CutBounds(tip.X as int * 91750, Unit); CutBounds(tip.Y as int * 91750, Unit);
    assert longer.X as int == tip.X as int * 91750 / Unit && longer.Y as int == tip.Y as int * 91750 / Unit;
    ItsLength(tip, longer, 91750);
    if Vectors.Length(longer) <= 12189696 {
      BackIs(longer, true);
      var l, m, B := Vectors.Length(tip) as real, Vectors.Length(longer) as real, Back(longer, true) as real;
      assert 91750.0 / 65536.0 * l <= m + 364.5 && m <= (B + 1.0) * (91750.0 / 65536.0);
      assert l <= B + 1.0 + 364.5 * 65536.0 / 91750.0;
    }
  }
  lemma AndBack(m: real, B: real, P: real, s: real) requires (s == 1.0 || s == 91750.0 / 65536.0) && B * s <= m <= (B + 1.0) * s && s * P - 630.0 <= m <= s * P + 700.0 ensures P - 631.0 <= B <= P + 700.0
  {
    if B > P + 700.0 { RealLess(P + 700.0, B, s); assert (P + 700.0) * s == s * P + 700.0 * s; assert false; }
    if B < P - 631.0 { RealLess(B + 1.0, P - 630.0, s); assert (P - 630.0) * s == s * P - 630.0 * s; assert false; }
  }
}
