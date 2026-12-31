include "Frozen.dfy"

// T31 and T39: for every input, the kernel gives what the frozen copy of today's game gives, to the last bit.

module SameAngleTables {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike

  lemma Cosines0(i: int) requires 0 <= i < 16 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(0) == FrozenAngleTables.Cosines(0); assert AngleTables.Cosines(1) == FrozenAngleTables.Cosines(1); assert AngleTables.Cosines(2) == FrozenAngleTables.Cosines(2); assert AngleTables.Cosines(3) == FrozenAngleTables.Cosines(3); assert AngleTables.Cosines(4) == FrozenAngleTables.Cosines(4); assert AngleTables.Cosines(5) == FrozenAngleTables.Cosines(5); assert AngleTables.Cosines(6) == FrozenAngleTables.Cosines(6); assert AngleTables.Cosines(7) == FrozenAngleTables.Cosines(7); assert AngleTables.Cosines(8) == FrozenAngleTables.Cosines(8); assert AngleTables.Cosines(9) == FrozenAngleTables.Cosines(9); assert AngleTables.Cosines(10) == FrozenAngleTables.Cosines(10); assert AngleTables.Cosines(11) == FrozenAngleTables.Cosines(11); assert AngleTables.Cosines(12) == FrozenAngleTables.Cosines(12); assert AngleTables.Cosines(13) == FrozenAngleTables.Cosines(13); assert AngleTables.Cosines(14) == FrozenAngleTables.Cosines(14); assert AngleTables.Cosines(15) == FrozenAngleTables.Cosines(15); }
  lemma Cosines1(i: int) requires 16 <= i < 32 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(16) == FrozenAngleTables.Cosines(16); assert AngleTables.Cosines(17) == FrozenAngleTables.Cosines(17); assert AngleTables.Cosines(18) == FrozenAngleTables.Cosines(18); assert AngleTables.Cosines(19) == FrozenAngleTables.Cosines(19); assert AngleTables.Cosines(20) == FrozenAngleTables.Cosines(20); assert AngleTables.Cosines(21) == FrozenAngleTables.Cosines(21); assert AngleTables.Cosines(22) == FrozenAngleTables.Cosines(22); assert AngleTables.Cosines(23) == FrozenAngleTables.Cosines(23); assert AngleTables.Cosines(24) == FrozenAngleTables.Cosines(24); assert AngleTables.Cosines(25) == FrozenAngleTables.Cosines(25); assert AngleTables.Cosines(26) == FrozenAngleTables.Cosines(26); assert AngleTables.Cosines(27) == FrozenAngleTables.Cosines(27); assert AngleTables.Cosines(28) == FrozenAngleTables.Cosines(28); assert AngleTables.Cosines(29) == FrozenAngleTables.Cosines(29); assert AngleTables.Cosines(30) == FrozenAngleTables.Cosines(30); assert AngleTables.Cosines(31) == FrozenAngleTables.Cosines(31); }
  lemma Cosines2(i: int) requires 32 <= i < 48 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(32) == FrozenAngleTables.Cosines(32); assert AngleTables.Cosines(33) == FrozenAngleTables.Cosines(33); assert AngleTables.Cosines(34) == FrozenAngleTables.Cosines(34); assert AngleTables.Cosines(35) == FrozenAngleTables.Cosines(35); assert AngleTables.Cosines(36) == FrozenAngleTables.Cosines(36); assert AngleTables.Cosines(37) == FrozenAngleTables.Cosines(37); assert AngleTables.Cosines(38) == FrozenAngleTables.Cosines(38); assert AngleTables.Cosines(39) == FrozenAngleTables.Cosines(39); assert AngleTables.Cosines(40) == FrozenAngleTables.Cosines(40); assert AngleTables.Cosines(41) == FrozenAngleTables.Cosines(41); assert AngleTables.Cosines(42) == FrozenAngleTables.Cosines(42); assert AngleTables.Cosines(43) == FrozenAngleTables.Cosines(43); assert AngleTables.Cosines(44) == FrozenAngleTables.Cosines(44); assert AngleTables.Cosines(45) == FrozenAngleTables.Cosines(45); assert AngleTables.Cosines(46) == FrozenAngleTables.Cosines(46); assert AngleTables.Cosines(47) == FrozenAngleTables.Cosines(47); }
  lemma Cosines3(i: int) requires 48 <= i < 64 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(48) == FrozenAngleTables.Cosines(48); assert AngleTables.Cosines(49) == FrozenAngleTables.Cosines(49); assert AngleTables.Cosines(50) == FrozenAngleTables.Cosines(50); assert AngleTables.Cosines(51) == FrozenAngleTables.Cosines(51); assert AngleTables.Cosines(52) == FrozenAngleTables.Cosines(52); assert AngleTables.Cosines(53) == FrozenAngleTables.Cosines(53); assert AngleTables.Cosines(54) == FrozenAngleTables.Cosines(54); assert AngleTables.Cosines(55) == FrozenAngleTables.Cosines(55); assert AngleTables.Cosines(56) == FrozenAngleTables.Cosines(56); assert AngleTables.Cosines(57) == FrozenAngleTables.Cosines(57); assert AngleTables.Cosines(58) == FrozenAngleTables.Cosines(58); assert AngleTables.Cosines(59) == FrozenAngleTables.Cosines(59); assert AngleTables.Cosines(60) == FrozenAngleTables.Cosines(60); assert AngleTables.Cosines(61) == FrozenAngleTables.Cosines(61); assert AngleTables.Cosines(62) == FrozenAngleTables.Cosines(62); assert AngleTables.Cosines(63) == FrozenAngleTables.Cosines(63); }
  lemma Cosines4(i: int) requires 64 <= i < 80 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(64) == FrozenAngleTables.Cosines(64); assert AngleTables.Cosines(65) == FrozenAngleTables.Cosines(65); assert AngleTables.Cosines(66) == FrozenAngleTables.Cosines(66); assert AngleTables.Cosines(67) == FrozenAngleTables.Cosines(67); assert AngleTables.Cosines(68) == FrozenAngleTables.Cosines(68); assert AngleTables.Cosines(69) == FrozenAngleTables.Cosines(69); assert AngleTables.Cosines(70) == FrozenAngleTables.Cosines(70); assert AngleTables.Cosines(71) == FrozenAngleTables.Cosines(71); assert AngleTables.Cosines(72) == FrozenAngleTables.Cosines(72); assert AngleTables.Cosines(73) == FrozenAngleTables.Cosines(73); assert AngleTables.Cosines(74) == FrozenAngleTables.Cosines(74); assert AngleTables.Cosines(75) == FrozenAngleTables.Cosines(75); assert AngleTables.Cosines(76) == FrozenAngleTables.Cosines(76); assert AngleTables.Cosines(77) == FrozenAngleTables.Cosines(77); assert AngleTables.Cosines(78) == FrozenAngleTables.Cosines(78); assert AngleTables.Cosines(79) == FrozenAngleTables.Cosines(79); }
  lemma Cosines5(i: int) requires 80 <= i < 96 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(80) == FrozenAngleTables.Cosines(80); assert AngleTables.Cosines(81) == FrozenAngleTables.Cosines(81); assert AngleTables.Cosines(82) == FrozenAngleTables.Cosines(82); assert AngleTables.Cosines(83) == FrozenAngleTables.Cosines(83); assert AngleTables.Cosines(84) == FrozenAngleTables.Cosines(84); assert AngleTables.Cosines(85) == FrozenAngleTables.Cosines(85); assert AngleTables.Cosines(86) == FrozenAngleTables.Cosines(86); assert AngleTables.Cosines(87) == FrozenAngleTables.Cosines(87); assert AngleTables.Cosines(88) == FrozenAngleTables.Cosines(88); assert AngleTables.Cosines(89) == FrozenAngleTables.Cosines(89); assert AngleTables.Cosines(90) == FrozenAngleTables.Cosines(90); assert AngleTables.Cosines(91) == FrozenAngleTables.Cosines(91); assert AngleTables.Cosines(92) == FrozenAngleTables.Cosines(92); assert AngleTables.Cosines(93) == FrozenAngleTables.Cosines(93); assert AngleTables.Cosines(94) == FrozenAngleTables.Cosines(94); assert AngleTables.Cosines(95) == FrozenAngleTables.Cosines(95); }
  lemma Cosines6(i: int) requires 96 <= i < 112 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(96) == FrozenAngleTables.Cosines(96); assert AngleTables.Cosines(97) == FrozenAngleTables.Cosines(97); assert AngleTables.Cosines(98) == FrozenAngleTables.Cosines(98); assert AngleTables.Cosines(99) == FrozenAngleTables.Cosines(99); assert AngleTables.Cosines(100) == FrozenAngleTables.Cosines(100); assert AngleTables.Cosines(101) == FrozenAngleTables.Cosines(101); assert AngleTables.Cosines(102) == FrozenAngleTables.Cosines(102); assert AngleTables.Cosines(103) == FrozenAngleTables.Cosines(103); assert AngleTables.Cosines(104) == FrozenAngleTables.Cosines(104); assert AngleTables.Cosines(105) == FrozenAngleTables.Cosines(105); assert AngleTables.Cosines(106) == FrozenAngleTables.Cosines(106); assert AngleTables.Cosines(107) == FrozenAngleTables.Cosines(107); assert AngleTables.Cosines(108) == FrozenAngleTables.Cosines(108); assert AngleTables.Cosines(109) == FrozenAngleTables.Cosines(109); assert AngleTables.Cosines(110) == FrozenAngleTables.Cosines(110); assert AngleTables.Cosines(111) == FrozenAngleTables.Cosines(111); }
  lemma Cosines7(i: int) requires 112 <= i < 128 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(112) == FrozenAngleTables.Cosines(112); assert AngleTables.Cosines(113) == FrozenAngleTables.Cosines(113); assert AngleTables.Cosines(114) == FrozenAngleTables.Cosines(114); assert AngleTables.Cosines(115) == FrozenAngleTables.Cosines(115); assert AngleTables.Cosines(116) == FrozenAngleTables.Cosines(116); assert AngleTables.Cosines(117) == FrozenAngleTables.Cosines(117); assert AngleTables.Cosines(118) == FrozenAngleTables.Cosines(118); assert AngleTables.Cosines(119) == FrozenAngleTables.Cosines(119); assert AngleTables.Cosines(120) == FrozenAngleTables.Cosines(120); assert AngleTables.Cosines(121) == FrozenAngleTables.Cosines(121); assert AngleTables.Cosines(122) == FrozenAngleTables.Cosines(122); assert AngleTables.Cosines(123) == FrozenAngleTables.Cosines(123); assert AngleTables.Cosines(124) == FrozenAngleTables.Cosines(124); assert AngleTables.Cosines(125) == FrozenAngleTables.Cosines(125); assert AngleTables.Cosines(126) == FrozenAngleTables.Cosines(126); assert AngleTables.Cosines(127) == FrozenAngleTables.Cosines(127); }
  lemma Cosines8(i: int) requires 128 <= i < 144 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(128) == FrozenAngleTables.Cosines(128); assert AngleTables.Cosines(129) == FrozenAngleTables.Cosines(129); assert AngleTables.Cosines(130) == FrozenAngleTables.Cosines(130); assert AngleTables.Cosines(131) == FrozenAngleTables.Cosines(131); assert AngleTables.Cosines(132) == FrozenAngleTables.Cosines(132); assert AngleTables.Cosines(133) == FrozenAngleTables.Cosines(133); assert AngleTables.Cosines(134) == FrozenAngleTables.Cosines(134); assert AngleTables.Cosines(135) == FrozenAngleTables.Cosines(135); assert AngleTables.Cosines(136) == FrozenAngleTables.Cosines(136); assert AngleTables.Cosines(137) == FrozenAngleTables.Cosines(137); assert AngleTables.Cosines(138) == FrozenAngleTables.Cosines(138); assert AngleTables.Cosines(139) == FrozenAngleTables.Cosines(139); assert AngleTables.Cosines(140) == FrozenAngleTables.Cosines(140); assert AngleTables.Cosines(141) == FrozenAngleTables.Cosines(141); assert AngleTables.Cosines(142) == FrozenAngleTables.Cosines(142); assert AngleTables.Cosines(143) == FrozenAngleTables.Cosines(143); }
  lemma Cosines9(i: int) requires 144 <= i < 160 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(144) == FrozenAngleTables.Cosines(144); assert AngleTables.Cosines(145) == FrozenAngleTables.Cosines(145); assert AngleTables.Cosines(146) == FrozenAngleTables.Cosines(146); assert AngleTables.Cosines(147) == FrozenAngleTables.Cosines(147); assert AngleTables.Cosines(148) == FrozenAngleTables.Cosines(148); assert AngleTables.Cosines(149) == FrozenAngleTables.Cosines(149); assert AngleTables.Cosines(150) == FrozenAngleTables.Cosines(150); assert AngleTables.Cosines(151) == FrozenAngleTables.Cosines(151); assert AngleTables.Cosines(152) == FrozenAngleTables.Cosines(152); assert AngleTables.Cosines(153) == FrozenAngleTables.Cosines(153); assert AngleTables.Cosines(154) == FrozenAngleTables.Cosines(154); assert AngleTables.Cosines(155) == FrozenAngleTables.Cosines(155); assert AngleTables.Cosines(156) == FrozenAngleTables.Cosines(156); assert AngleTables.Cosines(157) == FrozenAngleTables.Cosines(157); assert AngleTables.Cosines(158) == FrozenAngleTables.Cosines(158); assert AngleTables.Cosines(159) == FrozenAngleTables.Cosines(159); }
  lemma Cosines10(i: int) requires 160 <= i < 176 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(160) == FrozenAngleTables.Cosines(160); assert AngleTables.Cosines(161) == FrozenAngleTables.Cosines(161); assert AngleTables.Cosines(162) == FrozenAngleTables.Cosines(162); assert AngleTables.Cosines(163) == FrozenAngleTables.Cosines(163); assert AngleTables.Cosines(164) == FrozenAngleTables.Cosines(164); assert AngleTables.Cosines(165) == FrozenAngleTables.Cosines(165); assert AngleTables.Cosines(166) == FrozenAngleTables.Cosines(166); assert AngleTables.Cosines(167) == FrozenAngleTables.Cosines(167); assert AngleTables.Cosines(168) == FrozenAngleTables.Cosines(168); assert AngleTables.Cosines(169) == FrozenAngleTables.Cosines(169); assert AngleTables.Cosines(170) == FrozenAngleTables.Cosines(170); assert AngleTables.Cosines(171) == FrozenAngleTables.Cosines(171); assert AngleTables.Cosines(172) == FrozenAngleTables.Cosines(172); assert AngleTables.Cosines(173) == FrozenAngleTables.Cosines(173); assert AngleTables.Cosines(174) == FrozenAngleTables.Cosines(174); assert AngleTables.Cosines(175) == FrozenAngleTables.Cosines(175); }
  lemma Cosines11(i: int) requires 176 <= i < 192 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(176) == FrozenAngleTables.Cosines(176); assert AngleTables.Cosines(177) == FrozenAngleTables.Cosines(177); assert AngleTables.Cosines(178) == FrozenAngleTables.Cosines(178); assert AngleTables.Cosines(179) == FrozenAngleTables.Cosines(179); assert AngleTables.Cosines(180) == FrozenAngleTables.Cosines(180); assert AngleTables.Cosines(181) == FrozenAngleTables.Cosines(181); assert AngleTables.Cosines(182) == FrozenAngleTables.Cosines(182); assert AngleTables.Cosines(183) == FrozenAngleTables.Cosines(183); assert AngleTables.Cosines(184) == FrozenAngleTables.Cosines(184); assert AngleTables.Cosines(185) == FrozenAngleTables.Cosines(185); assert AngleTables.Cosines(186) == FrozenAngleTables.Cosines(186); assert AngleTables.Cosines(187) == FrozenAngleTables.Cosines(187); assert AngleTables.Cosines(188) == FrozenAngleTables.Cosines(188); assert AngleTables.Cosines(189) == FrozenAngleTables.Cosines(189); assert AngleTables.Cosines(190) == FrozenAngleTables.Cosines(190); assert AngleTables.Cosines(191) == FrozenAngleTables.Cosines(191); }
  lemma Cosines12(i: int) requires 192 <= i < 208 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(192) == FrozenAngleTables.Cosines(192); assert AngleTables.Cosines(193) == FrozenAngleTables.Cosines(193); assert AngleTables.Cosines(194) == FrozenAngleTables.Cosines(194); assert AngleTables.Cosines(195) == FrozenAngleTables.Cosines(195); assert AngleTables.Cosines(196) == FrozenAngleTables.Cosines(196); assert AngleTables.Cosines(197) == FrozenAngleTables.Cosines(197); assert AngleTables.Cosines(198) == FrozenAngleTables.Cosines(198); assert AngleTables.Cosines(199) == FrozenAngleTables.Cosines(199); assert AngleTables.Cosines(200) == FrozenAngleTables.Cosines(200); assert AngleTables.Cosines(201) == FrozenAngleTables.Cosines(201); assert AngleTables.Cosines(202) == FrozenAngleTables.Cosines(202); assert AngleTables.Cosines(203) == FrozenAngleTables.Cosines(203); assert AngleTables.Cosines(204) == FrozenAngleTables.Cosines(204); assert AngleTables.Cosines(205) == FrozenAngleTables.Cosines(205); assert AngleTables.Cosines(206) == FrozenAngleTables.Cosines(206); assert AngleTables.Cosines(207) == FrozenAngleTables.Cosines(207); }
  lemma Cosines13(i: int) requires 208 <= i < 224 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(208) == FrozenAngleTables.Cosines(208); assert AngleTables.Cosines(209) == FrozenAngleTables.Cosines(209); assert AngleTables.Cosines(210) == FrozenAngleTables.Cosines(210); assert AngleTables.Cosines(211) == FrozenAngleTables.Cosines(211); assert AngleTables.Cosines(212) == FrozenAngleTables.Cosines(212); assert AngleTables.Cosines(213) == FrozenAngleTables.Cosines(213); assert AngleTables.Cosines(214) == FrozenAngleTables.Cosines(214); assert AngleTables.Cosines(215) == FrozenAngleTables.Cosines(215); assert AngleTables.Cosines(216) == FrozenAngleTables.Cosines(216); assert AngleTables.Cosines(217) == FrozenAngleTables.Cosines(217); assert AngleTables.Cosines(218) == FrozenAngleTables.Cosines(218); assert AngleTables.Cosines(219) == FrozenAngleTables.Cosines(219); assert AngleTables.Cosines(220) == FrozenAngleTables.Cosines(220); assert AngleTables.Cosines(221) == FrozenAngleTables.Cosines(221); assert AngleTables.Cosines(222) == FrozenAngleTables.Cosines(222); assert AngleTables.Cosines(223) == FrozenAngleTables.Cosines(223); }
  lemma Cosines14(i: int) requires 224 <= i < 240 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(224) == FrozenAngleTables.Cosines(224); assert AngleTables.Cosines(225) == FrozenAngleTables.Cosines(225); assert AngleTables.Cosines(226) == FrozenAngleTables.Cosines(226); assert AngleTables.Cosines(227) == FrozenAngleTables.Cosines(227); assert AngleTables.Cosines(228) == FrozenAngleTables.Cosines(228); assert AngleTables.Cosines(229) == FrozenAngleTables.Cosines(229); assert AngleTables.Cosines(230) == FrozenAngleTables.Cosines(230); assert AngleTables.Cosines(231) == FrozenAngleTables.Cosines(231); assert AngleTables.Cosines(232) == FrozenAngleTables.Cosines(232); assert AngleTables.Cosines(233) == FrozenAngleTables.Cosines(233); assert AngleTables.Cosines(234) == FrozenAngleTables.Cosines(234); assert AngleTables.Cosines(235) == FrozenAngleTables.Cosines(235); assert AngleTables.Cosines(236) == FrozenAngleTables.Cosines(236); assert AngleTables.Cosines(237) == FrozenAngleTables.Cosines(237); assert AngleTables.Cosines(238) == FrozenAngleTables.Cosines(238); assert AngleTables.Cosines(239) == FrozenAngleTables.Cosines(239); }
  lemma Cosines15(i: int) requires 240 <= i < 256 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(240) == FrozenAngleTables.Cosines(240); assert AngleTables.Cosines(241) == FrozenAngleTables.Cosines(241); assert AngleTables.Cosines(242) == FrozenAngleTables.Cosines(242); assert AngleTables.Cosines(243) == FrozenAngleTables.Cosines(243); assert AngleTables.Cosines(244) == FrozenAngleTables.Cosines(244); assert AngleTables.Cosines(245) == FrozenAngleTables.Cosines(245); assert AngleTables.Cosines(246) == FrozenAngleTables.Cosines(246); assert AngleTables.Cosines(247) == FrozenAngleTables.Cosines(247); assert AngleTables.Cosines(248) == FrozenAngleTables.Cosines(248); assert AngleTables.Cosines(249) == FrozenAngleTables.Cosines(249); assert AngleTables.Cosines(250) == FrozenAngleTables.Cosines(250); assert AngleTables.Cosines(251) == FrozenAngleTables.Cosines(251); assert AngleTables.Cosines(252) == FrozenAngleTables.Cosines(252); assert AngleTables.Cosines(253) == FrozenAngleTables.Cosines(253); assert AngleTables.Cosines(254) == FrozenAngleTables.Cosines(254); assert AngleTables.Cosines(255) == FrozenAngleTables.Cosines(255); }
  lemma Cosines16(i: int) requires 256 <= i < 272 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(256) == FrozenAngleTables.Cosines(256); assert AngleTables.Cosines(257) == FrozenAngleTables.Cosines(257); assert AngleTables.Cosines(258) == FrozenAngleTables.Cosines(258); assert AngleTables.Cosines(259) == FrozenAngleTables.Cosines(259); assert AngleTables.Cosines(260) == FrozenAngleTables.Cosines(260); assert AngleTables.Cosines(261) == FrozenAngleTables.Cosines(261); assert AngleTables.Cosines(262) == FrozenAngleTables.Cosines(262); assert AngleTables.Cosines(263) == FrozenAngleTables.Cosines(263); assert AngleTables.Cosines(264) == FrozenAngleTables.Cosines(264); assert AngleTables.Cosines(265) == FrozenAngleTables.Cosines(265); assert AngleTables.Cosines(266) == FrozenAngleTables.Cosines(266); assert AngleTables.Cosines(267) == FrozenAngleTables.Cosines(267); assert AngleTables.Cosines(268) == FrozenAngleTables.Cosines(268); assert AngleTables.Cosines(269) == FrozenAngleTables.Cosines(269); assert AngleTables.Cosines(270) == FrozenAngleTables.Cosines(270); assert AngleTables.Cosines(271) == FrozenAngleTables.Cosines(271); }
  lemma Cosines17(i: int) requires 272 <= i < 288 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(272) == FrozenAngleTables.Cosines(272); assert AngleTables.Cosines(273) == FrozenAngleTables.Cosines(273); assert AngleTables.Cosines(274) == FrozenAngleTables.Cosines(274); assert AngleTables.Cosines(275) == FrozenAngleTables.Cosines(275); assert AngleTables.Cosines(276) == FrozenAngleTables.Cosines(276); assert AngleTables.Cosines(277) == FrozenAngleTables.Cosines(277); assert AngleTables.Cosines(278) == FrozenAngleTables.Cosines(278); assert AngleTables.Cosines(279) == FrozenAngleTables.Cosines(279); assert AngleTables.Cosines(280) == FrozenAngleTables.Cosines(280); assert AngleTables.Cosines(281) == FrozenAngleTables.Cosines(281); assert AngleTables.Cosines(282) == FrozenAngleTables.Cosines(282); assert AngleTables.Cosines(283) == FrozenAngleTables.Cosines(283); assert AngleTables.Cosines(284) == FrozenAngleTables.Cosines(284); assert AngleTables.Cosines(285) == FrozenAngleTables.Cosines(285); assert AngleTables.Cosines(286) == FrozenAngleTables.Cosines(286); assert AngleTables.Cosines(287) == FrozenAngleTables.Cosines(287); }
  lemma Cosines18(i: int) requires 288 <= i < 304 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(288) == FrozenAngleTables.Cosines(288); assert AngleTables.Cosines(289) == FrozenAngleTables.Cosines(289); assert AngleTables.Cosines(290) == FrozenAngleTables.Cosines(290); assert AngleTables.Cosines(291) == FrozenAngleTables.Cosines(291); assert AngleTables.Cosines(292) == FrozenAngleTables.Cosines(292); assert AngleTables.Cosines(293) == FrozenAngleTables.Cosines(293); assert AngleTables.Cosines(294) == FrozenAngleTables.Cosines(294); assert AngleTables.Cosines(295) == FrozenAngleTables.Cosines(295); assert AngleTables.Cosines(296) == FrozenAngleTables.Cosines(296); assert AngleTables.Cosines(297) == FrozenAngleTables.Cosines(297); assert AngleTables.Cosines(298) == FrozenAngleTables.Cosines(298); assert AngleTables.Cosines(299) == FrozenAngleTables.Cosines(299); assert AngleTables.Cosines(300) == FrozenAngleTables.Cosines(300); assert AngleTables.Cosines(301) == FrozenAngleTables.Cosines(301); assert AngleTables.Cosines(302) == FrozenAngleTables.Cosines(302); assert AngleTables.Cosines(303) == FrozenAngleTables.Cosines(303); }
  lemma Cosines19(i: int) requires 304 <= i < 320 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(304) == FrozenAngleTables.Cosines(304); assert AngleTables.Cosines(305) == FrozenAngleTables.Cosines(305); assert AngleTables.Cosines(306) == FrozenAngleTables.Cosines(306); assert AngleTables.Cosines(307) == FrozenAngleTables.Cosines(307); assert AngleTables.Cosines(308) == FrozenAngleTables.Cosines(308); assert AngleTables.Cosines(309) == FrozenAngleTables.Cosines(309); assert AngleTables.Cosines(310) == FrozenAngleTables.Cosines(310); assert AngleTables.Cosines(311) == FrozenAngleTables.Cosines(311); assert AngleTables.Cosines(312) == FrozenAngleTables.Cosines(312); assert AngleTables.Cosines(313) == FrozenAngleTables.Cosines(313); assert AngleTables.Cosines(314) == FrozenAngleTables.Cosines(314); assert AngleTables.Cosines(315) == FrozenAngleTables.Cosines(315); assert AngleTables.Cosines(316) == FrozenAngleTables.Cosines(316); assert AngleTables.Cosines(317) == FrozenAngleTables.Cosines(317); assert AngleTables.Cosines(318) == FrozenAngleTables.Cosines(318); assert AngleTables.Cosines(319) == FrozenAngleTables.Cosines(319); }
  lemma Cosines20(i: int) requires 320 <= i < 336 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(320) == FrozenAngleTables.Cosines(320); assert AngleTables.Cosines(321) == FrozenAngleTables.Cosines(321); assert AngleTables.Cosines(322) == FrozenAngleTables.Cosines(322); assert AngleTables.Cosines(323) == FrozenAngleTables.Cosines(323); assert AngleTables.Cosines(324) == FrozenAngleTables.Cosines(324); assert AngleTables.Cosines(325) == FrozenAngleTables.Cosines(325); assert AngleTables.Cosines(326) == FrozenAngleTables.Cosines(326); assert AngleTables.Cosines(327) == FrozenAngleTables.Cosines(327); assert AngleTables.Cosines(328) == FrozenAngleTables.Cosines(328); assert AngleTables.Cosines(329) == FrozenAngleTables.Cosines(329); assert AngleTables.Cosines(330) == FrozenAngleTables.Cosines(330); assert AngleTables.Cosines(331) == FrozenAngleTables.Cosines(331); assert AngleTables.Cosines(332) == FrozenAngleTables.Cosines(332); assert AngleTables.Cosines(333) == FrozenAngleTables.Cosines(333); assert AngleTables.Cosines(334) == FrozenAngleTables.Cosines(334); assert AngleTables.Cosines(335) == FrozenAngleTables.Cosines(335); }
  lemma Cosines21(i: int) requires 336 <= i < 352 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(336) == FrozenAngleTables.Cosines(336); assert AngleTables.Cosines(337) == FrozenAngleTables.Cosines(337); assert AngleTables.Cosines(338) == FrozenAngleTables.Cosines(338); assert AngleTables.Cosines(339) == FrozenAngleTables.Cosines(339); assert AngleTables.Cosines(340) == FrozenAngleTables.Cosines(340); assert AngleTables.Cosines(341) == FrozenAngleTables.Cosines(341); assert AngleTables.Cosines(342) == FrozenAngleTables.Cosines(342); assert AngleTables.Cosines(343) == FrozenAngleTables.Cosines(343); assert AngleTables.Cosines(344) == FrozenAngleTables.Cosines(344); assert AngleTables.Cosines(345) == FrozenAngleTables.Cosines(345); assert AngleTables.Cosines(346) == FrozenAngleTables.Cosines(346); assert AngleTables.Cosines(347) == FrozenAngleTables.Cosines(347); assert AngleTables.Cosines(348) == FrozenAngleTables.Cosines(348); assert AngleTables.Cosines(349) == FrozenAngleTables.Cosines(349); assert AngleTables.Cosines(350) == FrozenAngleTables.Cosines(350); assert AngleTables.Cosines(351) == FrozenAngleTables.Cosines(351); }
  lemma Cosines22(i: int) requires 352 <= i < 368 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(352) == FrozenAngleTables.Cosines(352); assert AngleTables.Cosines(353) == FrozenAngleTables.Cosines(353); assert AngleTables.Cosines(354) == FrozenAngleTables.Cosines(354); assert AngleTables.Cosines(355) == FrozenAngleTables.Cosines(355); assert AngleTables.Cosines(356) == FrozenAngleTables.Cosines(356); assert AngleTables.Cosines(357) == FrozenAngleTables.Cosines(357); assert AngleTables.Cosines(358) == FrozenAngleTables.Cosines(358); assert AngleTables.Cosines(359) == FrozenAngleTables.Cosines(359); assert AngleTables.Cosines(360) == FrozenAngleTables.Cosines(360); assert AngleTables.Cosines(361) == FrozenAngleTables.Cosines(361); assert AngleTables.Cosines(362) == FrozenAngleTables.Cosines(362); assert AngleTables.Cosines(363) == FrozenAngleTables.Cosines(363); assert AngleTables.Cosines(364) == FrozenAngleTables.Cosines(364); assert AngleTables.Cosines(365) == FrozenAngleTables.Cosines(365); assert AngleTables.Cosines(366) == FrozenAngleTables.Cosines(366); assert AngleTables.Cosines(367) == FrozenAngleTables.Cosines(367); }
  lemma Cosines23(i: int) requires 368 <= i < 384 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(368) == FrozenAngleTables.Cosines(368); assert AngleTables.Cosines(369) == FrozenAngleTables.Cosines(369); assert AngleTables.Cosines(370) == FrozenAngleTables.Cosines(370); assert AngleTables.Cosines(371) == FrozenAngleTables.Cosines(371); assert AngleTables.Cosines(372) == FrozenAngleTables.Cosines(372); assert AngleTables.Cosines(373) == FrozenAngleTables.Cosines(373); assert AngleTables.Cosines(374) == FrozenAngleTables.Cosines(374); assert AngleTables.Cosines(375) == FrozenAngleTables.Cosines(375); assert AngleTables.Cosines(376) == FrozenAngleTables.Cosines(376); assert AngleTables.Cosines(377) == FrozenAngleTables.Cosines(377); assert AngleTables.Cosines(378) == FrozenAngleTables.Cosines(378); assert AngleTables.Cosines(379) == FrozenAngleTables.Cosines(379); assert AngleTables.Cosines(380) == FrozenAngleTables.Cosines(380); assert AngleTables.Cosines(381) == FrozenAngleTables.Cosines(381); assert AngleTables.Cosines(382) == FrozenAngleTables.Cosines(382); assert AngleTables.Cosines(383) == FrozenAngleTables.Cosines(383); }
  lemma Cosines24(i: int) requires 384 <= i < 400 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(384) == FrozenAngleTables.Cosines(384); assert AngleTables.Cosines(385) == FrozenAngleTables.Cosines(385); assert AngleTables.Cosines(386) == FrozenAngleTables.Cosines(386); assert AngleTables.Cosines(387) == FrozenAngleTables.Cosines(387); assert AngleTables.Cosines(388) == FrozenAngleTables.Cosines(388); assert AngleTables.Cosines(389) == FrozenAngleTables.Cosines(389); assert AngleTables.Cosines(390) == FrozenAngleTables.Cosines(390); assert AngleTables.Cosines(391) == FrozenAngleTables.Cosines(391); assert AngleTables.Cosines(392) == FrozenAngleTables.Cosines(392); assert AngleTables.Cosines(393) == FrozenAngleTables.Cosines(393); assert AngleTables.Cosines(394) == FrozenAngleTables.Cosines(394); assert AngleTables.Cosines(395) == FrozenAngleTables.Cosines(395); assert AngleTables.Cosines(396) == FrozenAngleTables.Cosines(396); assert AngleTables.Cosines(397) == FrozenAngleTables.Cosines(397); assert AngleTables.Cosines(398) == FrozenAngleTables.Cosines(398); assert AngleTables.Cosines(399) == FrozenAngleTables.Cosines(399); }
  lemma Cosines25(i: int) requires 400 <= i < 416 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(400) == FrozenAngleTables.Cosines(400); assert AngleTables.Cosines(401) == FrozenAngleTables.Cosines(401); assert AngleTables.Cosines(402) == FrozenAngleTables.Cosines(402); assert AngleTables.Cosines(403) == FrozenAngleTables.Cosines(403); assert AngleTables.Cosines(404) == FrozenAngleTables.Cosines(404); assert AngleTables.Cosines(405) == FrozenAngleTables.Cosines(405); assert AngleTables.Cosines(406) == FrozenAngleTables.Cosines(406); assert AngleTables.Cosines(407) == FrozenAngleTables.Cosines(407); assert AngleTables.Cosines(408) == FrozenAngleTables.Cosines(408); assert AngleTables.Cosines(409) == FrozenAngleTables.Cosines(409); assert AngleTables.Cosines(410) == FrozenAngleTables.Cosines(410); assert AngleTables.Cosines(411) == FrozenAngleTables.Cosines(411); assert AngleTables.Cosines(412) == FrozenAngleTables.Cosines(412); assert AngleTables.Cosines(413) == FrozenAngleTables.Cosines(413); assert AngleTables.Cosines(414) == FrozenAngleTables.Cosines(414); assert AngleTables.Cosines(415) == FrozenAngleTables.Cosines(415); }
  lemma Cosines26(i: int) requires 416 <= i < 432 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(416) == FrozenAngleTables.Cosines(416); assert AngleTables.Cosines(417) == FrozenAngleTables.Cosines(417); assert AngleTables.Cosines(418) == FrozenAngleTables.Cosines(418); assert AngleTables.Cosines(419) == FrozenAngleTables.Cosines(419); assert AngleTables.Cosines(420) == FrozenAngleTables.Cosines(420); assert AngleTables.Cosines(421) == FrozenAngleTables.Cosines(421); assert AngleTables.Cosines(422) == FrozenAngleTables.Cosines(422); assert AngleTables.Cosines(423) == FrozenAngleTables.Cosines(423); assert AngleTables.Cosines(424) == FrozenAngleTables.Cosines(424); assert AngleTables.Cosines(425) == FrozenAngleTables.Cosines(425); assert AngleTables.Cosines(426) == FrozenAngleTables.Cosines(426); assert AngleTables.Cosines(427) == FrozenAngleTables.Cosines(427); assert AngleTables.Cosines(428) == FrozenAngleTables.Cosines(428); assert AngleTables.Cosines(429) == FrozenAngleTables.Cosines(429); assert AngleTables.Cosines(430) == FrozenAngleTables.Cosines(430); assert AngleTables.Cosines(431) == FrozenAngleTables.Cosines(431); }
  lemma Cosines27(i: int) requires 432 <= i < 448 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(432) == FrozenAngleTables.Cosines(432); assert AngleTables.Cosines(433) == FrozenAngleTables.Cosines(433); assert AngleTables.Cosines(434) == FrozenAngleTables.Cosines(434); assert AngleTables.Cosines(435) == FrozenAngleTables.Cosines(435); assert AngleTables.Cosines(436) == FrozenAngleTables.Cosines(436); assert AngleTables.Cosines(437) == FrozenAngleTables.Cosines(437); assert AngleTables.Cosines(438) == FrozenAngleTables.Cosines(438); assert AngleTables.Cosines(439) == FrozenAngleTables.Cosines(439); assert AngleTables.Cosines(440) == FrozenAngleTables.Cosines(440); assert AngleTables.Cosines(441) == FrozenAngleTables.Cosines(441); assert AngleTables.Cosines(442) == FrozenAngleTables.Cosines(442); assert AngleTables.Cosines(443) == FrozenAngleTables.Cosines(443); assert AngleTables.Cosines(444) == FrozenAngleTables.Cosines(444); assert AngleTables.Cosines(445) == FrozenAngleTables.Cosines(445); assert AngleTables.Cosines(446) == FrozenAngleTables.Cosines(446); assert AngleTables.Cosines(447) == FrozenAngleTables.Cosines(447); }
  lemma Cosines28(i: int) requires 448 <= i < 464 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(448) == FrozenAngleTables.Cosines(448); assert AngleTables.Cosines(449) == FrozenAngleTables.Cosines(449); assert AngleTables.Cosines(450) == FrozenAngleTables.Cosines(450); assert AngleTables.Cosines(451) == FrozenAngleTables.Cosines(451); assert AngleTables.Cosines(452) == FrozenAngleTables.Cosines(452); assert AngleTables.Cosines(453) == FrozenAngleTables.Cosines(453); assert AngleTables.Cosines(454) == FrozenAngleTables.Cosines(454); assert AngleTables.Cosines(455) == FrozenAngleTables.Cosines(455); assert AngleTables.Cosines(456) == FrozenAngleTables.Cosines(456); assert AngleTables.Cosines(457) == FrozenAngleTables.Cosines(457); assert AngleTables.Cosines(458) == FrozenAngleTables.Cosines(458); assert AngleTables.Cosines(459) == FrozenAngleTables.Cosines(459); assert AngleTables.Cosines(460) == FrozenAngleTables.Cosines(460); assert AngleTables.Cosines(461) == FrozenAngleTables.Cosines(461); assert AngleTables.Cosines(462) == FrozenAngleTables.Cosines(462); assert AngleTables.Cosines(463) == FrozenAngleTables.Cosines(463); }
  lemma Cosines29(i: int) requires 464 <= i < 480 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(464) == FrozenAngleTables.Cosines(464); assert AngleTables.Cosines(465) == FrozenAngleTables.Cosines(465); assert AngleTables.Cosines(466) == FrozenAngleTables.Cosines(466); assert AngleTables.Cosines(467) == FrozenAngleTables.Cosines(467); assert AngleTables.Cosines(468) == FrozenAngleTables.Cosines(468); assert AngleTables.Cosines(469) == FrozenAngleTables.Cosines(469); assert AngleTables.Cosines(470) == FrozenAngleTables.Cosines(470); assert AngleTables.Cosines(471) == FrozenAngleTables.Cosines(471); assert AngleTables.Cosines(472) == FrozenAngleTables.Cosines(472); assert AngleTables.Cosines(473) == FrozenAngleTables.Cosines(473); assert AngleTables.Cosines(474) == FrozenAngleTables.Cosines(474); assert AngleTables.Cosines(475) == FrozenAngleTables.Cosines(475); assert AngleTables.Cosines(476) == FrozenAngleTables.Cosines(476); assert AngleTables.Cosines(477) == FrozenAngleTables.Cosines(477); assert AngleTables.Cosines(478) == FrozenAngleTables.Cosines(478); assert AngleTables.Cosines(479) == FrozenAngleTables.Cosines(479); }
  lemma Cosines30(i: int) requires 480 <= i < 496 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(480) == FrozenAngleTables.Cosines(480); assert AngleTables.Cosines(481) == FrozenAngleTables.Cosines(481); assert AngleTables.Cosines(482) == FrozenAngleTables.Cosines(482); assert AngleTables.Cosines(483) == FrozenAngleTables.Cosines(483); assert AngleTables.Cosines(484) == FrozenAngleTables.Cosines(484); assert AngleTables.Cosines(485) == FrozenAngleTables.Cosines(485); assert AngleTables.Cosines(486) == FrozenAngleTables.Cosines(486); assert AngleTables.Cosines(487) == FrozenAngleTables.Cosines(487); assert AngleTables.Cosines(488) == FrozenAngleTables.Cosines(488); assert AngleTables.Cosines(489) == FrozenAngleTables.Cosines(489); assert AngleTables.Cosines(490) == FrozenAngleTables.Cosines(490); assert AngleTables.Cosines(491) == FrozenAngleTables.Cosines(491); assert AngleTables.Cosines(492) == FrozenAngleTables.Cosines(492); assert AngleTables.Cosines(493) == FrozenAngleTables.Cosines(493); assert AngleTables.Cosines(494) == FrozenAngleTables.Cosines(494); assert AngleTables.Cosines(495) == FrozenAngleTables.Cosines(495); }
  lemma Cosines31(i: int) requires 496 <= i < 512 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { assert AngleTables.Cosines(496) == FrozenAngleTables.Cosines(496); assert AngleTables.Cosines(497) == FrozenAngleTables.Cosines(497); assert AngleTables.Cosines(498) == FrozenAngleTables.Cosines(498); assert AngleTables.Cosines(499) == FrozenAngleTables.Cosines(499); assert AngleTables.Cosines(500) == FrozenAngleTables.Cosines(500); assert AngleTables.Cosines(501) == FrozenAngleTables.Cosines(501); assert AngleTables.Cosines(502) == FrozenAngleTables.Cosines(502); assert AngleTables.Cosines(503) == FrozenAngleTables.Cosines(503); assert AngleTables.Cosines(504) == FrozenAngleTables.Cosines(504); assert AngleTables.Cosines(505) == FrozenAngleTables.Cosines(505); assert AngleTables.Cosines(506) == FrozenAngleTables.Cosines(506); assert AngleTables.Cosines(507) == FrozenAngleTables.Cosines(507); assert AngleTables.Cosines(508) == FrozenAngleTables.Cosines(508); assert AngleTables.Cosines(509) == FrozenAngleTables.Cosines(509); assert AngleTables.Cosines(510) == FrozenAngleTables.Cosines(510); assert AngleTables.Cosines(511) == FrozenAngleTables.Cosines(511); }
  lemma SameCosines(i: int) requires 0 <= i < 512 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { if i < 16 { Cosines0(i); } else if i < 32 { Cosines1(i); } else if i < 48 { Cosines2(i); } else if i < 64 { Cosines3(i); } else if i < 80 { Cosines4(i); } else if i < 96 { Cosines5(i); } else if i < 112 { Cosines6(i); } else if i < 128 { Cosines7(i); } else if i < 144 { Cosines8(i); } else if i < 160 { Cosines9(i); } else if i < 176 { Cosines10(i); } else if i < 192 { Cosines11(i); } else if i < 208 { Cosines12(i); } else if i < 224 { Cosines13(i); } else if i < 240 { Cosines14(i); } else if i < 256 { Cosines15(i); } else if i < 272 { Cosines16(i); } else if i < 288 { Cosines17(i); } else if i < 304 { Cosines18(i); } else if i < 320 { Cosines19(i); } else if i < 336 { Cosines20(i); } else if i < 352 { Cosines21(i); } else if i < 368 { Cosines22(i); } else if i < 384 { Cosines23(i); } else if i < 400 { Cosines24(i); } else if i < 416 { Cosines25(i); } else if i < 432 { Cosines26(i); } else if i < 448 { Cosines27(i); } else if i < 464 { Cosines28(i); } else if i < 480 { Cosines29(i); } else if i < 496 { Cosines30(i); } else { Cosines31(i); } }
  lemma AllCosines() ensures forall i {:trigger AngleTables.Cosines(i)} {:trigger FrozenAngleTables.Cosines(i)} :: 0 <= i < 512 ==> AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i)
  { forall i | 0 <= i < 512 ensures AngleTables.Cosines(i) == FrozenAngleTables.Cosines(i) { SameCosines(i); } }

  lemma Tangents0(i: int) requires 0 <= i < 16 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(0) == FrozenAngleTables.Tangents(0); assert AngleTables.Tangents(1) == FrozenAngleTables.Tangents(1); assert AngleTables.Tangents(2) == FrozenAngleTables.Tangents(2); assert AngleTables.Tangents(3) == FrozenAngleTables.Tangents(3); assert AngleTables.Tangents(4) == FrozenAngleTables.Tangents(4); assert AngleTables.Tangents(5) == FrozenAngleTables.Tangents(5); assert AngleTables.Tangents(6) == FrozenAngleTables.Tangents(6); assert AngleTables.Tangents(7) == FrozenAngleTables.Tangents(7); assert AngleTables.Tangents(8) == FrozenAngleTables.Tangents(8); assert AngleTables.Tangents(9) == FrozenAngleTables.Tangents(9); assert AngleTables.Tangents(10) == FrozenAngleTables.Tangents(10); assert AngleTables.Tangents(11) == FrozenAngleTables.Tangents(11); assert AngleTables.Tangents(12) == FrozenAngleTables.Tangents(12); assert AngleTables.Tangents(13) == FrozenAngleTables.Tangents(13); assert AngleTables.Tangents(14) == FrozenAngleTables.Tangents(14); assert AngleTables.Tangents(15) == FrozenAngleTables.Tangents(15); }
  lemma Tangents1(i: int) requires 16 <= i < 32 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(16) == FrozenAngleTables.Tangents(16); assert AngleTables.Tangents(17) == FrozenAngleTables.Tangents(17); assert AngleTables.Tangents(18) == FrozenAngleTables.Tangents(18); assert AngleTables.Tangents(19) == FrozenAngleTables.Tangents(19); assert AngleTables.Tangents(20) == FrozenAngleTables.Tangents(20); assert AngleTables.Tangents(21) == FrozenAngleTables.Tangents(21); assert AngleTables.Tangents(22) == FrozenAngleTables.Tangents(22); assert AngleTables.Tangents(23) == FrozenAngleTables.Tangents(23); assert AngleTables.Tangents(24) == FrozenAngleTables.Tangents(24); assert AngleTables.Tangents(25) == FrozenAngleTables.Tangents(25); assert AngleTables.Tangents(26) == FrozenAngleTables.Tangents(26); assert AngleTables.Tangents(27) == FrozenAngleTables.Tangents(27); assert AngleTables.Tangents(28) == FrozenAngleTables.Tangents(28); assert AngleTables.Tangents(29) == FrozenAngleTables.Tangents(29); assert AngleTables.Tangents(30) == FrozenAngleTables.Tangents(30); assert AngleTables.Tangents(31) == FrozenAngleTables.Tangents(31); }
  lemma Tangents2(i: int) requires 32 <= i < 48 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(32) == FrozenAngleTables.Tangents(32); assert AngleTables.Tangents(33) == FrozenAngleTables.Tangents(33); assert AngleTables.Tangents(34) == FrozenAngleTables.Tangents(34); assert AngleTables.Tangents(35) == FrozenAngleTables.Tangents(35); assert AngleTables.Tangents(36) == FrozenAngleTables.Tangents(36); assert AngleTables.Tangents(37) == FrozenAngleTables.Tangents(37); assert AngleTables.Tangents(38) == FrozenAngleTables.Tangents(38); assert AngleTables.Tangents(39) == FrozenAngleTables.Tangents(39); assert AngleTables.Tangents(40) == FrozenAngleTables.Tangents(40); assert AngleTables.Tangents(41) == FrozenAngleTables.Tangents(41); assert AngleTables.Tangents(42) == FrozenAngleTables.Tangents(42); assert AngleTables.Tangents(43) == FrozenAngleTables.Tangents(43); assert AngleTables.Tangents(44) == FrozenAngleTables.Tangents(44); assert AngleTables.Tangents(45) == FrozenAngleTables.Tangents(45); assert AngleTables.Tangents(46) == FrozenAngleTables.Tangents(46); assert AngleTables.Tangents(47) == FrozenAngleTables.Tangents(47); }
  lemma Tangents3(i: int) requires 48 <= i < 64 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(48) == FrozenAngleTables.Tangents(48); assert AngleTables.Tangents(49) == FrozenAngleTables.Tangents(49); assert AngleTables.Tangents(50) == FrozenAngleTables.Tangents(50); assert AngleTables.Tangents(51) == FrozenAngleTables.Tangents(51); assert AngleTables.Tangents(52) == FrozenAngleTables.Tangents(52); assert AngleTables.Tangents(53) == FrozenAngleTables.Tangents(53); assert AngleTables.Tangents(54) == FrozenAngleTables.Tangents(54); assert AngleTables.Tangents(55) == FrozenAngleTables.Tangents(55); assert AngleTables.Tangents(56) == FrozenAngleTables.Tangents(56); assert AngleTables.Tangents(57) == FrozenAngleTables.Tangents(57); assert AngleTables.Tangents(58) == FrozenAngleTables.Tangents(58); assert AngleTables.Tangents(59) == FrozenAngleTables.Tangents(59); assert AngleTables.Tangents(60) == FrozenAngleTables.Tangents(60); assert AngleTables.Tangents(61) == FrozenAngleTables.Tangents(61); assert AngleTables.Tangents(62) == FrozenAngleTables.Tangents(62); assert AngleTables.Tangents(63) == FrozenAngleTables.Tangents(63); }
  lemma Tangents4(i: int) requires 64 <= i < 80 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(64) == FrozenAngleTables.Tangents(64); assert AngleTables.Tangents(65) == FrozenAngleTables.Tangents(65); assert AngleTables.Tangents(66) == FrozenAngleTables.Tangents(66); assert AngleTables.Tangents(67) == FrozenAngleTables.Tangents(67); assert AngleTables.Tangents(68) == FrozenAngleTables.Tangents(68); assert AngleTables.Tangents(69) == FrozenAngleTables.Tangents(69); assert AngleTables.Tangents(70) == FrozenAngleTables.Tangents(70); assert AngleTables.Tangents(71) == FrozenAngleTables.Tangents(71); assert AngleTables.Tangents(72) == FrozenAngleTables.Tangents(72); assert AngleTables.Tangents(73) == FrozenAngleTables.Tangents(73); assert AngleTables.Tangents(74) == FrozenAngleTables.Tangents(74); assert AngleTables.Tangents(75) == FrozenAngleTables.Tangents(75); assert AngleTables.Tangents(76) == FrozenAngleTables.Tangents(76); assert AngleTables.Tangents(77) == FrozenAngleTables.Tangents(77); assert AngleTables.Tangents(78) == FrozenAngleTables.Tangents(78); assert AngleTables.Tangents(79) == FrozenAngleTables.Tangents(79); }
  lemma Tangents5(i: int) requires 80 <= i < 96 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(80) == FrozenAngleTables.Tangents(80); assert AngleTables.Tangents(81) == FrozenAngleTables.Tangents(81); assert AngleTables.Tangents(82) == FrozenAngleTables.Tangents(82); assert AngleTables.Tangents(83) == FrozenAngleTables.Tangents(83); assert AngleTables.Tangents(84) == FrozenAngleTables.Tangents(84); assert AngleTables.Tangents(85) == FrozenAngleTables.Tangents(85); assert AngleTables.Tangents(86) == FrozenAngleTables.Tangents(86); assert AngleTables.Tangents(87) == FrozenAngleTables.Tangents(87); assert AngleTables.Tangents(88) == FrozenAngleTables.Tangents(88); assert AngleTables.Tangents(89) == FrozenAngleTables.Tangents(89); assert AngleTables.Tangents(90) == FrozenAngleTables.Tangents(90); assert AngleTables.Tangents(91) == FrozenAngleTables.Tangents(91); assert AngleTables.Tangents(92) == FrozenAngleTables.Tangents(92); assert AngleTables.Tangents(93) == FrozenAngleTables.Tangents(93); assert AngleTables.Tangents(94) == FrozenAngleTables.Tangents(94); assert AngleTables.Tangents(95) == FrozenAngleTables.Tangents(95); }
  lemma Tangents6(i: int) requires 96 <= i < 112 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(96) == FrozenAngleTables.Tangents(96); assert AngleTables.Tangents(97) == FrozenAngleTables.Tangents(97); assert AngleTables.Tangents(98) == FrozenAngleTables.Tangents(98); assert AngleTables.Tangents(99) == FrozenAngleTables.Tangents(99); assert AngleTables.Tangents(100) == FrozenAngleTables.Tangents(100); assert AngleTables.Tangents(101) == FrozenAngleTables.Tangents(101); assert AngleTables.Tangents(102) == FrozenAngleTables.Tangents(102); assert AngleTables.Tangents(103) == FrozenAngleTables.Tangents(103); assert AngleTables.Tangents(104) == FrozenAngleTables.Tangents(104); assert AngleTables.Tangents(105) == FrozenAngleTables.Tangents(105); assert AngleTables.Tangents(106) == FrozenAngleTables.Tangents(106); assert AngleTables.Tangents(107) == FrozenAngleTables.Tangents(107); assert AngleTables.Tangents(108) == FrozenAngleTables.Tangents(108); assert AngleTables.Tangents(109) == FrozenAngleTables.Tangents(109); assert AngleTables.Tangents(110) == FrozenAngleTables.Tangents(110); assert AngleTables.Tangents(111) == FrozenAngleTables.Tangents(111); }
  lemma Tangents7(i: int) requires 112 <= i < 128 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(112) == FrozenAngleTables.Tangents(112); assert AngleTables.Tangents(113) == FrozenAngleTables.Tangents(113); assert AngleTables.Tangents(114) == FrozenAngleTables.Tangents(114); assert AngleTables.Tangents(115) == FrozenAngleTables.Tangents(115); assert AngleTables.Tangents(116) == FrozenAngleTables.Tangents(116); assert AngleTables.Tangents(117) == FrozenAngleTables.Tangents(117); assert AngleTables.Tangents(118) == FrozenAngleTables.Tangents(118); assert AngleTables.Tangents(119) == FrozenAngleTables.Tangents(119); assert AngleTables.Tangents(120) == FrozenAngleTables.Tangents(120); assert AngleTables.Tangents(121) == FrozenAngleTables.Tangents(121); assert AngleTables.Tangents(122) == FrozenAngleTables.Tangents(122); assert AngleTables.Tangents(123) == FrozenAngleTables.Tangents(123); assert AngleTables.Tangents(124) == FrozenAngleTables.Tangents(124); assert AngleTables.Tangents(125) == FrozenAngleTables.Tangents(125); assert AngleTables.Tangents(126) == FrozenAngleTables.Tangents(126); assert AngleTables.Tangents(127) == FrozenAngleTables.Tangents(127); }
  lemma Tangents8(i: int) requires 128 <= i < 144 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(128) == FrozenAngleTables.Tangents(128); assert AngleTables.Tangents(129) == FrozenAngleTables.Tangents(129); assert AngleTables.Tangents(130) == FrozenAngleTables.Tangents(130); assert AngleTables.Tangents(131) == FrozenAngleTables.Tangents(131); assert AngleTables.Tangents(132) == FrozenAngleTables.Tangents(132); assert AngleTables.Tangents(133) == FrozenAngleTables.Tangents(133); assert AngleTables.Tangents(134) == FrozenAngleTables.Tangents(134); assert AngleTables.Tangents(135) == FrozenAngleTables.Tangents(135); assert AngleTables.Tangents(136) == FrozenAngleTables.Tangents(136); assert AngleTables.Tangents(137) == FrozenAngleTables.Tangents(137); assert AngleTables.Tangents(138) == FrozenAngleTables.Tangents(138); assert AngleTables.Tangents(139) == FrozenAngleTables.Tangents(139); assert AngleTables.Tangents(140) == FrozenAngleTables.Tangents(140); assert AngleTables.Tangents(141) == FrozenAngleTables.Tangents(141); assert AngleTables.Tangents(142) == FrozenAngleTables.Tangents(142); assert AngleTables.Tangents(143) == FrozenAngleTables.Tangents(143); }
  lemma Tangents9(i: int) requires 144 <= i < 160 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(144) == FrozenAngleTables.Tangents(144); assert AngleTables.Tangents(145) == FrozenAngleTables.Tangents(145); assert AngleTables.Tangents(146) == FrozenAngleTables.Tangents(146); assert AngleTables.Tangents(147) == FrozenAngleTables.Tangents(147); assert AngleTables.Tangents(148) == FrozenAngleTables.Tangents(148); assert AngleTables.Tangents(149) == FrozenAngleTables.Tangents(149); assert AngleTables.Tangents(150) == FrozenAngleTables.Tangents(150); assert AngleTables.Tangents(151) == FrozenAngleTables.Tangents(151); assert AngleTables.Tangents(152) == FrozenAngleTables.Tangents(152); assert AngleTables.Tangents(153) == FrozenAngleTables.Tangents(153); assert AngleTables.Tangents(154) == FrozenAngleTables.Tangents(154); assert AngleTables.Tangents(155) == FrozenAngleTables.Tangents(155); assert AngleTables.Tangents(156) == FrozenAngleTables.Tangents(156); assert AngleTables.Tangents(157) == FrozenAngleTables.Tangents(157); assert AngleTables.Tangents(158) == FrozenAngleTables.Tangents(158); assert AngleTables.Tangents(159) == FrozenAngleTables.Tangents(159); }
  lemma Tangents10(i: int) requires 160 <= i < 176 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(160) == FrozenAngleTables.Tangents(160); assert AngleTables.Tangents(161) == FrozenAngleTables.Tangents(161); assert AngleTables.Tangents(162) == FrozenAngleTables.Tangents(162); assert AngleTables.Tangents(163) == FrozenAngleTables.Tangents(163); assert AngleTables.Tangents(164) == FrozenAngleTables.Tangents(164); assert AngleTables.Tangents(165) == FrozenAngleTables.Tangents(165); assert AngleTables.Tangents(166) == FrozenAngleTables.Tangents(166); assert AngleTables.Tangents(167) == FrozenAngleTables.Tangents(167); assert AngleTables.Tangents(168) == FrozenAngleTables.Tangents(168); assert AngleTables.Tangents(169) == FrozenAngleTables.Tangents(169); assert AngleTables.Tangents(170) == FrozenAngleTables.Tangents(170); assert AngleTables.Tangents(171) == FrozenAngleTables.Tangents(171); assert AngleTables.Tangents(172) == FrozenAngleTables.Tangents(172); assert AngleTables.Tangents(173) == FrozenAngleTables.Tangents(173); assert AngleTables.Tangents(174) == FrozenAngleTables.Tangents(174); assert AngleTables.Tangents(175) == FrozenAngleTables.Tangents(175); }
  lemma Tangents11(i: int) requires 176 <= i < 192 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(176) == FrozenAngleTables.Tangents(176); assert AngleTables.Tangents(177) == FrozenAngleTables.Tangents(177); assert AngleTables.Tangents(178) == FrozenAngleTables.Tangents(178); assert AngleTables.Tangents(179) == FrozenAngleTables.Tangents(179); assert AngleTables.Tangents(180) == FrozenAngleTables.Tangents(180); assert AngleTables.Tangents(181) == FrozenAngleTables.Tangents(181); assert AngleTables.Tangents(182) == FrozenAngleTables.Tangents(182); assert AngleTables.Tangents(183) == FrozenAngleTables.Tangents(183); assert AngleTables.Tangents(184) == FrozenAngleTables.Tangents(184); assert AngleTables.Tangents(185) == FrozenAngleTables.Tangents(185); assert AngleTables.Tangents(186) == FrozenAngleTables.Tangents(186); assert AngleTables.Tangents(187) == FrozenAngleTables.Tangents(187); assert AngleTables.Tangents(188) == FrozenAngleTables.Tangents(188); assert AngleTables.Tangents(189) == FrozenAngleTables.Tangents(189); assert AngleTables.Tangents(190) == FrozenAngleTables.Tangents(190); assert AngleTables.Tangents(191) == FrozenAngleTables.Tangents(191); }
  lemma Tangents12(i: int) requires 192 <= i < 208 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(192) == FrozenAngleTables.Tangents(192); assert AngleTables.Tangents(193) == FrozenAngleTables.Tangents(193); assert AngleTables.Tangents(194) == FrozenAngleTables.Tangents(194); assert AngleTables.Tangents(195) == FrozenAngleTables.Tangents(195); assert AngleTables.Tangents(196) == FrozenAngleTables.Tangents(196); assert AngleTables.Tangents(197) == FrozenAngleTables.Tangents(197); assert AngleTables.Tangents(198) == FrozenAngleTables.Tangents(198); assert AngleTables.Tangents(199) == FrozenAngleTables.Tangents(199); assert AngleTables.Tangents(200) == FrozenAngleTables.Tangents(200); assert AngleTables.Tangents(201) == FrozenAngleTables.Tangents(201); assert AngleTables.Tangents(202) == FrozenAngleTables.Tangents(202); assert AngleTables.Tangents(203) == FrozenAngleTables.Tangents(203); assert AngleTables.Tangents(204) == FrozenAngleTables.Tangents(204); assert AngleTables.Tangents(205) == FrozenAngleTables.Tangents(205); assert AngleTables.Tangents(206) == FrozenAngleTables.Tangents(206); assert AngleTables.Tangents(207) == FrozenAngleTables.Tangents(207); }
  lemma Tangents13(i: int) requires 208 <= i < 224 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(208) == FrozenAngleTables.Tangents(208); assert AngleTables.Tangents(209) == FrozenAngleTables.Tangents(209); assert AngleTables.Tangents(210) == FrozenAngleTables.Tangents(210); assert AngleTables.Tangents(211) == FrozenAngleTables.Tangents(211); assert AngleTables.Tangents(212) == FrozenAngleTables.Tangents(212); assert AngleTables.Tangents(213) == FrozenAngleTables.Tangents(213); assert AngleTables.Tangents(214) == FrozenAngleTables.Tangents(214); assert AngleTables.Tangents(215) == FrozenAngleTables.Tangents(215); assert AngleTables.Tangents(216) == FrozenAngleTables.Tangents(216); assert AngleTables.Tangents(217) == FrozenAngleTables.Tangents(217); assert AngleTables.Tangents(218) == FrozenAngleTables.Tangents(218); assert AngleTables.Tangents(219) == FrozenAngleTables.Tangents(219); assert AngleTables.Tangents(220) == FrozenAngleTables.Tangents(220); assert AngleTables.Tangents(221) == FrozenAngleTables.Tangents(221); assert AngleTables.Tangents(222) == FrozenAngleTables.Tangents(222); assert AngleTables.Tangents(223) == FrozenAngleTables.Tangents(223); }
  lemma Tangents14(i: int) requires 224 <= i < 240 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(224) == FrozenAngleTables.Tangents(224); assert AngleTables.Tangents(225) == FrozenAngleTables.Tangents(225); assert AngleTables.Tangents(226) == FrozenAngleTables.Tangents(226); assert AngleTables.Tangents(227) == FrozenAngleTables.Tangents(227); assert AngleTables.Tangents(228) == FrozenAngleTables.Tangents(228); assert AngleTables.Tangents(229) == FrozenAngleTables.Tangents(229); assert AngleTables.Tangents(230) == FrozenAngleTables.Tangents(230); assert AngleTables.Tangents(231) == FrozenAngleTables.Tangents(231); assert AngleTables.Tangents(232) == FrozenAngleTables.Tangents(232); assert AngleTables.Tangents(233) == FrozenAngleTables.Tangents(233); assert AngleTables.Tangents(234) == FrozenAngleTables.Tangents(234); assert AngleTables.Tangents(235) == FrozenAngleTables.Tangents(235); assert AngleTables.Tangents(236) == FrozenAngleTables.Tangents(236); assert AngleTables.Tangents(237) == FrozenAngleTables.Tangents(237); assert AngleTables.Tangents(238) == FrozenAngleTables.Tangents(238); assert AngleTables.Tangents(239) == FrozenAngleTables.Tangents(239); }
  lemma Tangents15(i: int) requires 240 <= i < 256 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { assert AngleTables.Tangents(240) == FrozenAngleTables.Tangents(240); assert AngleTables.Tangents(241) == FrozenAngleTables.Tangents(241); assert AngleTables.Tangents(242) == FrozenAngleTables.Tangents(242); assert AngleTables.Tangents(243) == FrozenAngleTables.Tangents(243); assert AngleTables.Tangents(244) == FrozenAngleTables.Tangents(244); assert AngleTables.Tangents(245) == FrozenAngleTables.Tangents(245); assert AngleTables.Tangents(246) == FrozenAngleTables.Tangents(246); assert AngleTables.Tangents(247) == FrozenAngleTables.Tangents(247); assert AngleTables.Tangents(248) == FrozenAngleTables.Tangents(248); assert AngleTables.Tangents(249) == FrozenAngleTables.Tangents(249); assert AngleTables.Tangents(250) == FrozenAngleTables.Tangents(250); assert AngleTables.Tangents(251) == FrozenAngleTables.Tangents(251); assert AngleTables.Tangents(252) == FrozenAngleTables.Tangents(252); assert AngleTables.Tangents(253) == FrozenAngleTables.Tangents(253); assert AngleTables.Tangents(254) == FrozenAngleTables.Tangents(254); assert AngleTables.Tangents(255) == FrozenAngleTables.Tangents(255); }
  lemma SameTangents(i: int) requires 0 <= i < 256 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { if i < 16 { Tangents0(i); } else if i < 32 { Tangents1(i); } else if i < 48 { Tangents2(i); } else if i < 64 { Tangents3(i); } else if i < 80 { Tangents4(i); } else if i < 96 { Tangents5(i); } else if i < 112 { Tangents6(i); } else if i < 128 { Tangents7(i); } else if i < 144 { Tangents8(i); } else if i < 160 { Tangents9(i); } else if i < 176 { Tangents10(i); } else if i < 192 { Tangents11(i); } else if i < 208 { Tangents12(i); } else if i < 224 { Tangents13(i); } else if i < 240 { Tangents14(i); } else { Tangents15(i); } }
  lemma AllTangents() ensures forall i {:trigger AngleTables.Tangents(i)} {:trigger FrozenAngleTables.Tangents(i)} :: 0 <= i < 256 ==> AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i)
  { forall i | 0 <= i < 256 ensures AngleTables.Tangents(i) == FrozenAngleTables.Tangents(i) { SameTangents(i); } }
}

