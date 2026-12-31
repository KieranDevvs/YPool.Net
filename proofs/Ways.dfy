// How far two ways are apart, in real numbers. A way is a vector of any length but none; turning one by another is multiplying them.
module Ways {
  datatype Way = Way(x: real, y: real)

  function Dot(v: Way, w: Way): real { v.x * w.x + v.y * w.y }
  function Cross(v: Way, w: Way): real { v.x * w.y - v.y * w.x }
  function Square(v: Way): real { v.x * v.x + v.y * v.y }
  // v turned by the angle of w, and made longer by its length. Back(w) turns the other way.
  function Turn(v: Way, w: Way): Way { Way(v.x * w.x - v.y * w.y, v.x * w.y + v.y * w.x) }
  function Back(v: Way): Way { Way(v.x, -v.y) }
  function Longer(v: Way, k: real): Way { Way(k * v.x, k * v.y) }

  // The angle between v and w is under a right one, and its sine is at most `off`.
  predicate Within(v: Way, w: Way, off: real) { off >= 0.0 && Dot(v, w) > 0.0 && Cross(v, w) * Cross(v, w) <= off * off * (Square(v) * Square(w)) }

  lemma Mono(a: real, b: real, m: real) requires a <= b && m >= 0.0 ensures a * m <= b * m {}
  lemma Both(a: real, b: real, c: real, d: real) requires 0.0 <= a <= b && 0.0 <= c <= d ensures 0.0 <= a * c <= b * d { Mono(a, b, c); Mono(c, d, b); assert a * c >= 0.0 by { Mono(0.0, a, c); } }
  lemma SquareIsNone(a: real) ensures a * a >= 0.0 {}
  lemma Strict(a: real, b: real, m: real) requires a < b && m > 0.0 ensures a * m < b * m { assert (b - a) * m > 0.0; assert (b - a) * m == b * m - a * m; }
  lemma InTurn(a: real, b: real, c: real) ensures a * (b * c) == (a * b) * c {}
  lemma Pairs(a: real, b: real, c: real, d: real) ensures (a * b) * (c * d) == (a * c) * (b * d) { assert (a * b) * (c * d) == a * (b * (c * d)); assert b * (c * d) == c * (b * d); }
  lemma Roots(a: real, b: real) requires b >= 0.0 && a * a <= b * b ensures -b <= a <= b
  {
    if a > b { Strict(b, a, a); Mono(b, a, b); assert false; }
    if a < -b { var c := -a; assert c * c == a * a; Strict(b, c, c); Mono(b, c, b); assert false; }
  }

  lemma Lagrange(v: Way, w: Way) ensures Cross(v, w) * Cross(v, w) + Dot(v, w) * Dot(v, w) == Square(v) * Square(w)
  {
    var a, b, c, d := v.x, v.y, w.x, w.y;
    assert (a * d - b * c) * (a * d - b * c) == (a * d) * (a * d) - 2.0 * ((a * d) * (b * c)) + (b * c) * (b * c);
    assert (a * c + b * d) * (a * c + b * d) == (a * c) * (a * c) + 2.0 * ((a * c) * (b * d)) + (b * d) * (b * d);
    assert (a * d) * (b * c) == (a * c) * (b * d);
    assert (a * a + b * b) * (c * c + d * d) == (a * c) * (a * c) + (a * d) * (a * d) + (b * c) * (b * c) + (b * d) * (b * d);
  }

