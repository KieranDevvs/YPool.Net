include "Kernel.dfy"
// When two balls meet. For Contacts.TimeToBall, exactly as the C# has it: a pair is never let closer than 20 - 1/16 px
// before the time it gives (NeverLate), and at a time it gives they are within 20 + 1/16 px and closing (NeverMadeUp).
// C#'s whole-number arithmetic, as mathematical integers, and the 16.16 operations of Fixed and Fixed64.
// Everything here is a definition or a proved lemma: no axioms.
module Numerics {
  const K: int := 0x1_0000          // one, in 16.16
  const Two31: int := 0x8000_0000
  const Two32: int := 0x1_0000_0000
  const Two62: int := 0x4000_0000_0000_0000
  const Two63: int := 0x8000_0000_0000_0000
  const Two64: int := 0x1_0000_0000_0000_0000

  predicate IsInt(x: int) { -Two31 <= x < Two31 }
  predicate IsLong(x: int) { -Two63 <= x < Two63 }

  // Unchecked C#: a result out of range keeps its low bits.
  function WrapInt(x: int): (r: int) ensures IsInt(r) { (x + Two31) % Two32 - Two31 }
  function WrapLong(x: int): (r: int) ensures IsLong(r) { (x + Two63) % Two64 - Two63 }

  lemma WrapIntId(x: int) requires IsInt(x) ensures WrapInt(x) == x {}
  lemma WrapLongId(x: int) requires IsLong(x) ensures WrapLong(x) == x {}

  function Abs(x: int): int { if x < 0 then -x else x }

  // x >> 16 on a signed number rounds down. Dafny's / rounds down too for a divisor above zero.
  function Shr16(x: int): int { x / K }

  // C#'s / rounds towards zero.
  function Trunc(a: int, b: int): int requires b != 0
  {
    if (a >= 0) == (b > 0) || a == 0 then Abs(a) / Abs(b) else -(Abs(a) / Abs(b))
  }

  lemma TruncBounds(a: int, b: int)
    requires b != 0
    ensures Abs(Trunc(a, b)) * Abs(b) <= Abs(a) < (Abs(Trunc(a, b)) + 1) * Abs(b)
  {
    DivBounds(Abs(a), Abs(b));
  }

  lemma DivBounds(a: int, b: int)
    requires b > 0
    ensures a / b * b <= a < (a / b + 1) * b
  {
    assert a == a / b * b + a % b;
  }

  // Fixed * Fixed and Fixed64 * Fixed64
  function Mul(a: int, b: int): int { Shr16(a * b) }

  lemma MulBounds(a: int, b: int)
    ensures Mul(a, b) * K <= a * b < Mul(a, b) * K + K
  {
    DivBounds(a * b, K);
  }
}
// Fixed64.Sqrt and WrappingMath.IntegerRoot give the exact whole-number root, whatever first guess they start from
// (in the C# a double's root, which is only trusted to be a number: a bad one costs time, never the answer).
module Sqrt {
  import opened Numerics

  ghost predicate IsRoot(root: int, value: int) { root >= 0 && root * root <= value < (root + 1) * (root + 1) }

  lemma SquareMono(a: int, b: int) requires 0 <= a <= b ensures a * a <= b * b {}

  lemma RootUnique(a: int, b: int, value: int)
    requires IsRoot(a, value) && IsRoot(b, value)
    ensures a == b
  {
    if a < b { SquareMono(a + 1, b); } else if b < a { SquareMono(b + 1, a); }
  }

  const MaxRoot: int := 0x20_0000 - 1 // 21 bits, all set
}
// PoolBall.TimeToBall: the time two balls 20 px wide take to meet, as the engine rounds it, is never late by more than
// 1/16 of a pixel: up to that time their centres stay at least 20 - 1/16 px apart.
module ContactTime {
  import opened Numerics
  import opened Sqrt

  const R: int := 20 * K // a ball's width, 20 px

  // dx, dy: from one centre to the other; vx, vy: how that changes in a tick. All in 1/65536 px.
  function A(vx: int, vy: int): int { vx * vx + vy * vy }
  function B(dx: int, dy: int, vx: int, vy: int): int { dx * vx + dy * vy }
  function C(dx: int, dy: int): int { dx * dx + dy * dy - R * R }

  // What the engine computes, in 16.16.
  function Quadratic(vx: int, vy: int): int { Mul(vx, vx) + Mul(vy, vy) }
  function HalfLinear(dx: int, dy: int, vx: int, vy: int): int { Mul(dx, vx) + Mul(dy, vy) }
  function Constant(dx: int, dy: int): int { Mul(dx, dx) + Mul(dy, dy) - Mul(R, R) }
  function Delta(a: int, b: int, c: int): int { Mul(b, b) - 4 * Mul(a, c) }

  // K * K times (the squared distance t/65536 of a tick from now, less R * R), exactly.
  function Gap(dx: int, dy: int, vx: int, vy: int, t: int): int
  {
    (dx * K + vx * t) * (dx * K + vx * t) + (dy * K + vy * t) * (dy * K + vy * t) - R * K * (R * K)
  }

  lemma GapIsQuadratic(dx: int, dy: int, vx: int, vy: int, t: int)
    ensures Gap(dx, dy, vx, vy, t) == A(vx, vy) * (t * t) + 2 * K * (B(dx, dy, vx, vy) * t) + C(dx, dy) * K * K
  {
    Sq(dx * K, vx * t); Sq(dy * K, vy * t);
    assert vx * t * (vx * t) == vx * vx * (t * t) by { Swap(vx, t); }
    assert vy * t * (vy * t) == vy * vy * (t * t) by { Swap(vy, t); }
    assert dx * K * (vx * t) == K * (dx * vx * t);
    assert dy * K * (vy * t) == K * (dy * vy * t);
  }
  lemma Sq(p: int, q: int) ensures (p + q) * (p + q) == p * p + 2 * (p * q) + q * q {}
  lemma Swap(p: int, q: int) ensures p * q * (p * q) == p * p * (q * q) {}

  // The three rounded numbers are each at or a little under the exact ones.
  lemma Rounded(dx: int, dy: int, vx: int, vy: int)
    ensures 0 <= A(vx, vy) - Quadratic(vx, vy) * K < 2 * K
    ensures 0 <= B(dx, dy, vx, vy) - HalfLinear(dx, dy, vx, vy) * K < 2 * K
    ensures 0 <= C(dx, dy) - Constant(dx, dy) * K < 2 * K
  {
    MulBounds(vx, vx); MulBounds(vy, vy); MulBounds(dx, vx); MulBounds(dy, vy); MulBounds(dx, dx); MulBounds(dy, dy);
    assert Mul(R, R) * K == R * R;
  }