module SameCushionTables {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables

  lemma Constants()
    ensures CushionTables.Count == FrozenCushionTables.Count
  {}

  lemma FromX0(i: int) requires 0 <= i < 16 ensures CushionTables.FromX(i) == FrozenCushionTables.FromX(i)
  { assert CushionTables.FromX(0) == FrozenCushionTables.FromX(0); assert CushionTables.FromX(1) == FrozenCushionTables.FromX(1); assert CushionTables.FromX(2) == FrozenCushionTables.FromX(2); assert CushionTables.FromX(3) == FrozenCushionTables.FromX(3); assert CushionTables.FromX(4) == FrozenCushionTables.FromX(4); assert CushionTables.FromX(5) == FrozenCushionTables.FromX(5); assert CushionTables.FromX(6) == FrozenCushionTables.FromX(6); assert CushionTables.FromX(7) == FrozenCushionTables.FromX(7); assert CushionTables.FromX(8) == FrozenCushionTables.FromX(8); assert CushionTables.FromX(9) == FrozenCushionTables.FromX(9); assert CushionTables.FromX(10) == FrozenCushionTables.FromX(10); assert CushionTables.FromX(11) == FrozenCushionTables.FromX(11); assert CushionTables.FromX(12) == FrozenCushionTables.FromX(12); assert CushionTables.FromX(13) == FrozenCushionTables.FromX(13); assert CushionTables.FromX(14) == FrozenCushionTables.FromX(14); assert CushionTables.FromX(15) == FrozenCushionTables.FromX(15); }
  lemma FromX1(i: int) requires 16 <= i < 22 ensures CushionTables.FromX(i) == FrozenCushionTables.FromX(i)
  { assert CushionTables.FromX(16) == FrozenCushionTables.FromX(16); assert CushionTables.FromX(17) == FrozenCushionTables.FromX(17); assert CushionTables.FromX(18) == FrozenCushionTables.FromX(18); assert CushionTables.FromX(19) == FrozenCushionTables.FromX(19); assert CushionTables.FromX(20) == FrozenCushionTables.FromX(20); assert CushionTables.FromX(21) == FrozenCushionTables.FromX(21); }
  lemma SameFromX(i: int) requires 0 <= i < 22 ensures CushionTables.FromX(i) == FrozenCushionTables.FromX(i)
  { if i < 16 { FromX0(i); } else { FromX1(i); } }
  lemma AllFromX() ensures forall i {:trigger CushionTables.FromX(i)} {:trigger FrozenCushionTables.FromX(i)} :: 0 <= i < 22 ==> CushionTables.FromX(i) == FrozenCushionTables.FromX(i)
  { forall i | 0 <= i < 22 ensures CushionTables.FromX(i) == FrozenCushionTables.FromX(i) { SameFromX(i); } }