  // Being off adds up.
  lemma Then(v: Way, w: Way, u: Way, e: real, f: real)
    requires Within(v, w, e) && Within(w, u, f) && e <= 0.5 && f <= 0.5
    ensures Within(v, u, e + f)
  {
    var A, B, C, D, V, W, U := Cross(v, w), Dot(v, w), Cross(w, u), Dot(w, u), Square(v), Square(w), Square(u);
    Lagrange(v, w); Lagrange(w, u);
    AcrossThree(v, w, u); DotThree(v, w, u);
    hide *; reveal Within;
    assert A * A + B * B == V * W; assert C * C + D * D == W * U; assert B > 0.0 && D > 0.0;
    assert V >= 0.0 && W >= 0.0 && U >= 0.0 by { NotLess(v); NotLess(w); NotLess(u); }
    SumsUp(A, B, C, D, V, W, U, e, f, Cross(v, u), Dot(v, u));
  }
  lemma NotLess(v: Way) ensures Square(v) >= 0.0 { SquareIsNone(v.x); SquareIsNone(v.y); }
  lemma AcrossThree(v: Way, w: Way, u: Way) ensures Cross(v, u) * Square(w) == Cross(v, w) * Dot(w, u) + Dot(v, w) * Cross(w, u)
  {
    var a, b, c, d, g, h := v.x, v.y, w.x, w.y, u.x, u.y;
    assert (a * h - b * g) * (c * c + d * d) == a * h * c * c + a * h * d * d - b * g * c * c - b * g * d * d;
    assert (a * d - b * c) * (c * g + d * h) == a * d * c * g + a * d * d * h - b * c * c * g - b * c * d * h;
    assert (a * c + b * d) * (c * h - d * g) == a * c * c * h - a * c * d * g + b * d * c * h - b * d * d * g;
  }
  lemma DotThree(v: Way, w: Way, u: Way) ensures Dot(v, u) * Square(w) == Dot(v, w) * Dot(w, u) - Cross(v, w) * Cross(w, u)
  {
    var a, b, c, d, g, h := v.x, v.y, w.x, w.y, u.x, u.y;
    assert (a * g + b * h) * (c * c + d * d) == a * g * c * c + a * g * d * d + b * h * c * c + b * h * d * d;
    assert (a * c + b * d) * (c * g + d * h) == a * c * c * g + a * c * d * h + b * d * c * g + b * d * d * h;
    assert (a * d - b * c) * (c * h - d * g) == a * d * c * h - a * d * d * g - b * c * c * h + b * c * d * g;
  }
  lemma SumsUp(A: real, B: real, C: real, D: real, V: real, W: real, U: real, e: real, f: real, X: real, Y: real)
    requires 0.0 <= e <= 0.5 && 0.0 <= f <= 0.5 && B > 0.0 && D > 0.0 && V >= 0.0 && W >= 0.0 && U >= 0.0
    requires A * A + B * B == V * W && C * C + D * D == W * U && A * A <= e * e * (V * W) && C * C <= f * f * (W * U)
    requires X * W == A * D + B * C && Y * W == B * D - A * C
    ensures Y > 0.0 && X * X <= (e + f) * (e + f) * (V * U)
  {
    var P, Q := V * W, W * U; var K := P * Q;
    SquareIsNone(A); SquareIsNone(B); SquareIsNone(C); SquareIsNone(D);
    Strict(0.0, B, B); Strict(0.0, D, D); assert P > 0.0 && Q > 0.0; Strict(0.0, P, Q);
    if W <= 0.0 { assert W == 0.0; assert P == 0.0; assert false; }
    var a, b, c, d := A * A, B * B, C * C, D * D;
    var ee, ff := e * e, f * f;
    assert 0.0 <= ee <= 0.25 && 0.0 <= ff <= 0.25 by { Both(e, 0.5, e, 0.5); Both(f, 0.5, f, 0.5); }
    // The two parts of X W, squared.
    Both(a, ee * P, d, Q); assert a * d <= ee * K by { assert (ee * P) * Q == ee * K; }
    Both(b, P, c, ff * Q); assert b * c <= ff * K by { assert P * (ff * Q) == ff * K; }
    var p, q := A * D, B * C;
    assert p * p == a * d && q * q == b * c;
    Together(p, q, e, f, K);
    assert (X * W) * (X * W) <= (e + f) * (e + f) * K;
    assert (X * W) * (X * W) == (X * X) * (W * W);
    var E := (e + f) * (e + f); Strict(0.0, W, W);
    assert K == (V * U) * (W * W); InTurn(E, V * U, W * W);
    Divided(X * X, E * (V * U), W * W);
    WayItGoes(A, B, C, D, P, Q, ee, ff);
    assert Y * W > 0.0;
    if Y <= 0.0 { Mono(Y, 0.0, W); assert false; }
  }
  // B D is over A C.
  lemma WayItGoes(A: real, B: real, C: real, D: real, P: real, Q: real, ee: real, ff: real)
    requires A * A + B * B == P && C * C + D * D == Q && A * A <= ee * P && C * C <= ff * Q && 0.0 <= ee <= 0.25 && 0.0 <= ff <= 0.25 && P > 0.0 && Q > 0.0 && B > 0.0 && D > 0.0
    ensures B * D > A * C && B * D > -(A * C)
  {
    SquareIsNone(A); SquareIsNone(C); Mono(ee, 0.25, P); Mono(ff, 0.25, Q); Strict(0.0, B, D); Strict(0.0, P, Q);
    Pairs(B, D, B, D); Pairs(A, C, A, C);
    Quarters(A * A, B * B, C * C, D * D, P, Q);
    Further(B * D, A * C, P * Q);
  }
  lemma Quarters(a: real, b: real, c: real, d: real, P: real, Q: real)
    requires 0.0 <= a <= 0.25 * P && 0.0 <= c <= 0.25 * Q && b >= 0.75 * P && d >= 0.75 * Q && P > 0.0 && Q > 0.0
    ensures b * d >= 0.5625 * (P * Q) && a * c <= 0.0625 * (P * Q)
  { Both(a, 0.25 * P, c, 0.25 * Q); Both(0.75 * P, b, 0.75 * Q, d); Pairs(0.25, P, 0.25, Q); Pairs(0.75, P, 0.75, Q); }
  lemma Further(m: real, n: real, G: real) requires m > 0.0 && G > 0.0 && m * m >= 0.5625 * G && n * n <= 0.0625 * G ensures m > n && m > -n
  { if m <= n || m <= -n { var s := if n >= 0.0 then n else -n; assert s * s == n * n; Both(m, s, m, s); assert false; } }
  lemma Divided(a: real, b: real, m: real) requires m > 0.0 && a * m <= b * m ensures a <= b { if a > b { Strict(b, a, m); } }
  lemma Together(p: real, q: real, e: real, f: real, K: real)
    requires e >= 0.0 && f >= 0.0 && K >= 0.0 && p * p <= e * e * K && q * q <= f * f * K
    ensures (p + q) * (p + q) <= (e + f) * (e + f) * K
  {
    SquareIsNone(p); SquareIsNone(q);
    var m := e * f * K;
    assert m >= 0.0 by { Mono(0.0, e, f); Mono(0.0, e * f, K); }
    Both(p * p, e * e * K, q * q, f * f * K);
    assert (p * q) * (p * q) == (p * p) * (q * q);
    assert m * m == (e * e * K) * (f * f * K);
    Roots(p * q, m);
    assert (p + q) * (p + q) == p * p + 2.0 * (p * q) + q * q;
    assert (e + f) * (e + f) * K == e * e * K + 2.0 * m + f * f * K;
  }