  // So the rounded quadratic is never above the exact one, at any time from now on.
  lemma RoundedBelow(dx: int, dy: int, vx: int, vy: int, t: int)
    requires t >= 0
    ensures Gap(dx, dy, vx, vy, t)
         >= K * (Quadratic(vx, vy) * (t * t) + 2 * K * (HalfLinear(dx, dy, vx, vy) * t) + Constant(dx, dy) * K * K)
  {
    Rounded(dx, dy, vx, vy); GapIsQuadratic(dx, dy, vx, vy, t);
    MulMono(Quadratic(vx, vy) * K, A(vx, vy), t * t);
    MulMono(HalfLinear(dx, dy, vx, vy) * K, B(dx, dy, vx, vy), t);
    var a, h := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy);
    assert a * K * (t * t) == K * (a * (t * t));
    assert h * K * t == K * (h * t);
  }
  lemma MulMono(p: int, q: int, m: int) requires p <= q && m >= 0 ensures p * m <= q * m {}

  // Completing the square.
  lemma Completed(a: int, h: int, c: int, t: int)
    ensures 4 * a * (a * (t * t) + 2 * K * (h * t) + c * K * K)
         == (2 * (a * t) + 2 * h * K) * (2 * (a * t) + 2 * h * K) - (4 * (h * h) - 4 * (a * c)) * (K * K)
  {
    var at := a * t;
    Sq(2 * at, 2 * h * K);
    assert at * at == a * (a * (t * t)) by { Swap(a, t); assert a * a * (t * t) == a * (a * (t * t)); }
    assert at * (h * K) == a * (h * t) * K;
    assert 4 * a * (a * (t * t) + 2 * K * (h * t) + c * K * K)
        == 4 * (a * (a * (t * t))) + 8 * K * (a * (h * t)) + 4 * (a * c) * (K * K) by {
      Dist3(4 * a, a * (t * t), 2 * K * (h * t), c * K * K);
      assert 4 * a * (2 * K * (h * t)) == 8 * K * (a * (h * t));
      assert 4 * a * (c * K * K) == 4 * (a * c) * (K * K);
    }
    assert 2 * at * (2 * at) == 4 * (at * at);
    assert 2 * at * (2 * h * K) == 4 * (at * (h * K));
    assert 2 * h * K * (2 * h * K) == 4 * (h * h) * (K * K);
  }
  lemma Dist3(m: int, p: int, q: int, r: int) ensures m * (p + q + r) == m * p + m * q + m * r {}

  // The engine's discriminant against the one of the rounded numbers.
  lemma DeltaBounds(a: int, h: int, c: int)
    ensures 4 * (h * h) - 4 * (a * c) < (Delta(a, 2 * h, c) + 1) * K
    ensures Delta(a, 2 * h, c) * K < 4 * (h * h) - 4 * (a * c) + 4 * K
  {
    MulBounds(2 * h, 2 * h); MulBounds(a, c); assert 2 * h * (2 * h) == 4 * (h * h);
  }
}
module ContactTimeProof {
  import opened Numerics
  import opened Sqrt
  import opened ContactTime

  // The exact root, by halving (so it can be run too).
  function RootIn(value: int, lo: int, hi: int): (r: int)
    requires 0 <= lo < hi && lo * lo <= value < hi * hi
    ensures IsRoot(r, value) && lo <= r < hi
    decreases hi - lo
  {
    if hi - lo == 1 then lo else
      var mid := (lo + hi) / 2;
      if mid * mid <= value then RootIn(value, mid, hi) else RootIn(value, lo, mid)
  }

  const Two42: int := (MaxRoot + 1) * (MaxRoot + 1)

  // Fixed64.Sqrt
  function Root(value: int): (s: int)
    ensures value <= 0 ==> s == 0
    ensures 0 < value < Two42 ==> s % 256 == 0 && IsRoot(s / 256, value)
  {
    if value <= 0 then 0 else if value >= MaxRoot * MaxRoot then CapRoot(value) else RootIn(value, 0, MaxRoot + 1) * 256
  }
  function CapRoot(value: int): (s: int)
    requires value >= MaxRoot * MaxRoot
    ensures s == MaxRoot * 256
    ensures value < Two42 ==> IsRoot(s / 256, value)
  { MaxRoot * 256 }

  const NotThisTick: int := 2 * K

  // PoolBall.TimeToBall without a hint, with item 4 fixed: a time beyond this tick is "not this tick" instead of
  // wrapping round. (catchOverlap and catchTouching are always on in play.)
  function TimeToBall(dx: int, dy: int, vx: int, vy: int): int
  {
    if vx == 0 && vy == 0 then NotThisTick else
    var a := Quadratic(vx, vy);
    if a <= 0 then NotThisTick else
    var linear := 2 * HalfLinear(dx, dy, vx, vy);
    var c := Constant(dx, dy);
    var delta := Delta(a, linear, c);
    if delta < 0 then NotThisTick else
    var time := Trunc((-linear - Root(delta)) * K, 2 * a);
    if linear < 0 && time <= 0 && (c <= 0 || time == 0) then 1
    else if time <= 0 || time > K then NotThisTick
    else time
  }

  const VMax: int := 128 * K         // the most either axis of the relative speed may be, a tick
  const DMax: int := VMax + 25 * K   // further apart than this along either axis, a pair is skipped

  ghost predicate InRange(dx: int, dy: int, vx: int, vy: int)
  {
    Abs(dx) <= Abs(vx) + 25 * K && Abs(dy) <= Abs(vy) + 25 * K && Abs(vx) <= VMax && Abs(vy) <= VMax
  }

  lemma AbsMul(p: int, q: int, P: int, Q: int)
    requires Abs(p) <= P && Abs(q) <= Q
    ensures Abs(p * q) <= P * Q
  {
    assert Abs(p * q) == Abs(p) * Abs(q);
    MulMono(Abs(p), P, Abs(q)); MulMono(Abs(q), Q, P);
  }

  // The root of the rounded discriminant times itself, against it.
  lemma RootSquare(delta: int)
    requires 0 <= delta < Two42
    ensures Root(delta) >= 0
    ensures Root(delta) * Root(delta) <= K * delta
    ensures K * delta <= Root(delta) * Root(delta) + 512 * Root(delta)
  {
    if delta > 0 {
      var r := Root(delta) / 256;
      assert Root(delta) == 256 * r;
      assert Root(delta) * Root(delta) == K * (r * r);
      assert (r + 1) * (r + 1) == r * r + 2 * r + 1;
      assert delta <= r * r + 2 * r;
    }
  }

  // Never late, in the engine's rounded numbers.
  lemma NotLate(a: int, h: int, c: int, s: int, t: int, delta: int)
    requires a > 0 && t >= 0 && s >= 0
    requires delta == Delta(a, 2 * h, c)
    requires K * delta <= s * s + 512 * s
    requires 2 * (a * t) <= (-2 * h - s) * K
    ensures 4 * a * (a * (t * t) + 2 * K * (h * t) + c * K * K) >= -(512 * s + K) * (K * K)
  {
    Completed(a, h, c, t); DeltaBounds(a, h, c);
    var m := 2 * (a * t) + 2 * h * K;
    assert m <= -(s * K);
    SquareMono(s * K, -m);
    assert m * m == -m * -m;
    assert s * K * (s * K) == s * s * (K * K) by { Swap(s, K); }
    var e := 4 * (h * h) - 4 * (a * c);
    assert e < (delta + 1) * K;
    assert e <= s * s + 512 * s + K;
    MulMono(e, s * s + 512 * s + K, K * K);
    assert (s * s + 512 * s + K) * (K * K) == s * s * (K * K) + (512 * s + K) * (K * K);
    assert -(512 * s + K) * (K * K) == -((512 * s + K) * (K * K));
  }
}
module ContactTimeTheorems {
  import opened Numerics
  import opened Sqrt
  import opened ContactTime
  import opened ContactTimeProof

  const E: int := 4096 // the stated error, 1/16 px

  // The squared distance after t/65536 of a tick, times K * K.
  function DistSq(dx: int, dy: int, vx: int, vy: int, t: int): int
  {
    (dx * K + vx * t) * (dx * K + vx * t) + (dy * K + vy * t) * (dy * K + vy * t)
  }
  ghost predicate Apart(dx: int, dy: int, vx: int, vy: int, t: int, d: int) { DistSq(dx, dy, vx, vy, t) >= d * K * (d * K) }
  ghost predicate Within(dx: int, dy: int, vx: int, vy: int, t: int, d: int) { DistSq(dx, dy, vx, vy, t) <= d * K * (d * K) }