  lemma FromY0(i: int) requires 0 <= i < 16 ensures CushionTables.FromY(i) == FrozenCushionTables.FromY(i)
  { assert CushionTables.FromY(0) == FrozenCushionTables.FromY(0); assert CushionTables.FromY(1) == FrozenCushionTables.FromY(1); assert CushionTables.FromY(2) == FrozenCushionTables.FromY(2); assert CushionTables.FromY(3) == FrozenCushionTables.FromY(3); assert CushionTables.FromY(4) == FrozenCushionTables.FromY(4); assert CushionTables.FromY(5) == FrozenCushionTables.FromY(5); assert CushionTables.FromY(6) == FrozenCushionTables.FromY(6); assert CushionTables.FromY(7) == FrozenCushionTables.FromY(7); assert CushionTables.FromY(8) == FrozenCushionTables.FromY(8); assert CushionTables.FromY(9) == FrozenCushionTables.FromY(9); assert CushionTables.FromY(10) == FrozenCushionTables.FromY(10); assert CushionTables.FromY(11) == FrozenCushionTables.FromY(11); assert CushionTables.FromY(12) == FrozenCushionTables.FromY(12); assert CushionTables.FromY(13) == FrozenCushionTables.FromY(13); assert CushionTables.FromY(14) == FrozenCushionTables.FromY(14); assert CushionTables.FromY(15) == FrozenCushionTables.FromY(15); }
  lemma FromY1(i: int) requires 16 <= i < 22 ensures CushionTables.FromY(i) == FrozenCushionTables.FromY(i)
  { assert CushionTables.FromY(16) == FrozenCushionTables.FromY(16); assert CushionTables.FromY(17) == FrozenCushionTables.FromY(17); assert CushionTables.FromY(18) == FrozenCushionTables.FromY(18); assert CushionTables.FromY(19) == FrozenCushionTables.FromY(19); assert CushionTables.FromY(20) == FrozenCushionTables.FromY(20); assert CushionTables.FromY(21) == FrozenCushionTables.FromY(21); }
  lemma SameFromY(i: int) requires 0 <= i < 22 ensures CushionTables.FromY(i) == FrozenCushionTables.FromY(i)
  { if i < 16 { FromY0(i); } else { FromY1(i); } }
  lemma AllFromY() ensures forall i {:trigger CushionTables.FromY(i)} {:trigger FrozenCushionTables.FromY(i)} :: 0 <= i < 22 ==> CushionTables.FromY(i) == FrozenCushionTables.FromY(i)
  { forall i | 0 <= i < 22 ensures CushionTables.FromY(i) == FrozenCushionTables.FromY(i) { SameFromY(i); } }

