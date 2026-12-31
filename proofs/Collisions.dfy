include "Accuracy.dfy"

// T11 and T12 for two balls that touch: what each does after is the formula's, to 1/32 px a tick and 1/512 of the speed they
// meet at, and together they never carry more energy than before, but for a fixed rounding allowance.
//
// The formula: the ball gives up the part of its speed, against the other ball's, that is towards it, and keeps 55536/65536
// of what is left. With d the line from one centre to the other, L its length, and u how fast the two close, a side of the
// speed given up is d.x / L * (u . d / L).

module TheSums {
  import opened Exactly

  lemma Small(h: real) requires 0.0 <= h <= 0.000207 ensures 0.0 <= (1.0 + h) * (1.0 + h) - 1.0 <= 0.000415
  { RealMono(h, 0.000207, h); RealMono(0.0, h, h); assert (1.0 + h) * (1.0 + h) == 1.0 + 2.0 * h + h * h; }

  lemma Sized(a: real, A: real, b: real, B: real) requires Among(a, A) && Among(b, B) ensures Among(a * b, A * B)
  {
    var c := if a >= 0.0 then a else -a;
    var s := if b >= 0.0 then b else -b;
    RealMono(c, A, s); RealMono(s, B, A);
    assert c * s <= A * B by { assert s * A == A * s; assert B * A == A * B; }
    assert a * b == c * s || a * b == -(c * s) by { Signs(a, b, c, s); }
    RealMono(0.0, c, s);
  }
  lemma Signs(a: real, b: real, c: real, s: real) requires (c == a || c == -a) && (s == b || s == -b) ensures a * b == c * s || a * b == -(c * s) {}

  // p and c: parts of the exact length; g: how much longer the exact length is than the rounded one.
  lemma Pushed(p: real, c: real, g: real, W: real, e: real, alpha: real, rough: real, push: real)
    requires -1.0 <= p <= 1.0 && 0.0 <= W && Among(c, W) && 1.0 <= g <= 1.000207
    requires alpha == c * g + e && Among(e, W / 32768.0 + 2.0) && rough == p * g * alpha && Among(push - rough, Big(alpha) / 65536.0 + 1.0)
    ensures Among(push - p * c, W / 2048.0 + 4.0)
  {
    var h := g - 1.0;
    Small(h);
    var q := g * g - 1.0;
    assert 0.0 <= q <= 0.000415 by { assert g == 1.0 + h; }
    var inner := g * alpha - c;
    var one, two := c * q, g * e;
    Inner(c, g, e, alpha, q);
    assert inner == one + two;
    Sized(c, W, q, 0.000415);
    Sized(g, 1.000207, e, W / 32768.0 + 2.0);
    var most := W * 0.000415 + 1.000207 * (W / 32768.0 + 2.0);
    assert Among(inner, most);
    Sized(p, 1.0, inner, most);
    Outer(p, g, alpha, c, rough);
    assert Among(rough - p * c, most) by { assert 1.0 * most == most; }
    Sized(c, W, g, 1.000207);
    assert Big(alpha) <= W * 1.000207 + W / 32768.0 + 2.0;
    Adds(W, most, Big(alpha));
  }
  function Big(x: real): real { if x >= 0.0 then x else -x }
  lemma Inner(c: real, g: real, e: real, alpha: real, q: real) requires alpha == c * g + e && q == g * g - 1.0 ensures g * alpha - c == c * q + g * e
  { assert g * (c * g + e) == c * (g * g) + g * e; assert c * (g * g - 1.0) == c * (g * g) - c; }
  lemma Outer(p: real, g: real, alpha: real, c: real, rough: real) requires rough == p * g * alpha ensures rough - p * c == p * (g * alpha - c) { assert p * g * alpha == p * (g * alpha); }
  lemma Adds(W: real, most: real, big: real) requires 0.0 <= W && most == W * 0.000415 + 1.000207 * (W / 32768.0 + 2.0) && big <= W * 1.000207 + W / 32768.0 + 2.0
    ensures most + big / 65536.0 + 1.0 <= W / 2048.0 + 4.0 {}
}

module ThePush {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened TheSums
  import Bounces
  import Fix
  import Friction
  import Vectors

  // How far v goes along the line from one centre to the other, less how far w does, against the exact (v - w) . x / l.
  lemma OneAxis(v: int, w: int, x: int, l: int)
    requires 0 < l
    ensures var n := Cut(x * Unit, l); Size((v * n / Unit - w * n / Unit) * l - (v - w) * x) * Unit <= (Size(v - w) + Unit) * l
  {
    var n := Cut(x * Unit, l);
    var t := v * n / Unit - w * n / Unit;
    var u, e := v - w, n * l - x * Unit;
    CutIsClose(x, l);
    var r := t * Unit - u * n;
    assert u * n == v * n - w * n;
    assert -Unit < r < Unit;
    assert t * l * Unit == (u * n + r) * l by { assert t * l * Unit == t * Unit * l; }
    assert (u * n + r) * l == u * n * l + r * l;
    assert u * n * l == u * (n * l) == u * (x * Unit + e) == u * x * Unit + u * e by { assert u * (x * Unit) == u * x * Unit; }
    assert (t * l - u * x) * Unit == u * e + r * l;
    ProductWithin(u, e, Size(u), l);
    ProductWithin(r, l, Unit, l);
    assert (Size(u) + Unit) * l == Size(u) * l + Unit * l;
    assert Size(t * l - u * x) * Unit == Size((t * l - u * x) * Unit);
  }
  lemma CutIsClose(x: int, l: int) requires 0 < l ensures Within(Cut(x * Unit, l) * l - x * Unit, l)
  {
    var q := Cut(x * Unit, l);
    CutBounds(x * Unit, l);
    assert Size(x * Unit) == Size(x) * Unit;
    assert (Size(q) + 1) * l == Size(q) * l + l;
    if x >= 0 { assert q >= 0; } else { assert q <= 0; assert q * l == -(Size(q) * l); }
  }