  // ---- vectors ----
  lemma Cauchy(ux: int, uy: int, wx: int, wy: int)
    ensures (ux * wx + uy * wy) * (ux * wx + uy * wy) <= (ux * ux + uy * uy) * (wx * wx + wy * wy)
  {
    var cross := ux * wy - uy * wx;
    calc {
      (ux * ux + uy * uy) * (wx * wx + wy * wy) - (ux * wx + uy * wy) * (ux * wx + uy * wy);
      == { Lagrange(ux, uy, wx, wy); }
      cross * cross;
    }
    assert cross * cross >= 0;
  }
  lemma Lagrange(a: int, b: int, c: int, d: int)
    ensures (a * a + b * b) * (c * c + d * d) == (a * c + b * d) * (a * c + b * d) + (a * d - b * c) * (a * d - b * c)
  {
    var p, q, r, s := a * c, b * d, a * d, b * c;
    assert (a * a + b * b) * (c * c + d * d) == a * a * (c * c) + a * a * (d * d) + b * b * (c * c) + b * b * (d * d);
    Swap(a, c); Swap(a, d); Swap(b, c); Swap(b, d);
    assert (p + q) * (p + q) == p * p + 2 * (p * q) + q * q;
    assert (r - s) * (r - s) == r * r - 2 * (r * s) + s * s;
    assert p * q == r * s by { assert a * c * (b * d) == a * d * (b * c); }
  }
  lemma AbsFromSquare(x: int, b: int) requires b >= 0 && x * x <= b * b ensures -b <= x <= b
  {
    if x > b { SquareMono(b + 1, x); assert (b + 1) * (b + 1) == b * b + 2 * b + 1; }
    else if x < -b { SquareMono(b + 1, -x); assert (b + 1) * (b + 1) == b * b + 2 * b + 1; assert -x * -x == x * x; }
  }
  lemma DotBound(ux: int, uy: int, wx: int, wy: int, U: int, W: int)
    requires U >= 0 && W >= 0 && ux * ux + uy * uy <= U * U && wx * wx + wy * wy <= W * W
    ensures -(U * W) <= ux * wx + uy * wy <= U * W
  {
    Cauchy(ux, uy, wx, wy);
    MulMono(ux * ux + uy * uy, U * U, wx * wx + wy * wy);
    MulMono(wx * wx + wy * wy, W * W, U * U);
    Swap(U, W);
    AbsFromSquare(ux * wx + uy * wy, U * W);
  }
  // Moving a point by no more than W brings it no more than W closer or further.
  lemma MovedUp(px: int, py: int, wx: int, wy: int, P: int, W: int)
    requires P >= 0 && W >= 0 && px * px + py * py <= P * P && wx * wx + wy * wy <= W * W
    ensures (px + wx) * (px + wx) + (py + wy) * (py + wy) <= (P + W) * (P + W)
  {
    DotBound(px, py, wx, wy, P, W); Sq(px, wx); Sq(py, wy); Sq(P, W);
  }
  lemma MovedDown(px: int, py: int, wx: int, wy: int, P: int, W: int)
    requires P >= W >= 0 && px * px + py * py >= P * P && wx * wx + wy * wy <= W * W
    ensures (px + wx) * (px + wx) + (py + wy) * (py + wy) >= (P - W) * (P - W)
  {
    var ux, uy := px + wx, py + wy;
    if ux * ux + uy * uy < (P - W) * (P - W) {
      var U := P - W;
      if U == 0 { assert ux * ux >= 0 && uy * uy >= 0; assert false; }
      DotBound(ux, uy, -wx, -wy, U, W);
      Sq(ux, -wx); Sq(uy, -wy); Sq(U, W);
      assert ux + -wx == px && uy + -wy == py;
      assert (-wx) * (-wx) == wx * wx && (-wy) * (-wy) == wy * wy;
      assert false;
    }
  }

  lemma MoveSquared(vx: int, vy: int, t: int, V: int)
    requires 0 <= t && V >= 0 && A(vx, vy) <= V * V
    ensures vx * t * (vx * t) + vy * t * (vy * t) <= V * t * (V * t)
  {
    Swap(vx, t); Swap(vy, t); Swap(V, t); MulMono(A(vx, vy), V * V, t * t);
    assert A(vx, vy) * (t * t) == vx * vx * (t * t) + vy * vy * (t * t);
  }

  lemma SmallMoveKeepsApart(dx: int, dy: int, vx: int, vy: int, t: int, d: int, V: int)
    requires 0 <= t && V >= 0 && A(vx, vy) <= V * V && V * t <= E * K && d >= E
    requires Apart(dx, dy, vx, vy, 0, d)
    ensures Apart(dx, dy, vx, vy, t, d - E)
  {
    MoveSquared(vx, vy, t, V); SquareMono(V * t, E * K);
    assert vx * 0 == 0 && vy * 0 == 0;
    MovedDown(dx * K, dy * K, vx * t, vy * t, d * K, E * K);
    assert d * K - E * K == (d - E) * K;
  }

  // ---- how big the root can be ----
  lemma SpeedBound(vx: int, vy: int)
    requires Abs(vx) <= VMax && Abs(vy) <= VMax
    ensures 0 <= A(vx, vy) <= 32768 * K * K
  {
    AbsMul(vx, vx, VMax, VMax); AbsMul(vy, vy, VMax, VMax);
    assert vx * vx >= 0 && vy * vy >= 0;
  }

  // (hK)^2 against B^2, where hK is B rounded down by y.
  lemma SquareRounded(b: int, y: int, h: int)
    requires 0 <= y < 2 * K && h == b - y
    ensures h * h <= b * b + 4 * K * Abs(b) + 4 * K * K
  {
    Sq(b, -y); AbsMul(b, y, Abs(b), 2 * K); AbsMul(y, y, 2 * K, 2 * K);
    assert b * -y == -(b * y); assert -y * -y == y * y;
    assert Abs(b) * (2 * K) == 2 * K * Abs(b);
  }
  // (aK)(cK) against AC, each rounded down.
  lemma ProductRounded(p: int, x: int, q: int, z: int)
    requires p >= 0 && 0 <= x < 2 * K && 0 <= z < 2 * K
    ensures (p - x) * (q - z) >= p * q - 2 * K * Abs(q) - 2 * K * p
  {
    Foil(p, x, q, z);
    AbsMul(x, q, 2 * K, Abs(q)); AbsMul(p, z, p, 2 * K);
    MulMono(0, x, z); assert 0 * z == 0;
  }
  // B^2 - AC <= A R^2: what is left of the distance squared can't be below zero.
  lemma Discriminant(dx: int, dy: int, vx: int, vy: int)
    ensures B(dx, dy, vx, vy) * B(dx, dy, vx, vy) - A(vx, vy) * C(dx, dy) <= A(vx, vy) * (R * R)
  {
    Cauchy(dx, dy, vx, vy);
    var AA, D := A(vx, vy), dx * dx + dy * dy;
    DistSub(AA, D, R * R);
    assert D * AA == AA * D;
  }
  // Sizes when neither axis of the speed is over top pixels a tick.
  ghost predicate Under(vx: int, vy: int, top: int) { Abs(vx) <= top * K && Abs(vy) <= top * K }