  lemma AlongX0(i: int) requires 0 <= i < 16 ensures CushionTables.AlongX(i) == FrozenCushionTables.AlongX(i)
  { assert CushionTables.AlongX(0) == FrozenCushionTables.AlongX(0); assert CushionTables.AlongX(1) == FrozenCushionTables.AlongX(1); assert CushionTables.AlongX(2) == FrozenCushionTables.AlongX(2); assert CushionTables.AlongX(3) == FrozenCushionTables.AlongX(3); assert CushionTables.AlongX(4) == FrozenCushionTables.AlongX(4); assert CushionTables.AlongX(5) == FrozenCushionTables.AlongX(5); assert CushionTables.AlongX(6) == FrozenCushionTables.AlongX(6); assert CushionTables.AlongX(7) == FrozenCushionTables.AlongX(7); assert CushionTables.AlongX(8) == FrozenCushionTables.AlongX(8); assert CushionTables.AlongX(9) == FrozenCushionTables.AlongX(9); assert CushionTables.AlongX(10) == FrozenCushionTables.AlongX(10); assert CushionTables.AlongX(11) == FrozenCushionTables.AlongX(11); assert CushionTables.AlongX(12) == FrozenCushionTables.AlongX(12); assert CushionTables.AlongX(13) == FrozenCushionTables.AlongX(13); assert CushionTables.AlongX(14) == FrozenCushionTables.AlongX(14); assert CushionTables.AlongX(15) == FrozenCushionTables.AlongX(15); }
  lemma AlongX1(i: int) requires 16 <= i < 22 ensures CushionTables.AlongX(i) == FrozenCushionTables.AlongX(i)
  { assert CushionTables.AlongX(16) == FrozenCushionTables.AlongX(16); assert CushionTables.AlongX(17) == FrozenCushionTables.AlongX(17); assert CushionTables.AlongX(18) == FrozenCushionTables.AlongX(18); assert CushionTables.AlongX(19) == FrozenCushionTables.AlongX(19); assert CushionTables.AlongX(20) == FrozenCushionTables.AlongX(20); assert CushionTables.AlongX(21) == FrozenCushionTables.AlongX(21); }
  lemma SameAlongX(i: int) requires 0 <= i < 22 ensures CushionTables.AlongX(i) == FrozenCushionTables.AlongX(i)
  { if i < 16 { AlongX0(i); } else { AlongX1(i); } }
  lemma AllAlongX() ensures forall i {:trigger CushionTables.AlongX(i)} {:trigger FrozenCushionTables.AlongX(i)} :: 0 <= i < 22 ==> CushionTables.AlongX(i) == FrozenCushionTables.AlongX(i)
  { forall i | 0 <= i < 22 ensures CushionTables.AlongX(i) == FrozenCushionTables.AlongX(i) { SameAlongX(i); } }

  lemma AlongY0(i: int) requires 0 <= i < 16 ensures CushionTables.AlongY(i) == FrozenCushionTables.AlongY(i)
  { assert CushionTables.AlongY(0) == FrozenCushionTables.AlongY(0); assert CushionTables.AlongY(1) == FrozenCushionTables.AlongY(1); assert CushionTables.AlongY(2) == FrozenCushionTables.AlongY(2); assert CushionTables.AlongY(3) == FrozenCushionTables.AlongY(3); assert CushionTables.AlongY(4) == FrozenCushionTables.AlongY(4); assert CushionTables.AlongY(5) == FrozenCushionTables.AlongY(5); assert CushionTables.AlongY(6) == FrozenCushionTables.AlongY(6); assert CushionTables.AlongY(7) == FrozenCushionTables.AlongY(7); assert CushionTables.AlongY(8) == FrozenCushionTables.AlongY(8); assert CushionTables.AlongY(9) == FrozenCushionTables.AlongY(9); assert CushionTables.AlongY(10) == FrozenCushionTables.AlongY(10); assert CushionTables.AlongY(11) == FrozenCushionTables.AlongY(11); assert CushionTables.AlongY(12) == FrozenCushionTables.AlongY(12); assert CushionTables.AlongY(13) == FrozenCushionTables.AlongY(13); assert CushionTables.AlongY(14) == FrozenCushionTables.AlongY(14); assert CushionTables.AlongY(15) == FrozenCushionTables.AlongY(15); }
  lemma AlongY1(i: int) requires 16 <= i < 22 ensures CushionTables.AlongY(i) == FrozenCushionTables.AlongY(i)
  { assert CushionTables.AlongY(16) == FrozenCushionTables.AlongY(16); assert CushionTables.AlongY(17) == FrozenCushionTables.AlongY(17); assert CushionTables.AlongY(18) == FrozenCushionTables.AlongY(18); assert CushionTables.AlongY(19) == FrozenCushionTables.AlongY(19); assert CushionTables.AlongY(20) == FrozenCushionTables.AlongY(20); assert CushionTables.AlongY(21) == FrozenCushionTables.AlongY(21); }
  lemma SameAlongY(i: int) requires 0 <= i < 22 ensures CushionTables.AlongY(i) == FrozenCushionTables.AlongY(i)
  { if i < 16 { AlongY0(i); } else { AlongY1(i); } }
  lemma AllAlongY() ensures forall i {:trigger CushionTables.AlongY(i)} {:trigger FrozenCushionTables.AlongY(i)} :: 0 <= i < 22 ==> CushionTables.AlongY(i) == FrozenCushionTables.AlongY(i)
  { forall i | 0 <= i < 22 ensures CushionTables.AlongY(i) == FrozenCushionTables.AlongY(i) { SameAlongY(i); } }

  lemma FacingX0(i: int) requires 0 <= i < 16 ensures CushionTables.FacingX(i) == FrozenCushionTables.FacingX(i)
  { assert CushionTables.FacingX(0) == FrozenCushionTables.FacingX(0); assert CushionTables.FacingX(1) == FrozenCushionTables.FacingX(1); assert CushionTables.FacingX(2) == FrozenCushionTables.FacingX(2); assert CushionTables.FacingX(3) == FrozenCushionTables.FacingX(3); assert CushionTables.FacingX(4) == FrozenCushionTables.FacingX(4); assert CushionTables.FacingX(5) == FrozenCushionTables.FacingX(5); assert CushionTables.FacingX(6) == FrozenCushionTables.FacingX(6); assert CushionTables.FacingX(7) == FrozenCushionTables.FacingX(7); assert CushionTables.FacingX(8) == FrozenCushionTables.FacingX(8); assert CushionTables.FacingX(9) == FrozenCushionTables.FacingX(9); assert CushionTables.FacingX(10) == FrozenCushionTables.FacingX(10); assert CushionTables.FacingX(11) == FrozenCushionTables.FacingX(11); assert CushionTables.FacingX(12) == FrozenCushionTables.FacingX(12); assert CushionTables.FacingX(13) == FrozenCushionTables.FacingX(13); assert CushionTables.FacingX(14) == FrozenCushionTables.FacingX(14); assert CushionTables.FacingX(15) == FrozenCushionTables.FacingX(15); }
  lemma FacingX1(i: int) requires 16 <= i < 22 ensures CushionTables.FacingX(i) == FrozenCushionTables.FacingX(i)
  { assert CushionTables.FacingX(16) == FrozenCushionTables.FacingX(16); assert CushionTables.FacingX(17) == FrozenCushionTables.FacingX(17); assert CushionTables.FacingX(18) == FrozenCushionTables.FacingX(18); assert CushionTables.FacingX(19) == FrozenCushionTables.FacingX(19); assert CushionTables.FacingX(20) == FrozenCushionTables.FacingX(20); assert CushionTables.FacingX(21) == FrozenCushionTables.FacingX(21); }
  lemma SameFacingX(i: int) requires 0 <= i < 22 ensures CushionTables.FacingX(i) == FrozenCushionTables.FacingX(i)
  { if i < 16 { FacingX0(i); } else { FacingX1(i); } }
  lemma AllFacingX() ensures forall i {:trigger CushionTables.FacingX(i)} {:trigger FrozenCushionTables.FacingX(i)} :: 0 <= i < 22 ==> CushionTables.FacingX(i) == FrozenCushionTables.FacingX(i)
  { forall i | 0 <= i < 22 ensures CushionTables.FacingX(i) == FrozenCushionTables.FacingX(i) { SameFacingX(i); } }

  lemma FacingY0(i: int) requires 0 <= i < 16 ensures CushionTables.FacingY(i) == FrozenCushionTables.FacingY(i)
  { assert CushionTables.FacingY(0) == FrozenCushionTables.FacingY(0); assert CushionTables.FacingY(1) == FrozenCushionTables.FacingY(1); assert CushionTables.FacingY(2) == FrozenCushionTables.FacingY(2); assert CushionTables.FacingY(3) == FrozenCushionTables.FacingY(3); assert CushionTables.FacingY(4) == FrozenCushionTables.FacingY(4); assert CushionTables.FacingY(5) == FrozenCushionTables.FacingY(5); assert CushionTables.FacingY(6) == FrozenCushionTables.FacingY(6); assert CushionTables.FacingY(7) == FrozenCushionTables.FacingY(7); assert CushionTables.FacingY(8) == FrozenCushionTables.FacingY(8); assert CushionTables.FacingY(9) == FrozenCushionTables.FacingY(9); assert CushionTables.FacingY(10) == FrozenCushionTables.FacingY(10); assert CushionTables.FacingY(11) == FrozenCushionTables.FacingY(11); assert CushionTables.FacingY(12) == FrozenCushionTables.FacingY(12); assert CushionTables.FacingY(13) == FrozenCushionTables.FacingY(13); assert CushionTables.FacingY(14) == FrozenCushionTables.FacingY(14); assert CushionTables.FacingY(15) == FrozenCushionTables.FacingY(15); }
  lemma FacingY1(i: int) requires 16 <= i < 22 ensures CushionTables.FacingY(i) == FrozenCushionTables.FacingY(i)
  { assert CushionTables.FacingY(16) == FrozenCushionTables.FacingY(16); assert CushionTables.FacingY(17) == FrozenCushionTables.FacingY(17); assert CushionTables.FacingY(18) == FrozenCushionTables.FacingY(18); assert CushionTables.FacingY(19) == FrozenCushionTables.FacingY(19); assert CushionTables.FacingY(20) == FrozenCushionTables.FacingY(20); assert CushionTables.FacingY(21) == FrozenCushionTables.FacingY(21); }
  lemma SameFacingY(i: int) requires 0 <= i < 22 ensures CushionTables.FacingY(i) == FrozenCushionTables.FacingY(i)
  { if i < 16 { FacingY0(i); } else { FacingY1(i); } }
  lemma AllFacingY() ensures forall i {:trigger CushionTables.FacingY(i)} {:trigger FrozenCushionTables.FacingY(i)} :: 0 <= i < 22 ==> CushionTables.FacingY(i) == FrozenCushionTables.FacingY(i)
  { forall i | 0 <= i < 22 ensures CushionTables.FacingY(i) == FrozenCushionTables.FacingY(i) { SameFacingY(i); } }

  lemma Length0(i: int) requires 0 <= i < 16 ensures CushionTables.Length(i) == FrozenCushionTables.Length(i)
  { assert CushionTables.Length(0) == FrozenCushionTables.Length(0); assert CushionTables.Length(1) == FrozenCushionTables.Length(1); assert CushionTables.Length(2) == FrozenCushionTables.Length(2); assert CushionTables.Length(3) == FrozenCushionTables.Length(3); assert CushionTables.Length(4) == FrozenCushionTables.Length(4); assert CushionTables.Length(5) == FrozenCushionTables.Length(5); assert CushionTables.Length(6) == FrozenCushionTables.Length(6); assert CushionTables.Length(7) == FrozenCushionTables.Length(7); assert CushionTables.Length(8) == FrozenCushionTables.Length(8); assert CushionTables.Length(9) == FrozenCushionTables.Length(9); assert CushionTables.Length(10) == FrozenCushionTables.Length(10); assert CushionTables.Length(11) == FrozenCushionTables.Length(11); assert CushionTables.Length(12) == FrozenCushionTables.Length(12); assert CushionTables.Length(13) == FrozenCushionTables.Length(13); assert CushionTables.Length(14) == FrozenCushionTables.Length(14); assert CushionTables.Length(15) == FrozenCushionTables.Length(15); }
  lemma Length1(i: int) requires 16 <= i < 22 ensures CushionTables.Length(i) == FrozenCushionTables.Length(i)
  { assert CushionTables.Length(16) == FrozenCushionTables.Length(16); assert CushionTables.Length(17) == FrozenCushionTables.Length(17); assert CushionTables.Length(18) == FrozenCushionTables.Length(18); assert CushionTables.Length(19) == FrozenCushionTables.Length(19); assert CushionTables.Length(20) == FrozenCushionTables.Length(20); assert CushionTables.Length(21) == FrozenCushionTables.Length(21); }
  lemma SameLength(i: int) requires 0 <= i < 22 ensures CushionTables.Length(i) == FrozenCushionTables.Length(i)
  { if i < 16 { Length0(i); } else { Length1(i); } }
  lemma AllLength() ensures forall i {:trigger CushionTables.Length(i)} {:trigger FrozenCushionTables.Length(i)} :: 0 <= i < 22 ==> CushionTables.Length(i) == FrozenCushionTables.Length(i)
  { forall i | 0 <= i < 22 ensures CushionTables.Length(i) == FrozenCushionTables.Length(i) { SameLength(i); } }

  lemma NormalX0(i: int) requires 0 <= i < 16 ensures CushionTables.NormalX(i) == FrozenCushionTables.NormalX(i)
  { assert CushionTables.NormalX(0) == FrozenCushionTables.NormalX(0); assert CushionTables.NormalX(1) == FrozenCushionTables.NormalX(1); assert CushionTables.NormalX(2) == FrozenCushionTables.NormalX(2); assert CushionTables.NormalX(3) == FrozenCushionTables.NormalX(3); assert CushionTables.NormalX(4) == FrozenCushionTables.NormalX(4); assert CushionTables.NormalX(5) == FrozenCushionTables.NormalX(5); assert CushionTables.NormalX(6) == FrozenCushionTables.NormalX(6); assert CushionTables.NormalX(7) == FrozenCushionTables.NormalX(7); assert CushionTables.NormalX(8) == FrozenCushionTables.NormalX(8); assert CushionTables.NormalX(9) == FrozenCushionTables.NormalX(9); assert CushionTables.NormalX(10) == FrozenCushionTables.NormalX(10); assert CushionTables.NormalX(11) == FrozenCushionTables.NormalX(11); assert CushionTables.NormalX(12) == FrozenCushionTables.NormalX(12); assert CushionTables.NormalX(13) == FrozenCushionTables.NormalX(13); assert CushionTables.NormalX(14) == FrozenCushionTables.NormalX(14); assert CushionTables.NormalX(15) == FrozenCushionTables.NormalX(15); }
  lemma NormalX1(i: int) requires 16 <= i < 22 ensures CushionTables.NormalX(i) == FrozenCushionTables.NormalX(i)
  { assert CushionTables.NormalX(16) == FrozenCushionTables.NormalX(16); assert CushionTables.NormalX(17) == FrozenCushionTables.NormalX(17); assert CushionTables.NormalX(18) == FrozenCushionTables.NormalX(18); assert CushionTables.NormalX(19) == FrozenCushionTables.NormalX(19); assert CushionTables.NormalX(20) == FrozenCushionTables.NormalX(20); assert CushionTables.NormalX(21) == FrozenCushionTables.NormalX(21); }
  lemma SameNormalX(i: int) requires 0 <= i < 22 ensures CushionTables.NormalX(i) == FrozenCushionTables.NormalX(i)
  { if i < 16 { NormalX0(i); } else { NormalX1(i); } }
  lemma AllNormalX() ensures forall i {:trigger CushionTables.NormalX(i)} {:trigger FrozenCushionTables.NormalX(i)} :: 0 <= i < 22 ==> CushionTables.NormalX(i) == FrozenCushionTables.NormalX(i)
  { forall i | 0 <= i < 22 ensures CushionTables.NormalX(i) == FrozenCushionTables.NormalX(i) { SameNormalX(i); } }

  lemma NormalY0(i: int) requires 0 <= i < 16 ensures CushionTables.NormalY(i) == FrozenCushionTables.NormalY(i)
  { assert CushionTables.NormalY(0) == FrozenCushionTables.NormalY(0); assert CushionTables.NormalY(1) == FrozenCushionTables.NormalY(1); assert CushionTables.NormalY(2) == FrozenCushionTables.NormalY(2); assert CushionTables.NormalY(3) == FrozenCushionTables.NormalY(3); assert CushionTables.NormalY(4) == FrozenCushionTables.NormalY(4); assert CushionTables.NormalY(5) == FrozenCushionTables.NormalY(5); assert CushionTables.NormalY(6) == FrozenCushionTables.NormalY(6); assert CushionTables.NormalY(7) == FrozenCushionTables.NormalY(7); assert CushionTables.NormalY(8) == FrozenCushionTables.NormalY(8); assert CushionTables.NormalY(9) == FrozenCushionTables.NormalY(9); assert CushionTables.NormalY(10) == FrozenCushionTables.NormalY(10); assert CushionTables.NormalY(11) == FrozenCushionTables.NormalY(11); assert CushionTables.NormalY(12) == FrozenCushionTables.NormalY(12); assert CushionTables.NormalY(13) == FrozenCushionTables.NormalY(13); assert CushionTables.NormalY(14) == FrozenCushionTables.NormalY(14); assert CushionTables.NormalY(15) == FrozenCushionTables.NormalY(15); }
  lemma NormalY1(i: int) requires 16 <= i < 22 ensures CushionTables.NormalY(i) == FrozenCushionTables.NormalY(i)
  { assert CushionTables.NormalY(16) == FrozenCushionTables.NormalY(16); assert CushionTables.NormalY(17) == FrozenCushionTables.NormalY(17); assert CushionTables.NormalY(18) == FrozenCushionTables.NormalY(18); assert CushionTables.NormalY(19) == FrozenCushionTables.NormalY(19); assert CushionTables.NormalY(20) == FrozenCushionTables.NormalY(20); assert CushionTables.NormalY(21) == FrozenCushionTables.NormalY(21); }
  lemma SameNormalY(i: int) requires 0 <= i < 22 ensures CushionTables.NormalY(i) == FrozenCushionTables.NormalY(i)
  { if i < 16 { NormalY0(i); } else { NormalY1(i); } }
  lemma AllNormalY() ensures forall i {:trigger CushionTables.NormalY(i)} {:trigger FrozenCushionTables.NormalY(i)} :: 0 <= i < 22 ==> CushionTables.NormalY(i) == FrozenCushionTables.NormalY(i)
  { forall i | 0 <= i < 22 ensures CushionTables.NormalY(i) == FrozenCushionTables.NormalY(i) { SameNormalY(i); } }

