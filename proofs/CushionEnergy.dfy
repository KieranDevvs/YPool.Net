include "Energy.dfy"

// Vectors of real numbers: how long two of them can be together.
module Lengths {
  import opened Arithmetic
  import opened Exactly

  // (x, y) is no longer than R.
  opaque predicate Shorter(x: real, y: real, R: real) { R >= 0.0 && x * x + y * y <= R * R }

  lemma Exact(v: V, L: real) requires L >= 0.0 && L * L == (v.x * v.x + v.y * v.y) as real ensures Shorter(v.x as real, v.y as real, L)
  { reveal Shorter; Whole(v.x, v.x); Whole(v.y, v.y); }
  datatype V = V(x: int, y: int)

  lemma Longer(x: real, y: real, R: real, S: real) requires Shorter(x, y, R) && R <= S ensures Shorter(x, y, S)
  { reveal Shorter; RealMono(R, S, R); RealMono(R, S, S); }

  lemma Smaller(x: real, y: real, a: real, b: real, R: real) requires Shorter(x, y, R) && Among2(a, x) && Among2(b, y) ensures Shorter(a, b, R)
  { reveal Shorter; SquareUnder(a, x); SquareUnder(b, y); }
  // a is no further from 0 than x.
  predicate Among2(a: real, x: real) { if x >= 0.0 then -x <= a <= x else x <= a <= -x }
  lemma SquareUnder(a: real, x: real) requires Among2(a, x) ensures a * a <= x * x
  {
    var p, q := if a >= 0.0 then a else -a, if x >= 0.0 then x else -x;
    assert p * p == a * a && q * q == x * x;
    RealMono(p, q, p); RealMono(p, q, q);
  }

  // One after the other they reach no further than both lengths.
  lemma Together(x: real, y: real, R: real, a: real, b: real, S: real) requires Shorter(x, y, R) && Shorter(a, b, S) ensures Shorter(x + a, y + b, R + S)
  {
    reveal Shorter;
    var d := x * a + y * b;
    Cauchy(x, y, a, b);
    var p, q := x * x + y * y, a * a + b * b;
    assert x * x >= 0.0 && y * y >= 0.0 && a * a >= 0.0 && b * b >= 0.0;
    RealMono(p, R * R, q); RealMono(q, S * S, R * R);
    assert R * R * (S * S) == R * S * (R * S);
    assert d * d <= R * S * (R * S);
    assert R * S >= 0.0;
    if d > R * S { RealMono(R * S, d, R * S); RealLess(R * S, d, d); assert false; }
    Opened(x, a); Opened(y, b); Opened(R, S);
  }
  lemma Opened(a: real, b: real) ensures (a + b) * (a + b) == a * a + 2.0 * (a * b) + b * b {}
  lemma Cauchy(x: real, y: real, a: real, b: real) ensures (x * a + y * b) * (x * a + y * b) <= (x * x + y * y) * (a * a + b * b)
  {
    var p, q, r, t := x * a, y * b, x * b, y * a;
    var u, v := p + q, r - t;
    assert v * v >= 0.0;
    Opened(p, q); Opened(r, -t);
    CrossSame(x, y, a, b, p, q, r, t);
    assert r * -t == -(r * t) && -t * -t == t * t;
    Four(x * x, y * y, a * a, b * b);
    SquareOf(x, a, p); SquareOf(y, b, q); SquareOf(x, b, r); SquareOf(y, a, t);
    assert u * u + v * v == p * p + q * q + r * r + t * t;
  }
  lemma SquareOf(x: real, a: real, p: real) requires p == x * a ensures p * p == x * x * (a * a) {}
  lemma CrossSame(x: real, y: real, a: real, b: real, p: real, q: real, r: real, t: real) requires p == x * a && q == y * b && r == x * b && t == y * a ensures p * q == r * t {}
  lemma Four(xx: real, yy: real, aa: real, bb: real) ensures (xx + yy) * (aa + bb) == xx * aa + yy * bb + xx * bb + yy * aa {}

  // Both sides within e of (x, y)'s: at most 1.5 e longer.
  lemma NearlyAsLong(x: real, y: real, R: real, a: real, b: real, e: real) requires Shorter(x, y, R) && e >= 0.0 && Among(a - x, e) && Among(b - y, e) ensures Shorter(a, b, R + 1.5 * e)
  {
    var p, q := a - x, b - y;
    assert Shorter(p, q, 1.5 * e) by { reveal Shorter; SquareUnder(p, e); SquareUnder(q, e); assert 1.5 * e * (1.5 * e) == 2.25 * (e * e); }
    Together(x, y, R, p, q, 1.5 * e);
    assert x + p == a && y + q == b;
  }
}

// The game's lookup tables turn a velocity without lengthening it by more than 1/100,000.
module TheTurn {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import Angles
  import AngleTables
  import Fix
  import Vectors