  lemma Sizes(dx: int, dy: int, vx: int, vy: int, top: int)
    requires InRange(dx, dy, vx, vy) && Under(vx, vy, top) && (top == 64 || top == 128)
    ensures Abs(B(dx, dy, vx, vy)) <= 2 * top * (top + 25) * (K * K)
    ensures Abs(C(dx, dy)) <= 2 * (top + 25) * (top + 25) * (K * K)
    ensures 0 <= A(vx, vy) <= 2 * top * top * (K * K)
  {
    var V, D := top * K, (top + 25) * K;
    AbsMul(dx, vx, D, V); AbsMul(dy, vy, D, V);
    AbsMul(dx, dx, D, D); AbsMul(dy, dy, D, D);
    AbsMul(vx, vx, V, V); AbsMul(vy, vy, V, V);
    assert dx * dx >= 0 && dy * dy >= 0 && vx * vx >= 0 && vy * vy >= 0;
  }
  function Extra(top: int): int { if top == 64 then 380_000 else 1_263_400 }
  // The sum, with every product a plain number.
  lemma DeltaSizeSum(dKKK: int, hh: int, ac: int, bb: int, AC: int, AR: int, AA: int, absB: int, absC: int, top: int)
    requires top == 64 || top == 128
    requires dKKK <= 4 * hh - 4 * ac + 4 * K * (K * K)
    requires hh <= bb + 4 * K * absB + 4 * K * K
    requires ac >= AC - 2 * K * absC - 2 * K * AA
    requires bb - AC <= AR && AR == 400 * (K * K) * AA
    requires 0 <= absB <= 2 * top * (top + 25) * (K * K) && 0 <= absC <= 2 * (top + 25) * (top + 25) * (K * K) && 0 <= AA <= 2 * top * top * (K * K)
    ensures dKKK <= 1600 * (K * K) * AA + Extra(top) * K * (K * K)
  {}

  lemma DeltaSizeUnder(dx: int, dy: int, vx: int, vy: int, top: int)
    requires InRange(dx, dy, vx, vy) && Under(vx, vy, top) && (top == 64 || top == 128)
    ensures Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy)) * K <= 1600 * A(vx, vy) + Extra(top) * K
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    var AA, BB, CC := A(vx, vy), B(dx, dy, vx, vy), C(dx, dy);
    Rounded(dx, dy, vx, vy); Sizes(dx, dy, vx, vy, top); Discriminant(dx, dy, vx, vy);
    SquareRounded(BB, BB - h * K, h * K);
    ProductRounded(AA, AA - a * K, CC, CC - c * K);
    var d := Delta(a, 2 * h, c);
    DeltaBounds(a, h, c);
    ScaleUp(d, h, a, c);
    assert AA * (R * R) == 400 * (K * K) * AA by { assert R * R == 400 * (K * K); }
    DeltaSizeSum(d * K * (K * K), h * K * (h * K), a * K * (c * K), BB * BB, AA * CC, AA * (R * R), AA, Abs(BB), Abs(CC), top);
    var x := Extra(top);
    assert (1600 * AA + x * K) * (K * K) == 1600 * (K * K) * AA + x * K * (K * K);
    Cancel(d * K, 1600 * AA + x * K, K * K);
  }
  lemma DeltaSize(dx: int, dy: int, vx: int, vy: int)
    requires InRange(dx, dy, vx, vy)
    ensures Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy)) * K <= 1600 * A(vx, vy) + 1_263_400 * K
  { DeltaSizeUnder(dx, dy, vx, vy, 128); }

  lemma ScaleUp(d: int, h: int, a: int, c: int)
    requires d * K < 4 * (h * h) - 4 * (a * c) + 4 * K
    ensures d * K * (K * K) <= 4 * (h * K * (h * K)) - 4 * (a * K * (c * K)) + 4 * K * (K * K)
  {
    Swap(h, K);
    assert a * K * (c * K) == a * c * (K * K);
    MulMono(d * K, 4 * (h * h) - 4 * (a * c) + 4 * K, K * K);
  }
  lemma Foil(p: int, x: int, q: int, z: int) ensures (p - x) * (q - z) == p * q - x * q - p * z + x * z {}
  lemma DistSub(m: int, p: int, q: int) ensures m * (p - q) == m * p - m * q {}
  lemma Cancel(p: int, q: int, m: int) requires m > 0 && p * m <= q * m ensures p <= q
  {
    if p > q { MulMono(q + 1, p, m); assert (q + 1) * m == q * m + m; }
  }

  lemma DeltaFits(dx: int, dy: int, vx: int, vy: int)
    requires InRange(dx, dy, vx, vy)
    ensures Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy)) < Two42
  {
    DeltaSize(dx, dy, vx, vy); SpeedBound(vx, vy);
    var d := Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy));
    if d >= Two42 { MulMono(Two42, d, K); }
  }

  // For all but the slowest pairs, the root is small beside the square of the speed.
  lemma RootSmall(dx: int, dy: int, vx: int, vy: int, s: int)
    requires InRange(dx, dy, vx, vy) && A(vx, vy) >= E * E && s >= 0
    requires s * s <= K * Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy))
    ensures 512 * s <= 7 * A(vx, vy)
  {
    if Under(vx, vy, 64) {
      DeltaSizeUnder(dx, dy, vx, vy, 64);
    } else {
      DeltaSize(dx, dy, vx, vy);
      FastSquare(vx, vy);
    }
    RootSmallNumbers(A(vx, vy), s);
  }
  lemma FastSquare(vx: int, vy: int)
    requires !Under(vx, vy, 64)
    ensures A(vx, vy) >= 4096 * K * K
  {
    assert vx * vx >= 0 && vy * vy >= 0;
    if Abs(vx) > 64 * K { SquareMono(64 * K, Abs(vx)); assert Abs(vx) * Abs(vx) == vx * vx; }
    else { SquareMono(64 * K, Abs(vy)); assert Abs(vy) * Abs(vy) == vy * vy; }
  }
  lemma RootSmallNumbers(AA: int, s: int)
    requires AA >= E * E && s >= 0 && (s * s <= 1600 * AA + 380_000 * K || (AA >= 4096 * K * K && s * s <= 1600 * AA + 1_263_400 * K))
    ensures 512 * s <= 7 * AA
  {
    assert s * s <= 3136 * AA;
    if 512 * s > 7 * AA {
      SquareMono(56 * AA, 4096 * s);
      var ss, aa := s * s, AA * AA;
      assert 56 * AA * (56 * AA) == 3136 * aa;
      assert 4096 * s * (4096 * s) == 16777216 * ss;
      SquareMono(56 * AA + 1, 4096 * s);
      assert (56 * AA + 1) * (56 * AA + 1) == 3136 * aa + 112 * AA + 1;
      MulMono(16777216, AA, AA);
      assert 16777216 * ss <= 16777216 * (3136 * AA);
      assert 16777216 * AA <= aa;
    }
  }
}
module ContactTimeResults {
  import opened Numerics
  import opened Sqrt
  import opened ContactTime
  import opened ContactTimeProof
  import opened ContactTimeTheorems

  lemma GapIsDistance(dx: int, dy: int, vx: int, vy: int, t: int)
    ensures DistSq(dx, dy, vx, vy, t) == Gap(dx, dy, vx, vy, t) + R * K * (R * K)
  {}

  lemma TruncUp(n: int, d: int)
    requires n >= 0 && d > 0
    ensures Trunc(n, d) >= 0 && Trunc(n, d) * d <= n < (Trunc(n, d) + 1) * d
  { DivBounds(n, d); if n == 0 { assert 0 / d == 0; } }