  lemma Slack0(i: int) requires 0 <= i < 16 ensures CushionTables.Slack(i) == FrozenCushionTables.Slack(i)
  { assert CushionTables.Slack(0) == FrozenCushionTables.Slack(0); assert CushionTables.Slack(1) == FrozenCushionTables.Slack(1); assert CushionTables.Slack(2) == FrozenCushionTables.Slack(2); assert CushionTables.Slack(3) == FrozenCushionTables.Slack(3); assert CushionTables.Slack(4) == FrozenCushionTables.Slack(4); assert CushionTables.Slack(5) == FrozenCushionTables.Slack(5); assert CushionTables.Slack(6) == FrozenCushionTables.Slack(6); assert CushionTables.Slack(7) == FrozenCushionTables.Slack(7); assert CushionTables.Slack(8) == FrozenCushionTables.Slack(8); assert CushionTables.Slack(9) == FrozenCushionTables.Slack(9); assert CushionTables.Slack(10) == FrozenCushionTables.Slack(10); assert CushionTables.Slack(11) == FrozenCushionTables.Slack(11); assert CushionTables.Slack(12) == FrozenCushionTables.Slack(12); assert CushionTables.Slack(13) == FrozenCushionTables.Slack(13); assert CushionTables.Slack(14) == FrozenCushionTables.Slack(14); assert CushionTables.Slack(15) == FrozenCushionTables.Slack(15); }
  lemma Slack1(i: int) requires 16 <= i < 22 ensures CushionTables.Slack(i) == FrozenCushionTables.Slack(i)
  { assert CushionTables.Slack(16) == FrozenCushionTables.Slack(16); assert CushionTables.Slack(17) == FrozenCushionTables.Slack(17); assert CushionTables.Slack(18) == FrozenCushionTables.Slack(18); assert CushionTables.Slack(19) == FrozenCushionTables.Slack(19); assert CushionTables.Slack(20) == FrozenCushionTables.Slack(20); assert CushionTables.Slack(21) == FrozenCushionTables.Slack(21); }
  lemma SameSlack(i: int) requires 0 <= i < 22 ensures CushionTables.Slack(i) == FrozenCushionTables.Slack(i)
  { if i < 16 { Slack0(i); } else { Slack1(i); } }
  lemma AllSlack() ensures forall i {:trigger CushionTables.Slack(i)} {:trigger FrozenCushionTables.Slack(i)} :: 0 <= i < 22 ==> CushionTables.Slack(i) == FrozenCushionTables.Slack(i)
  { forall i | 0 <= i < 22 ensures CushionTables.Slack(i) == FrozenCushionTables.Slack(i) { SameSlack(i); } }

  lemma TipAt0(i: int) requires 0 <= i < 16 ensures CushionTables.TipAt(i) == FrozenCushionTables.TipAt(i)
  { assert CushionTables.TipAt(0) == FrozenCushionTables.TipAt(0); assert CushionTables.TipAt(1) == FrozenCushionTables.TipAt(1); assert CushionTables.TipAt(2) == FrozenCushionTables.TipAt(2); assert CushionTables.TipAt(3) == FrozenCushionTables.TipAt(3); assert CushionTables.TipAt(4) == FrozenCushionTables.TipAt(4); assert CushionTables.TipAt(5) == FrozenCushionTables.TipAt(5); assert CushionTables.TipAt(6) == FrozenCushionTables.TipAt(6); assert CushionTables.TipAt(7) == FrozenCushionTables.TipAt(7); assert CushionTables.TipAt(8) == FrozenCushionTables.TipAt(8); assert CushionTables.TipAt(9) == FrozenCushionTables.TipAt(9); assert CushionTables.TipAt(10) == FrozenCushionTables.TipAt(10); assert CushionTables.TipAt(11) == FrozenCushionTables.TipAt(11); assert CushionTables.TipAt(12) == FrozenCushionTables.TipAt(12); assert CushionTables.TipAt(13) == FrozenCushionTables.TipAt(13); assert CushionTables.TipAt(14) == FrozenCushionTables.TipAt(14); assert CushionTables.TipAt(15) == FrozenCushionTables.TipAt(15); }
  lemma TipAt1(i: int) requires 16 <= i < 22 ensures CushionTables.TipAt(i) == FrozenCushionTables.TipAt(i)
  { assert CushionTables.TipAt(16) == FrozenCushionTables.TipAt(16); assert CushionTables.TipAt(17) == FrozenCushionTables.TipAt(17); assert CushionTables.TipAt(18) == FrozenCushionTables.TipAt(18); assert CushionTables.TipAt(19) == FrozenCushionTables.TipAt(19); assert CushionTables.TipAt(20) == FrozenCushionTables.TipAt(20); assert CushionTables.TipAt(21) == FrozenCushionTables.TipAt(21); }
  lemma SameTipAt(i: int) requires 0 <= i < 22 ensures CushionTables.TipAt(i) == FrozenCushionTables.TipAt(i)
  { if i < 16 { TipAt0(i); } else { TipAt1(i); } }
  lemma AllTipAt() ensures forall i {:trigger CushionTables.TipAt(i)} {:trigger FrozenCushionTables.TipAt(i)} :: 0 <= i < 22 ==> CushionTables.TipAt(i) == FrozenCushionTables.TipAt(i)
  { forall i | 0 <= i < 22 ensures CushionTables.TipAt(i) == FrozenCushionTables.TipAt(i) { SameTipAt(i); } }
  lemma Behind0(i: int) requires 0 <= i < 16 ensures CushionTables.Behind(i) == FrozenCushionTables.Behind(i)
  { assert CushionTables.Behind(0) == FrozenCushionTables.Behind(0); assert CushionTables.Behind(1) == FrozenCushionTables.Behind(1); assert CushionTables.Behind(2) == FrozenCushionTables.Behind(2); assert CushionTables.Behind(3) == FrozenCushionTables.Behind(3); assert CushionTables.Behind(4) == FrozenCushionTables.Behind(4); assert CushionTables.Behind(5) == FrozenCushionTables.Behind(5); assert CushionTables.Behind(6) == FrozenCushionTables.Behind(6); assert CushionTables.Behind(7) == FrozenCushionTables.Behind(7); assert CushionTables.Behind(8) == FrozenCushionTables.Behind(8); assert CushionTables.Behind(9) == FrozenCushionTables.Behind(9); assert CushionTables.Behind(10) == FrozenCushionTables.Behind(10); assert CushionTables.Behind(11) == FrozenCushionTables.Behind(11); assert CushionTables.Behind(12) == FrozenCushionTables.Behind(12); assert CushionTables.Behind(13) == FrozenCushionTables.Behind(13); assert CushionTables.Behind(14) == FrozenCushionTables.Behind(14); assert CushionTables.Behind(15) == FrozenCushionTables.Behind(15); }
  lemma Behind1(i: int) requires 16 <= i < 22 ensures CushionTables.Behind(i) == FrozenCushionTables.Behind(i)
  { assert CushionTables.Behind(16) == FrozenCushionTables.Behind(16); assert CushionTables.Behind(17) == FrozenCushionTables.Behind(17); assert CushionTables.Behind(18) == FrozenCushionTables.Behind(18); assert CushionTables.Behind(19) == FrozenCushionTables.Behind(19); assert CushionTables.Behind(20) == FrozenCushionTables.Behind(20); assert CushionTables.Behind(21) == FrozenCushionTables.Behind(21); }
  lemma SameBehind(i: int) requires 0 <= i < 22 ensures CushionTables.Behind(i) == FrozenCushionTables.Behind(i)
  { if i < 16 { Behind0(i); } else { Behind1(i); } }
  lemma AllBehind() ensures forall i {:trigger CushionTables.Behind(i)} {:trigger FrozenCushionTables.Behind(i)} :: 0 <= i < 22 ==> CushionTables.Behind(i) == FrozenCushionTables.Behind(i)
  { forall i | 0 <= i < 22 ensures CushionTables.Behind(i) == FrozenCushionTables.Behind(i) { SameBehind(i); } }

  lemma PastX0(i: int) requires 0 <= i < 16 ensures CushionTables.PastX(i) == FrozenCushionTables.PastX(i)
  { assert CushionTables.PastX(0) == FrozenCushionTables.PastX(0); assert CushionTables.PastX(1) == FrozenCushionTables.PastX(1); assert CushionTables.PastX(2) == FrozenCushionTables.PastX(2); assert CushionTables.PastX(3) == FrozenCushionTables.PastX(3); assert CushionTables.PastX(4) == FrozenCushionTables.PastX(4); assert CushionTables.PastX(5) == FrozenCushionTables.PastX(5); assert CushionTables.PastX(6) == FrozenCushionTables.PastX(6); assert CushionTables.PastX(7) == FrozenCushionTables.PastX(7); assert CushionTables.PastX(8) == FrozenCushionTables.PastX(8); assert CushionTables.PastX(9) == FrozenCushionTables.PastX(9); assert CushionTables.PastX(10) == FrozenCushionTables.PastX(10); assert CushionTables.PastX(11) == FrozenCushionTables.PastX(11); assert CushionTables.PastX(12) == FrozenCushionTables.PastX(12); assert CushionTables.PastX(13) == FrozenCushionTables.PastX(13); assert CushionTables.PastX(14) == FrozenCushionTables.PastX(14); assert CushionTables.PastX(15) == FrozenCushionTables.PastX(15); }
  lemma PastX1(i: int) requires 16 <= i < 22 ensures CushionTables.PastX(i) == FrozenCushionTables.PastX(i)
  { assert CushionTables.PastX(16) == FrozenCushionTables.PastX(16); assert CushionTables.PastX(17) == FrozenCushionTables.PastX(17); assert CushionTables.PastX(18) == FrozenCushionTables.PastX(18); assert CushionTables.PastX(19) == FrozenCushionTables.PastX(19); assert CushionTables.PastX(20) == FrozenCushionTables.PastX(20); assert CushionTables.PastX(21) == FrozenCushionTables.PastX(21); }
  lemma SamePastX(i: int) requires 0 <= i < 22 ensures CushionTables.PastX(i) == FrozenCushionTables.PastX(i)
  { if i < 16 { PastX0(i); } else { PastX1(i); } }
  lemma AllPastX() ensures forall i {:trigger CushionTables.PastX(i)} {:trigger FrozenCushionTables.PastX(i)} :: 0 <= i < 22 ==> CushionTables.PastX(i) == FrozenCushionTables.PastX(i)
  { forall i | 0 <= i < 22 ensures CushionTables.PastX(i) == FrozenCushionTables.PastX(i) { SamePastX(i); } }

  lemma PastY0(i: int) requires 0 <= i < 16 ensures CushionTables.PastY(i) == FrozenCushionTables.PastY(i)
  { assert CushionTables.PastY(0) == FrozenCushionTables.PastY(0); assert CushionTables.PastY(1) == FrozenCushionTables.PastY(1); assert CushionTables.PastY(2) == FrozenCushionTables.PastY(2); assert CushionTables.PastY(3) == FrozenCushionTables.PastY(3); assert CushionTables.PastY(4) == FrozenCushionTables.PastY(4); assert CushionTables.PastY(5) == FrozenCushionTables.PastY(5); assert CushionTables.PastY(6) == FrozenCushionTables.PastY(6); assert CushionTables.PastY(7) == FrozenCushionTables.PastY(7); assert CushionTables.PastY(8) == FrozenCushionTables.PastY(8); assert CushionTables.PastY(9) == FrozenCushionTables.PastY(9); assert CushionTables.PastY(10) == FrozenCushionTables.PastY(10); assert CushionTables.PastY(11) == FrozenCushionTables.PastY(11); assert CushionTables.PastY(12) == FrozenCushionTables.PastY(12); assert CushionTables.PastY(13) == FrozenCushionTables.PastY(13); assert CushionTables.PastY(14) == FrozenCushionTables.PastY(14); assert CushionTables.PastY(15) == FrozenCushionTables.PastY(15); }
  lemma PastY1(i: int) requires 16 <= i < 22 ensures CushionTables.PastY(i) == FrozenCushionTables.PastY(i)
  { assert CushionTables.PastY(16) == FrozenCushionTables.PastY(16); assert CushionTables.PastY(17) == FrozenCushionTables.PastY(17); assert CushionTables.PastY(18) == FrozenCushionTables.PastY(18); assert CushionTables.PastY(19) == FrozenCushionTables.PastY(19); assert CushionTables.PastY(20) == FrozenCushionTables.PastY(20); assert CushionTables.PastY(21) == FrozenCushionTables.PastY(21); }
  lemma SamePastY(i: int) requires 0 <= i < 22 ensures CushionTables.PastY(i) == FrozenCushionTables.PastY(i)
  { if i < 16 { PastY0(i); } else { PastY1(i); } }
  lemma AllPastY() ensures forall i {:trigger CushionTables.PastY(i)} {:trigger FrozenCushionTables.PastY(i)} :: 0 <= i < 22 ==> CushionTables.PastY(i) == FrozenCushionTables.PastY(i)
  { forall i | 0 <= i < 22 ensures CushionTables.PastY(i) == FrozenCushionTables.PastY(i) { SamePastY(i); } }
}

module SameFix {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables
  import SameCushionTables

  lemma Constants()
    ensures Fix.One == FrozenFix.One && Fix.MaxValue == FrozenFix.MaxValue && Fix.MinValue == FrozenFix.MinValue && Fix.MaxRoot == FrozenFix.MaxRoot
  {}

  lemma SameAbs(value: int32)
    requires value != Fix.MinValue
    ensures Fix.Abs(value) == FrozenFix.Abs(value)
  {  }
  lemma AllAbs() ensures forall value: int32 {:trigger Fix.Abs(value)} {:trigger FrozenFix.Abs(value)} :: ((value != Fix.MinValue)) ==> Fix.Abs(value) == FrozenFix.Abs(value)
  { forall value: int32 | (value != Fix.MinValue) ensures Fix.Abs(value) == FrozenFix.Abs(value) { SameAbs(value); } }

  lemma SameLeast(a: int32, b: int32)
    ensures Fix.Least(a, b) == FrozenFix.Least(a, b)
  {  }
  lemma AllLeast() ensures forall a: int32, b: int32 {:trigger Fix.Least(a, b)} {:trigger FrozenFix.Least(a, b)} :: Fix.Least(a, b) == FrozenFix.Least(a, b)
  { forall a: int32, b: int32 ensures Fix.Least(a, b) == FrozenFix.Least(a, b) { SameLeast(a, b); } }

  lemma SameMost(a: int32, b: int32)
    ensures Fix.Most(a, b) == FrozenFix.Most(a, b)
  {  }
  lemma AllMost() ensures forall a: int32, b: int32 {:trigger Fix.Most(a, b)} {:trigger FrozenFix.Most(a, b)} :: Fix.Most(a, b) == FrozenFix.Most(a, b)
  { forall a: int32, b: int32 ensures Fix.Most(a, b) == FrozenFix.Most(a, b) { SameMost(a, b); } }

  lemma SameTimes(a: int32, b: int32)
    requires Fits(a, b)
    ensures Fix.Times(a, b) == FrozenFix.Times(a, b)
  {  reveal Fix.Times, FrozenFix.Times; }
  lemma AllTimes() ensures forall a: int32, b: int32 {:trigger Fix.Times(a, b)} {:trigger FrozenFix.Times(a, b)} :: ((Fits(a, b))) ==> Fix.Times(a, b) == FrozenFix.Times(a, b)
  { forall a: int32, b: int32 | (Fits(a, b)) ensures Fix.Times(a, b) == FrozenFix.Times(a, b) { SameTimes(a, b); } }

  lemma SameTimes64(a: int64, b: int64)
    requires Within(a, 0x8000_0000) && Within(b, 0x8000_0000)
    ensures Fix.Times64(a, b) == FrozenFix.Times64(a, b)
  {  reveal Fix.Times64, FrozenFix.Times64; }
  lemma AllTimes64() ensures forall a: int64, b: int64 {:trigger Fix.Times64(a, b)} {:trigger FrozenFix.Times64(a, b)} :: ((Within(a, 0x8000_0000) && Within(b, 0x8000_0000))) ==> Fix.Times64(a, b) == FrozenFix.Times64(a, b)
  { forall a: int64, b: int64 | (Within(a, 0x8000_0000) && Within(b, 0x8000_0000)) ensures Fix.Times64(a, b) == FrozenFix.Times64(a, b) { SameTimes64(a, b); } }

  lemma SameOver(a: int32, b: int32)
    ensures Fix.Over(a, b) == FrozenFix.Over(a, b)
  {  reveal Fix.Over, FrozenFix.Over; }
  lemma AllOver() ensures forall a: int32, b: int32 {:trigger Fix.Over(a, b)} {:trigger FrozenFix.Over(a, b)} :: Fix.Over(a, b) == FrozenFix.Over(a, b)
  { forall a: int32, b: int32 ensures Fix.Over(a, b) == FrozenFix.Over(a, b) { SameOver(a, b); } }