  // The cosine and the sine at each place of the table: their squares together, against 65536 squared.
  opaque predicate OnCircle(i: int) requires 0 <= i < 512 { var c, s := AngleTables.Cosines(i) as int, AngleTables.Cosines((i + 384) % 512) as int; Unit * Unit - 257142 <= c * c + s * s <= Unit * Unit + 69130 }
  lemma Row0(i: int) requires 0 <= i < 32 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(0); assert OnCircle(1); assert OnCircle(2); assert OnCircle(3); assert OnCircle(4); assert OnCircle(5); assert OnCircle(6); assert OnCircle(7); assert OnCircle(8); assert OnCircle(9); assert OnCircle(10); assert OnCircle(11); assert OnCircle(12); assert OnCircle(13); assert OnCircle(14); assert OnCircle(15); assert OnCircle(16); assert OnCircle(17); assert OnCircle(18); assert OnCircle(19); assert OnCircle(20); assert OnCircle(21); assert OnCircle(22); assert OnCircle(23); assert OnCircle(24); assert OnCircle(25); assert OnCircle(26); assert OnCircle(27); assert OnCircle(28); assert OnCircle(29); assert OnCircle(30); assert OnCircle(31); }
  lemma Row1(i: int) requires 32 <= i < 64 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(32); assert OnCircle(33); assert OnCircle(34); assert OnCircle(35); assert OnCircle(36); assert OnCircle(37); assert OnCircle(38); assert OnCircle(39); assert OnCircle(40); assert OnCircle(41); assert OnCircle(42); assert OnCircle(43); assert OnCircle(44); assert OnCircle(45); assert OnCircle(46); assert OnCircle(47); assert OnCircle(48); assert OnCircle(49); assert OnCircle(50); assert OnCircle(51); assert OnCircle(52); assert OnCircle(53); assert OnCircle(54); assert OnCircle(55); assert OnCircle(56); assert OnCircle(57); assert OnCircle(58); assert OnCircle(59); assert OnCircle(60); assert OnCircle(61); assert OnCircle(62); assert OnCircle(63); }
  lemma Row2(i: int) requires 64 <= i < 96 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(64); assert OnCircle(65); assert OnCircle(66); assert OnCircle(67); assert OnCircle(68); assert OnCircle(69); assert OnCircle(70); assert OnCircle(71); assert OnCircle(72); assert OnCircle(73); assert OnCircle(74); assert OnCircle(75); assert OnCircle(76); assert OnCircle(77); assert OnCircle(78); assert OnCircle(79); assert OnCircle(80); assert OnCircle(81); assert OnCircle(82); assert OnCircle(83); assert OnCircle(84); assert OnCircle(85); assert OnCircle(86); assert OnCircle(87); assert OnCircle(88); assert OnCircle(89); assert OnCircle(90); assert OnCircle(91); assert OnCircle(92); assert OnCircle(93); assert OnCircle(94); assert OnCircle(95); }
  lemma Row3(i: int) requires 96 <= i < 128 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(96); assert OnCircle(97); assert OnCircle(98); assert OnCircle(99); assert OnCircle(100); assert OnCircle(101); assert OnCircle(102); assert OnCircle(103); assert OnCircle(104); assert OnCircle(105); assert OnCircle(106); assert OnCircle(107); assert OnCircle(108); assert OnCircle(109); assert OnCircle(110); assert OnCircle(111); assert OnCircle(112); assert OnCircle(113); assert OnCircle(114); assert OnCircle(115); assert OnCircle(116); assert OnCircle(117); assert OnCircle(118); assert OnCircle(119); assert OnCircle(120); assert OnCircle(121); assert OnCircle(122); assert OnCircle(123); assert OnCircle(124); assert OnCircle(125); assert OnCircle(126); assert OnCircle(127); }
  lemma Row4(i: int) requires 128 <= i < 160 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(128); assert OnCircle(129); assert OnCircle(130); assert OnCircle(131); assert OnCircle(132); assert OnCircle(133); assert OnCircle(134); assert OnCircle(135); assert OnCircle(136); assert OnCircle(137); assert OnCircle(138); assert OnCircle(139); assert OnCircle(140); assert OnCircle(141); assert OnCircle(142); assert OnCircle(143); assert OnCircle(144); assert OnCircle(145); assert OnCircle(146); assert OnCircle(147); assert OnCircle(148); assert OnCircle(149); assert OnCircle(150); assert OnCircle(151); assert OnCircle(152); assert OnCircle(153); assert OnCircle(154); assert OnCircle(155); assert OnCircle(156); assert OnCircle(157); assert OnCircle(158); assert OnCircle(159); }
  lemma Row5(i: int) requires 160 <= i < 192 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(160); assert OnCircle(161); assert OnCircle(162); assert OnCircle(163); assert OnCircle(164); assert OnCircle(165); assert OnCircle(166); assert OnCircle(167); assert OnCircle(168); assert OnCircle(169); assert OnCircle(170); assert OnCircle(171); assert OnCircle(172); assert OnCircle(173); assert OnCircle(174); assert OnCircle(175); assert OnCircle(176); assert OnCircle(177); assert OnCircle(178); assert OnCircle(179); assert OnCircle(180); assert OnCircle(181); assert OnCircle(182); assert OnCircle(183); assert OnCircle(184); assert OnCircle(185); assert OnCircle(186); assert OnCircle(187); assert OnCircle(188); assert OnCircle(189); assert OnCircle(190); assert OnCircle(191); }
  lemma Row6(i: int) requires 192 <= i < 224 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(192); assert OnCircle(193); assert OnCircle(194); assert OnCircle(195); assert OnCircle(196); assert OnCircle(197); assert OnCircle(198); assert OnCircle(199); assert OnCircle(200); assert OnCircle(201); assert OnCircle(202); assert OnCircle(203); assert OnCircle(204); assert OnCircle(205); assert OnCircle(206); assert OnCircle(207); assert OnCircle(208); assert OnCircle(209); assert OnCircle(210); assert OnCircle(211); assert OnCircle(212); assert OnCircle(213); assert OnCircle(214); assert OnCircle(215); assert OnCircle(216); assert OnCircle(217); assert OnCircle(218); assert OnCircle(219); assert OnCircle(220); assert OnCircle(221); assert OnCircle(222); assert OnCircle(223); }
  lemma Row7(i: int) requires 224 <= i < 256 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(224); assert OnCircle(225); assert OnCircle(226); assert OnCircle(227); assert OnCircle(228); assert OnCircle(229); assert OnCircle(230); assert OnCircle(231); assert OnCircle(232); assert OnCircle(233); assert OnCircle(234); assert OnCircle(235); assert OnCircle(236); assert OnCircle(237); assert OnCircle(238); assert OnCircle(239); assert OnCircle(240); assert OnCircle(241); assert OnCircle(242); assert OnCircle(243); assert OnCircle(244); assert OnCircle(245); assert OnCircle(246); assert OnCircle(247); assert OnCircle(248); assert OnCircle(249); assert OnCircle(250); assert OnCircle(251); assert OnCircle(252); assert OnCircle(253); assert OnCircle(254); assert OnCircle(255); }
  lemma Row8(i: int) requires 256 <= i < 288 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(256); assert OnCircle(257); assert OnCircle(258); assert OnCircle(259); assert OnCircle(260); assert OnCircle(261); assert OnCircle(262); assert OnCircle(263); assert OnCircle(264); assert OnCircle(265); assert OnCircle(266); assert OnCircle(267); assert OnCircle(268); assert OnCircle(269); assert OnCircle(270); assert OnCircle(271); assert OnCircle(272); assert OnCircle(273); assert OnCircle(274); assert OnCircle(275); assert OnCircle(276); assert OnCircle(277); assert OnCircle(278); assert OnCircle(279); assert OnCircle(280); assert OnCircle(281); assert OnCircle(282); assert OnCircle(283); assert OnCircle(284); assert OnCircle(285); assert OnCircle(286); assert OnCircle(287); }
  lemma Row9(i: int) requires 288 <= i < 320 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(288); assert OnCircle(289); assert OnCircle(290); assert OnCircle(291); assert OnCircle(292); assert OnCircle(293); assert OnCircle(294); assert OnCircle(295); assert OnCircle(296); assert OnCircle(297); assert OnCircle(298); assert OnCircle(299); assert OnCircle(300); assert OnCircle(301); assert OnCircle(302); assert OnCircle(303); assert OnCircle(304); assert OnCircle(305); assert OnCircle(306); assert OnCircle(307); assert OnCircle(308); assert OnCircle(309); assert OnCircle(310); assert OnCircle(311); assert OnCircle(312); assert OnCircle(313); assert OnCircle(314); assert OnCircle(315); assert OnCircle(316); assert OnCircle(317); assert OnCircle(318); assert OnCircle(319); }
  lemma Row10(i: int) requires 320 <= i < 352 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(320); assert OnCircle(321); assert OnCircle(322); assert OnCircle(323); assert OnCircle(324); assert OnCircle(325); assert OnCircle(326); assert OnCircle(327); assert OnCircle(328); assert OnCircle(329); assert OnCircle(330); assert OnCircle(331); assert OnCircle(332); assert OnCircle(333); assert OnCircle(334); assert OnCircle(335); assert OnCircle(336); assert OnCircle(337); assert OnCircle(338); assert OnCircle(339); assert OnCircle(340); assert OnCircle(341); assert OnCircle(342); assert OnCircle(343); assert OnCircle(344); assert OnCircle(345); assert OnCircle(346); assert OnCircle(347); assert OnCircle(348); assert OnCircle(349); assert OnCircle(350); assert OnCircle(351); }
  lemma Row11(i: int) requires 352 <= i < 384 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(352); assert OnCircle(353); assert OnCircle(354); assert OnCircle(355); assert OnCircle(356); assert OnCircle(357); assert OnCircle(358); assert OnCircle(359); assert OnCircle(360); assert OnCircle(361); assert OnCircle(362); assert OnCircle(363); assert OnCircle(364); assert OnCircle(365); assert OnCircle(366); assert OnCircle(367); assert OnCircle(368); assert OnCircle(369); assert OnCircle(370); assert OnCircle(371); assert OnCircle(372); assert OnCircle(373); assert OnCircle(374); assert OnCircle(375); assert OnCircle(376); assert OnCircle(377); assert OnCircle(378); assert OnCircle(379); assert OnCircle(380); assert OnCircle(381); assert OnCircle(382); assert OnCircle(383); }
  lemma Row12(i: int) requires 384 <= i < 416 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(384); assert OnCircle(385); assert OnCircle(386); assert OnCircle(387); assert OnCircle(388); assert OnCircle(389); assert OnCircle(390); assert OnCircle(391); assert OnCircle(392); assert OnCircle(393); assert OnCircle(394); assert OnCircle(395); assert OnCircle(396); assert OnCircle(397); assert OnCircle(398); assert OnCircle(399); assert OnCircle(400); assert OnCircle(401); assert OnCircle(402); assert OnCircle(403); assert OnCircle(404); assert OnCircle(405); assert OnCircle(406); assert OnCircle(407); assert OnCircle(408); assert OnCircle(409); assert OnCircle(410); assert OnCircle(411); assert OnCircle(412); assert OnCircle(413); assert OnCircle(414); assert OnCircle(415); }
  lemma Row13(i: int) requires 416 <= i < 448 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(416); assert OnCircle(417); assert OnCircle(418); assert OnCircle(419); assert OnCircle(420); assert OnCircle(421); assert OnCircle(422); assert OnCircle(423); assert OnCircle(424); assert OnCircle(425); assert OnCircle(426); assert OnCircle(427); assert OnCircle(428); assert OnCircle(429); assert OnCircle(430); assert OnCircle(431); assert OnCircle(432); assert OnCircle(433); assert OnCircle(434); assert OnCircle(435); assert OnCircle(436); assert OnCircle(437); assert OnCircle(438); assert OnCircle(439); assert OnCircle(440); assert OnCircle(441); assert OnCircle(442); assert OnCircle(443); assert OnCircle(444); assert OnCircle(445); assert OnCircle(446); assert OnCircle(447); }
  lemma Row14(i: int) requires 448 <= i < 480 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(448); assert OnCircle(449); assert OnCircle(450); assert OnCircle(451); assert OnCircle(452); assert OnCircle(453); assert OnCircle(454); assert OnCircle(455); assert OnCircle(456); assert OnCircle(457); assert OnCircle(458); assert OnCircle(459); assert OnCircle(460); assert OnCircle(461); assert OnCircle(462); assert OnCircle(463); assert OnCircle(464); assert OnCircle(465); assert OnCircle(466); assert OnCircle(467); assert OnCircle(468); assert OnCircle(469); assert OnCircle(470); assert OnCircle(471); assert OnCircle(472); assert OnCircle(473); assert OnCircle(474); assert OnCircle(475); assert OnCircle(476); assert OnCircle(477); assert OnCircle(478); assert OnCircle(479); }
  lemma Row15(i: int) requires 480 <= i < 512 ensures OnCircle(i)
  { reveal OnCircle; assert OnCircle(480); assert OnCircle(481); assert OnCircle(482); assert OnCircle(483); assert OnCircle(484); assert OnCircle(485); assert OnCircle(486); assert OnCircle(487); assert OnCircle(488); assert OnCircle(489); assert OnCircle(490); assert OnCircle(491); assert OnCircle(492); assert OnCircle(493); assert OnCircle(494); assert OnCircle(495); assert OnCircle(496); assert OnCircle(497); assert OnCircle(498); assert OnCircle(499); assert OnCircle(500); assert OnCircle(501); assert OnCircle(502); assert OnCircle(503); assert OnCircle(504); assert OnCircle(505); assert OnCircle(506); assert OnCircle(507); assert OnCircle(508); assert OnCircle(509); assert OnCircle(510); assert OnCircle(511); }
  lemma AllOnCircle(i: int) requires 0 <= i < 512 ensures OnCircle(i)
  {
    if i < 32 { Row0(i); }
    else if i < 64 { Row1(i); }
    else if i < 96 { Row2(i); }
    else if i < 128 { Row3(i); }
    else if i < 160 { Row4(i); }
    else if i < 192 { Row5(i); }
    else if i < 224 { Row6(i); }
    else if i < 256 { Row7(i); }
    else if i < 288 { Row8(i); }
    else if i < 320 { Row9(i); }
    else if i < 352 { Row10(i); }
    else if i < 384 { Row11(i); }
    else if i < 416 { Row12(i); }
    else if i < 448 { Row13(i); }
    else if i < 480 { Row14(i); }
    else { Row15(i); }
  }

  lemma SineIsAQuarterOn(units: int32) requires Within(units, 0x3000_0000)
    ensures Angles.TableIndex(units - Angles.QuarterTurn + 16384) as int == (Angles.TableIndex(units + 16384) as int + 384) % 512
  {
    var p := (units + 16384) / 32768;
    assert (units - Angles.QuarterTurn + 16384) / 32768 == p - 128;
  }

  lemma CosAndSin(angle: int32) requires Within(angle, 8 * Angles.Pi)
    ensures var c, s := Angles.Cos(angle) as int, Angles.Sin(angle) as int; Unit * Unit - 257142 <= c * c + s * s <= Unit * Unit + 69130
  {
    var units := Angles.ToUnits(angle);
    var i := Angles.TableIndex(units + 16384);
    SineIsAQuarterOn(units);
    AllOnCircle(i);
    reveal OnCircle;
  }

  // Its length, squared.
  opaque function Far(x: int, y: int): int { x * x + y * y }

  // Turned exactly by a cosine and sine of c / 65536 and s / 65536.
  opaque function Across(x: int, y: int, c: int, s: int): real { (x * c - y * s) as real / 65536.0 }
  opaque function Up(x: int, y: int, c: int, s: int): real { (x * s + y * c) as real / 65536.0 }

  lemma Circle(x: int, y: int, c: int, s: int) ensures (x * c - y * s) * (x * c - y * s) + (x * s + y * c) * (x * s + y * c) == (x * x + y * y) * (c * c + s * s)
  {
    var xx, yy, cc, ss := x * x, y * y, c * c, s * s;
    var a, b, d, e := x * c, y * s, x * s, y * c;
    assert (a - b) * (a - b) == a * a - 2 * (a * b) + b * b;
    assert (d + e) * (d + e) == d * d + 2 * (d * e) + e * e;
    assert a * b == d * e;
    assert a * a == xx * cc; assert b * b == yy * ss; assert d * d == xx * ss; assert e * e == yy * cc;
    assert (xx + yy) * (cc + ss) == xx * cc + yy * ss + xx * ss + yy * cc;
  }

  // A whole number over 65536, squared.
  lemma Over65536(p: int) ensures var a := p as real / 65536.0; a * a == (p * p) as real / 4294967296.0
  { Whole(p, p); var P := p as real; var a := P / 65536.0; assert a * 65536.0 == P; assert a * a * 4294967296.0 == a * 65536.0 * (a * 65536.0); }
  lemma Stretched(N: real, k: real, L: real, sum: real) requires N >= 0.0 && L >= 0.0 && N <= L * L && 0.9999 <= k <= 1.0000162 && sum == N * k
    ensures 0.9999 * N <= sum <= 1.00001 * L * (1.00001 * L)
  {
    RealMono(k, 1.0000162, N); RealMono(0.9999, k, N);
    assert 1.00001 * L * (1.00001 * L) == 1.0000200001 * (L * L);
  }
  lemma TwoOver(p: int, q: int, n: int, w: int) requires p * p + q * q == n * w
    ensures var a, b := p as real / 65536.0, q as real / 65536.0; a * a + b * b == n as real * (w as real / 4294967296.0)
  { Over65536(p); Over65536(q); Whole(n, w); assert (p * p + q * q) as real == n as real * w as real; Times2(n as real, w as real); }
  lemma Times2(n: real, w: real) ensures n * w / 4294967296.0 == n * (w / 4294967296.0) {}

  lemma ExactTurn(x: int, y: int, c: int, s: int, L: real)
    requires Shorter(x as real, y as real, L) && Unit * Unit - 257142 <= c * c + s * s <= Unit * Unit + 69130
    ensures var a, b := Across(x, y, c, s), Up(x, y, c, s); Shorter(a, b, 1.00001 * L) && 0.9999 * Far(x, y) as real <= a * a + b * b
  {
    var p, q, n, w := x * c - y * s, x * s + y * c, x * x + y * y, c * c + s * s;
    reveal Across, Up;
    Circle(x, y, c, s);
    TwoOver(p, q, n, w);
    FromShorter(x, y, L);
    reveal Far;
    var a, b := p as real / 65536.0, q as real / 65536.0;
    SquaresAreNot(x, y);
    InCircle(w);
    Stretched(n as real, w as real / 4294967296.0, L, a * a + b * b);
    IsShorter(a, b, 1.00001 * L);
  }
  lemma FromShorter(x: int, y: int, L: real) requires Shorter(x as real, y as real, L) ensures L >= 0.0 && Far(x, y) as real <= L * L { reveal Shorter, Far; Whole(x, x); Whole(y, y); }
  lemma InCircle(w: int) requires Unit * Unit - 257142 <= w <= Unit * Unit + 69130 ensures 0.9999 <= w as real / 4294967296.0 <= 1.0000162 {}
  lemma SquaresAreNot(x: int, y: int) ensures x * x + y * y >= 0 { assert x * x >= 0 && y * y >= 0; }
  lemma IsShorter(a: real, b: real, R: real) requires R >= 0.0 && a * a + b * b <= R * R ensures Shorter(a, b, R) { reveal Shorter; }

  lemma RoundedTurn(p: int, q: int) ensures var got := p / Unit - q / Unit; Among(got as real - (p - q) as real / 65536.0, 2.0) ensures var got := p / Unit + q / Unit; Among(got as real - (p + q) as real / 65536.0, 2.0) {}

  // The turned vector, to 2 along each side.
  lemma NearTheTurn(v: Vec, angle: int32)
    requires Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Within(angle, 8 * Angles.Pi)
    ensures var t, c, s := Angles.Turned(v, angle), Angles.Cos(angle) as int, Angles.Sin(angle) as int; Near(t.X, Across(v.X, v.Y, c, s), 2.0) && Near(t.Y, Up(v.X, v.Y, c, s), 2.0)
  {
    reveal Fix.Times(), Across, Up;
    var c, s := Angles.Cos(angle) as int, Angles.Sin(angle) as int;
    RoundedTurn(v.X * c, v.Y * s); RoundedTurn(v.X * s, v.Y * c);
  }

  lemma TurnedIsAsLong(v: Vec, angle: int32, L: real)
    requires Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Within(angle, 8 * Angles.Pi) && Shorter(v.X as real, v.Y as real, L)
    ensures var t := Angles.Turned(v, angle); Shorter(t.X as real, t.Y as real, 1.00001 * L + 3.0)
    ensures Far(v.X, v.Y) >= 4225000000 ==> var t := Angles.Turned(v, angle); Size(t.X) >= 45000 || Size(t.Y) >= 45000
  {
    hide *;
    reveal Within;
    var c, s := Angles.Cos(angle) as int, Angles.Sin(angle) as int;
    var a, b := Across(v.X, v.Y, c, s), Up(v.X, v.Y, c, s);
    var t := Angles.Turned(v, angle);
    CosAndSin(angle);
    FromShorter(v.X, v.Y, L);
    ExactTurn(v.X, v.Y, c, s, L);
    NearTheTurn(v, angle);
    Joined(t, a, b, L, Far(v.X, v.Y));
  }
  lemma Joined(t: Vec, a: real, b: real, L: real, n: int)
    requires L >= 0.0 && Shorter(a, b, 1.00001 * L) && 0.9999 * n as real <= a * a + b * b && Near(t.X, a, 2.0) && Near(t.Y, b, 2.0)
    ensures Shorter(t.X as real, t.Y as real, 1.00001 * L + 3.0)
    ensures n >= 4225000000 ==> Size(t.X) >= 45000 || Size(t.Y) >= 45000
  {
    NearlyAsLong(a, b, 1.00001 * L, t.X as real, t.Y as real, 2.0);
    if n >= 4225000000 && Size(t.X) < 45000 && Size(t.Y) < 45000 { NotSoShort(a, b); }
  }
  lemma NotSoShort(a: real, b: real) requires 4224577500.0 <= a * a + b * b && Among2(a, 45002.0) && Among2(b, 45002.0) ensures false
  {
    SquareUnder(a, 45002.0); SquareUnder(b, 45002.0);
  }
}