  lemma TruncDown(n: int, d: int)
    requires n < 0 && d > 0
    ensures Trunc(n, d) <= 0
  { DivBounds(-n, d); if -n / d < 0 { MulMono(-n / d + 1, 0, d); } }

  // From "at worst (512 s + K) K^2 below, times 4a" to 1/16 px.
  lemma LateEnough(dx: int, dy: int, vx: int, vy: int, t: int, s: int)
    requires A(vx, vy) >= E * E && s >= 0 && 512 * s <= 7 * A(vx, vy) && t >= 0
    requires var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
      4 * a * (a * (t * t) + 2 * K * (h * t) + c * K * K) >= -(512 * s + K) * (K * K)
    ensures Apart(dx, dy, vx, vy, t, R - E)
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    var q := a * (t * t) + 2 * K * (h * t) + c * K * K;
    Rounded(dx, dy, vx, vy);
    var allowed := 2 * R * E - E * E; // 2.496 px^2
    assert allowed == 10_720_641_024;
    assert 4 * a * allowed >= (512 * s + K) * K by {
      assert a * K >= A(vx, vy) - 2 * K;
      assert 4 * a * allowed == 654_336 * (a * K);
      assert (512 * s + K) * K == K * (512 * s) + K * K;
    }
    if q < -(allowed * K) {
      MulMono(q + 1, -(allowed * K), 4 * a);
      assert (q + 1) * (4 * a) == 4 * a * q + 4 * a;
      assert -(allowed * K) * (4 * a) == -(4 * a * allowed * K);
      MulMono((512 * s + K) * K, 4 * a * allowed, K);
      assert (512 * s + K) * K * K == (512 * s + K) * (K * K);
      assert -(512 * s + K) * (K * K) == -((512 * s + K) * (K * K));
      assert a > 0;
      assert false;
    }
    RoundedBelow(dx, dy, vx, vy, t);
    GapIsDistance(dx, dy, vx, vy, t);
    MulMono(-(allowed * K), q, K);
    assert (R - E) * K * ((R - E) * K) == R * K * (R * K) - allowed * K * K;
  }

  // What a pair that is closing, by the engine's rounded numbers, gets.
  lemma ClosingTime(dx: int, dy: int, vx: int, vy: int, a: int, h: int, c: int, delta: int, s: int, n: int, time: int)
    requires a == Quadratic(vx, vy) && h == HalfLinear(dx, dy, vx, vy) && c == Constant(dx, dy) && delta == Delta(a, 2 * h, c)
    requires a > 0 && h < 0 && delta >= 0 && s == Root(delta) && n == (-2 * h - s) * K && time == Trunc(n, 2 * a)
    ensures TimeToBall(dx, dy, vx, vy) == if time <= 0 && (c <= 0 || time == 0) then 1 else if time <= 0 || time > K then NotThisTick else time
  {
    if vx == 0 && vy == 0 { assert vx * vx == 0; assert Mul(vx, vx) == 0; }
    assert 2 * h == 2 * HalfLinear(dx, dy, vx, vy);
    assert -(2 * h) - s == -2 * h - s;
  }

  // A gap left: the root is no more than |2h|, so the time can't come out below zero.
  lemma NotNegative(a: int, h: int, c: int, delta: int, s: int)
    requires a > 0 && h < 0 && c > 0 && s >= 0 && delta == Delta(a, 2 * h, c) && s * s <= K * delta
    ensures -2 * h - s >= 0
  {
    MulMono(0, a, c); assert 0 * c == 0; assert Mul(a, c) >= 0 by { DivBounds(a * c, K); }
    MulBounds(2 * h, 2 * h);
    if s > -2 * h {
      SquareMono(-2 * h + 1, s);
      var g := -2 * h;
      assert (g + 1) * (g + 1) == g * g + 2 * g + 1;
      assert g * g == 2 * h * (2 * h);
    }
  }

  lemma FastEnough(vx: int, vy: int)
    requires A(vx, vy) >= E * E
    ensures Quadratic(vx, vy) >= 254
  { MulBounds(vx, vx); MulBounds(vy, vy); }

  // No real root: they pass clear.
  lemma PassClear(dx: int, dy: int, vx: int, vy: int, t: int)
    requires A(vx, vy) >= E * E && t >= 0
    requires Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy)) < 0
    ensures Apart(dx, dy, vx, vy, t, R - E)
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    PassClearNumbers(a, h, c, t);
    LateEnough(dx, dy, vx, vy, t, 0);
  }
  lemma PassClearNumbers(a: int, h: int, c: int, t: int)
    requires Delta(a, 2 * h, c) < 0
    ensures 4 * a * (a * (t * t) + 2 * K * (h * t) + c * K * K) >= -(512 * 0 + K) * (K * K)
  {
    Completed(a, h, c, t); DeltaBounds(a, h, c);
    var e := 4 * (h * h) - 4 * (a * c);
    var delta := Delta(a, 2 * h, c);
    assert e <= 0 by { MulMono(delta + 1, 0, K); }
    MulMono(e, 0, K * K);
    var m := 2 * (a * t) + 2 * h * K;
    assert m * m >= 0;
  }

  // NEVER LATE. Balls at least S apart (S at most a ball's width) come no closer than S less 1/16 px before the time
  // the engine gives them to meet, or before the end of the tick if it gives none.
  lemma NeverLate(dx: int, dy: int, vx: int, vy: int, S: int, t: int)
    requires InRange(dx, dy, vx, vy) && E <= S <= R
    requires Apart(dx, dy, vx, vy, 0, S)
    requires 0 <= t <= K && t <= TimeToBall(dx, dy, vx, vy)
    ensures Apart(dx, dy, vx, vy, t, S - E)
  {
    if A(vx, vy) < E * E {
      assert E * t <= E * K;
      SmallMoveKeepsApart(dx, dy, vx, vy, t, S, E);
    } else if HalfLinear(dx, dy, vx, vy) >= 0 {
      assert B(dx, dy, vx, vy) >= 0 by { Rounded(dx, dy, vx, vy); }
      Parting(dx, dy, vx, vy, t);
      SquareMono((S - E) * K, S * K);
    } else {
      SquareMono((S - E) * K, (R - E) * K);
      FastEnough(vx, vy);
      if Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy)) < 0 {
        PassClear(dx, dy, vx, vy, t);
      } else {
        NeverLateClosing(dx, dy, vx, vy, S, t);
      }
    }
  }

  lemma NeverLateClosing(dx: int, dy: int, vx: int, vy: int, S: int, t: int)
    requires InRange(dx, dy, vx, vy) && E <= S <= R && A(vx, vy) >= E * E
    requires Quadratic(vx, vy) > 0 && HalfLinear(dx, dy, vx, vy) < 0
    requires Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy)) >= 0
    requires Apart(dx, dy, vx, vy, 0, S)
    requires 0 <= t <= K && t <= TimeToBall(dx, dy, vx, vy)
    ensures Apart(dx, dy, vx, vy, t, S - E) || Apart(dx, dy, vx, vy, t, R - E)
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    var delta := Delta(a, 2 * h, c);
    DeltaFits(dx, dy, vx, vy); RootSquare(delta);
    var s := Root(delta);
    RootSmall(dx, dy, vx, vy, s);
    var n := (-2 * h - s) * K;
    var time := Trunc(n, 2 * a);
    ClosingTime(dx, dy, vx, vy, a, h, c, delta, s, n, time);

    if time <= 0 && (c <= 0 || time == 0) {
      AtMostOne(dx, dy, vx, vy, t, S);
      return;
    }
    if time <= 0 {
      NotNegative(a, h, c, delta, s);
      TruncUp(n, 2 * a);
      return;
    }
    BeforeTime(a, h, c, delta, s, n, time, t);
    LateEnough(dx, dy, vx, vy, t, s);
  }

  // The same in plain numbers: nothing about the balls is needed.
  lemma BeforeTime(a: int, h: int, c: int, delta: int, s: int, n: int, time: int, t: int)
    requires a > 0 && s >= 0 && delta == Delta(a, 2 * h, c) && K * delta <= s * s + 512 * s
    requires n == (-2 * h - s) * K && time == Trunc(n, 2 * a) && 0 <= t
    requires time > 0 && t <= time
    ensures 4 * a * (a * (t * t) + 2 * K * (h * t) + c * K * K) >= -(512 * s + K) * (K * K)
  {
    if n >= 0 { TruncUp(n, 2 * a); } else { TruncDown(n, 2 * a); }
    MulMono(t, time, 2 * a);
    assert t * (2 * a) == 2 * (a * t);
    NotLate(a, h, c, s, t, delta);
  }

  lemma Parting(dx: int, dy: int, vx: int, vy: int, t: int)
    requires t >= 0 && B(dx, dy, vx, vy) >= 0
    ensures DistSq(dx, dy, vx, vy, t) >= DistSq(dx, dy, vx, vy, 0)
  {
    GapIsQuadratic(dx, dy, vx, vy, t); GapIsQuadratic(dx, dy, vx, vy, 0);
    GapIsDistance(dx, dy, vx, vy, t); GapIsDistance(dx, dy, vx, vy, 0);
    assert vx * vx >= 0 && vy * vy >= 0;
    MulMono(0, A(vx, vy), t * t); MulMono(0, B(dx, dy, vx, vy), t);
    assert A(vx, vy) * (0 * 0) == 0; assert B(dx, dy, vx, vy) * 0 == 0;
  }

  // One 65536th of a tick is too short to matter.
  lemma AtMostOne(dx: int, dy: int, vx: int, vy: int, t: int, S: int)
    requires InRange(dx, dy, vx, vy) && E <= S && 0 <= t <= 1 && Apart(dx, dy, vx, vy, 0, S)
    ensures Apart(dx, dy, vx, vy, t, S - E)
  {
    SpeedBound(vx, vy);
    assert 32768 * K * K <= (182 * K) * (182 * K);
    MulMono(t, 1, 182 * K);
    SmallMoveKeepsApart(dx, dy, vx, vy, t, S, 182 * K);
  }

  // NEVER MADE UP. When the engine says they meet, they are no more than 1/16 px from touching, and were closing (by
  // the engine's own rounding: faster than 1/20 of the smallest speed there is).
  lemma NeverMadeUp(dx: int, dy: int, vx: int, vy: int)
    requires InRange(dx, dy, vx, vy)
    requires TimeToBall(dx, dy, vx, vy) <= K
    ensures 1 <= TimeToBall(dx, dy, vx, vy)
    ensures Within(dx, dy, vx, vy, TimeToBall(dx, dy, vx, vy), R + E)
    ensures B(dx, dy, vx, vy) < K
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    if h >= 0 { NoTimeWhenParting(dx, dy, vx, vy); return; }
    assert B(dx, dy, vx, vy) < K by { Rounded(dx, dy, vx, vy); }
    var delta := Delta(a, 2 * h, c);
    assert delta >= 0 && a > 0;
    DeltaFits(dx, dy, vx, vy); RootSquare(delta);
    var s := Root(delta);
    var n := (-2 * h - s) * K;
    var time := Trunc(n, 2 * a);
    ClosingTime(dx, dy, vx, vy, a, h, c, delta, s, n, time);
    if time <= 0 && c <= 0 {
      TouchingNow(dx, dy, vx, vy);
    } else {
      assert 0 <= time <= K;
      NearAtTime(dx, dy, vx, vy, a, h, c, delta, s, n, time);
      if time == 0 { OneMore(dx, dy, vx, vy); } else { SquareMono((R + E / 2) * K, (R + E) * K); }
    }
  }

  lemma NoTimeWhenParting(dx: int, dy: int, vx: int, vy: int)
    requires HalfLinear(dx, dy, vx, vy) >= 0
    ensures TimeToBall(dx, dy, vx, vy) == NotThisTick
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    if (vx == 0 && vy == 0) || a <= 0 { return; }
    var delta := Delta(a, 2 * h, c);
    if delta < 0 { return; }
    var s := Root(delta);
    assert s >= 0;
    var n := (-(2 * h) - s) * K;
    assert n <= 0;
    if n < 0 { TruncDown(n, 2 * a); } else { assert 0 / (2 * a) == 0; }
  }

  lemma NearAtTime(dx: int, dy: int, vx: int, vy: int, a: int, h: int, c: int, delta: int, s: int, n: int, time: int)
    requires InRange(dx, dy, vx, vy)
    requires a == Quadratic(vx, vy) && h == HalfLinear(dx, dy, vx, vy) && c == Constant(dx, dy) && delta == Delta(a, 2 * h, c)
    requires a > 0 && s >= 0 && s * s <= K * delta && n == (-2 * h - s) * K && time == Trunc(n, 2 * a) && 0 <= time <= K
    ensures Within(dx, dy, vx, vy, time, R + E / 2)
  {
    RootNotHuge(dx, dy, vx, vy, s);
    AtTimeNumbers(a, h, s, n, time);
    UpperNumbers(a, h, c, s, time, delta);
    AboveRounded(dx, dy, vx, vy, time);
    AtMost32768(vx, vy);
    WithinFromGap(dx, dy, vx, vy, time, RoundedGap(a, h, c, time), s, a);
  }
  function RoundedGap(a: int, h: int, c: int, t: int): int { a * (t * t) + 2 * K * (h * t) + c * K * K }
  lemma AtMost32768(vx: int, vy: int)
    requires Abs(vx) <= VMax && Abs(vy) <= VMax
    ensures 0 <= Quadratic(vx, vy) <= 32768 * K
  {
    SpeedBound(vx, vy); MulBounds(vx, vx); MulBounds(vy, vy);
    assert vx * vx >= 0 && vy * vy >= 0;
  }
  lemma AtTimeNumbers(a: int, h: int, s: int, n: int, time: int)
    requires a > 0 && n == (-2 * h - s) * K && time == Trunc(n, 2 * a) && 0 <= time
    ensures -(s * K) - 2 * a <= 2 * (a * time) + 2 * h * K <= -(s * K) + 2 * a
  {
    assert n == -2 * h * K - s * K;
    if n < 0 {
      TruncDown(n, 2 * a); assert time == 0; NegativeSmall(n, 2 * a); assert a * time == 0;
    } else {
      TruncUp(n, 2 * a);
      var m := a * time;
      assert time * (2 * a) == 2 * m; assert (time + 1) * (2 * a) == 2 * m + 2 * a;
    }
  }

  lemma NegativeSmall(n: int, d: int)
    requires n < 0 && d > 0 && Trunc(n, d) == 0
    ensures -d < n
  { DivBounds(-n, d); }

  lemma RootNotHuge(dx: int, dy: int, vx: int, vy: int, s: int)
    requires InRange(dx, dy, vx, vy) && s >= 0
    requires s * s <= K * Delta(Quadratic(vx, vy), 2 * HalfLinear(dx, dy, vx, vy), Constant(dx, dy))
    ensures s <= 7300 * K
  {
    DeltaSize(dx, dy, vx, vy); SpeedBound(vx, vy);
    if s > 7300 * K { SquareMono(7300 * K, s); }
  }

  lemma UpperNumbers(a: int, h: int, c: int, s: int, t: int, delta: int)
    requires a > 0 && s >= 0 && delta == Delta(a, 2 * h, c) && s * s <= K * delta
    requires -(s * K) - 2 * a <= 2 * (a * t) + 2 * h * K <= -(s * K) + 2 * a
    ensures a * (t * t) + 2 * K * (h * t) + c * K * K <= s * K + a + K * K * K
  {
    Completed(a, h, c, t); DeltaBounds(a, h, c);
    var m := 2 * (a * t) + 2 * h * K;
    var e := 4 * (h * h) - 4 * (a * c);
    var q := a * (t * t) + 2 * K * (h * t) + c * K * K;
    SquareWithin(m, s * K, 2 * a);
    Swap(s, K);
    ShiftedSquare(s * s, e);
    assert 4 * a * q == m * m - e * (K * K);
    var sK := s * K;
    assert 2 * sK * (2 * a) == 4 * (a * sK);
    assert 2 * a * (2 * a) == 4 * (a * a);
    TimesA(a, q, sK);
  }
  lemma SquareWithin(m: int, u: int, w: int)
    requires u >= 0 && w >= 0 && -u - w <= m <= -u + w
    ensures m * m <= u * u + 2 * u * w + w * w
  {
    if m <= 0 { SquareMono(-m, u + w); assert -m * -m == m * m; } else { SquareMono(m, u + w); }
    Sq(u, w); assert 2 * (u * w) == 2 * u * w;
  }
  lemma ShiftedSquare(ss: int, e: int)
    requires e >= ss - 4 * K
    ensures e * (K * K) >= ss * (K * K) - 4 * K * (K * K)
  {}
  lemma TimesA(a: int, q: int, sK: int)
    requires a > 0 && 4 * a * q <= 4 * (a * sK) + 4 * (a * a) + 4 * K * (K * K)
    ensures q <= sK + a + K * K * K
  {
    var k3 := K * K * K;
    var top := sK + a + k3;
    if q > top {
      MulMono(top + 1, q, a);
      assert (top + 1) * a == a * sK + a * a + k3 * a + a by { Dist3(a, sK, a, k3 + 1); }
      MulMono(1, a, k3); assert a * k3 == k3 * a;
      assert q * a == a * q; assert 4 * a * q == 4 * (a * q);
    }
  }

  // The exact gap is at most this much above the rounded one, within the tick.
  lemma AboveRounded(dx: int, dy: int, vx: int, vy: int, t: int)
    requires 0 <= t <= K
    ensures Gap(dx, dy, vx, vy, t)
         <= K * (Quadratic(vx, vy) * (t * t) + 2 * K * (HalfLinear(dx, dy, vx, vy) * t) + Constant(dx, dy) * K * K) + 8 * K * K * K
  {
    var a, h, c := Quadratic(vx, vy), HalfLinear(dx, dy, vx, vy), Constant(dx, dy);
    Rounded(dx, dy, vx, vy); GapIsQuadratic(dx, dy, vx, vy, t);
    SquareMono(t, K);
    MulMono(A(vx, vy), a * K + 2 * K, t * t);
    MulMono(B(dx, dy, vx, vy), h * K + 2 * K, t);
    assert (a * K + 2 * K) * (t * t) == K * (a * (t * t)) + 2 * K * (t * t);
    assert (h * K + 2 * K) * t == K * (h * t) + 2 * K * t;
  }

  lemma WithinFromGap(dx: int, dy: int, vx: int, vy: int, t: int, q: int, s: int, a: int)
    requires q <= s * K + a + K * K * K && 0 <= s <= 7300 * K && 0 <= a <= 32768 * K
    requires Gap(dx, dy, vx, vy, t) <= K * q + 8 * K * K * K
    ensures Within(dx, dy, vx, vy, t, R + E / 2)
  {
    GapIsDistance(dx, dy, vx, vy, t);
    MulMono(s, 7300 * K, K);
    assert (R + E / 2) * K * ((R + E / 2) * K) == R * K * (R * K) + (R * E + E * E / 4) * (K * K);
  }

  lemma TouchingNow(dx: int, dy: int, vx: int, vy: int)
    requires InRange(dx, dy, vx, vy) && Constant(dx, dy) <= 0
    ensures Within(dx, dy, vx, vy, 1, R + E)
  {
    Rounded(dx, dy, vx, vy);
    assert C(dx, dy) < 2 * K;
    assert vx * 0 == 0 && vy * 0 == 0;
    assert dx * K * (dx * K) + dy * K * (dy * K) == (C(dx, dy) + R * R) * (K * K) by { Swap(dx, K); Swap(dy, K); }
    assert (R + E / 2) * K * ((R + E / 2) * K) == (R * R + R * E + E * E / 4) * (K * K);
    OneMore(dx, dy, vx, vy);
  }

  lemma OneMore(dx: int, dy: int, vx: int, vy: int)
    requires InRange(dx, dy, vx, vy) && Within(dx, dy, vx, vy, 0, R + E / 2)
    ensures Within(dx, dy, vx, vy, 1, R + E)
  {
    SpeedBound(vx, vy);
    MoveSquared(vx, vy, 1, 182 * K);
    SquareMono(182 * K, E / 2 * K);
    assert vx * 0 == 0 && vy * 0 == 0;
    MovedUp(dx * K, dy * K, vx * 1, vy * 1, (R + E / 2) * K, E / 2 * K);
    assert (R + E / 2) * K + E / 2 * K == (R + E) * K;
  }
}