  lemma SameRootFrom_Loop2(value: int64, guess: int64, root: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    requires 0 <= root <= 0x7fff_ffff && root * root <= value
    ensures Fix.RootFrom_Loop2(value, guess, root) == FrozenFix.RootFrom_Loop2(value, guess, root)
    decreases 0x7fff_ffff - root
  {  }
  lemma AllRootFrom_Loop2() ensures forall value: int64, guess: int64, root: int64 {:trigger Fix.RootFrom_Loop2(value, guess, root)} {:trigger FrozenFix.RootFrom_Loop2(value, guess, root)} :: ((0 <= value <= 0x7fff_ffff * 0x7fff_ffff) && (0 <= root <= 0x7fff_ffff && root * root <= value)) ==> Fix.RootFrom_Loop2(value, guess, root) == FrozenFix.RootFrom_Loop2(value, guess, root)
  { forall value: int64, guess: int64, root: int64 | (0 <= value <= 0x7fff_ffff * 0x7fff_ffff) && (0 <= root <= 0x7fff_ffff && root * root <= value) ensures Fix.RootFrom_Loop2(value, guess, root) == FrozenFix.RootFrom_Loop2(value, guess, root) { SameRootFrom_Loop2(value, guess, root); } }

  lemma SameRootFrom_Loop1(value: int64, guess: int64, root: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    requires 0 <= root <= 0x7fff_ffff
    ensures Fix.RootFrom_Loop1(value, guess, root) == FrozenFix.RootFrom_Loop1(value, guess, root)
    decreases root
  { AllRootFrom_Loop2(); }
  lemma AllRootFrom_Loop1() ensures forall value: int64, guess: int64, root: int64 {:trigger Fix.RootFrom_Loop1(value, guess, root)} {:trigger FrozenFix.RootFrom_Loop1(value, guess, root)} :: ((0 <= value <= 0x7fff_ffff * 0x7fff_ffff) && (0 <= root <= 0x7fff_ffff)) ==> Fix.RootFrom_Loop1(value, guess, root) == FrozenFix.RootFrom_Loop1(value, guess, root)
  { forall value: int64, guess: int64, root: int64 | (0 <= value <= 0x7fff_ffff * 0x7fff_ffff) && (0 <= root <= 0x7fff_ffff) ensures Fix.RootFrom_Loop1(value, guess, root) == FrozenFix.RootFrom_Loop1(value, guess, root) { SameRootFrom_Loop1(value, guess, root); } }

  lemma SameRootFrom(value: int64, guess: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    ensures Fix.RootFrom(value, guess) == FrozenFix.RootFrom(value, guess)
  { AllRootFrom_Loop1(); }
  lemma AllRootFrom() ensures forall value: int64, guess: int64 {:trigger Fix.RootFrom(value, guess)} {:trigger FrozenFix.RootFrom(value, guess)} :: ((0 <= value <= 0x7fff_ffff * 0x7fff_ffff)) ==> Fix.RootFrom(value, guess) == FrozenFix.RootFrom(value, guess)
  { forall value: int64, guess: int64 | (0 <= value <= 0x7fff_ffff * 0x7fff_ffff) ensures Fix.RootFrom(value, guess) == FrozenFix.RootFrom(value, guess) { SameRootFrom(value, guess); } }

  lemma SameWholeRoot(value: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    ensures Fix.WholeRoot(value) == FrozenFix.WholeRoot(value)
  { AllRootFrom(); reveal Fix.WholeRoot, FrozenFix.WholeRoot; }
  lemma AllWholeRoot() ensures forall value: int64 {:trigger Fix.WholeRoot(value)} {:trigger FrozenFix.WholeRoot(value)} :: ((0 <= value <= 0x7fff_ffff * 0x7fff_ffff)) ==> Fix.WholeRoot(value) == FrozenFix.WholeRoot(value)
  { forall value: int64 | (0 <= value <= 0x7fff_ffff * 0x7fff_ffff) ensures Fix.WholeRoot(value) == FrozenFix.WholeRoot(value) { SameWholeRoot(value); } }

  lemma SameRoot(value: int64)
    ensures Fix.Root(value) == FrozenFix.Root(value)
  { AllWholeRoot(); reveal Fix.Root, FrozenFix.Root; }
  lemma AllRoot() ensures forall value: int64 {:trigger Fix.Root(value)} {:trigger FrozenFix.Root(value)} :: Fix.Root(value) == FrozenFix.Root(value)
  { forall value: int64 ensures Fix.Root(value) == FrozenFix.Root(value) { SameRoot(value); } }

  lemma SameWhole(value: int32)
    ensures Fix.Whole(value) == FrozenFix.Whole(value)
  {  }
  lemma AllWhole() ensures forall value: int32 {:trigger Fix.Whole(value)} {:trigger FrozenFix.Whole(value)} :: Fix.Whole(value) == FrozenFix.Whole(value)
  { forall value: int32 ensures Fix.Whole(value) == FrozenFix.Whole(value) { SameWhole(value); } }
}

module SameVectors {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables
  import SameCushionTables
  import SameFix

  lemma SameBounded(v: Vec)
    ensures Vectors.Bounded(v) == FrozenVectors.Bounded(v)
  {  }
  lemma AllBounded() ensures forall v: Vec {:trigger Vectors.Bounded(v)} {:trigger FrozenVectors.Bounded(v)} :: Vectors.Bounded(v) == FrozenVectors.Bounded(v)
  { forall v: Vec ensures Vectors.Bounded(v) == FrozenVectors.Bounded(v) { SameBounded(v); } }

  lemma SameIsZero(v: Vec)
    ensures Vectors.IsZero(v) == FrozenVectors.IsZero(v)
  {  }
  lemma AllIsZero() ensures forall v: Vec {:trigger Vectors.IsZero(v)} {:trigger FrozenVectors.IsZero(v)} :: Vectors.IsZero(v) == FrozenVectors.IsZero(v)
  { forall v: Vec ensures Vectors.IsZero(v) == FrozenVectors.IsZero(v) { SameIsZero(v); } }

  lemma SameNorm(v: Vec)
    requires Vectors.Bounded(v)
    ensures Vectors.Norm(v) == FrozenVectors.Norm(v)
  { AllBounded(); SameFix.AllTimes64(); }
  lemma AllNorm() ensures forall v: Vec {:trigger Vectors.Norm(v)} {:trigger FrozenVectors.Norm(v)} :: ((Vectors.Bounded(v))) ==> Vectors.Norm(v) == FrozenVectors.Norm(v)
  { forall v: Vec | (Vectors.Bounded(v)) ensures Vectors.Norm(v) == FrozenVectors.Norm(v) { SameNorm(v); } }

  lemma SameLength(v: Vec)
    requires Vectors.Bounded(v)
    ensures Vectors.Length(v) == FrozenVectors.Length(v)
  { AllBounded(); AllNorm(); SameFix.AllTimes64(); SameFix.AllRoot(); }
  lemma AllLength() ensures forall v: Vec {:trigger Vectors.Length(v)} {:trigger FrozenVectors.Length(v)} :: ((Vectors.Bounded(v))) ==> Vectors.Length(v) == FrozenVectors.Length(v)
  { forall v: Vec | (Vectors.Bounded(v)) ensures Vectors.Length(v) == FrozenVectors.Length(v) { SameLength(v); } }

  lemma SameDot(v: Vec, w: Vec)
    requires Vectors.Bounded(v) && Vectors.Bounded(w)
    ensures Vectors.Dot(v, w) == FrozenVectors.Dot(v, w)
  { AllBounded(); SameFix.AllTimes64(); }
  lemma AllDot() ensures forall v: Vec, w: Vec {:trigger Vectors.Dot(v, w)} {:trigger FrozenVectors.Dot(v, w)} :: ((Vectors.Bounded(v) && Vectors.Bounded(w))) ==> Vectors.Dot(v, w) == FrozenVectors.Dot(v, w)
  { forall v: Vec, w: Vec | (Vectors.Bounded(v) && Vectors.Bounded(w)) ensures Vectors.Dot(v, w) == FrozenVectors.Dot(v, w) { SameDot(v, w); } }

  lemma SameOver(v: Vec, length: int32)
    ensures Vectors.Over(v, length) == FrozenVectors.Over(v, length)
  { SameFix.AllOver(); }
  lemma AllOver() ensures forall v: Vec, length: int32 {:trigger Vectors.Over(v, length)} {:trigger FrozenVectors.Over(v, length)} :: Vectors.Over(v, length) == FrozenVectors.Over(v, length)
  { forall v: Vec, length: int32 ensures Vectors.Over(v, length) == FrozenVectors.Over(v, length) { SameOver(v, length); } }

  lemma SameDirection(v: Vec)
    requires Vectors.Bounded(v)
    ensures Vectors.Direction(v) == FrozenVectors.Direction(v)
  { AllBounded(); AllLength(); AllOver(); }
  lemma AllDirection() ensures forall v: Vec {:trigger Vectors.Direction(v)} {:trigger FrozenVectors.Direction(v)} :: ((Vectors.Bounded(v))) ==> Vectors.Direction(v) == FrozenVectors.Direction(v)
  { forall v: Vec | (Vectors.Bounded(v)) ensures Vectors.Direction(v) == FrozenVectors.Direction(v) { SameDirection(v); } }

  lemma SameScale(v: Vec, factor: int32)
    requires Fits(v.X, factor) && Fits(v.Y, factor)
    ensures Vectors.Scale(v, factor) == FrozenVectors.Scale(v, factor)
  { SameFix.AllTimes(); }
  lemma AllScale() ensures forall v: Vec, factor: int32 {:trigger Vectors.Scale(v, factor)} {:trigger FrozenVectors.Scale(v, factor)} :: ((Fits(v.X, factor) && Fits(v.Y, factor))) ==> Vectors.Scale(v, factor) == FrozenVectors.Scale(v, factor)
  { forall v: Vec, factor: int32 | (Fits(v.X, factor) && Fits(v.Y, factor)) ensures Vectors.Scale(v, factor) == FrozenVectors.Scale(v, factor) { SameScale(v, factor); } }

  lemma SameAdd(v: Vec, w: Vec)
    requires Vectors.Bounded(v) && Vectors.Bounded(w)
    ensures Vectors.Add(v, w) == FrozenVectors.Add(v, w)
  { AllBounded(); }
  lemma AllAdd() ensures forall v: Vec, w: Vec {:trigger Vectors.Add(v, w)} {:trigger FrozenVectors.Add(v, w)} :: ((Vectors.Bounded(v) && Vectors.Bounded(w))) ==> Vectors.Add(v, w) == FrozenVectors.Add(v, w)
  { forall v: Vec, w: Vec | (Vectors.Bounded(v) && Vectors.Bounded(w)) ensures Vectors.Add(v, w) == FrozenVectors.Add(v, w) { SameAdd(v, w); } }

  lemma SameLess(v: Vec, w: Vec)
    requires Vectors.Bounded(v) && Vectors.Bounded(w)
    ensures Vectors.Less(v, w) == FrozenVectors.Less(v, w)
  { AllBounded(); }
  lemma AllLess() ensures forall v: Vec, w: Vec {:trigger Vectors.Less(v, w)} {:trigger FrozenVectors.Less(v, w)} :: ((Vectors.Bounded(v) && Vectors.Bounded(w))) ==> Vectors.Less(v, w) == FrozenVectors.Less(v, w)
  { forall v: Vec, w: Vec | (Vectors.Bounded(v) && Vectors.Bounded(w)) ensures Vectors.Less(v, w) == FrozenVectors.Less(v, w) { SameLess(v, w); } }

  lemma SameBack(v: Vec)
    requires Vectors.Bounded(v)
    ensures Vectors.Back(v) == FrozenVectors.Back(v)
  { AllBounded(); }
  lemma AllBack() ensures forall v: Vec {:trigger Vectors.Back(v)} {:trigger FrozenVectors.Back(v)} :: ((Vectors.Bounded(v))) ==> Vectors.Back(v) == FrozenVectors.Back(v)
  { forall v: Vec | (Vectors.Bounded(v)) ensures Vectors.Back(v) == FrozenVectors.Back(v) { SameBack(v); } }

  lemma SameShortenFrom(v: Vec, length: int32, amount: int32)
    requires Vectors.Bounded(v) && 0 <= length <= 0x1fff_ff00 && 0 <= amount
    requires length == 0 || (Size(v.X) <= 2 * length && Size(v.Y) <= 2 * length) || (length <= 0x80_0000 && Size(v.X) <= 4 * length && Size(v.Y) <= 4 * length)
    ensures Vectors.ShortenFrom(v, length, amount) == FrozenVectors.ShortenFrom(v, length, amount)
  { AllBounded(); AllOver(); AllScale(); }
  lemma AllShortenFrom() ensures forall v: Vec, length: int32, amount: int32 {:trigger Vectors.ShortenFrom(v, length, amount)} {:trigger FrozenVectors.ShortenFrom(v, length, amount)} :: ((Vectors.Bounded(v) && 0 <= length <= 0x1fff_ff00 && 0 <= amount) && (length == 0 || (Size(v.X) <= 2 * length && Size(v.Y) <= 2 * length) || (length <= 0x80_0000 && Size(v.X) <= 4 * length && Size(v.Y) <= 4 * length))) ==> Vectors.ShortenFrom(v, length, amount) == FrozenVectors.ShortenFrom(v, length, amount)
  { forall v: Vec, length: int32, amount: int32 | (Vectors.Bounded(v) && 0 <= length <= 0x1fff_ff00 && 0 <= amount) && (length == 0 || (Size(v.X) <= 2 * length && Size(v.Y) <= 2 * length) || (length <= 0x80_0000 && Size(v.X) <= 4 * length && Size(v.Y) <= 4 * length)) ensures Vectors.ShortenFrom(v, length, amount) == FrozenVectors.ShortenFrom(v, length, amount) { SameShortenFrom(v, length, amount); } }

  lemma SameShorten(v: Vec, amount: int32)
    requires Vectors.Bounded(v) && 0 <= amount
    ensures Vectors.Shorten(v, amount) == FrozenVectors.Shorten(v, amount)
  { AllBounded(); AllLength(); AllShortenFrom(); }
  lemma AllShorten() ensures forall v: Vec, amount: int32 {:trigger Vectors.Shorten(v, amount)} {:trigger FrozenVectors.Shorten(v, amount)} :: ((Vectors.Bounded(v) && 0 <= amount)) ==> Vectors.Shorten(v, amount) == FrozenVectors.Shorten(v, amount)
  { forall v: Vec, amount: int32 | (Vectors.Bounded(v) && 0 <= amount) ensures Vectors.Shorten(v, amount) == FrozenVectors.Shorten(v, amount) { SameShorten(v, amount); } }

  lemma SameAlong(v: Vec, w: Vec)
    requires Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Vectors.Bounded(w)
    ensures Vectors.Along(v, w) == FrozenVectors.Along(v, w)
  { AllBounded(); AllDirection(); SameFix.AllTimes(); }
  lemma AllAlong() ensures forall v: Vec, w: Vec {:trigger Vectors.Along(v, w)} {:trigger FrozenVectors.Along(v, w)} :: ((Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Vectors.Bounded(w))) ==> Vectors.Along(v, w) == FrozenVectors.Along(v, w)
  { forall v: Vec, w: Vec | (Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Vectors.Bounded(w)) ensures Vectors.Along(v, w) == FrozenVectors.Along(v, w) { SameAlong(v, w); } }

  lemma SameCosine(v: Vec, w: Vec)
    requires Vectors.Bounded(v) && Vectors.Bounded(w)
    ensures Vectors.Cosine(v, w) == FrozenVectors.Cosine(v, w)
  { AllBounded(); AllDirection(); SameFix.AllTimes(); }
  lemma AllCosine() ensures forall v: Vec, w: Vec {:trigger Vectors.Cosine(v, w)} {:trigger FrozenVectors.Cosine(v, w)} :: ((Vectors.Bounded(v) && Vectors.Bounded(w))) ==> Vectors.Cosine(v, w) == FrozenVectors.Cosine(v, w)
  { forall v: Vec, w: Vec | (Vectors.Bounded(v) && Vectors.Bounded(w)) ensures Vectors.Cosine(v, w) == FrozenVectors.Cosine(v, w) { SameCosine(v, w); } }

  lemma SameSameDirection(v: Vec, w: Vec)
    requires Vectors.Bounded(v) && Vectors.Bounded(w)
    ensures Vectors.SameDirection(v, w) == FrozenVectors.SameDirection(v, w)
  { AllBounded(); AllCosine(); SameFix.AllAbs(); }
  lemma AllSameDirection() ensures forall v: Vec, w: Vec {:trigger Vectors.SameDirection(v, w)} {:trigger FrozenVectors.SameDirection(v, w)} :: ((Vectors.Bounded(v) && Vectors.Bounded(w))) ==> Vectors.SameDirection(v, w) == FrozenVectors.SameDirection(v, w)
  { forall v: Vec, w: Vec | (Vectors.Bounded(v) && Vectors.Bounded(w)) ensures Vectors.SameDirection(v, w) == FrozenVectors.SameDirection(v, w) { SameSameDirection(v, w); } }

  lemma SameOppositeDirection(v: Vec, w: Vec)
    requires Vectors.Bounded(v) && Vectors.Bounded(w)
    ensures Vectors.OppositeDirection(v, w) == FrozenVectors.OppositeDirection(v, w)
  { AllBounded(); AllCosine(); SameFix.AllAbs(); }
  lemma AllOppositeDirection() ensures forall v: Vec, w: Vec {:trigger Vectors.OppositeDirection(v, w)} {:trigger FrozenVectors.OppositeDirection(v, w)} :: ((Vectors.Bounded(v) && Vectors.Bounded(w))) ==> Vectors.OppositeDirection(v, w) == FrozenVectors.OppositeDirection(v, w)
  { forall v: Vec, w: Vec | (Vectors.Bounded(v) && Vectors.Bounded(w)) ensures Vectors.OppositeDirection(v, w) == FrozenVectors.OppositeDirection(v, w) { SameOppositeDirection(v, w); } }
}

module SameAngles {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables
  import SameCushionTables
  import SameFix
  import SameVectors

  lemma Constants()
    ensures Angles.Pi == FrozenAngles.Pi && Angles.HalfPi == FrozenAngles.HalfPi && Angles.UnitsPerPi == FrozenAngles.UnitsPerPi && Angles.QuarterTurn == FrozenAngles.QuarterTurn
  {}

  lemma SameTableIndex(units: int32)
    ensures Angles.TableIndex(units) == FrozenAngles.TableIndex(units)
  {  }
  lemma AllTableIndex() ensures forall units: int32 {:trigger Angles.TableIndex(units)} {:trigger FrozenAngles.TableIndex(units)} :: Angles.TableIndex(units) == FrozenAngles.TableIndex(units)
  { forall units: int32 ensures Angles.TableIndex(units) == FrozenAngles.TableIndex(units) { SameTableIndex(units); } }

  lemma SameToUnits(angle: int32)
    requires Within(angle, 8 * Angles.Pi)
    ensures Angles.ToUnits(angle) == FrozenAngles.ToUnits(angle)
  { SameFix.AllTimes(); SameFix.AllOver(); }
  lemma AllToUnits() ensures forall angle: int32 {:trigger Angles.ToUnits(angle)} {:trigger FrozenAngles.ToUnits(angle)} :: ((Within(angle, 8 * Angles.Pi))) ==> Angles.ToUnits(angle) == FrozenAngles.ToUnits(angle)
  { forall angle: int32 | (Within(angle, 8 * Angles.Pi)) ensures Angles.ToUnits(angle) == FrozenAngles.ToUnits(angle) { SameToUnits(angle); } }

  lemma SameCos(angle: int32)
    requires Within(angle, 8 * Angles.Pi)
    ensures Angles.Cos(angle) == FrozenAngles.Cos(angle)
  { AllTableIndex(); AllToUnits(); SameAngleTables.AllCosines(); }
  lemma AllCos() ensures forall angle: int32 {:trigger Angles.Cos(angle)} {:trigger FrozenAngles.Cos(angle)} :: ((Within(angle, 8 * Angles.Pi))) ==> Angles.Cos(angle) == FrozenAngles.Cos(angle)
  { forall angle: int32 | (Within(angle, 8 * Angles.Pi)) ensures Angles.Cos(angle) == FrozenAngles.Cos(angle) { SameCos(angle); } }

  lemma SameSin(angle: int32)
    requires Within(angle, 8 * Angles.Pi)
    ensures Angles.Sin(angle) == FrozenAngles.Sin(angle)
  { AllTableIndex(); AllToUnits(); SameAngleTables.AllCosines(); }
  lemma AllSin() ensures forall angle: int32 {:trigger Angles.Sin(angle)} {:trigger FrozenAngles.Sin(angle)} :: ((Within(angle, 8 * Angles.Pi))) ==> Angles.Sin(angle) == FrozenAngles.Sin(angle)
  { forall angle: int32 | (Within(angle, 8 * Angles.Pi)) ensures Angles.Sin(angle) == FrozenAngles.Sin(angle) { SameSin(angle); } }

  lemma SameFromUnits(units: int32)
    requires Within(units, 0x100_0000)
    ensures Angles.FromUnits(units) == FrozenAngles.FromUnits(units)
  { SameFix.AllTimes(); SameFix.AllOver(); }
  lemma AllFromUnits() ensures forall units: int32 {:trigger Angles.FromUnits(units)} {:trigger FrozenAngles.FromUnits(units)} :: ((Within(units, 0x100_0000))) ==> Angles.FromUnits(units) == FrozenAngles.FromUnits(units)
  { forall units: int32 | (Within(units, 0x100_0000)) ensures Angles.FromUnits(units) == FrozenAngles.FromUnits(units) { SameFromUnits(units); } }

  lemma SameOfSlope_Loop1(slope: int32, low: int32, high: int32, middle: int32)
    requires 0 <= low <= middle <= high <= 255 && middle == (low + high) / 2
    requires if slope >= 0 then high <= 127 else low >= 128
    ensures Angles.OfSlope_Loop1(slope, low, high, middle) == FrozenAngles.OfSlope_Loop1(slope, low, high, middle)
    decreases high - low
  { AllFromUnits(); SameAngleTables.AllTangents(); }
  lemma AllOfSlope_Loop1() ensures forall slope: int32, low: int32, high: int32, middle: int32 {:trigger Angles.OfSlope_Loop1(slope, low, high, middle)} {:trigger FrozenAngles.OfSlope_Loop1(slope, low, high, middle)} :: ((0 <= low <= middle <= high <= 255 && middle == (low + high) / 2) && (if slope >= 0 then high <= 127 else low >= 128)) ==> Angles.OfSlope_Loop1(slope, low, high, middle) == FrozenAngles.OfSlope_Loop1(slope, low, high, middle)
  { forall slope: int32, low: int32, high: int32, middle: int32 | (0 <= low <= middle <= high <= 255 && middle == (low + high) / 2) && (if slope >= 0 then high <= 127 else low >= 128) ensures Angles.OfSlope_Loop1(slope, low, high, middle) == FrozenAngles.OfSlope_Loop1(slope, low, high, middle) { SameOfSlope_Loop1(slope, low, high, middle); } }

  lemma SameOfSlope(slope: int32)
    ensures Angles.OfSlope(slope) == FrozenAngles.OfSlope(slope)
  { AllOfSlope_Loop1(); }
  lemma AllOfSlope() ensures forall slope: int32 {:trigger Angles.OfSlope(slope)} {:trigger FrozenAngles.OfSlope(slope)} :: Angles.OfSlope(slope) == FrozenAngles.OfSlope(slope)
  { forall slope: int32 ensures Angles.OfSlope(slope) == FrozenAngles.OfSlope(slope) { SameOfSlope(slope); } }

  lemma SameOf(y: int32, x: int32)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000)
    ensures Angles.Of(y, x) == FrozenAngles.Of(y, x)
  { AllToUnits(); AllFromUnits(); AllOfSlope(); SameFix.AllOver(); }
  lemma AllOf() ensures forall y: int32, x: int32 {:trigger Angles.Of(y, x)} {:trigger FrozenAngles.Of(y, x)} :: ((Within(x, 0x4000_0000) && Within(y, 0x4000_0000))) ==> Angles.Of(y, x) == FrozenAngles.Of(y, x)
  { forall y: int32, x: int32 | (Within(x, 0x4000_0000) && Within(y, 0x4000_0000)) ensures Angles.Of(y, x) == FrozenAngles.Of(y, x) { SameOf(y, x); } }

  lemma SameBetween(v: Vec, w: Vec)
    requires Within(v.X, 0x4000_0000) && Within(v.Y, 0x4000_0000) && Within(w.X, 0x4000_0000) && Within(w.Y, 0x4000_0000)
    ensures Angles.Between(v, w) == FrozenAngles.Between(v, w)
  { AllOf(); }
  lemma AllBetween() ensures forall v: Vec, w: Vec {:trigger Angles.Between(v, w)} {:trigger FrozenAngles.Between(v, w)} :: ((Within(v.X, 0x4000_0000) && Within(v.Y, 0x4000_0000) && Within(w.X, 0x4000_0000) && Within(w.Y, 0x4000_0000))) ==> Angles.Between(v, w) == FrozenAngles.Between(v, w)
  { forall v: Vec, w: Vec | (Within(v.X, 0x4000_0000) && Within(v.Y, 0x4000_0000) && Within(w.X, 0x4000_0000) && Within(w.Y, 0x4000_0000)) ensures Angles.Between(v, w) == FrozenAngles.Between(v, w) { SameBetween(v, w); } }

  lemma SameTurned(v: Vec, angle: int32)
    requires Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Within(angle, 8 * Angles.Pi)
    ensures Angles.Turned(v, angle) == FrozenAngles.Turned(v, angle)
  { AllCos(); AllSin(); SameFix.AllTimes(); }
  lemma AllTurned() ensures forall v: Vec, angle: int32 {:trigger Angles.Turned(v, angle)} {:trigger FrozenAngles.Turned(v, angle)} :: ((Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Within(angle, 8 * Angles.Pi))) ==> Angles.Turned(v, angle) == FrozenAngles.Turned(v, angle)
  { forall v: Vec, angle: int32 | (Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) && Within(angle, 8 * Angles.Pi)) ensures Angles.Turned(v, angle) == FrozenAngles.Turned(v, angle) { SameTurned(v, angle); } }
}

module SameFriction {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables
  import SameCushionTables
  import SameFix
  import SameVectors
  import SameAngles

  lemma Constants()
    ensures Friction.FastestVelocity == FrozenFriction.FastestVelocity && Friction.FastestRoll == FrozenFriction.FastestRoll && Friction.MostSpin == FrozenFriction.MostSpin && Friction.Linear == FrozenFriction.Linear && Friction.Reduced == FrozenFriction.Reduced && Friction.Rotation == FrozenFriction.Rotation && Friction.Side == FrozenFriction.Side && Friction.SpinTransfer == FrozenFriction.SpinTransfer && Friction.LongestSlide == FrozenFriction.LongestSlide
  {}

  lemma SameSoundVelocity(velocity: Vec)
    ensures Friction.SoundVelocity(velocity) == FrozenFriction.SoundVelocity(velocity)
  {  }
  lemma AllSoundVelocity() ensures forall velocity: Vec {:trigger Friction.SoundVelocity(velocity)} {:trigger FrozenFriction.SoundVelocity(velocity)} :: Friction.SoundVelocity(velocity) == FrozenFriction.SoundVelocity(velocity)
  { forall velocity: Vec ensures Friction.SoundVelocity(velocity) == FrozenFriction.SoundVelocity(velocity) { SameSoundVelocity(velocity); } }

  lemma SameSound(ball: Motion)
    ensures Friction.Sound(ball) == FrozenFriction.Sound(ball)
  { AllSoundVelocity(); }
  lemma AllSound() ensures forall ball: Motion {:trigger Friction.Sound(ball)} {:trigger FrozenFriction.Sound(ball)} :: Friction.Sound(ball) == FrozenFriction.Sound(ball)
  { forall ball: Motion ensures Friction.Sound(ball) == FrozenFriction.Sound(ball) { SameSound(ball); } }

  lemma SameSoundSlide(slide: Slide)
    ensures Friction.SoundSlide(slide) == FrozenFriction.SoundSlide(slide)
  {  }
  lemma AllSoundSlide() ensures forall slide: Slide {:trigger Friction.SoundSlide(slide)} {:trigger FrozenFriction.SoundSlide(slide)} :: Friction.SoundSlide(slide) == FrozenFriction.SoundSlide(slide)
  { forall slide: Slide ensures Friction.SoundSlide(slide) == FrozenFriction.SoundSlide(slide) { SameSoundSlide(slide); } }

  lemma SameIsGoing(ball: Motion)
    requires Friction.Sound(ball)
    ensures Friction.IsGoing(ball) == FrozenFriction.IsGoing(ball)
  { AllSound(); SameVectors.AllIsZero(); SameVectors.AllLength(); }
  lemma AllIsGoing() ensures forall ball: Motion {:trigger Friction.IsGoing(ball)} {:trigger FrozenFriction.IsGoing(ball)} :: ((Friction.Sound(ball))) ==> Friction.IsGoing(ball) == FrozenFriction.IsGoing(ball)
  { forall ball: Motion | (Friction.Sound(ball)) ensures Friction.IsGoing(ball) == FrozenFriction.IsGoing(ball) { SameIsGoing(ball); } }

  lemma SameKeep(value: int32, most: int32)
    requires 0 <= most
    ensures Friction.Keep(value, most) == FrozenFriction.Keep(value, most)
  {  }
  lemma AllKeep() ensures forall value: int32, most: int32 {:trigger Friction.Keep(value, most)} {:trigger FrozenFriction.Keep(value, most)} :: ((0 <= most)) ==> Friction.Keep(value, most) == FrozenFriction.Keep(value, most)
  { forall value: int32, most: int32 | (0 <= most) ensures Friction.Keep(value, most) == FrozenFriction.Keep(value, most) { SameKeep(value, most); } }

  lemma SameKeptVelocity(velocity: Vec)
    ensures Friction.KeptVelocity(velocity) == FrozenFriction.KeptVelocity(velocity)
  { AllKeep(); }
  lemma AllKeptVelocity() ensures forall velocity: Vec {:trigger Friction.KeptVelocity(velocity)} {:trigger FrozenFriction.KeptVelocity(velocity)} :: Friction.KeptVelocity(velocity) == FrozenFriction.KeptVelocity(velocity)
  { forall velocity: Vec ensures Friction.KeptVelocity(velocity) == FrozenFriction.KeptVelocity(velocity) { SameKeptVelocity(velocity); } }

  lemma SameKept(velocity: Vec, roll: Vec, spin: int32, sliding: bool)
    ensures Friction.Kept(velocity, roll, spin, sliding) == FrozenFriction.Kept(velocity, roll, spin, sliding)
  { AllKeep(); AllKeptVelocity(); }
  lemma AllKept() ensures forall velocity: Vec, roll: Vec, spin: int32, sliding: bool {:trigger Friction.Kept(velocity, roll, spin, sliding)} {:trigger FrozenFriction.Kept(velocity, roll, spin, sliding)} :: Friction.Kept(velocity, roll, spin, sliding) == FrozenFriction.Kept(velocity, roll, spin, sliding)
  { forall velocity: Vec, roll: Vec, spin: int32, sliding: bool ensures Friction.Kept(velocity, roll, spin, sliding) == FrozenFriction.Kept(velocity, roll, spin, sliding) { SameKept(velocity, roll, spin, sliding); } }

  lemma SameLessSpin(spin: int32, amount: int32)
    requires Within(spin, Friction.MostSpin) && 0 <= amount
    ensures Friction.LessSpin(spin, amount) == FrozenFriction.LessSpin(spin, amount)
  {  }
  lemma AllLessSpin() ensures forall spin: int32, amount: int32 {:trigger Friction.LessSpin(spin, amount)} {:trigger FrozenFriction.LessSpin(spin, amount)} :: ((Within(spin, Friction.MostSpin) && 0 <= amount)) ==> Friction.LessSpin(spin, amount) == FrozenFriction.LessSpin(spin, amount)
  { forall spin: int32, amount: int32 | (Within(spin, Friction.MostSpin) && 0 <= amount) ensures Friction.LessSpin(spin, amount) == FrozenFriction.LessSpin(spin, amount) { SameLessSpin(spin, amount); } }

  lemma SameLengthened(v: Vec, amount: int32)
    requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && 0 <= amount <= Unit
    ensures Friction.Lengthened(v, amount) == FrozenFriction.Lengthened(v, amount)
  { SameVectors.AllDirection(); SameVectors.AllScale(); SameVectors.AllAdd(); }
  lemma AllLengthened() ensures forall v: Vec, amount: int32 {:trigger Friction.Lengthened(v, amount)} {:trigger FrozenFriction.Lengthened(v, amount)} :: ((Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && 0 <= amount <= Unit)) ==> Friction.Lengthened(v, amount) == FrozenFriction.Lengthened(v, amount)
  { forall v: Vec, amount: int32 | (Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll) && 0 <= amount <= Unit) ensures Friction.Lengthened(v, amount) == FrozenFriction.Lengthened(v, amount) { SameLengthened(v, amount); } }

  lemma SameSlideAlong(velocity: Vec, roll: Vec, excess: int32)
    requires Friction.Sound(Motion(velocity, roll, 0, true)) && Within(excess, 0x1fff_ff00)
    ensures Friction.SlideAlong(velocity, roll, excess) == FrozenFriction.SlideAlong(velocity, roll, excess)
  { AllSound(); AllLengthened(); SameVectors.AllIsZero(); SameVectors.AllDirection(); SameVectors.AllShorten(); }
  lemma AllSlideAlong() ensures forall velocity: Vec, roll: Vec, excess: int32 {:trigger Friction.SlideAlong(velocity, roll, excess)} {:trigger FrozenFriction.SlideAlong(velocity, roll, excess)} :: ((Friction.Sound(Motion(velocity, roll, 0, true)) && Within(excess, 0x1fff_ff00))) ==> Friction.SlideAlong(velocity, roll, excess) == FrozenFriction.SlideAlong(velocity, roll, excess)
  { forall velocity: Vec, roll: Vec, excess: int32 | (Friction.Sound(Motion(velocity, roll, 0, true)) && Within(excess, 0x1fff_ff00)) ensures Friction.SlideAlong(velocity, roll, excess) == FrozenFriction.SlideAlong(velocity, roll, excess) { SameSlideAlong(velocity, roll, excess); } }

  lemma SameTraded(v: Vec)
    requires Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll)
    ensures Friction.Traded(v) == FrozenFriction.Traded(v)
  { SameFix.AllOver(); SameVectors.AllLength(); SameVectors.AllOver(); SameVectors.AllScale(); }
  lemma AllTraded() ensures forall v: Vec {:trigger Friction.Traded(v)} {:trigger FrozenFriction.Traded(v)} :: ((Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll))) ==> Friction.Traded(v) == FrozenFriction.Traded(v)
  { forall v: Vec | (Within(v.X, Friction.FastestRoll) && Within(v.Y, Friction.FastestRoll)) ensures Friction.Traded(v) == FrozenFriction.Traded(v) { SameTraded(v); } }

  lemma SameSlideStep(velocity: Vec, roll: Vec, spin: int32)
    requires Friction.Sound(Motion(velocity, roll, spin, true))
    ensures Friction.SlideStep(velocity, roll, spin) == FrozenFriction.SlideStep(velocity, roll, spin)
  { AllSound(); AllKept(); AllSlideAlong(); AllTraded(); SameVectors.AllNorm(); SameVectors.AllLength(); SameVectors.AllDirection(); SameVectors.AllScale(); SameVectors.AllAdd(); SameVectors.AllLess(); SameVectors.AllShorten(); SameVectors.AllSameDirection(); SameVectors.AllOppositeDirection(); }
  lemma AllSlideStep() ensures forall velocity: Vec, roll: Vec, spin: int32 {:trigger Friction.SlideStep(velocity, roll, spin)} {:trigger FrozenFriction.SlideStep(velocity, roll, spin)} :: ((Friction.Sound(Motion(velocity, roll, spin, true)))) ==> Friction.SlideStep(velocity, roll, spin) == FrozenFriction.SlideStep(velocity, roll, spin)
  { forall velocity: Vec, roll: Vec, spin: int32 | (Friction.Sound(Motion(velocity, roll, spin, true))) ensures Friction.SlideStep(velocity, roll, spin) == FrozenFriction.SlideStep(velocity, roll, spin) { SameSlideStep(velocity, roll, spin); } }

  lemma SameTick(ball: Motion, slide: Slide)
    requires Friction.Sound(ball) && Friction.SoundSlide(slide)
    ensures Friction.Tick(ball, slide) == FrozenFriction.Tick(ball, slide)
  { AllSound(); AllSoundSlide(); AllIsGoing(); AllKept(); AllLessSpin(); AllSlideStep(); SameVectors.AllIsZero(); SameVectors.AllShorten(); }
  lemma AllTick() ensures forall ball: Motion, slide: Slide {:trigger Friction.Tick(ball, slide)} {:trigger FrozenFriction.Tick(ball, slide)} :: ((Friction.Sound(ball) && Friction.SoundSlide(slide))) ==> Friction.Tick(ball, slide) == FrozenFriction.Tick(ball, slide)
  { forall ball: Motion, slide: Slide | (Friction.Sound(ball) && Friction.SoundSlide(slide)) ensures Friction.Tick(ball, slide) == FrozenFriction.Tick(ball, slide) { SameTick(ball, slide); } }
}