// One cushion: what it does to a speed.
module OffTheCushion {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened TheTurn
  import Angles
  import Bounces
  import CushionTables
  import Cushions
  import Fix
  import Friction
  import Vectors

  predicate AtMost(v: Vec, R: real) { Shorter(v.X as real, v.Y as real, R) }
  predicate NoBigger(a: Vec, v: Vec) { Size(a.X) <= Size(v.X) && Size(a.Y) <= Size(v.Y) }
  lemma NoLonger(a: Vec, v: Vec, R: real) requires AtMost(v, R) && NoBigger(a, v) ensures AtMost(a, R) { Smaller(v.X as real, v.Y as real, a.X as real, a.Y as real, R); }
  lemma NoneAtAll(R: real) requires R >= 0.0 ensures AtMost(Vec(0, 0), R) { reveal Shorter; assert R * R >= 0.0; }

  // Thrown back by the cushion, whatever it loses.
  lemma TurnedBackIsNoLonger(v: Vec, normal: Vec, loss: int32, L: real)
    requires Friction.SoundVelocity(v) && Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss && AtMost(v, L)
    ensures AtMost(Bounces.TurnedBack(v, normal, loss), 1.00001 * L + 3.0)
  {
    var l := Vectors.Length(v);
    FromShorter(v.X, v.Y, L);
    if l == 0 || l <= loss { NoneAtAll(1.00001 * L + 3.0); }
    else {
      var angle := 2 * Angles.Between(v, normal);
      var turned := Angles.Turned(v, angle);
      TurnedIsAsLong(v, angle, L);
      var back := Vectors.Back(turned);
      NoLonger(back, turned, 1.00001 * L + 3.0);
      ScaledIsClose(back.X, l, l - loss); ScaledIsClose(back.Y, l, l - loss);
      var after := Vectors.ShortenFrom(back, l, loss);
      assert NoBigger(after, back) by { reveal Fix.Over(), Fix.Times(); FitsOver(back.X, l); FitsOver(back.Y, l); }
      NoLonger(after, back, 1.00001 * L + 3.0);
    }
  }
  lemma FitsOver(x: int, l: int) requires 0 < l && Size(x) <= 4 * l ensures Within(Cut(x * Unit, l), 4 * Unit) { CutWithin(x * Unit, l, 4 * Unit); }