// The same for the function the game runs.
module Meeting {
  import opened CSharp
  import N = Numerics
  import Sqrt
  import CT = ContactTime
  import P = ContactTimeProof
  import T = ContactTimeTheorems
  import L = ContactTimeResults
  import A = Arithmetic
  import opened KernelTypes
  import opened Vectors
  import Fix
  import Contacts

  const K: int := 0x1_0000
  const E: int := 4096

  ghost predicate Seen(apart: Vec, closing: Vec)
  {
    Bounded(apart) && A.Within(closing.X, Contacts.FastestClosing) && A.Within(closing.Y, Contacts.FastestClosing)
  }
  ghost predicate Skipped(apart: Vec, closing: Vec)
  {
    N.Abs(apart.X) - N.Abs(closing.X) > 25 * K || N.Abs(apart.Y) - N.Abs(closing.Y) > 25 * K
  }

  // Getting closer, exactly.
  ghost predicate Closing(apart: Vec, closing: Vec) { CT.B(apart.X, apart.Y, closing.X, closing.Y) < 0 }

  // The four cases of the game's function.
  lemma FourCases(apart: Vec, closing: Vec) returns (time: int)
    requires Seen(apart, closing)
    ensures time == Contacts.TimeToBall(apart, closing)
    ensures Skipped(apart, closing) || !Closing(apart, closing) ==> time == Contacts.Never
    ensures !Skipped(apart, closing) && Closing(apart, closing) && CT.Constant(apart.X, apart.Y) < -40960 ==> time == Contacts.Now
    ensures !Skipped(apart, closing) && Closing(apart, closing) && CT.Constant(apart.X, apart.Y) >= -40960 ==> time == P.TimeToBall(apart.X, apart.Y, closing.X, closing.Y)
  {
    time := Contacts.TimeToBall(apart, closing);
    if !Skipped(apart, closing) && Closing(apart, closing) {
      SameConstant(apart);
      SameTime(apart, closing);
    }
  }
  lemma SameConstant(apart: Vec) requires A.Within(apart.X, 0x99_0000) && A.Within(apart.Y, 0x99_0000) ensures Contacts.Constant(apart) == CT.Constant(apart.X, apart.Y)
  { reveal Fix.Times64(); }