  // Turning both, by the same, or making either longer, changes nothing.
  lemma Turned(v: Way, w: Way, k: Way, off: real) requires Within(v, w, off) && Square(k) > 0.0 ensures Within(Turn(v, k), Turn(w, k), off)
  {
    hide *; reveal Within;
    SquareTurned(v, k); SquareTurned(w, k); CrossTurned(v, w, k);
    TimesAll(Cross(v, w), Dot(v, w), Square(v), Square(w), off, Square(k), Square(Turn(v, k)), Square(Turn(w, k)));
  }
  lemma TimesAll(c: real, d: real, V: real, W: real, off: real, k: real, V2: real, W2: real)
    requires k > 0.0 && d > 0.0 && c * c <= off * off * (V * W) && V2 == V * k && W2 == W * k
    ensures k * d > 0.0 && (k * c) * (k * c) <= off * off * (V2 * W2)
  {
    Pairs(V, k, W, k); TimesTwo(c, d, V * W, off, k, V2 * W2);
  }
  lemma TimesTwo(c: real, d: real, P: real, off: real, k: real, P2: real)
    requires k > 0.0 && d > 0.0 && c * c <= off * off * P && P2 == P * (k * k)
    ensures k * d > 0.0 && (k * c) * (k * c) <= off * off * P2
  {
    var o := off * off; SquareIsNone(k); Mono(c * c, o * P, k * k); Strict(0.0, d, k); Pairs(k, c, k, c); InTurn(o, P, k * k);
  }
  lemma SquareTurned(v: Way, k: Way) ensures Square(Turn(v, k)) == Square(v) * Square(k)
  {
    var a, b, c, d := v.x, v.y, k.x, k.y;
    assert (a * c - b * d) * (a * c - b * d) == (a * c) * (a * c) - 2.0 * ((a * c) * (b * d)) + (b * d) * (b * d);
    assert (a * d + b * c) * (a * d + b * c) == (a * d) * (a * d) + 2.0 * ((a * d) * (b * c)) + (b * c) * (b * c);
    assert (a * d) * (b * c) == (a * c) * (b * d);
    assert (a * a + b * b) * (c * c + d * d) == (a * c) * (a * c) + (a * d) * (a * d) + (b * c) * (b * c) + (b * d) * (b * d);
  }
  lemma CrossTurned(v: Way, w: Way, k: Way) ensures Cross(Turn(v, k), Turn(w, k)) == Square(k) * Cross(v, w) && Dot(Turn(v, k), Turn(w, k)) == Square(k) * Dot(v, w)
  {
    var a, b, c, d, g, h := v.x, v.y, w.x, w.y, k.x, k.y;
    assert (a * g - b * h) * (c * h + d * g) == a * g * c * h + a * g * d * g - b * h * c * h - b * h * d * g;
    assert (a * h + b * g) * (c * g - d * h) == a * h * c * g - a * h * d * h + b * g * c * g - b * g * d * h;
    assert (g * g + h * h) * (a * d - b * c) == g * g * a * d - g * g * b * c + h * h * a * d - h * h * b * c;
    assert (a * g - b * h) * (c * g - d * h) == a * g * c * g - a * g * d * h - b * h * c * g + b * h * d * h;
    assert (a * h + b * g) * (c * h + d * g) == a * h * c * h + a * h * d * g + b * g * c * h + b * g * d * g;
    assert (g * g + h * h) * (a * c + b * d) == g * g * a * c + g * g * b * d + h * h * a * c + h * h * b * d;
  }
  lemma Swapped(v: Way, k: Way) ensures Turn(v, k) == Turn(k, v) {}
  lemma InARow(v: Way, k: Way, l: Way) ensures Turn(Turn(v, k), l) == Turn(v, Turn(k, l))
  {
    var a, b, c, d, g, h := v.x, v.y, k.x, k.y, l.x, l.y;
    assert (a * c - b * d) * g - (a * d + b * c) * h == a * (c * g - d * h) - b * (c * h + d * g);
    assert (a * c - b * d) * h + (a * d + b * c) * g == a * (c * h + d * g) + b * (c * g - d * h);
  }
  lemma BothBack(v: Way, w: Way, off: real) requires Within(v, w, off) ensures Within(Back(v), Back(w), off) { assert Cross(Back(v), Back(w)) == -Cross(v, w); assert Square(Back(v)) == Square(v) && Square(Back(w)) == Square(w); }
  lemma AnyLength(v: Way, w: Way, k: real, off: real) requires Within(v, w, off) && k > 0.0 ensures Within(v, Longer(w, k), off)
  {
    hide *; reveal Within;
    LongerIs(v, w, k); InTurn(Square(v), Square(w), k * k);
    TimesTwo(Cross(v, w), Dot(v, w), Square(v) * Square(w), off, k, Square(v) * Square(Longer(w, k)));
  }
  lemma LongerIs(v: Way, w: Way, k: real) ensures Cross(v, Longer(w, k)) == k * Cross(v, w) && Dot(v, Longer(w, k)) == k * Dot(v, w) && Square(Longer(w, k)) == Square(w) * (k * k)
  { Pairs(k, w.x, k, w.x); Pairs(k, w.y, k, w.y); }