  lemma Multiplied(x: real, y: real, R: real, k: real, a: real, b: real, S: real) requires Shorter(x, y, R) && k >= 0.0 && a == k * x && b == k * y && S == k * R ensures Shorter(a, b, S)
  {
    reveal Shorter;
    assert k * x * (k * x) == k * k * (x * x); assert k * y * (k * y) == k * k * (y * y); assert k * R * (k * R) == k * k * (R * R);
    assert k * k >= 0.0;
    RealMono(x * x + y * y, R * R, k * k);
    assert k * R >= 0.0;
  }

  // A vector is no longer than the length the game has for it and 257 (of 65536 to a pixel).
  lemma ByItsLength(v: Vec) requires Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Vectors.Length(v) >= 32768 ensures AtMost(v, (Vectors.Length(v) + 257) as real)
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
    assert (l + 257) * (l + 257) == (l + 256) * (l + 256) + 2 * (l + 256) + 1;
    assert Far(x, y) <= (l + 257) * (l + 257) by { reveal Far; }
    Whole(l + 257, l + 257);
    AsShorter(x, y, (l + 257) as real);
  }

  // The way along a cushion is a unit vector, to 1 part in 100.
  lemma TheWayAlong(normal: Vec)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit) && 4225000000 <= Far(normal.X, normal.Y) <= 4297372816
    ensures AtMost(Bounces.AlongCushion(normal), 66191.0)
  {
    hide *;
    reveal Within, Size, Bounces.AlongCushion, Unit, Angles.Pi;
    var t := Angles.Turned(normal, -102944);
    assert 65554.4 * 65554.4 >= 4297372816.0;
    AsShorter(normal.X, normal.Y, 65554.4);
    TurnedIsAsLong(normal, -102944, 65554.4);
    TheDirection(t);
  }
  lemma AsShorter(x: int, y: int, R: real) requires R >= 0.0 && Far(x, y) as real <= R * R ensures Shorter(x as real, y as real, R) { reveal Far; Whole(x, x); Whole(y, y); IsShorter(x as real, y as real, R); }
  lemma TheDirection(t: Vec) requires Within(t.X, 0x20_0000) && Within(t.Y, 0x20_0000) && (Size(t.X) >= 45000 || Size(t.Y) >= 45000) ensures AtMost(Vectors.Direction(t), 66191.0)
  {
    var l := Vectors.Length(t);
    var d := Vectors.Direction(t);
    assert l >= 44744;
    ByItsLength(t);
    DirectionIs(t, l);
    hide *;
    Shrunk(t.X, t.Y, l, d.X, d.Y);
  }
  lemma Shrunk(x: int, y: int, l: int, dx: int, dy: int) requires l >= 44744 && Shorter(x as real, y as real, (l + 257) as real) && dx == Cut(x * Unit, l) && dy == Cut(y * Unit, l) ensures Shorter(dx as real, dy as real, 66191.0)
  {
    var k := 65536.0 / l as real;
    var a, b, R := k * x as real, k * y as real, k * (l + 257) as real;
    Positive(l, k);
    Multiplied(x as real, y as real, (l + 257) as real, k, a, b, R);
    HardlyOver(l, k);
    Longer(a, b, R, 66191.0);
    CutIsLess(x, l, k); CutIsLess(y, l, k);
    hide *;
    Smaller(a, b, dx as real, dy as real, 66191.0);
  }
  lemma DirectionIs(t: Vec, l: int32) requires Within(t.X, 0x20_0000) && Within(t.Y, 0x20_0000) && l == Vectors.Length(t) && l > 0
    ensures var d := Vectors.Direction(t); d.X as int == Cut(t.X * Unit, l) && d.Y as int == Cut(t.Y * Unit, l)
  { reveal Fix.Over(); FitsOver(t.X, l); FitsOver(t.Y, l); }
  lemma Positive(l: int, k: real) requires l > 0 && k == 65536.0 / l as real ensures k > 0.0 {}
  lemma HardlyOver(l: int, k: real) requires l >= 44744 && k == 65536.0 / l as real ensures k * (l + 257) as real <= 66191.0
  { assert k * l as real == 65536.0; assert k <= 1.4647; assert k * (l + 257) as real == k * l as real + 257.0 * k; }
  lemma CutIsLess(x: int, l: int, k: real) requires 0 < l && k == 65536.0 / l as real ensures Among2(Cut(x * Unit, l) as real, k * x as real)
  {
    var q := Cut(x * Unit, l);
    CutBounds(x * Unit, l);
    var X, Q, l' := x as real, q as real, l as real;
    assert k * l' == 65536.0;
    Whole(q, l);
    assert k * X * l' == 65536.0 * X by { assert k * X * l' == k * l' * X; }
    if x >= 0 { assert 0 <= q * l <= x * Unit; assert Q * l' <= k * X * l'; if Q > k * X { RealLess(k * X, Q, l'); assert false; } assert k * X >= 0.0; }
    else { assert x * Unit <= q * l <= 0; assert Q * l' >= k * X * l'; if Q < k * X { RealLess(Q, k * X, l'); assert false; } assert k * -X >= 0.0; assert k * X <= 0.0; }
  }

  // What the side spin gives.
  lemma SpinGives(d: Vec, g: int32) requires AtMost(d, 66191.0) && Within(d.X, 2 * Unit) && Within(d.Y, 2 * Unit) && Within(g, Friction.MostSpin)
    ensures AtMost(Vectors.Scale(d, g), 1.01 * Size(g) as real + 1.5)
  {
    var size := Size(g) as real;
    var k, e := size / 65536.0, g as real / 65536.0;
    var x, y, R := k * d.X as real, k * d.Y as real, k * 66191.0;
    Multiplied(d.X as real, d.Y as real, 66191.0, k, x, y, R);
    var a, b := e * d.X as real, e * d.Y as real;
    Signs(k, e, d.X as real); Signs(k, e, d.Y as real);
    Smaller(x, y, a, b, R);
    assert R <= 1.01 * size;
    Longer(a, b, R, 1.01 * size);
    var w := Vectors.Scale(d, g);
    ScaleIs(d, g);
    Floored(d.X, g); Floored(d.Y, g);
    NearlyAsLong(a, b, 1.01 * size, w.X as real, w.Y as real, 1.0);
  }
  lemma Signs(k: real, e: real, x: real) requires k >= 0.0 && (e == k || e == -k) ensures Among2(e * x, k * x)
  { NegateFirst(k, x); if x >= 0.0 { RealMono(0.0, x, k); } else { RealMono(0.0, -x, k); Negate(k, x); } }
  lemma ScaleIs(d: Vec, g: int32) requires Within(d.X, 2 * Unit) && Within(d.Y, 2 * Unit) && Within(g, Friction.MostSpin)
    ensures var w := Vectors.Scale(d, g); w.X as int == d.X as int * g as int / Unit && w.Y as int == d.Y as int * g as int / Unit
  { reveal Fix.Times(); SpinFits(d.X, g); SpinFits(d.Y, g); }
  lemma SpinFits(d: int, g: int) requires Within(d, 2 * Unit) && Within(g, 0x80_0000) ensures Within(d * g / Unit, 0x100_0000) { ProductWithin(d, g, 2 * Unit, 0x80_0000); DownWithin(d * g, 0x100_0000); }
  lemma Floored(d: int, g: int) ensures Among((d * g / Unit) as real - g as real / 65536.0 * d as real, 1.0)
  { Whole(d, g); var e := d * g - d * g / Unit * Unit; assert 0 <= e < Unit; assert g as real / 65536.0 * d as real == (d * g) as real / 65536.0; }

  // The cushions' normals, and the ways they face in whole steps.
  lemma Normals(c: int) requires 0 <= c < 22
    ensures var n := Cushions.Normal(c); 4294967296 <= Far(n.X, n.Y) <= 4297372416 && (c < 6 ==> Far(n.X, n.Y) == 4294967296)
  { reveal Far; }

  // The speed into a cushion turned round, as the game does when the turn has left some: at most 0.12% longer off a jaw, and
  // no longer off a long cushion.
  function Stretch(c: int): real { if c < 6 then 1.0 else 1.0012 }

  lemma ReversedIsNoLonger(v: Vec, c: int32, R: real)
    requires 0 <= c < 22 && Within(v.X, 0x400_0000) && Within(v.Y, 0x400_0000) && AtMost(v, R)
    ensures var n := Cushions.Normal(c); var w := Bounces.Reversed(v, n); AtMost(w, Stretch(c) * R + 6.5) && -131072 <= w.X as int * n.X as int + w.Y as int * n.Y as int
  {
    var n := Cushions.Normal(c);
    var P := v.X as int * n.X as int + v.Y as int * n.Y as int;
    var k := -Vectors.Dot(v, n) as int;
    FromShorter(v.X, v.Y, R);
    IntoIs(v, n);
    if k > 0 {
      Normals(c);
      ReversedIs(v, n);
      var w := Bounces.Reversed(v, n);
      Mirrored(v.X, v.Y, n.X, n.Y, k, P, c, R, w.X, w.Y);
    } else { assert P >= 0; RealMono(1.0, Stretch(c), R); Longer(v.X as real, v.Y as real, R, Stretch(c) * R + 6.5); }
  }
  lemma IntoIs(v: Vec, n: Vec) requires Within(v.X, 0x400_0000) && Within(v.Y, 0x400_0000) && Within(n.X, Unit) && Within(n.Y, Unit)
    ensures var P, k := v.X as int * n.X as int + v.Y as int * n.Y as int, -Vectors.Dot(v, n) as int; -Unit * k <= P < 2 * Unit - Unit * k && Within(k, 0x800_0000)
  { reveal Fix.Times64(); ProductWithin(v.X, n.X, 0x400_0000, Unit); ProductWithin(v.Y, n.Y, 0x400_0000, Unit); }
  lemma ReversedIs(v: Vec, n: Vec) requires Within(v.X, 0x400_0000) && Within(v.Y, 0x400_0000) && Within(n.X, Unit) && Within(n.Y, Unit) && -Vectors.Dot(v, n) > 0
    ensures var w, k := Bounces.Reversed(v, n), -Vectors.Dot(v, n) as int; w.X as int == v.X as int + n.X as int * (2 * k) / Unit && w.Y as int == v.Y as int + n.Y as int * (2 * k) / Unit
  { reveal Fix.Times(); }

  lemma Mirrored(x: int, y: int, nx: int, ny: int, k: int, P: int, c: int, R: real, wx: int, wy: int)
    requires 0 <= c < 22 && P == x * nx + y * ny && k > 0 && -Unit * k <= P < 2 * Unit - Unit * k && Shorter(x as real, y as real, R) && Within(nx, Unit) && Within(ny, Unit)
    requires 4294967296 <= Far(nx, ny) <= 4297372416 && (c < 6 ==> Far(nx, ny) == 4294967296) && wx == x + nx * (2 * k) / Unit && wy == y + ny * (2 * k) / Unit
    ensures Shorter(wx as real, wy as real, Stretch(c) * R + 6.5) && -131072 <= wx * nx + wy * ny
  {
    var a, b, S := (x * Unit + nx * (2 * k)) as real / 65536.0, (y * Unit + ny * (2 * k)) as real / 65536.0, Stretch(c) * R + 5.0;
    MirroredExactly(x, y, nx, ny, k, P, c, R, a, b, S);
    OneFloor(x, nx * (2 * k)); OneFloor(y, ny * (2 * k));
    var X, Y := wx as real, wy as real;
    hide *;
    reveal Among;
    NearlyAsLong(a, b, S, X, Y, 1.0);
    NoLongerInto(x, y, nx, ny, k, P);
  }
  lemma MirroredExactly(x: int, y: int, nx: int, ny: int, k: int, P: int, c: int, R: real, a: real, b: real, S: real)
    requires 0 <= c < 22 && P == x * nx + y * ny && k > 0 && P < 2 * Unit - Unit * k && Shorter(x as real, y as real, R)
    requires 4294967296 <= Far(nx, ny) <= 4297372416 && (c < 6 ==> Far(nx, ny) == 4294967296)
    requires a == (x * Unit + nx * (2 * k)) as real / 65536.0 && b == (y * Unit + ny * (2 * k)) as real / 65536.0 && S == Stretch(c) * R + 5.0
    ensures Shorter(a, b, S)
  {
    var p, q := x * Unit + nx * (2 * k), y * Unit + ny * (2 * k);
    var sum := p * p + q * q;
    FromShorter(x, y, R);
    Mirror(x, y, nx, ny, k, P);
    KIsSmall(x, y, nx, ny, k, P, R);
    MirrorIsNoLonger(sum, Far(x, y), Far(nx, ny), k, P, c, R);
    assert S >= 0.0;
    hide *;
    AsReals(p, q, sum, a, b, S);
  }
  lemma AsReals(p: int, q: int, sum: int, a: real, b: real, S: real) requires sum == p * p + q * q && a == p as real / 65536.0 && b == q as real / 65536.0 && S >= 0.0 && sum as real / 4294967296.0 <= S * S ensures Shorter(a, b, S)
  {
    Over65536(p); Over65536(q);
    assert sum as real == (p * p) as real + (q * q) as real;
    assert a * a + b * b == sum as real / 4294967296.0;
    IsShorter(a, b, S);
  }
  lemma OneFloor(x: int, m: int) ensures Among((x + m / Unit) as real - (x * Unit + m) as real / 65536.0, 1.0) {}

  lemma Mirror(x: int, y: int, nx: int, ny: int, k: int, P: int) requires P == x * nx + y * ny
    ensures var p, q := x * Unit + nx * (2 * k), y * Unit + ny * (2 * k); p * p + q * q == Unit * Unit * Far(x, y) + 4 * Unit * (k * P) + 4 * (k * k * Far(nx, ny))
  {
    reveal Far;
    OneMirror(x, nx, k); OneMirror(y, ny, k);
    assert k * P == k * (x * nx) + k * (y * ny);
    assert k * k * (nx * nx + ny * ny) == k * k * (nx * nx) + k * k * (ny * ny);
  }
  lemma OneMirror(x: int, n: int, k: int) ensures (x * Unit + n * (2 * k)) * (x * Unit + n * (2 * k)) == Unit * Unit * (x * x) + 4 * Unit * (k * (x * n)) + 4 * (k * k * (n * n))
  {
    var a, b := x * Unit, n * (2 * k);
    assert (a + b) * (a + b) == a * a + 2 * (a * b) + b * b;
    assert a * a == Unit * Unit * (x * x);
    assert a * b == 2 * Unit * (k * (x * n)) by { assert a * b == Unit * (x * b); assert x * b == 2 * (k * (x * n)); }
    assert b * b == 4 * (k * k * (n * n)) by { assert b == 2 * (n * k); assert n * k * (n * k) == k * k * (n * n); }
  }

  // How fast it goes into the cushion is no more than how fast it goes.
  lemma KIsSmall(x: int, y: int, nx: int, ny: int, k: int, P: int, R: real)
    requires P == x * nx + y * ny && k > 0 && P < 2 * Unit - Unit * k && R >= 0.0 && Far(x, y) as real <= R * R && 0 <= Far(nx, ny) <= 4297372416
    ensures k as real <= 1.0003 * R + 2.0
  {
    var m := k - 2;
    if m > 0 {
      assert 0 < m * Unit <= -P;
      SquareMono(m * Unit, -P);
      assert P * P <= Far(x, y) * Far(nx, ny) by { reveal Far; WholeCauchy(x, y, nx, ny); }
      assert Far(x, y) >= 0 by { reveal Far; SquaresAreNot(x, y); }
      Mono(Far(nx, ny), 4297372416, Far(x, y));
      assert m * Unit * (m * Unit) == 4294967296 * (m * m);
      assert 4294967296 * (m * m) <= 4297372416 * Far(x, y);
      Whole(m, m);
      var M := m as real;
      assert 4294967296.0 * (M * M) <= 4297372416.0 * Far(x, y) as real;
      assert 1.0003 * R * (1.0003 * R) == 1.00060009 * (R * R);
      assert M * M <= 1.0003 * R * (1.0003 * R);
      RealSquares(M, 1.0003 * R);
    }
  }
  lemma WholeCauchy(x: int, y: int, a: int, b: int) ensures (x * a + y * b) * (x * a + y * b) <= (x * x + y * y) * (a * a + b * b)
  {
    var p, q, r, t := x * a, y * b, x * b, y * a;
    var xx, yy, aa, bb := x * x, y * y, a * a, b * b;
    WholeSquare(x, a, p, xx, aa); WholeSquare(y, b, q, yy, bb); WholeSquare(x, b, r, xx, bb); WholeSquare(y, a, t, yy, aa);
    CrossWhole(x, y, a, b, p, q, r, t);
    WholeFour(xx, yy, aa, bb);
    hide *;
    SumOfSquares(p, q, r, t);
  }
  lemma CrossWhole(x: int, y: int, a: int, b: int, p: int, q: int, r: int, t: int) requires p == x * a && q == y * b && r == x * b && t == y * a ensures p * q == r * t {}
  lemma WholeFour(xx: int, yy: int, aa: int, bb: int) ensures (xx + yy) * (aa + bb) == xx * aa + yy * bb + xx * bb + yy * aa {}
  lemma SumOfSquares(p: int, q: int, r: int, t: int) requires p * q == r * t ensures (p + q) * (p + q) <= p * p + q * q + r * r + t * t
  {
    assert (r - t) * (r - t) >= 0;
    assert (r - t) * (r - t) == r * r - 2 * (r * t) + t * t;
    assert (p + q) * (p + q) == p * p + 2 * (p * q) + q * q;
  }
  lemma WholeSquare(x: int, a: int, p: int, xx: int, aa: int) requires p == x * a && xx == x * x && aa == a * a ensures p * p == xx * aa {}

  lemma MirrorIsNoLonger(sum: int, V: int, N: int, k: int, P: int, c: int, R: real)
    requires sum == Unit * Unit * V + 4 * Unit * (k * P) + 4 * (k * k * N) && k > 0 && P < 2 * Unit - Unit * k && R >= 0.0 && V as real <= R * R && k as real <= 1.0003 * R + 2.0
    requires 4294967296 <= N <= 4297372416 && (c < 6 ==> N == 4294967296)
    ensures sum as real / 4294967296.0 <= (Stretch(c) * R + 5.0) * (Stretch(c) * R + 5.0)
  {
    var D := N - 4294967296;
    Mono(P, 2 * Unit - Unit * k, k);
    assert (2 * Unit - Unit * k) * k == 2 * Unit * k - Unit * (k * k);
    assert k * k * N == k * k * 4294967296 + k * k * D;
    assert sum <= 4294967296 * V + 8 * 4294967296 * k + 4 * (k * k * D);
    Whole(k, k);
    var W, KK, kkD := V as real, (k * k) as real, k * k * D;
    var S := Stretch(c) * R + 5.0;
    if c < 6 {
      assert kkD == 0;
      SumOver(sum, V, k, 0, 0.0);
      hide *;
      reveal Stretch;
      OffStraight(W, k as real, R, S);
    } else {
      Mono(D, 2405120, k * k);
      assert kkD <= 2405120 * (k * k);
      SumOver(sum, V, k, k * k, 2405120.0);
      hide *;
      reveal Stretch;
      OffSlanted(W, k as real, KK, R, S);
    }
  }
  lemma SumOver(sum: int, V: int, k: int, kk: int, D: real) requires D == 0.0 || D == 2405120.0
    requires sum as real <= 4294967296.0 * V as real + 34359738368.0 * k as real + 4.0 * (D * kk as real) && kk >= 0
    ensures sum as real / 4294967296.0 <= V as real + 8.0 * k as real + (if D == 0.0 then 0.0 else 0.00224 * kk as real)
  { }
  lemma OffStraight(V: real, K: real, R: real, S: real) requires R >= 0.0 && V <= R * R && K <= 1.0003 * R + 2.0 && S == 1.0 * R + 5.0 ensures V + 8.0 * K <= S * S
  { Opened(R, 5.0); }
  lemma OffSlanted(V: real, K: real, KK: real, R: real, S: real) requires R >= 0.0 && V <= R * R && 0.0 <= K <= 1.0003 * R + 2.0 && KK == K * K && S == 1.0012 * R + 5.0 ensures V + 8.0 * K + 0.00224 * KK <= S * S
  {
    var RR := R * R;
    var a, most := 1.0003 * R, 1.0003 * R + 2.0;
    RealMono(K, most, K); RealMono(K, most, most);
    Opened(a, 2.0);
    assert a * a == 1.00060009 * RR;
    assert KK <= 1.00060009 * RR + 4.0012 * R + 4.0;
    var s := 1.0012 * R;
    Opened(s, 5.0);
    assert s * s == 1.00240144 * RR;
    assert RR >= 0.0;
  }

  lemma NoLongerInto(x: int, y: int, nx: int, ny: int, k: int, P: int)
    requires P == x * nx + y * ny && k > 0 && -Unit * k <= P && Within(nx, Unit) && Within(ny, Unit) && 4294967296 <= Far(nx, ny)
    ensures -131072 <= (x + nx * (2 * k) / Unit) * nx + (y + ny * (2 * k) / Unit) * ny
  {
    var p, q := nx * (2 * k) / Unit, ny * (2 * k) / Unit;
    var A, B, a, b := p * nx, q * ny, k * (nx * nx), k * (ny * ny);
    OneInto(nx, k, p, A, a); OneInto(ny, k, q, B, b);
    assert (x + p) * nx == x * nx + A; assert (y + q) * ny == y * ny + B;
    var N := Far(nx, ny);
    assert k * N == a + b by { reveal Far; }
    Mono(4294967296, N, k);
    assert Unit * (P + A + B) >= -(Unit * Unit * k) + 2 * (a + b) - 2 * Unit * Unit;
  }
  lemma OneInto(n: int, k: int, p: int, A: int, a: int) requires Within(n, Unit) && k > 0 && p == n * (2 * k) / Unit && A == p * n && a == k * (n * n) ensures Unit * A >= 2 * a - Unit * Unit
  {
    var m := n * (2 * k);
    var e := m - p * Unit;
    assert 0 <= e < Unit;
    assert Unit * (p * n) == (m - e) * n by { assert p * Unit * n == Unit * (p * n); }
    assert (m - e) * n == m * n - e * n;
    assert m * n == 2 * (k * (n * n)) by { assert m * n == n * (2 * k) * n; }
    ProductWithin(e, n, Unit, Unit);
  }

  // What rounding leaves of its speed into the cushion: 62 of 65536 to a pixel along each side at most is taken off.
  lemma AlmostOff(v: Vec, c: int32)
    requires 0 <= c < 22 && Friction.SoundVelocity(v) && var n := Cushions.Normal(c); -131072 <= v.X as int * n.X as int + v.Y as int * n.Y as int
    ensures var f := Cushions.Facing(c); -62 * (Size(f.X) + Size(f.Y)) <= v.X as int * f.X as int + v.Y as int * f.Y as int
  {
    var x, y := v.X as int, v.Y as int;
    var n, f := Cushions.Normal(c), Cushions.Facing(c);
    if c < 6 { } else if c < 10 { } else if c < 12 { } else if c < 16 { } else if c < 18 { } else { }
  }

  lemma TakenOff(v: Vec, c: int32, R: real)
    requires 0 <= c < 22 && Friction.SoundVelocity(v) && AtMost(v, R) && var n := Cushions.Normal(c); -131072 <= v.X as int * n.X as int + v.Y as int * n.Y as int
    ensures AtMost(Bounces.NotInto(v, Cushions.Facing(c)), R + 93.0)
  {
    var f := Cushions.Facing(c);
    var w := Bounces.NotInto(v, f);
    AlmostOff(v, c);
    FromShorter(v.X, v.Y, R);
    if Bounces.Going(v, f) >= 0 { Longer(v.X as real, v.Y as real, R, R + 93.0); }
    else { Hairs(v, f); if w == Vec(0, 0) { NoneAtAll(R + 93.0); } else { NearlyAsLong(v.X as real, v.Y as real, R, w.X as real, w.Y as real, 62.0); } }
  }
  lemma Hairs(v: Vec, f: Vec) requires Friction.SoundVelocity(v) && Within(f.X, 13) && Within(f.Y, 13) && !Vectors.IsZero(f)
    requires -62 * (Size(f.X) + Size(f.Y)) <= Bounces.Going(v, f) < 0
    ensures var w := Bounces.NotInto(v, f); w == Vec(0, 0) || (Within(w.X as int - v.X as int, 62) && Within(w.Y as int - v.Y as int, 62))
  {
    var way := Vectors.Back(f);
    var span := Bounces.Span(way) as int;
    var along := -Bounces.Going(v, f) as int;
    assert span == Size(f.X) + Size(f.Y) && span > 0;
    Few(along, span);
  }
  lemma Few(along: int, span: int) requires 0 < along <= 62 * span && span > 0 ensures 0 <= (along + span - 1) / span <= 62
  { var h := (along + span - 1) / span; assert h * span <= along + span - 1; if h > 62 { Mono(63, h, span); assert false; } }
}

// T12 for a ball and a cushion.
module NoEnergyFromCushions {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened Lengths
  import opened TheTurn
  import opened OffTheCushion
  import Angles
  import Bounces
  import Cushions
  import Fix
  import Friction
  import Vectors

  // The side spin the cushion takes and gives back as speed along itself: part of the spin model, and never more than the ball had.
  opaque function SpinSpent(ball: Motion, normal: Vec): (g: int32)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures Size(g) <= Size(ball.Spin) && Within(g, Friction.MostSpin)
  {
    Fits8(Into(ball, normal));
    var given := Friction.Keep(ball.Spin, Fix.Times(Bounces.SpinGiven, Into(ball, normal)));
    given
  }
  function Into(ball: Motion, normal: Vec): (speed: int32)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures 0 <= speed <= 0x80_0000
  {
    TimesWithin(ball.Velocity.X, normal.X, Friction.FastestVelocity, Unit, 0x40_0000); TimesWithin(ball.Velocity.Y, normal.Y, Friction.FastestVelocity, Unit, 0x40_0000);
    Fix.Abs(Fix.Times(ball.Velocity.X, normal.X) + Fix.Times(ball.Velocity.Y, normal.Y))
  }
  lemma Fits8(speed: int32) requires 0 <= speed <= 0x80_0000 ensures Fits(Bounces.SpinGiven, speed) && 0 <= Fix.Times(Bounces.SpinGiven, speed) <= 0x400_0000 { TimesWithin(speed, Bounces.SpinGiven, 0x80_0000, Bounces.SpinGiven, 0x400_0000); reveal Fix.Times(); }

  // The ball thrown back, with what the spin gives.
  function Spun(ball: Motion, normal: Vec): (v: Vec)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures Within(v.X, 0x400_0000) && Within(v.Y, 0x400_0000)
  {
    var g := SpinSpent(ball, normal);
    Fits8(Into(ball, normal)); TimesWithin(Into(ball, normal), Bounces.Quarter, 0x80_0000, Bounces.Quarter, 0x20_0000);
    var turned := Bounces.TurnedBack(ball.Velocity, normal, QuarterOf(Into(ball, normal)));
    var way := Bounces.AlongCushion(normal);
    ScaleIs(way, g); SpinFits(way.X, g); SpinFits(way.Y, g);
    if g == 0 then turned else Vectors.Add(turned, Vectors.Scale(way, g))
  }
  function QuarterOf(speed: int32): (loss: int32) requires 0 <= speed <= 0x80_0000 ensures 0 <= loss
  { TimesWithin(speed, Bounces.Quarter, 0x80_0000, Bounces.Quarter, 0x20_0000); reveal Fix.Times(); Fix.Times(speed, Bounces.Quarter) }

  // The bounce is those steps.
  lemma TheBounceIs(ball: Motion, c: int32) requires Friction.Sound(ball) && 0 <= c < 22
    ensures var n := Cushions.Normal(c); Bounces.OffCushion(ball, n, Cushions.Facing(c)).Velocity == Bounces.NotInto(Friction.KeptVelocity(Bounces.Reversed(Spun(ball, n), n)), Cushions.Facing(c))
    ensures var n := Cushions.Normal(c); Bounces.OffCushion(ball, n, Cushions.Facing(c)).Spin == ball.Spin - SpinSpent(ball, n)
  { BounceUnfolds(ball, Cushions.Normal(c), Cushions.Facing(c)); }
  lemma BounceUnfolds(ball: Motion, n: Vec, f: Vec) requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) && Within(f.X, 13) && Within(f.Y, 13) && !Vectors.IsZero(f)
    ensures Bounces.OffCushion(ball, n, f).Velocity == Bounces.NotInto(Friction.KeptVelocity(Bounces.Reversed(Spun(ball, n), n)), f)
    ensures Bounces.OffCushion(ball, n, f).Spin == ball.Spin - SpinSpent(ball, n)
  {
    hide *;
    reveal Bounces.OffCushion, Spun, SpinSpent, Into, QuarterOf, Friction.Kept, Friction.KeptVelocity, Friction.Keep, Friction.SoundVelocity, Friction.Sound, Friction.MostSpin, Friction.FastestVelocity, Within, Size, Fits, Add32, Sub32, Vectors.Bounded, Fix.Abs, Neg32;
  }

  lemma SpunIsNoLonger(ball: Motion, c: int32, L: real, G: real)
    requires Friction.Sound(ball) && 0 <= c < 22 && AtMost(ball.Velocity, L) && G == Size(SpinSpent(ball, Cushions.Normal(c))) as real
    ensures AtMost(Spun(ball, Cushions.Normal(c)), 1.00001 * L + 1.01 * G + 4.5)
  {
    var n := Cushions.Normal(c);
    Normals(c);
    OneSpun(ball, n, SpinSpent(ball, n), L, G);
  }
  lemma OneSpun(ball: Motion, n: Vec, g: int32, L: real, G: real)
    requires Friction.Sound(ball) && Within(n.X, Unit) && Within(n.Y, Unit) && 4294967296 <= Far(n.X, n.Y) <= 4297372416 && AtMost(ball.Velocity, L) && g == SpinSpent(ball, n) && G == Size(g) as real
    ensures AtMost(Spun(ball, n), 1.00001 * L + 1.01 * G + 4.5)
  {
    hide *;
    reveal Friction.Sound, Friction.SoundVelocity, Friction.MostSpin, Friction.FastestVelocity, Vectors.Bounded, Within, Size, Fits, Unit, Add32;
    var speed := Into(ball, n);
    var loss := QuarterOf(speed);
    var turned, way := Bounces.TurnedBack(ball.Velocity, n, loss), Bounces.AlongCushion(n);
    TurnedBackIsNoLonger(ball.Velocity, n, loss, L);
    TheWayAlong(n);
    SpinGives(way, g);
    ScaleIs(way, g); SpinFits(way.X, g); SpinFits(way.Y, g);
    var given := Vectors.Scale(way, g);
    var spun := Spun(ball, n);
    assert spun == if g == 0 then turned else Vectors.Add(turned, given) by { reveal Spun; }
    assert g != 0 ==> spun.X as int == turned.X as int + given.X as int && spun.Y as int == turned.Y as int + given.Y as int by { reveal Vectors.Add; }
    AddedUp(turned, given, spun, g, 1.00001 * L, G);
  }
  lemma AddedUp(turned: Vec, given: Vec, spun: Vec, g: int, M: real, G: real)
    requires AtMost(turned, M + 3.0) && AtMost(given, 1.01 * G + 1.5) && G >= 0.0
    requires if g != 0 then spun.X as int == turned.X as int + given.X as int && spun.Y as int == turned.Y as int + given.Y as int else spun == turned
    ensures AtMost(spun, M + 1.01 * G + 4.5)
  {
    var X, Y, R := spun.X as real, spun.Y as real, M + 1.01 * G + 4.5;
    if g == 0 { Longer(X, Y, M + 3.0, R); }
    else {
      Together(turned.X as real, turned.Y as real, M + 3.0, given.X as real, given.Y as real, 1.01 * G + 1.5);
      assert X == turned.X as real + given.X as real && Y == turned.Y as real + given.Y as real && R == M + 3.0 + (1.01 * G + 1.5);
    }
  }

  // THE THEOREM. L is how fast it went and G the side spin the cushion turns into speed. It leaves no faster than the two
  // together give, and an allowance of 1/600 px a tick, and off a jaw 1/800 of its speed: at the fastest there is, 0.12 px a
  // tick. (It holds up to 63 px a tick, spin and all. Past that the game's own limit cuts it.)
  opaque function Most(c: int, L: real, G: real): real { Stretch(c) * (1.00001 * L + 1.01 * G + 4.5) + 99.5 }

  lemma CushionsAddNone(ball: Motion, c: int32, L: real, G: real)
    requires Friction.Sound(ball) && 0 <= c < 22 && AtMost(ball.Velocity, L) && G == Size(SpinSpent(ball, Cushions.Normal(c))) as real && L + 1.01 * G <= 4128768.0
    ensures AtMost(Bounces.OffCushion(ball, Cushions.Normal(c), Cushions.Facing(c)).Velocity, Most(c, L, G))
  {
    var n := Cushions.Normal(c);
    TheBounceIs(ball, c);
    SpunIsNoLonger(ball, c, L, G);
    FromShorter(ball.Velocity.X, ball.Velocity.Y, L);
    var spun := Spun(ball, n);
    hide *;
    reveal Within;
    TheRest(spun, c, L, G);
  }
  lemma TheRest(spun: Vec, c: int32, L: real, G: real)
    requires 0 <= c < 22 && Within(spun.X, 0x400_0000) && Within(spun.Y, 0x400_0000) && AtMost(spun, 1.00001 * L + 1.01 * G + 4.5) && L >= 0.0 && G >= 0.0 && L + 1.01 * G <= 4128768.0
    ensures AtMost(Bounces.NotInto(Friction.KeptVelocity(Bounces.Reversed(spun, Cushions.Normal(c))), Cushions.Facing(c)), Most(c, L, G))
  {
    var n := Cushions.Normal(c);
    var R := 1.00001 * L + 1.01 * G + 4.5;
    ReversedIsNoLonger(spun, c, R);
    var turned := Bounces.Reversed(spun, n);
    var S := Stretch(c) * R + 6.5;
    InsideTheLimit(c, L, G, R, S);
    SidesUnder(turned, S);
    assert Friction.KeptVelocity(turned) == turned;
    TakenOff(turned, c, S);
    assert Most(c, L, G) == S + 93.0 by { reveal Most; }
  }
  lemma InsideTheLimit(c: int, L: real, G: real, R: real, S: real) requires L >= 0.0 && G >= 0.0 && L + 1.01 * G <= 4128768.0 && R == 1.00001 * L + 1.01 * G + 4.5 && S == Stretch(c) * R + 6.5 ensures 0.0 <= S <= 4194304.0
  { RealMono(Stretch(c), 1.0012, R); RealMono(1.0, Stretch(c), R); }
  lemma SidesUnder(v: Vec, S: real) requires AtMost(v, S) && 0.0 <= S <= 4194304.0 ensures Friction.SoundVelocity(v)
  { OneSideUnder(v.X, v.Y, S); assert AtMost(Vec(v.Y, v.X), S) by { reveal Shorter; } OneSideUnder(v.Y, v.X, S); }
  lemma OneSideUnder(x: int, y: int, S: real) requires Shorter(x as real, y as real, S) && S <= 4194304.0 ensures Within(x, 4194304)
  {
    reveal Shorter;
    var a := Size(x) as real;
    var X, Y := x as real, y as real;
    assert a * a == X * X by { if x >= 0 { assert a == X; } else { assert a == -X; } }
    assert Y * Y >= 0.0;
    RealSquares(a, S);
  }

  // Without side spin it leaves a long cushion no faster than it came, but for 1/600 px a tick.
  lemma OffALongCushion(ball: Motion, c: int32, L: real)
    requires Friction.Sound(ball) && 0 <= c < 6 && AtMost(ball.Velocity, L) && L <= 4128768.0 && ball.Spin == 0
    ensures AtMost(Bounces.OffCushion(ball, Cushions.Normal(c), Cushions.Facing(c)).Velocity, 1.00001 * L + 104.0)
  { CushionsAddNone(ball, c, L, 0.0); reveal Most; }

  // Off a jaw, but for that and 1/800 of its speed.
  lemma OffAJaw(ball: Motion, c: int32, L: real)
    requires Friction.Sound(ball) && 0 <= c < 22 && AtMost(ball.Velocity, L) && L <= 4128768.0 && ball.Spin == 0
    ensures AtMost(Bounces.OffCushion(ball, Cushions.Normal(c), Cushions.Facing(c)).Velocity, 1.00125 * L + 105.0)
  {
    CushionsAddNone(ball, c, L, 0.0); reveal Most;
    FromShorter(ball.Velocity.X, ball.Velocity.Y, L);
    var v := Bounces.OffCushion(ball, Cushions.Normal(c), Cushions.Facing(c)).Velocity;
    var R := 1.00001 * L + 4.5;
    RealMono(Stretch(c), 1.0012, R);
    Longer(v.X as real, v.Y as real, Most(c, L, 0.0), 1.00125 * L + 105.0);
  }
}