  // It is the function of the proofs above, for every pair not too far apart to meet.
  lemma SameTime(apart: Vec, closing: Vec)
    requires Seen(apart, closing) && !Skipped(apart, closing)
    ensures Contacts.TimeToTouch(apart, closing) == P.TimeToBall(apart.X, apart.Y, closing.X, closing.Y)
  {
    reveal Fix.Times64();
    var dx, dy, vx, vy := apart.X, apart.Y, closing.X, closing.Y;
    if vx == 0 && vy == 0 { return; }
    var a := Contacts.Quadratic(closing);
    assert a == CT.Quadratic(vx, vy);
    if a <= 0 { return; }
    var h := Contacts.HalfLinear(apart, closing);
    assert h == CT.HalfLinear(dx, dy, vx, vy);
    var c := Contacts.Constant(apart);
    assert c == CT.Constant(dx, dy);
    var delta := Contacts.Discriminant(a, h, c);
    assert delta == CT.Delta(a, 2 * h, c);
    if delta < 0 { return; }
    T.DeltaFits(dx, dy, vx, vy);
    SameRoot(delta);
    var n := (-2 * h - Fix.Root(delta)) * K;
    SameCut(n, 2 * a);
  }
  lemma SameRoot(value: int)
    requires 0 <= value < P.Two42
    ensures Fix.Root(value) == P.Root(value)
  {
    if value > 0 {
      var s := P.Root(value);
      assert A.IsRoot(s / 256, value);
      var f := Fix.Root(value);
      assert f % 256 == 0 && A.IsRoot(f / 256, value);
      A.RootUnique(s / 256, f / 256, value);
    }
  }
  lemma SameCut(a: int, b: int) requires b > 0 ensures A.Cut(a, b) == N.Trunc(a, b)
  {
    if a < 0 { assert -(-a / b) == N.Trunc(a, b); }
  }