  // x over l, times m of either sign.
  lemma ScaledEitherWay(x: int, l: int, m: int)
    requires 0 < l
    ensures Size(Cut(x * Unit, l) * m / Unit * l - x * m) * Unit <= l * (Size(m) + Unit)
  {
    var q := Cut(x * Unit, l);
    var t := q * m / Unit;
    CutIsClose(x, l);
    var e, r := q * l - x * Unit, q * m - t * Unit;
    assert 0 <= r < Unit;
    ProductWithin(e, m, l, Size(m)); ProductWithin(r, l, Unit, l);
    assert q * m * l == (x * Unit + e) * m == x * m * Unit + e * m by { assert q * m * l == q * l * m; assert x * Unit * m == x * m * Unit; }
    assert t * l * Unit == q * m * l - r * l by { assert t * Unit * l == t * l * Unit; }
    assert (t * l - x * m) * Unit == e * m - r * l;
    assert Size(t * l - x * m) * Unit == Size((t * l - x * m) * Unit);
    assert l * (Size(m) + Unit) == l * Size(m) + Unit * l;
  }

  // An error of a whole-number sum, over l.
  lemma OverL(t: int, l: int, exact: int, most: int, e: real, off: real, m: real)
    requires 0 < l && Size(t * l - exact) * Unit <= most * l && e == exact as real / l as real && off == t as real - e && m == most as real / 65536.0
    ensures Among(off, m)
  {
    var l' := l as real;
    Whole(t, l); Whole(most, l);
    var d := t * l - exact;
    BackAgain(exact as real, l', e);
    Taken(t as real, e, l');
    assert off * l' == d as real;
    assert Size(d) as real * 65536.0 <= most as real * l' by { assert (Size(d) * Unit) as real <= (most * l) as real; }
    UnderScaled(Size(d) as real, most as real, m, l');
    SignedUnder(d, off * l', m * l');
    Divide(off, m, l');
  }
  lemma BackAgain(a: real, l: real, e: real) requires l > 0.0 && e == a / l ensures e * l == a {}
  lemma SignedUnder(d: int, x: real, most: real) requires x == d as real && Size(d) as real <= most ensures Among(x, most) { if d < 0 { assert (-d) as real == -(d as real); } }
  lemma UnderScaled(d: real, most: real, m: real, l: real) requires d * 65536.0 <= most * l && m == most / 65536.0 ensures d <= m * l { assert m * l * 65536.0 == most * l; }

  lemma RoughIs(x: int, alpha: int, L: real, l: real, p: real, g: real, rough: real) requires L > 0.0 && l > 0.0 && p == x as real / L && g == L / l && rough == (x * alpha) as real / l
    ensures rough == p * g * alpha as real
  {
    Whole(x, alpha);
    Times(x as real, alpha as real, l);
    InTurn(x as real, L, l);
  }
  lemma AlphaIs(M: int, alpha: int, L: real, l: real, c: real, g: real, e: real) requires L > 0.0 && l > 0.0 && c == M as real / L && g == L / l && e == alpha as real - M as real / l
    ensures alpha as real == c * g + e
  { InTurn(M as real, L, l); }

  lemma {:isolate_assertions} PushSide(x: int, l: int, L: real, M: int, alpha: int, W: real, sides: int, px: int)
    requires 19 * Unit <= l && l as real <= L < l as real + 257.0 && Size(x) as real <= L && 0.0 <= W && Among(M as real, W * L)
    requires 0 <= sides && sides as real <= 2.0 * W && Size(alpha * l - M) * Unit <= (sides + 2 * Unit) * l
    requires Size(px * l - x * alpha) * Unit <= l * (Size(alpha) + Unit)
    ensures Near(px, Given(x, M, L), W / 2048.0 + 4.0)
  {
    var l', g, p, c := l as real, L / l as real, Part(x, L), Part(M, L);
    PartIsSmall(x as real, L);
    var e, rough := alpha as real - M as real / l', (x * alpha) as real / l';
    var offE, offP := (sides + 2 * Unit) as real / 65536.0, (Size(alpha) + Unit) as real / 65536.0;
    OverL(alpha, l, M, sides + 2 * Unit, M as real / l', e, offE);
    assert l * (Size(alpha) + Unit) == (Size(alpha) + Unit) * l;
    OverL(px, l, x * alpha, Size(alpha) + Unit, rough, px as real - rough, offP);
    LittleLonger(L, l');
    CapPart(M as real, L, W);
    AlphaIs(M, alpha, L, l', c, g, e);
    RoughIs(x, alpha, L, l', p, g, rough);
    InPixels(sides, W, alpha);
    Pushed(p, c, g, W, e, alpha as real, rough, px as real);
    var exact := Given(x, M, L);
    assert exact == p * c by { reveal Given; }
    assert Among(px as real - exact, W / 2048.0 + 4.0);
  }
  lemma InPixels(sides: int, W: real, alpha: int) requires sides as real <= 2.0 * W
    ensures (sides + 2 * Unit) as real / 65536.0 <= W / 32768.0 + 2.0 && (Size(alpha) + Unit) as real / 65536.0 == Big(alpha as real) / 65536.0 + 1.0
  {}
  // What a ball gives up of its speed along one side, exactly: M is how fast they close times L, x that side of the line between them.
  opaque function Given(x: int, M: int, L: real): real requires L > 0.0 { Part(x, L) * Part(M, L) }
  function Part(x: int, L: real): real requires L > 0.0 { x as real / L }
  lemma InTurn(x: real, L: real, l: real) requires L > 0.0 && l > 0.0 ensures x / l == x / L * (L / l) { assert x / L * (L / l) == x / L * L / l; assert x / L * L == x; }
  lemma CapPart(m: real, L: real, W: real) requires L > 0.0 && Among(m, W * L) ensures Among(m / L, W) { var c := m / L; assert c * L == m; Divide(c, W, L); }
  lemma SameQuotient(L: real, l: real, k: real) requires l > 0.0 && k * l == L ensures L / l == k {}
  lemma LittleLonger(L: real, l: real) requires 1245184.0 <= l <= L < l + 257.0 ensures 1.0 <= L / l <= 1.000207
  {
    var m := (L - l) / l;
    assert m * l == L - l;
    if m < 0.0 { RealLess(m, 0.0, l); assert false; }
    if m > 0.000207 { RealLess(0.000207, m, l); assert false; }
    assert (1.0 + m) * l == L;
    SameQuotient(L, l, 1.0 + m);
  }

  // The whole push, as OffBall works it out: a ball at v, the other at w, d from the one to the other, and W the speed between
  // them.
  predicate Meets(v: Vec, w: Vec, d: Vec, L: real, W: real)
  {
    Within(v.X, Friction.FastestVelocity) && Within(v.Y, Friction.FastestVelocity) && Within(w.X, Friction.FastestVelocity) && Within(w.Y, Friction.FastestVelocity)
    && Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Vectors.Length(d) >= 19 * Unit && IsLength(L, d) && L > 0.0
    && 0.0 <= W && W * W == ((v.X as int - w.X as int) * (v.X as int - w.X as int) + (v.Y as int - w.Y as int) * (v.Y as int - w.Y as int)) as real
  }
  function Closing(v: Vec, w: Vec, d: Vec): int { (v.X as int - w.X as int) * d.X as int + (v.Y as int - w.Y as int) * d.Y as int }

  // The push itself.
  function PushOf(v: Vec, w: Vec, d: Vec): Vec
    requires Within(v.X, Friction.FastestVelocity) && Within(v.Y, Friction.FastestVelocity) && Within(w.X, Friction.FastestVelocity) && Within(w.Y, Friction.FastestVelocity)
    requires Vectors.Bounded(d)
  {
    var direction := Vectors.Direction(d);
    Vectors.Scale(direction, To32(Sub64(Vectors.Dot(v, direction), Vectors.Dot(w, direction))))
  }

  lemma Cauchy(a: int, b: int, c: int, d: int) ensures (a * c + b * d) * (a * c + b * d) <= (a * a + b * b) * (c * c + d * d)
  {
    var e := a * d - b * c;
    assert e * e >= 0;
    calc {
      (a * a + b * b) * (c * c + d * d) - (a * c + b * d) * (a * c + b * d);
      == { Lagrange(a, b, c, d); } e * e;
    }
  }
  lemma Lagrange(a: int, b: int, c: int, d: int) ensures (a * a + b * b) * (c * c + d * d) - (a * c + b * d) * (a * c + b * d) == (a * d - b * c) * (a * d - b * c)
  {
    var p, q, r, s := a * c, b * d, a * d, b * c;
    assert (a * a + b * b) * (c * c + d * d) == p * p + r * r + s * s + q * q by {
      assert a * a * (c * c) == p * p; assert a * a * (d * d) == r * r; assert b * b * (c * c) == s * s; assert b * b * (d * d) == q * q;
      assert (a * a + b * b) * (c * c + d * d) == a * a * (c * c) + a * a * (d * d) + b * b * (c * c) + b * b * (d * d);
    }
    assert p * q == r * s;
    assert (p + q) * (p + q) == p * p + 2 * (p * q) + q * q;
    assert (r - s) * (r - s) == r * r - 2 * (r * s) + s * s;
  }

  lemma ClosingIsUnder(v: Vec, w: Vec, d: Vec, L: real, W: real) requires Meets(v, w, d, L, W) ensures Among(Closing(v, w, d) as real, W * L)
  {
    var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int;
    var M, N, D := Closing(v, w, d), a * a + b * b, d.X as int * d.X as int + d.Y as int * d.Y as int;
    Cauchy(a, b, d.X as int, d.Y as int);
    assert Size(M) * Size(M) == M * M;
    Whole(Size(M), Size(M)); Whole(N, D);
    assert (W * L) * (W * L) == (W * W) * (L * L) by { Shuffle(W, L); }
    RealMono(0.0, W, L);
    RealSquares(Size(M) as real, W * L);
  }
  lemma Shuffle(a: real, b: real) ensures (a * b) * (a * b) == (a * a) * (b * b) { assert (a * b) * (a * b) == a * b * a * b; assert a * b * a == a * a * b; }

  lemma {:isolate_assertions} PushIsClose(v: Vec, w: Vec, d: Vec, L: real, W: real)
    requires Meets(v, w, d, L, W)
    ensures var push := PushOf(v, w, d); var M := Closing(v, w, d); Near(push.X, Given(d.X, M, L), W / 2048.0 + 4.0) && Near(push.Y, Given(d.Y, M, L), W / 2048.0 + 4.0)
  {
    var l := Vectors.Length(d);
    var n := Vectors.Direction(d);
    var M := Closing(v, w, d);
    var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int;
    LengthIsClose(d, L);
    SideIsShorter(d, L);
    var u := Vec(a as int32, b as int32);
    assert IsLength(W, u);
    SideIsShorter(u, W);
    DirectionIsCut(d, l);
    var alpha := AlphaOf(v, w, n);
    AlphaIsClose(v, w, d, l, n);
    PushIsScaled(v, w, d, n, alpha);
    ScaledEitherWay(d.X, l, alpha); ScaledEitherWay(d.Y, l, alpha);
    ClosingIsUnder(v, w, d, L, W);
    var push := PushOf(v, w, d);
    PushSide(d.X, l, L, M, alpha, W, Size(a) + Size(b), push.X);
    PushSide(d.Y, l, L, M, alpha, W, Size(a) + Size(b), push.Y);
  }
  function AlphaOf(v: Vec, w: Vec, n: Vec): int { (v.X as int * n.X as int / Unit - w.X as int * n.X as int / Unit) + (v.Y as int * n.Y as int / Unit - w.Y as int * n.Y as int / Unit) }
  lemma DirectionIsCut(d: Vec, l: int32) requires Vectors.Bounded(d) && l == Vectors.Length(d) && l >= 256
    ensures var n := Vectors.Direction(d); n.X as int == Cut(d.X * Unit, l) && n.Y as int == Cut(d.Y * Unit, l)
  { reveal Fix.Over(); CutWithin(d.X * Unit, l, 2 * Unit); CutWithin(d.Y * Unit, l, 2 * Unit); }
  lemma AlphaIsClose(v: Vec, w: Vec, d: Vec, l: int, n: Vec)
    requires 0 < l && n.X as int == Cut(d.X * Unit, l) && n.Y as int == Cut(d.Y * Unit, l)
    ensures var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int; Size(AlphaOf(v, w, n) * l - Closing(v, w, d)) * Unit <= (Size(a) + Size(b) + 2 * Unit) * l
  {
    OneAxis(v.X, w.X, d.X, l); OneAxis(v.Y, w.Y, d.Y, l);
    var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int;
    var s, t := v.X as int * n.X as int / Unit - w.X as int * n.X as int / Unit, v.Y as int * n.Y as int / Unit - w.Y as int * n.Y as int / Unit;
    assert (s + t) * l == s * l + t * l;
    assert (Size(a) + Size(b) + 2 * Unit) * l == (Size(a) + Unit) * l + (Size(b) + Unit) * l;
  }
  lemma PushIsScaled(v: Vec, w: Vec, d: Vec, n: Vec, alpha: int)
    requires Within(v.X, Friction.FastestVelocity) && Within(v.Y, Friction.FastestVelocity) && Within(w.X, Friction.FastestVelocity) && Within(w.Y, Friction.FastestVelocity)
    requires Vectors.Bounded(d) && n == Vectors.Direction(d) && alpha == AlphaOf(v, w, n)
    ensures var push := PushOf(v, w, d); push.X as int == n.X * alpha / Unit && push.Y as int == n.Y * alpha / Unit
  { reveal Fix.Times(), Fix.Times64(); }
}

module OneBall {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened ThePush
  import Bounces
  import Fix
  import Friction
  import Vectors

  // What the formula leaves a ball of its speed along one side.
  opaque function Lasts(v: int, given: real): real { (v as real - given) * 55536.0 / 65536.0 }

  // Before the loss, neither side would be over 63 px a tick: none in a game is (the most there can be is 64).
  predicate Moderate(v: Vec, d: Vec, M: int, L: real) requires L > 0.0
  { Among(v.X as real - Given(d.X, M, L), 4128768.0) && Among(v.Y as real - Given(d.Y, M, L), 4128768.0) }

  lemma SpeedBetween(v: Vec, w: Vec, d: Vec, L: real, W: real) requires Meets(v, w, d, L, W) ensures W <= 16777216.0
  {
    var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int;
    var s := Size(a) + Size(b);
    assert s * s == a * a + b * b + 2 * (Size(a) * Size(b)) by { assert Size(a) * Size(a) == a * a; assert Size(b) * Size(b) == b * b; assert s * s == Size(a) * Size(a) + 2 * (Size(a) * Size(b)) + Size(b) * Size(b); }
    Mono(0, Size(a), Size(b));
    Whole(s, s);
    RealSquares(W, s as real);
  }

  // One side, from the push to what is kept of the speed.
  lemma SideLeft(v: int, push: int, given: real, W: real, k: int, s: int)
    requires 0.0 <= W <= 16777216.0 && Near(push, given, W / 2048.0 + 4.0) && Among(v as real - given, 4128768.0)
    requires k == v - push && s == k * 55536 / Unit
    ensures Within(k, 0x40_0000) && Within(s, 0x40_0000) && Near(s, Lasts(v, given), W / 2048.0 + 5.0)
  {
    assert k as real == v as real - push as real;
    assert W / 2048.0 <= 8192.0;
    assert Among(k as real, 4128768.0 + 8196.0);
    var r := k * 55536 - s * Unit;
    assert 0 <= r < Unit;
    reveal Lasts;
    var exact, off := (v as real - given) * 55536.0 / 65536.0, k as real - (v as real - given);
    assert Among(off, W / 2048.0 + 4.0);
    assert s as real * 65536.0 == k as real * 55536.0 - r as real;
    assert s as real - exact == off * 55536.0 / 65536.0 - r as real / 65536.0;
  }

  // The loss of a speed too slow to go on: under 573 / 65536 px a tick.
  lemma TooSlow(v: Vec) requires Vectors.Bounded(v) && Vectors.Norm(v) < 5 ensures Within(v.X, 572) && Within(v.Y, 572)
  { reveal Fix.Times64(); SmallSide(v.X); SmallSide(v.Y); assert v.X as int * v.X as int >= 0; assert v.Y as int * v.Y as int >= 0; }
  lemma SmallSide(x: int) ensures x * x / Unit < 5 ==> Within(x, 572) { if Size(x) > 572 { SquareMono(573, Size(x)); assert Size(x) * Size(x) == x * x; } }

  lemma OffBallGoes(ball: Motion, d: Vec, w: Vec, factor: int32, push: Vec, k: Vec, s: Vec)
    requires Friction.Sound(ball) && Within(w.X, Friction.FastestVelocity) && Within(w.Y, Friction.FastestVelocity) && Vectors.Bounded(d) && 0 <= factor <= 3 * Unit
    requires push == PushOf(ball.Velocity, w, d) && k.X as int == ball.Velocity.X as int - push.X as int && k.Y as int == ball.Velocity.Y as int - push.Y as int
    requires Within(k.X, 0x40_0000) && Within(k.Y, 0x40_0000) && s.X as int == k.X as int * 55536 / Unit && s.Y as int == k.Y as int * 55536 / Unit
    ensures Bounces.OffBall(ball, d, w, false, factor).Velocity == if Vectors.Norm(s) < 5 then Vec(0, 0) else s
  {
    assert Vectors.Less(ball.Velocity, push) == k;
    assert Friction.KeptVelocity(k) == k;
    assert Vectors.Scale(k, Bounces.KeptByBall) == s by { reveal Fix.Times(); }
  }

  lemma {:isolate_assertions} OffBallIsClose(ball: Motion, d: Vec, w: Vec, factor: int32, L: real, W: real)
    requires Friction.Sound(ball) && Meets(ball.Velocity, w, d, L, W) && 0 <= factor <= 3 * Unit && Moderate(ball.Velocity, d, Closing(ball.Velocity, w, d), L)
    ensures var v := ball.Velocity; var M := Closing(v, w, d); var after := Bounces.OffBall(ball, d, w, false, factor).Velocity;
      Near(after.X, Lasts(v.X, Given(d.X, M, L)), W / 2048.0 + 577.0) && Near(after.Y, Lasts(v.Y, Given(d.Y, M, L)), W / 2048.0 + 577.0) && Within(after.X, 0x40_0000) && Within(after.Y, 0x40_0000)
  {
    var v := ball.Velocity;
    var M := Closing(v, w, d);
    var push := PushOf(v, w, d);
    PushIsClose(v, w, d, L, W);
    SpeedBetween(v, w, d, L, W);
    var kx, ky := v.X as int - push.X as int, v.Y as int - push.Y as int;
    var sx, sy := kx * 55536 / Unit, ky * 55536 / Unit;
    SideLeft(v.X, push.X, Given(d.X, M, L), W, kx, sx);
    SideLeft(v.Y, push.Y, Given(d.Y, M, L), W, ky, sy);
    var k, s := Vec(kx as int32, ky as int32), Vec(sx as int32, sy as int32);
    OffBallGoes(ball, d, w, factor, push, k, s);
    if Vectors.Norm(s) < 5 { TooSlow(s); }
  }
}

// T11: the two balls together. Boosted contacts (the break's extra power) are left out: that is today's on purpose (T31).
module BothBalls {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened TheSums
  import opened ThePush
  import opened OneBall
  import Bounces
  import Friction
  import TheStrike
  import Vectors

  // Two sides of the exact speeds after, a's and b's, for a side x of the line from a to b.
  lemma OtherWay(v: int, w: int, x: int, M: int, L: real) requires L > 0.0
    ensures Given(-x, M, L) == -Given(x, M, L)
  { reveal Given; var p, c := Part(x, L), Part(M, L); assert Part(-x, L) == -p by { assert (-x) as real == -(x as real); NegatePart(x as real, L); } NegateFirst(p, c); }
  lemma NegatePart(x: real, L: real) requires L > 0.0 ensures (-x) / L == -(x / L) { var q := x / L; assert q * L == x; assert (-q) * L == -x by { NegateFirst(q, L); } SameQuotient(-x, L, -q); }

  opaque function Along(p: real, q: real, x: int, y: int): real { p * x as real + q * y as real }
  opaque function UpTo(z: real, x: int, y: int): real { z * (Size(x) + Size(y)) as real }
  opaque function KeptOf(M: int): real { 55536.0 / 65536.0 * M as real }

  // Worked out exactly, two balls that were closing at c go apart at 55536/65536 of c. So what still closes after the rounding is
  // no more than the two errors.
  lemma ExactlyApart(ax: int, ay: int, bx: int, by': int, x: int, y: int, L: real, gx: real, gy: real)
    requires L > 0.0 && L * L == (x * x + y * y) as real
    requires var M := (ax - bx) * x + (ay - by') * y; gx == Given(x, M, L) && gy == Given(y, M, L)
    ensures Along(Lasts(ax, gx) - Lasts(bx, -gx), Lasts(ay, gy) - Lasts(by', -gy), x, y) == -KeptOf((ax - bx) * x + (ay - by') * y)
  {
    reveal Along, KeptOf;
    var M := (ax - bx) * x + (ay - by') * y;
    var c, X, Y := Part(M, L), x as real, y as real;
    var ux, uy := (ax - bx) as real, (ay - by') as real;
    LeftApart(ax, bx, gx); LeftApart(ay, by', gy);
    assert gx * X + gy * Y == M as real by { GivenAlong(x, y, M, L, gx, gy); }
    Whole(ax - bx, x); Whole(ay - by', y);
    assert ux * X + uy * Y == M as real;
    var k := 55536.0 / 65536.0;
    var one, two := Lasts(ax, gx) - Lasts(bx, -gx), Lasts(ay, gy) - Lasts(by', -gy);
    assert one == k * (ux - 2.0 * gx) && two == k * (uy - 2.0 * gy);
    Along2(k, ux, uy, gx, gy, X, Y, M as real);
    assert one * X + two * Y == -(k * M as real);
  }
  lemma LeftApart(a: int, b: int, g: real) ensures Lasts(a, g) - Lasts(b, -g) == 55536.0 / 65536.0 * ((a - b) as real - 2.0 * g) { reveal Lasts; }
  lemma Along2(k: real, a: real, b: real, g: real, h: real, X: real, Y: real, M: real) requires a * X + b * Y == M && g * X + h * Y == M ensures k * (a - 2.0 * g) * X + k * (b - 2.0 * h) * Y == -(k * M)
  {
    calc {
      k * (a - 2.0 * g) * X + k * (b - 2.0 * h) * Y;
      == { assert k * (a - 2.0 * g) * X == k * ((a - 2.0 * g) * X); assert k * (b - 2.0 * h) * Y == k * ((b - 2.0 * h) * Y); } k * ((a - 2.0 * g) * X) + k * ((b - 2.0 * h) * Y);
      == k * ((a - 2.0 * g) * X + (b - 2.0 * h) * Y);
      == { assert (a - 2.0 * g) * X == a * X - 2.0 * (g * X); assert (b - 2.0 * h) * Y == b * Y - 2.0 * (h * Y); } k * (M - 2.0 * M);
      == -(k * M);
    }
  }
  lemma GivenAlong(x: int, y: int, M: int, L: real, gx: real, gy: real) requires L > 0.0 && L * L == (x * x + y * y) as real && gx == Given(x, M, L) && gy == Given(y, M, L) ensures gx * x as real + gy * y as real == M as real
  {
    var p, q, c := Part(x, L), Part(y, L), Part(M, L);
    var X, Y := x as real, y as real;
    reveal Given;
    BackAgain(X, L, p); BackAgain(Y, L, q); BackAgain(M as real, L, c);
    Whole(x, x); Whole(y, y);
    Unit2(p, q, L, X, Y);
    assert p * c * X + q * c * Y == c * L by {
      assert p * c * X == p * c * (p * L); assert q * c * Y == q * c * (q * L);
      Gather(p, q, c, L);
    }
  }
  lemma Unit2(p: real, q: real, L: real, X: real, Y: real) requires L > 0.0 && X == p * L && Y == q * L && L * L == X * X + Y * Y ensures p * p + q * q == 1.0
  {
    assert X * X == p * p * (L * L) by { assert p * L * (p * L) == p * p * (L * L); }
    assert Y * Y == q * q * (L * L) by { assert q * L * (q * L) == q * q * (L * L); }
    var s, D := p * p + q * q, L * L;
    assert D > 0.0 by { RealLess(0.0, L, L); }
    assert s * D == D;
    if s < 1.0 { RealLess(s, 1.0, D); } else if s > 1.0 { RealLess(1.0, s, D); }
  }
  lemma Gather(p: real, q: real, c: real, L: real) requires p * p + q * q == 1.0 ensures p * c * (p * L) + q * c * (q * L) == c * L
  {
    assert p * c * (p * L) == p * p * (c * L); assert q * c * (q * L) == q * q * (c * L);
    assert p * p * (c * L) + q * q * (c * L) == (p * p + q * q) * (c * L);
  }

  // From b, looking the other way: the same line, the same speeds, the same closing.
  lemma FromTheOther(v: Vec, w: Vec, d: Vec, L: real, W: real)
    requires Meets(v, w, d, L, W)
    ensures Meets(w, v, Vectors.Back(d), L, W) && Closing(w, v, Vectors.Back(d)) == Closing(v, w, d)
  {
    TheStrike.AsLongBack(d);
    TheStrike.Squares(d.X); TheStrike.Squares(d.Y);
    var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int;
    TheStrike.Squares(a); TheStrike.Squares(b);
    assert w.X as int - v.X as int == -a && w.Y as int - v.Y as int == -b;
    Opposites(a, d.X); Opposites(b, d.Y);
  }
  lemma Opposites(a: int, x: int) ensures (-a) * (-x) == a * x {}

  // What the rounding leaves closing, in all: twice the error of one side, for each 65536th of the line between them.
  lemma ClosingLeft(ax: int, ay: int, bx: int, by': int, x: int, y: int, eax: real, eay: real, ebx: real, eby: real, E: real, z: real)
    requires E >= 0.0 && Near(ax, eax, E) && Near(ay, eay, E) && Near(bx, ebx, E) && Near(by', eby, E)
    requires Along(eax - ebx, eay - eby, x, y) <= UpTo(z, x, y)
    ensures ((ax - bx) * x + (ay - by') * y) as real <= (2.0 * E + z) * (Size(x) + Size(y)) as real
  {
    reveal Along, UpTo;
    var X, Y := x as real, y as real;
    var p, q := (ax - bx) as real - (eax - ebx), (ay - by') as real - (eay - eby);
    Whole(ax - bx, x); Whole(ay - by', y);
    Sized(p, 2.0 * E, X, Size(x) as real); Sized(q, 2.0 * E, Y, Size(y) as real);
    assert (ax - bx) as real * X == p * X + (eax - ebx) * X; 
    assert (ay - by') as real * Y == q * Y + (eay - eby) * Y;
    assert 2.0 * E * (Size(x) + Size(y)) as real == 2.0 * E * Size(x) as real + 2.0 * E * Size(y) as real;
    assert (2.0 * E + z) * (Size(x) + Size(y)) as real == 2.0 * E * (Size(x) + Size(y)) as real + z * (Size(x) + Size(y)) as real;
  }

  lemma HairsAreFew(closing: int, span: int, hairs: int, e: real)
    requires 0 < span && 0 < closing && hairs == (closing + span - 1) / span && closing as real <= e * span as real
    ensures 0 <= hairs && hairs as real <= e + 1.0
  {
    assert hairs * span <= closing + span - 1;
    Whole(hairs, span);
    var h, s := hairs as real, span as real;
    assert h * s <= (e + 1.0) * s by { assert (e + 1.0) * s == e * s + s; }
    if h > e + 1.0 { RealLess(e + 1.0, h, s); assert false; }
    if hairs < 0 { Mono(hairs, -1, span); assert false; }
  }

  // Taking those off leaves each side within three times the error.
  lemma {:isolate_assertions} PartedIsClose(a: Vec, b: Vec, d: Vec, eax: real, eay: real, ebx: real, eby: real, E: real, z: real)
    requires 0.0 <= E <= 8769.0 && 0.0 <= z <= 3500.0 && Within(a.X, 0x3F_0000) && Within(a.Y, 0x3F_0000) && Within(b.X, 0x3F_0000) && Within(b.Y, 0x3F_0000)
    requires Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && !Vectors.IsZero(d)
    requires Near(a.X, eax, E) && Near(a.Y, eay, E) && Near(b.X, ebx, E) && Near(b.Y, eby, E) && Along(eax - ebx, eay - eby, d.X, d.Y) <= UpTo(z, d.X, d.Y)
    ensures var (p, q) := Bounces.Parted(a, b, d); Near(p.X, eax, 3.0 * E + z + 1.0) && Near(p.Y, eay, 3.0 * E + z + 1.0) && Near(q.X, ebx, 3.0 * E + z + 1.0) && Near(q.Y, eby, 3.0 * E + z + 1.0)
  {
    var closing := Bounces.Going(Vectors.Less(a, b), d);
    ClosingLeft(a.X, a.Y, b.X, b.Y, d.X, d.Y, eax, eay, ebx, eby, E, z);
    var span := Size(d.X) + Size(d.Y);
    if closing > 0 {
      var hairs := (closing as int + span - 1) / span;
      HairsAreFew(closing as int, span, hairs, 2.0 * E + z);
      if Vectors.IsZero(a) { TakenOff(b, Vectors.Back(d), closing, hairs); }
      else { TakenOff(a, d, closing, hairs); }
    }
  }
  lemma TakenOff(v: Vec, way: Vec, excess: int64, hairs: int)
    requires Within(v.X, 0x3F_0000) && Within(v.Y, 0x3F_0000) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Bounces.Span(way) > 0 && 0 < excess <= 0x80_0000 * Bounces.Span(way)
    requires hairs == (excess as int + Size(way.X) + Size(way.Y) - 1) / (Size(way.X) + Size(way.Y)) && 0 <= hairs <= 21040
    ensures var held := Bounces.Held(v, way, excess); Within(held.X - v.X, hairs) && Within(held.Y - v.Y, hairs) && Friction.SoundVelocity(held)
  {}

  // Closing, or no more than a hair past that: two balls that only graze can have just begun to part when they are found to touch.
  predicate NearlyClosing(M: int, L: real, W: real) { -(M as real) <= L * (W / 4800.0 + 1.0) }
  lemma HardlyMore(d: Vec, M: int, L: real, W: real) requires IsLength(L, d) && NearlyClosing(M, L, W) && 0.0 <= W
    ensures -KeptOf(M) <= UpTo(W / 4800.0 + 1.0, d.X, d.Y)
  {
    reveal KeptOf, UpTo;
    var z, span := W / 4800.0 + 1.0, Size(d.X) + Size(d.Y);
    var x, y := Size(d.X), Size(d.Y);
    assert span * span == x * x + y * y + 2 * (x * y) by { assert span * span == x * x + 2 * (x * y) + y * y; }
    assert x * x == d.X as int * d.X as int && y * y == d.Y as int * d.Y as int;
    Mono(0, x, y);
    Whole(span, span);
    RealSquares(L, span as real);
    RealMono(L, span as real, z);
    if M >= 0 { RealMono(0.0, span as real, z); }
  }

  lemma ExactEnough(v: Vec, w: Vec, d: Vec, M: int, L: real, W: real, gx: real, gy: real, z: real)
    requires Meets(v, w, d, L, W) && M == Closing(v, w, d) && NearlyClosing(M, L, W) && gx == Given(d.X, M, L) && gy == Given(d.Y, M, L) && z == W / 4800.0 + 1.0
    ensures Along(Lasts(v.X, gx) - Lasts(w.X, -gx), Lasts(v.Y, gy) - Lasts(w.Y, -gy), d.X, d.Y) <= UpTo(z, d.X, d.Y)
  {
    ExactlyApart(v.X, v.Y, w.X, w.Y, d.X, d.Y, L, gx, gy);
    HardlyMore(d, M, L, W);
  }

  // THE THEOREM.
  lemma {:isolate_assertions} PairIsClose(a: Motion, b: Motion, d: Vec, factor: int32, L: real, W: real)
    requires Friction.Sound(a) && Friction.Sound(b) && 0 <= factor <= 3 * Unit && Meets(a.Velocity, b.Velocity, d, L, W)
    requires var M := Closing(a.Velocity, b.Velocity, d); NearlyClosing(M, L, W) && Moderate(a.Velocity, d, M, L) && Moderate(b.Velocity, Vectors.Back(d), M, L)
    ensures var M := Closing(a.Velocity, b.Velocity, d); var gx, gy := Given(d.X, M, L), Given(d.Y, M, L); var (p, q) := Bounces.Pair(a, b, d, false, false, factor);
      var most := W / 512.0 + 2048.0;
      Near(p.Velocity.X, Lasts(a.Velocity.X, gx), most) && Near(p.Velocity.Y, Lasts(a.Velocity.Y, gy), most) && Near(q.Velocity.X, Lasts(b.Velocity.X, -gx), most) && Near(q.Velocity.Y, Lasts(b.Velocity.Y, -gy), most)
  {
    var v, w, back := a.Velocity, b.Velocity, Vectors.Back(d);
    var M := Closing(v, w, d);
    var gx, gy := Given(d.X, M, L), Given(d.Y, M, L);
    FromTheOther(v, w, d, L, W);
    OtherWay(0, 0, d.X, M, L); OtherWay(0, 0, d.Y, M, L);
    SpeedBetween(v, w, d, L, W);
    OffBallIsClose(a, d, w, factor, L, W);
    OffBallIsClose(b, back, v, factor, L, W);
    var A, B := Bounces.OffBall(a, d, w, false, factor).Velocity, Bounces.OffBall(b, back, v, false, factor).Velocity;
    var E, z := W / 2048.0 + 577.0, W / 4800.0 + 1.0;
    ExactEnough(v, w, d, M, L, W, gx, gy, z);
    KeptInside(A.X, v.X, gx, E); KeptInside(A.Y, v.Y, gy, E); KeptInside(B.X, w.X, -gx, E); KeptInside(B.Y, w.Y, -gy, E);
    PartedIsClose(A, B, d, Lasts(v.X, gx), Lasts(v.Y, gy), Lasts(w.X, -gx), Lasts(w.Y, -gy), E, z);
  }
  lemma KeptInside(got: int, v: int, given: real, E: real) requires Among(v as real - given, 4128768.0) && E <= 8769.0 && Near(got, Lasts(v, given), E) ensures Within(got, 0x3F_0000) { reveal Lasts; }
}