module SameBounces {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables
  import SameCushionTables
  import SameFix
  import SameVectors
  import SameAngles
  import SameFriction

  lemma Constants()
    ensures Bounces.KeptByBall == FrozenBounces.KeptByBall && Bounces.Half == FrozenBounces.Half && Bounces.Tenth == FrozenBounces.Tenth && Bounces.Quarter == FrozenBounces.Quarter && Bounces.RollLoss == FrozenBounces.RollLoss && Bounces.SpinGiven == FrozenBounces.SpinGiven && Bounces.BoostX == FrozenBounces.BoostX && Bounces.BoostY == FrozenBounces.BoostY && Bounces.EighthTurn == FrozenBounces.EighthTurn
  {}

  lemma SameBoostFor(velocity: Vec)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    ensures Bounces.BoostFor(velocity) == FrozenBounces.BoostFor(velocity)
  { SameFix.AllWhole(); SameVectors.AllLength(); }
  lemma AllBoostFor() ensures forall velocity: Vec {:trigger Bounces.BoostFor(velocity)} {:trigger FrozenBounces.BoostFor(velocity)} :: ((Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity))) ==> Bounces.BoostFor(velocity) == FrozenBounces.BoostFor(velocity)
  { forall velocity: Vec | (Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)) ensures Bounces.BoostFor(velocity) == FrozenBounces.BoostFor(velocity) { SameBoostFor(velocity); } }

  lemma SameSlowPart(velocity: Vec)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    ensures Bounces.SlowPart(velocity) == FrozenBounces.SlowPart(velocity)
  { SameFix.AllWhole(); SameVectors.AllLength(); }
  lemma AllSlowPart() ensures forall velocity: Vec {:trigger Bounces.SlowPart(velocity)} {:trigger FrozenBounces.SlowPart(velocity)} :: ((Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity))) ==> Bounces.SlowPart(velocity) == FrozenBounces.SlowPart(velocity)
  { forall velocity: Vec | (Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)) ensures Bounces.SlowPart(velocity) == FrozenBounces.SlowPart(velocity) { SameSlowPart(velocity); } }

  lemma SameOffBall(ball: Motion, toOther: Vec, otherVelocity: Vec, boosted: bool, factor: int32)
    requires Friction.Sound(ball) && Within(otherVelocity.X, Friction.FastestVelocity) && Within(otherVelocity.Y, Friction.FastestVelocity)
    requires Vectors.Bounded(toOther) && 0 <= factor <= 3 * Unit
    ensures Bounces.OffBall(ball, toOther, otherVelocity, boosted, factor) == FrozenBounces.OffBall(ball, toOther, otherVelocity, boosted, factor)
  { hide Bounces.SlowPart, FrozenBounces.SlowPart, Vectors.Cosine, FrozenVectors.Cosine, Vectors.Shorten, FrozenVectors.Shorten, Vectors.Direction, FrozenVectors.Direction, Vectors.Norm, FrozenVectors.Norm, Friction.LessSpin, FrozenFriction.LessSpin, Friction.Kept, FrozenFriction.Kept, Fix.Times, FrozenFix.Times; AllSlowPart(); SameFix.AllAbs(); SameFix.AllTimes(); SameVectors.AllBounded(); SameVectors.AllNorm(); SameVectors.AllDot(); SameVectors.AllDirection(); SameVectors.AllScale(); SameVectors.AllLess(); SameVectors.AllShorten(); SameVectors.AllAlong(); SameVectors.AllCosine(); SameFriction.AllSound(); SameFriction.AllKeptVelocity(); SameFriction.AllKept(); SameFriction.AllLessSpin(); }
  lemma AllOffBall() ensures forall ball: Motion, toOther: Vec, otherVelocity: Vec, boosted: bool, factor: int32 {:trigger Bounces.OffBall(ball, toOther, otherVelocity, boosted, factor)} {:trigger FrozenBounces.OffBall(ball, toOther, otherVelocity, boosted, factor)} :: ((Friction.Sound(ball) && Within(otherVelocity.X, Friction.FastestVelocity) && Within(otherVelocity.Y, Friction.FastestVelocity)) && (Vectors.Bounded(toOther) && 0 <= factor <= 3 * Unit)) ==> Bounces.OffBall(ball, toOther, otherVelocity, boosted, factor) == FrozenBounces.OffBall(ball, toOther, otherVelocity, boosted, factor)
  { forall ball: Motion, toOther: Vec, otherVelocity: Vec, boosted: bool, factor: int32 | (Friction.Sound(ball) && Within(otherVelocity.X, Friction.FastestVelocity) && Within(otherVelocity.Y, Friction.FastestVelocity)) && (Vectors.Bounded(toOther) && 0 <= factor <= 3 * Unit) ensures Bounces.OffBall(ball, toOther, otherVelocity, boosted, factor) == FrozenBounces.OffBall(ball, toOther, otherVelocity, boosted, factor) { SameOffBall(ball, toOther, otherVelocity, boosted, factor); } }

  lemma SameInBoost(number: int32, place: Vec)
    requires Within(place.X, 0x1000_0000) && Within(place.Y, 0x1000_0000)
    ensures Bounces.InBoost(number, place) == FrozenBounces.InBoost(number, place)
  { SameVectors.AllLength(); SameVectors.AllLess(); }
  lemma AllInBoost() ensures forall number: int32, place: Vec {:trigger Bounces.InBoost(number, place)} {:trigger FrozenBounces.InBoost(number, place)} :: ((Within(place.X, 0x1000_0000) && Within(place.Y, 0x1000_0000))) ==> Bounces.InBoost(number, place) == FrozenBounces.InBoost(number, place)
  { forall number: int32, place: Vec | (Within(place.X, 0x1000_0000) && Within(place.Y, 0x1000_0000)) ensures Bounces.InBoost(number, place) == FrozenBounces.InBoost(number, place) { SameInBoost(number, place); } }

  lemma SameTurnedBack(velocity: Vec, normal: Vec, loss: int32)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss
    ensures Bounces.TurnedBack(velocity, normal, loss) == FrozenBounces.TurnedBack(velocity, normal, loss)
  { SameVectors.AllLength(); SameVectors.AllBack(); SameVectors.AllShortenFrom(); SameAngles.AllBetween(); SameAngles.AllTurned(); }
  lemma AllTurnedBack() ensures forall velocity: Vec, normal: Vec, loss: int32 {:trigger Bounces.TurnedBack(velocity, normal, loss)} {:trigger FrozenBounces.TurnedBack(velocity, normal, loss)} :: ((Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)) && (Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss)) ==> Bounces.TurnedBack(velocity, normal, loss) == FrozenBounces.TurnedBack(velocity, normal, loss)
  { forall velocity: Vec, normal: Vec, loss: int32 | (Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)) && (Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss) ensures Bounces.TurnedBack(velocity, normal, loss) == FrozenBounces.TurnedBack(velocity, normal, loss) { SameTurnedBack(velocity, normal, loss); } }

  lemma SameAlongCushion(normal: Vec)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures Bounces.AlongCushion(normal) == FrozenBounces.AlongCushion(normal)
  { SameVectors.AllDirection(); SameAngles.AllTurned(); }
  lemma AllAlongCushion() ensures forall normal: Vec {:trigger Bounces.AlongCushion(normal)} {:trigger FrozenBounces.AlongCushion(normal)} :: ((Within(normal.X, Unit) && Within(normal.Y, Unit))) ==> Bounces.AlongCushion(normal) == FrozenBounces.AlongCushion(normal)
  { forall normal: Vec | (Within(normal.X, Unit) && Within(normal.Y, Unit)) ensures Bounces.AlongCushion(normal) == FrozenBounces.AlongCushion(normal) { SameAlongCushion(normal); } }

  lemma SameReversed(velocity: Vec, normal: Vec)
    requires Within(velocity.X, 0x400_0000) && Within(velocity.Y, 0x400_0000) && Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures Bounces.Reversed(velocity, normal) == FrozenBounces.Reversed(velocity, normal)
  { SameVectors.AllDot(); SameVectors.AllScale(); SameVectors.AllAdd(); }
  lemma AllReversed() ensures forall velocity: Vec, normal: Vec {:trigger Bounces.Reversed(velocity, normal)} {:trigger FrozenBounces.Reversed(velocity, normal)} :: ((Within(velocity.X, 0x400_0000) && Within(velocity.Y, 0x400_0000) && Within(normal.X, Unit) && Within(normal.Y, Unit))) ==> Bounces.Reversed(velocity, normal) == FrozenBounces.Reversed(velocity, normal)
  { forall velocity: Vec, normal: Vec | (Within(velocity.X, 0x400_0000) && Within(velocity.Y, 0x400_0000) && Within(normal.X, Unit) && Within(normal.Y, Unit)) ensures Bounces.Reversed(velocity, normal) == FrozenBounces.Reversed(velocity, normal) { SameReversed(velocity, normal); } }

  lemma SameGoing(v: Vec, w: Vec)
    requires Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Within(w.X, 0x200_0000) && Within(w.Y, 0x200_0000)
    ensures Bounces.Going(v, w) == FrozenBounces.Going(v, w)
  {  reveal Bounces.Going, FrozenBounces.Going; }
  lemma AllGoing() ensures forall v: Vec, w: Vec {:trigger Bounces.Going(v, w)} {:trigger FrozenBounces.Going(v, w)} :: ((Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Within(w.X, 0x200_0000) && Within(w.Y, 0x200_0000))) ==> Bounces.Going(v, w) == FrozenBounces.Going(v, w)
  { forall v: Vec, w: Vec | (Within(v.X, 0x100_0000) && Within(v.Y, 0x100_0000) && Within(w.X, 0x200_0000) && Within(w.Y, 0x200_0000)) ensures Bounces.Going(v, w) == FrozenBounces.Going(v, w) { SameGoing(v, w); } }

  lemma SameSpan(v: Vec)
    requires Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000)
    ensures Bounces.Span(v) == FrozenBounces.Span(v)
  { SameFix.AllAbs(); }
  lemma AllSpan() ensures forall v: Vec {:trigger Bounces.Span(v)} {:trigger FrozenBounces.Span(v)} :: ((Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000))) ==> Bounces.Span(v) == FrozenBounces.Span(v)
  { forall v: Vec | (Within(v.X, 0x200_0000) && Within(v.Y, 0x200_0000)) ensures Bounces.Span(v) == FrozenBounces.Span(v) { SameSpan(v); } }

  lemma SameSafe(velocity: Vec)
    ensures Bounces.Safe(velocity) == FrozenBounces.Safe(velocity)
  { SameFriction.AllSoundVelocity(); }
  lemma AllSafe() ensures forall velocity: Vec {:trigger Bounces.Safe(velocity)} {:trigger FrozenBounces.Safe(velocity)} :: Bounces.Safe(velocity) == FrozenBounces.Safe(velocity)
  { forall velocity: Vec ensures Bounces.Safe(velocity) == FrozenBounces.Safe(velocity) { SameSafe(velocity); } }

  lemma SameWay(value: int32)
    ensures Bounces.Way(value) == FrozenBounces.Way(value)
  {  }
  lemma AllWay() ensures forall value: int32 {:trigger Bounces.Way(value)} {:trigger FrozenBounces.Way(value)} :: Bounces.Way(value) == FrozenBounces.Way(value)
  { forall value: int32 ensures Bounces.Way(value) == FrozenBounces.Way(value) { SameWay(value); } }

  lemma SameHeld(velocity: Vec, way: Vec, excess: int64)
    requires Friction.SoundVelocity(velocity) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Bounces.Span(way) > 0
    requires 0 < excess <= 0x80_0000 * Bounces.Span(way)
    ensures Bounces.Held(velocity, way, excess) == FrozenBounces.Held(velocity, way, excess)
  { AllSpan(); AllWay(); SameFriction.AllSoundVelocity(); }
  lemma AllHeld() ensures forall velocity: Vec, way: Vec, excess: int64 {:trigger Bounces.Held(velocity, way, excess)} {:trigger FrozenBounces.Held(velocity, way, excess)} :: ((Friction.SoundVelocity(velocity) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Bounces.Span(way) > 0) && (0 < excess <= 0x80_0000 * Bounces.Span(way))) ==> Bounces.Held(velocity, way, excess) == FrozenBounces.Held(velocity, way, excess)
  { forall velocity: Vec, way: Vec, excess: int64 | (Friction.SoundVelocity(velocity) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Bounces.Span(way) > 0) && (0 < excess <= 0x80_0000 * Bounces.Span(way)) ensures Bounces.Held(velocity, way, excess) == FrozenBounces.Held(velocity, way, excess) { SameHeld(velocity, way, excess); } }

  lemma SameParted(a: Vec, b: Vec, apart: Vec)
    requires Friction.SoundVelocity(a) && Friction.SoundVelocity(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    ensures Bounces.Parted(a, b, apart) == FrozenBounces.Parted(a, b, apart)
  { AllGoing(); AllHeld(); SameVectors.AllIsZero(); SameVectors.AllLess(); SameVectors.AllBack(); SameFriction.AllSoundVelocity(); }
  lemma AllParted() ensures forall a: Vec, b: Vec, apart: Vec {:trigger Bounces.Parted(a, b, apart)} {:trigger FrozenBounces.Parted(a, b, apart)} :: ((Friction.SoundVelocity(a) && Friction.SoundVelocity(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart))) ==> Bounces.Parted(a, b, apart) == FrozenBounces.Parted(a, b, apart)
  { forall a: Vec, b: Vec, apart: Vec | (Friction.SoundVelocity(a) && Friction.SoundVelocity(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)) ensures Bounces.Parted(a, b, apart) == FrozenBounces.Parted(a, b, apart) { SameParted(a, b, apart); } }

  lemma SamePair(a: Motion, b: Motion, apart: Vec, boostA: bool, boostB: bool, factor: int32)
    requires Friction.Sound(a) && Friction.Sound(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    requires 0 <= factor <= 3 * Unit
    ensures Bounces.Pair(a, b, apart, boostA, boostB, factor) == FrozenBounces.Pair(a, b, apart, boostA, boostB, factor)
  { AllOffBall(); AllParted(); SameVectors.AllIsZero(); SameVectors.AllBack(); SameFriction.AllSound(); }
  lemma AllPair() ensures forall a: Motion, b: Motion, apart: Vec, boostA: bool, boostB: bool, factor: int32 {:trigger Bounces.Pair(a, b, apart, boostA, boostB, factor)} {:trigger FrozenBounces.Pair(a, b, apart, boostA, boostB, factor)} :: ((Friction.Sound(a) && Friction.Sound(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)) && (0 <= factor <= 3 * Unit)) ==> Bounces.Pair(a, b, apart, boostA, boostB, factor) == FrozenBounces.Pair(a, b, apart, boostA, boostB, factor)
  { forall a: Motion, b: Motion, apart: Vec, boostA: bool, boostB: bool, factor: int32 | (Friction.Sound(a) && Friction.Sound(b) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)) && (0 <= factor <= 3 * Unit) ensures Bounces.Pair(a, b, apart, boostA, boostB, factor) == FrozenBounces.Pair(a, b, apart, boostA, boostB, factor) { SamePair(a, b, apart, boostA, boostB, factor); } }

  lemma SameNotInto(velocity: Vec, facing: Vec)
    requires Friction.SoundVelocity(velocity) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    ensures Bounces.NotInto(velocity, facing) == FrozenBounces.NotInto(velocity, facing)
  { AllGoing(); AllSafe(); AllHeld(); SameVectors.AllIsZero(); SameVectors.AllBack(); SameFriction.AllSoundVelocity(); }
  lemma AllNotInto() ensures forall velocity: Vec, facing: Vec {:trigger Bounces.NotInto(velocity, facing)} {:trigger FrozenBounces.NotInto(velocity, facing)} :: ((Friction.SoundVelocity(velocity) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing))) ==> Bounces.NotInto(velocity, facing) == FrozenBounces.NotInto(velocity, facing)
  { forall velocity: Vec, facing: Vec | (Friction.SoundVelocity(velocity) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)) ensures Bounces.NotInto(velocity, facing) == FrozenBounces.NotInto(velocity, facing) { SameNotInto(velocity, facing); } }

  function Into(ball: Motion, normal: Vec): (speed: int32)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures 0 <= speed <= 0x80_0000
  {
    TimesWithin(ball.Velocity.X, normal.X, Friction.FastestVelocity, Unit, 0x40_0000); TimesWithin(ball.Velocity.Y, normal.Y, Friction.FastestVelocity, Unit, 0x40_0000);
    Fix.Abs(Fix.Times(ball.Velocity.X, normal.X) + Fix.Times(ball.Velocity.Y, normal.Y))
  }
  // Its parts, one after the other.
  lemma OffCushionIs(ball: Motion, normal: Vec, facing: Vec, speed: int32, loss: int32, most: int32, less: int32)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing) && speed == Into(ball, normal)
    requires Fits(speed, Bounces.RollLoss) && Fits(Bounces.SpinGiven, speed) && Fits(speed, Bounces.Quarter) && loss == Fix.Times(speed, Bounces.RollLoss) && most == Fix.Times(Bounces.SpinGiven, speed) && less == Fix.Times(speed, Bounces.Quarter)
    requires loss == FrozenFix.Times(speed, Bounces.RollLoss) && most == FrozenFix.Times(Bounces.SpinGiven, speed) && less == FrozenFix.Times(speed, Bounces.Quarter)
    requires Fix.Times(ball.Velocity.X, normal.X) == FrozenFix.Times(ball.Velocity.X, normal.X) && Fix.Times(ball.Velocity.Y, normal.Y) == FrozenFix.Times(ball.Velocity.Y, normal.Y)
    requires 0 <= loss <= 0x300_0000 && 0 <= most <= 0x400_0000 && 0 <= less
    ensures Bounces.OffCushion(ball, normal, facing) == FrozenBounces.OffCushion(ball, normal, facing)
  {
    hide Vectors.Along, Vectors.Shorten, Bounces.TurnedBack, Bounces.AlongCushion, Bounces.Reversed, Bounces.NotInto;
    hide FrozenVectors.Along, FrozenVectors.Shorten, FrozenBounces.TurnedBack, FrozenBounces.AlongCushion, FrozenBounces.Reversed, FrozenBounces.NotInto;
    SameVectors.AllScale(); SameVectors.AllAlong(); SameVectors.AllAdd(); SameVectors.AllShorten(); SameFriction.AllKeep(); SameFriction.AllKeptVelocity(); SameFriction.AllKept();
    SameTurnedBack(ball.Velocity, normal, less); SameAlongCushion(normal); AllReversed(); AllNotInto();
  }

  lemma SameOffCushion(ball: Motion, normal: Vec, facing: Vec)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    ensures Bounces.OffCushion(ball, normal, facing) == FrozenBounces.OffCushion(ball, normal, facing)
  {  
    var speed := Into(ball, normal);
    SameFix.SameTimes(ball.Velocity.X, normal.X); SameFix.SameTimes(ball.Velocity.Y, normal.Y);
    TimesWithin(speed, Bounces.RollLoss, 0x80_0000, Bounces.RollLoss, 0x300_0000);
    TimesWithin(speed, Bounces.SpinGiven, 0x80_0000, Bounces.SpinGiven, 0x400_0000);
    TimesWithin(speed, Bounces.Quarter, 0x80_0000, Bounces.Quarter, 0x20_0000);
    SameFix.SameTimes(speed, Bounces.RollLoss); SameFix.SameTimes(Bounces.SpinGiven, speed); SameFix.SameTimes(speed, Bounces.Quarter);
    var loss, most, less := Fix.Times(speed, Bounces.RollLoss), Fix.Times(Bounces.SpinGiven, speed), Fix.Times(speed, Bounces.Quarter);
    assert 0 <= loss <= 0x300_0000 && 0 <= most <= 0x400_0000 && 0 <= less by { reveal Fix.Times(); }
    OffCushionIs(ball, normal, facing, speed, loss, most, less);
  }
  lemma AllOffCushion() ensures forall ball: Motion, normal: Vec, facing: Vec {:trigger Bounces.OffCushion(ball, normal, facing)} {:trigger FrozenBounces.OffCushion(ball, normal, facing)} :: ((Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing))) ==> Bounces.OffCushion(ball, normal, facing) == FrozenBounces.OffCushion(ball, normal, facing)
  { forall ball: Motion, normal: Vec, facing: Vec | (Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)) ensures Bounces.OffCushion(ball, normal, facing) == FrozenBounces.OffCushion(ball, normal, facing) { SameOffCushion(ball, normal, facing); } }
}