  ghost predicate Apart(apart: Vec, closing: Vec, t: int, d: int) { T.Apart(apart.X, apart.Y, closing.X, closing.Y, t, d) }
  ghost predicate Near(apart: Vec, closing: Vec, t: int, d: int) { T.Within(apart.X, apart.Y, closing.X, closing.Y, t, d) }

  // NEVER LATE, for every pair, however far apart.
  lemma NeverLate(apart: Vec, closing: Vec, S: int, t: int)
    requires Seen(apart, closing) && E <= S <= 20 * K && Apart(apart, closing, 0, S)
    requires 0 <= t <= K && t <= Contacts.TimeToBall(apart, closing)
    ensures Apart(apart, closing, t, S - E)
  {
    var time := FourCases(apart, closing);
    var dx, dy, vx, vy := apart.X, apart.Y, closing.X, closing.Y;
    if Skipped(apart, closing) {
      StillFar(apart, closing, S, t);
    } else if !Closing(apart, closing) {
      L.Parting(dx, dy, vx, vy, t);
      Sqrt.SquareMono((S - E) * K, S * K);
    } else if CT.Constant(dx, dy) < -40960 {
      L.AtMostOne(dx, dy, vx, vy, t, S);
    } else {
      L.NeverLate(dx, dy, vx, vy, S, t);
    }
  }

  lemma StillFar(apart: Vec, closing: Vec, S: int, t: int)
    requires Seen(apart, closing) && Skipped(apart, closing) && E <= S <= 20 * K && 0 <= t <= K
    ensures Apart(apart, closing, t, S - E)
  {
    var ax, ay := apart.X * K + closing.X * t, apart.Y * K + closing.Y * t;
    if N.Abs(apart.X) - N.Abs(closing.X) > 25 * K { AxisFar(apart.X, closing.X, t); FarSquare(ax, ay, S); }
    else { AxisFar(apart.Y, closing.Y, t); FarSquare(ay, ax, S); }
  }
  lemma AxisFar(d: int, v: int, t: int)
    requires N.Abs(d) - N.Abs(v) > 25 * K && 0 <= t <= K
    ensures N.Abs(d * K + v * t) >= 25 * K * K
  {
    P.AbsMul(v, t, N.Abs(v), K);
    assert N.Abs(d * K) == N.Abs(d) * K;
  }
  lemma FarSquare(far: int, other: int, S: int)
    requires N.Abs(far) >= 25 * K * K && E <= S <= 20 * K
    ensures far * far + other * other >= (S - E) * K * ((S - E) * K)
  {
    Sqrt.SquareMono((S - E) * K, N.Abs(far)) by { CT.MulMono(S - E, 25 * K, K); }
    assert N.Abs(far) * N.Abs(far) == far * far; assert other * other >= 0;
  }

  // NEVER MADE UP: at a time it gives, they are within 1/16 px of touching, and are getting closer.
  lemma NeverMadeUp(apart: Vec, closing: Vec)
    requires Seen(apart, closing) && Contacts.TimeToBall(apart, closing) != Contacts.Never
    ensures Near(apart, closing, Contacts.TimeToBall(apart, closing), 20 * K + E)
    ensures apart.X * closing.X + apart.Y * closing.Y < 0
  {
    var time := FourCases(apart, closing);
    if CT.Constant(apart.X, apart.Y) < -40960 { L.TouchingNow(apart.X, apart.Y, closing.X, closing.Y); }
    else { L.NeverMadeUp(apart.X, apart.Y, closing.X, closing.Y); }
  }

  // NOT SEEN means not closing, or not touching by the end of the tick, or at most 1/64 px into one another; so a pair never
  // sinks deeper than that, and what it goes in one step, however slowly it closes.
  lemma NotSeen(apart: Vec, closing: Vec)
    requires Seen(apart, closing) && Contacts.TimeToBall(apart, closing) > 1 && !Skipped(apart, closing) && Closing(apart, closing)
    ensures T.Apart(apart.X, apart.Y, closing.X, closing.Y, 0, 20 * K - 1025)
  {
    var time := FourCases(apart, closing);
    var dx, dy := apart.X, apart.Y;
    CT.Rounded(dx, dy, closing.X, closing.Y);
    NotDeep(dx, dy, CT.Constant(dx, dy));
    ScaledUp(dx, dy, 20 * K - 1025);
    assert closing.X * 0 == 0 && closing.Y * 0 == 0;
  }
  lemma NotDeep(dx: int, dy: int, c: int) requires c >= -40960 && dx * dx + dy * dy - 20 * K * (20 * K) >= c * K ensures dx * dx + dy * dy >= (20 * K - 1025) * (20 * K - 1025)
  { assert c * K >= -40960 * K; assert (20 * K - 1025) * (20 * K - 1025) <= 20 * K * (20 * K) - 40960 * K; }
  lemma ScaledUp(x: int, y: int, d: int) requires x * x + y * y >= d * d ensures x * K * (x * K) + y * K * (y * K) >= d * K * (d * K)
  { assert x * K * (x * K) == K * K * (x * x) && y * K * (y * K) == K * K * (y * y) && d * K * (d * K) == K * K * (d * d); }
}