  // Rounding each side by at most `most` turns a long way hardly at all.
  lemma Rounded(v: Way, w: Way, most: real, off: real)
    requires -most <= v.x - w.x <= most && -most <= v.y - w.y <= most && 0.0 < off <= 0.5 && 8.0 * (most * most) <= off * off * Square(w) && Square(w) > 0.0
    ensures Within(v, w, off) && 2.0 * Square(v) >= Square(w)
  {
    var r := Way(v.x - w.x, v.y - w.y); var W, R := Square(w), Square(r);
    assert R <= 2.0 * (most * most) by { Sides(r, most); }
    Lagrange(r, w);
    var c, d := Cross(r, w), Dot(r, w);
    assert Cross(v, w) == c by { assert v.x == w.x + r.x && v.y == w.y + r.y; assert (w.x + r.x) * w.y - (w.y + r.y) * w.x == r.x * w.y - r.y * w.x; }
    assert Dot(v, w) == W + d by { assert (w.x + r.x) * w.x + (w.y + r.y) * w.y == W + d; }
    assert Square(v) == W + 2.0 * d + R by { assert (w.x + r.x) * (w.x + r.x) + (w.y + r.y) * (w.y + r.y) == W + 2.0 * d + R; }
    SquareIsNone(c); SquareIsNone(d); SquareIsNone(r.x); SquareIsNone(r.y);
    Mono(R, 2.0 * (most * most), W);
    var oo := off * off;
    Both(off, 0.5, off, 0.5); Strict(0.0, off, off);
    assert 4.0 * R <= oo * W; Mono(oo, 0.25, W); assert R <= 0.0625 * W; Mono(R, 0.0625 * W, W);
    assert (0.0625 * W) * W == (0.25 * W) * (0.25 * W);
    Roots(d, 0.25 * W);
    assert Square(v) >= 0.5 * W;
    assert c * c <= R * W;
    Mono(4.0 * R, oo * W, W); assert 4.0 * (R * W) <= (oo * W) * W;
    Mono(0.5 * W, Square(v), oo * W); assert (oo * W) * W <= 2.0 * (oo * (Square(v) * W)) by { assert (0.5 * W) * (oo * W) == 0.5 * ((oo * W) * W); assert Square(v) * (oo * W) == oo * (Square(v) * W); }
    assert R * W <= 0.5 * (oo * (Square(v) * W));
    assert oo * (Square(v) * W) >= 0.0 by { Mono(0.0, Square(v), W); Mono(0.0, oo, Square(v) * W); }
  }
  lemma Sides(r: Way, most: real) requires -most <= r.x <= most && -most <= r.y <= most ensures Square(r) <= 2.0 * (most * most) { Size(r.x, most); Size(r.y, most); }
  lemma Size(a: real, most: real) requires -most <= a <= most ensures a * a <= most * most && most >= 0.0 { var s := if a >= 0.0 then a else -a; assert s * s == a * a; Both(s, most, s, most); }
}