module SameStrike {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import FrozenAngleTables
  import CushionTables
  import FrozenCushionTables
  import Fix
  import FrozenFix
  import Vectors
  import FrozenVectors
  import Angles
  import FrozenAngles
  import Friction
  import FrozenFriction
  import Bounces
  import FrozenBounces
  import Strike
  import FrozenStrike
  import SameAngleTables
  import SameCushionTables
  import SameFix
  import SameVectors
  import SameAngles
  import SameFriction
  import SameBounces

  lemma Constants()
    ensures Strike.Radius == FrozenStrike.Radius && Strike.LongestPull == FrozenStrike.LongestPull && Strike.Force == FrozenStrike.Force && Strike.Thousandth == FrozenStrike.Thousandth && Strike.Stick == FrozenStrike.Stick && Strike.StickByRadius == FrozenStrike.StickByRadius && Strike.SpinForce == FrozenStrike.SpinForce && Strike.FullPower == FrozenStrike.FullPower && Strike.BreakStretch == FrozenStrike.BreakStretch
  {}

  lemma SameIsLegal(tip: Vec, offset: Vec)
    ensures Strike.IsLegal(tip, offset) == FrozenStrike.IsLegal(tip, offset)
  { SameVectors.AllBounded(); SameVectors.AllLength(); }
  lemma AllIsLegal() ensures forall tip: Vec, offset: Vec {:trigger Strike.IsLegal(tip, offset)} {:trigger FrozenStrike.IsLegal(tip, offset)} :: Strike.IsLegal(tip, offset) == FrozenStrike.IsLegal(tip, offset)
  { forall tip: Vec, offset: Vec ensures Strike.IsLegal(tip, offset) == FrozenStrike.IsLegal(tip, offset) { SameIsLegal(tip, offset); } }

  lemma SameRolled(spin: int32)
    requires Within(spin, 18 * Unit)
    ensures Strike.Rolled(spin) == FrozenStrike.Rolled(spin)
  { SameFix.AllTimes(); }
  lemma AllRolled() ensures forall spin: int32 {:trigger Strike.Rolled(spin)} {:trigger FrozenStrike.Rolled(spin)} :: ((Within(spin, 18 * Unit))) ==> Strike.Rolled(spin) == FrozenStrike.Rolled(spin)
  { forall spin: int32 | (Within(spin, 18 * Unit)) ensures Strike.Rolled(spin) == FrozenStrike.Rolled(spin) { SameRolled(spin); } }

  lemma SameSpun(velocity: Vec, offset: Vec, size: int32)
    requires Within(velocity.X, 72 * Unit) && Within(velocity.Y, 72 * Unit) && Vectors.Bounded(offset) && 0 <= size <= 9 * Unit
    ensures Strike.Spun(velocity, offset, size) == FrozenStrike.Spun(velocity, offset, size)
  { AllRolled(); SameFix.AllTimes(); SameVectors.AllBounded(); SameVectors.AllDirection(); SameVectors.AllScale(); SameFriction.AllKept(); }
  lemma AllSpun() ensures forall velocity: Vec, offset: Vec, size: int32 {:trigger Strike.Spun(velocity, offset, size)} {:trigger FrozenStrike.Spun(velocity, offset, size)} :: ((Within(velocity.X, 72 * Unit) && Within(velocity.Y, 72 * Unit) && Vectors.Bounded(offset) && 0 <= size <= 9 * Unit)) ==> Strike.Spun(velocity, offset, size) == FrozenStrike.Spun(velocity, offset, size)
  { forall velocity: Vec, offset: Vec, size: int32 | (Within(velocity.X, 72 * Unit) && Within(velocity.Y, 72 * Unit) && Vectors.Bounded(offset) && 0 <= size <= 9 * Unit) ensures Strike.Spun(velocity, offset, size) == FrozenStrike.Spun(velocity, offset, size) { SameSpun(velocity, offset, size); } }

  lemma SameShare(part: int32)
    requires 0 <= part <= Unit
    ensures Strike.Share(part) == FrozenStrike.Share(part)
  { SameFix.AllTimes(); SameFix.AllRoot(); }
  lemma AllShare() ensures forall part: int32 {:trigger Strike.Share(part)} {:trigger FrozenStrike.Share(part)} :: ((0 <= part <= Unit)) ==> Strike.Share(part) == FrozenStrike.Share(part)
  { forall part: int32 | (0 <= part <= Unit) ensures Strike.Share(part) == FrozenStrike.Share(part) { SameShare(part); } }

  lemma SameQuotient(a: int32, b: int32)
    requires 0 <= a <= 0x100_0000 && 10289 <= b <= 102890
    ensures Strike.Quotient(a, b) == FrozenStrike.Quotient(a, b)
  {  }
  lemma AllQuotient() ensures forall a: int32, b: int32 {:trigger Strike.Quotient(a, b)} {:trigger FrozenStrike.Quotient(a, b)} :: ((0 <= a <= 0x100_0000 && 10289 <= b <= 102890)) ==> Strike.Quotient(a, b) == FrozenStrike.Quotient(a, b)
  { forall a: int32, b: int32 | (0 <= a <= 0x100_0000 && 10289 <= b <= 102890) ensures Strike.Quotient(a, b) == FrozenStrike.Quotient(a, b) { SameQuotient(a, b); } }

  lemma SameSpeed(power: int32, part: int32)
    requires 0 < power <= Strike.LongestPull && 0 <= part <= Unit
    ensures Strike.Speed(power, part) == FrozenStrike.Speed(power, part)
  { AllShare(); AllQuotient(); SameFix.AllTimes(); }
  lemma AllSpeed() ensures forall power: int32, part: int32 {:trigger Strike.Speed(power, part)} {:trigger FrozenStrike.Speed(power, part)} :: ((0 < power <= Strike.LongestPull && 0 <= part <= Unit)) ==> Strike.Speed(power, part) == FrozenStrike.Speed(power, part)
  { forall power: int32, part: int32 | (0 < power <= Strike.LongestPull && 0 <= part <= Unit) ensures Strike.Speed(power, part) == FrozenStrike.Speed(power, part) { SameSpeed(power, part); } }

  lemma SameSpin(power: int32, part: int32)
    requires 0 < power <= Strike.LongestPull && 0 <= part <= Unit
    ensures Strike.Spin(power, part) == FrozenStrike.Spin(power, part)
  { AllQuotient(); }
  lemma AllSpin() ensures forall power: int32, part: int32 {:trigger Strike.Spin(power, part)} {:trigger FrozenStrike.Spin(power, part)} :: ((0 < power <= Strike.LongestPull && 0 <= part <= Unit)) ==> Strike.Spin(power, part) == FrozenStrike.Spin(power, part)
  { forall power: int32, part: int32 | (0 < power <= Strike.LongestPull && 0 <= part <= Unit) ensures Strike.Spin(power, part) == FrozenStrike.Spin(power, part) { SameSpin(power, part); } }

  lemma SameStruck(tip: Vec, offset: Vec)
    requires Strike.IsLegal(tip, offset) && FrozenStrike.IsLegal(tip, offset)
    ensures Strike.Struck(tip, offset) == FrozenStrike.Struck(tip, offset)
  { AllIsLegal(); AllSpun(); AllSpeed(); AllSpin(); SameFix.AllOver(); SameVectors.AllLength(); SameVectors.AllDirection(); SameVectors.AllScale(); SameVectors.AllBack(); SameFriction.AllKept(); }
  lemma AllStruck() ensures forall tip: Vec, offset: Vec {:trigger Strike.Struck(tip, offset)} {:trigger FrozenStrike.Struck(tip, offset)} :: ((Strike.IsLegal(tip, offset) && FrozenStrike.IsLegal(tip, offset))) ==> Strike.Struck(tip, offset) == FrozenStrike.Struck(tip, offset)
  { forall tip: Vec, offset: Vec | (Strike.IsLegal(tip, offset) && FrozenStrike.IsLegal(tip, offset)) ensures Strike.Struck(tip, offset) == FrozenStrike.Struck(tip, offset) { SameStruck(tip, offset); } }
}

module SameTableAsFrozen {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Contacts
  import Placing
  import Pockets
  import Settling
  import Table
  import TableArea
  import WholeShot
  import Vectors
  import Z = FrozenTable
  import FrozenMeeting
  import SameBounces
  import SameVectors
  import Bounces
  import FrozenBounces
  import Friction
  import FrozenFriction

  // Sizes, distances and limits.
  lemma Constants() ensures Pockets.Count == Z.PocketsCount && Pockets.None == Z.PocketsNone && Pockets.CaptureSquared == Z.PocketsCaptureSquared && TableArea.Left == Z.TableAreaLeft && TableArea.Top == Z.TableAreaTop && TableArea.Right == Z.TableAreaRight && TableArea.Bottom == Z.TableAreaBottom && TableArea.Slack == Z.TableAreaSlack && Contacts.Deep == 40960 && Table.Count == Z.TableCount && Table.InPlay == Z.TableInPlay && Table.Absent == Z.TableAbsent && Table.MostContacts == Z.TableMostContacts && Table.ClosestSquared == Z.TableClosestSquared && Table.LogSize == Z.TableLogSize && Contacts.Never == Z.ContactsNever && Contacts.Now == Z.ContactsNow && Contacts.FastestClosing == Z.ContactsFastestClosing && Contacts.TouchingSquared == Z.ContactsTouchingSquared && Contacts.Near == Z.ContactsNear && Settling.Passes == Z.SettlingPasses && Settling.Width == Z.SettlingWidth && Settling.Margin == Z.SettlingMargin && WholeShot.MostTicks == Z.WholeShotMostTicks && Placing.Width == Z.PlacingWidth && Placing.Step == Z.PlacingStep && Placing.First == Z.PlacingFirst && Placing.End == Z.PlacingEnd && Placing.Across == Z.PlacingAcross && Placing.MostPlaces == Z.PlacingMostPlaces && Placing.BreakLine == Z.PlacingBreakLine {}

  // The pockets.
  lemma Pocket(i: int) requires 0 <= i < 6 ensures Pockets.CentreX(i) == Z.CentreX(i) && Pockets.CentreY(i) == Z.CentreY(i) {}

  lemma TwoPlaces(a: Ball, b: Ball) requires Table.SaneBall(a) && Table.SaneBall(b) && Table.Apart(a.Place, b.Place) ensures a.Place != b.Place {}
  lemma IsFine(a: Ball) requires Table.SaneBall(a) && Table.IsInPlay(a) ensures FrozenMeeting.Fine(a.Motion, a.Place) {}

  lemma ByOne(other: Ball, ball: Ball, boost: Boost, contact: Contact, balls: Balls)
    requires Table.AllSane(balls) && 0 <= boost.Factor <= 3 * Unit && contact.Kind == ContactKind.Ball && 0 <= contact.Other < contact.Ball < Table.Count && Table.IsInPlay(balls[contact.Ball]) && Table.IsInPlay(balls[contact.Other])
    requires other == balls[contact.Other] && ball == balls[contact.Ball] && Table.Apart(other.Place, ball.Place) && other.Place != ball.Place && FrozenMeeting.Fine(other.Motion, other.Place) && FrozenMeeting.Fine(ball.Motion, ball.Place)
    requires FrozenBounces.InBoost(contact.Other, other.Place) == Bounces.InBoost(contact.Other, other.Place) && FrozenBounces.InBoost(contact.Ball, ball.Place) == Bounces.InBoost(contact.Ball, ball.Place)
    requires var fast := if Vectors.IsZero(other.Motion.Velocity) then ball.Motion.Velocity else other.Motion.Velocity; Bounces.BoostFor(fast) == FrozenBounces.BoostFor(fast)
    ensures var power := FrozenMeeting.Power(other, ball, boost); 0 <= power.Factor <= 3 * Unit && (var (after, now) := Table.Resolve(balls, boost, contact); now == power && (after[contact.Other].Motion, after[contact.Ball].Motion) == FrozenMeeting.Meet(other, contact.Other, ball, contact.Ball, power))
  {
    var power := FrozenMeeting.Power(other, ball, boost);
    var apart := Vectors.Less(ball.Place, other.Place);
    SameBounces.SamePair(other.Motion, ball.Motion, apart, power.On && Bounces.InBoost(contact.Other, other.Place), power.On && Bounces.InBoost(contact.Ball, ball.Place), power.Factor);
    hide Bounces.Pair, Bounces.InBoost, Bounces.BoostFor, FrozenBounces.Pair, FrozenBounces.InBoost, FrozenBounces.BoostFor;
  }

  // The break's extra power: when it acts, on which ball, how much; and what two balls that touch do.
  lemma Meeting(balls: Balls, boost: Boost, contact: Contact)
    requires Table.AllSane(balls) && 0 <= boost.Factor <= 3 * Unit && contact.Kind == ContactKind.Ball && 0 <= contact.Other < contact.Ball < Table.Count && Table.IsInPlay(balls[contact.Ball]) && Table.IsInPlay(balls[contact.Other])
    requires Table.Apart(balls[contact.Other].Place, balls[contact.Ball].Place)
    ensures var other, ball := balls[contact.Other], balls[contact.Ball]; FrozenMeeting.Fine(other.Motion, other.Place) && FrozenMeeting.Fine(ball.Motion, ball.Place) && other.Place != ball.Place && (var power := FrozenMeeting.Power(other, ball, boost); 0 <= power.Factor <= 3 * Unit && (var (after, now) := Table.Resolve(balls, boost, contact); now == power && (after[contact.Other].Motion, after[contact.Ball].Motion) == FrozenMeeting.Meet(other, contact.Other, ball, contact.Ball, power)))
  {
    var other, ball := balls[contact.Other], balls[contact.Ball];
    TwoPlaces(other, ball);
    IsFine(other); IsFine(ball);
    hide *;
    reveal FrozenMeeting.Fine, Friction.Sound, FrozenFriction.Sound, Friction.SoundVelocity, FrozenFriction.SoundVelocity, Friction.FastestVelocity, FrozenFriction.FastestVelocity, Within, Table.AllSane;
    SameBounces.SameInBoost(contact.Other, other.Place); SameBounces.SameInBoost(contact.Ball, ball.Place);
    SameBounces.SameBoostFor(if Vectors.IsZero(other.Motion.Velocity) then ball.Motion.Velocity else other.Motion.Velocity);
    ByOne(other, ball, boost, contact, balls);
  }
}

// The length of a tick, and the controls' limits.
module SameControls {
  import Aiming
  import Controls
  import Placing
  import Strike
  import WholeShot
  import Z = FrozenControls

  lemma T39_TickAndControls()
    ensures WholeShot.TickTime == Z.TickTime
    ensures Aiming.FullPull == Z.LongestPull && Aiming.Radius == Controls.TipGap == Z.TipGap && Controls.CueLength == Z.CueLength && Controls.KeyPull == Z.KeyPull && Controls.RepeatAfter == Z.RepeatAfter
    ensures Controls.Reach == 2 * Z.MarkReach && Aiming.FurthestSpin == Z.MarkSquared / 4
    ensures Controls.TapDistance == Z.TapDistance && Controls.DecideDistance == Z.DecideDistance && Controls.SteadyDistance == Z.SteadyDistance && Controls.LeastPull == Z.LeastPull
    ensures Controls.BreakLine == Placing.BreakLine == Z.BreakLine && Controls.MostAngle == Z.FastestStep
    ensures Aiming.BreakStretch == Strike.BreakStretch == Z.BreakStretch && Strike.FullPower == Z.FullPower && Strike.BreakSpread == Z.BreakSpread && Aiming.NextTo == Z.NextTo
  {}
}
