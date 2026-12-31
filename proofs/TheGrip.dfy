include "RulesOfTheControls.dfy"

// T44: what each hand and key does to the cue, the pull, the spin mark and the balls, written out in full. How far the cue turns is in
// TheHand.dfy. A place is in 65536ths of a pixel, the spin mark in half pixels.
module TheGrip {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Controls
  import opened RulesOfTheControls
  import BallSet
  import PoolRules
  import Table
  import Vectors

  const PX := 65536
  const FULL := 120 * PX

  // ---- what a hand takes hold of as it goes down ----

  function HoldOf(grip: Grip, i: Input, was: Vec, pull: int32, ball: int32, pocket: int32): Hold { Hold(grip, i.Hand, i.With == HandKind.Finger, PlaceOf(i), Vec(0, 0), was, pull, false, ball, pocket) }
  predicate NobodyHolds(h: Hold) { h.Grip == Grip.None }
  predicate NoHandHolds(s: ControlState) { NobodyHolds(s.OnAim) && NobodyHolds(s.OnPull) && NobodyHolds(s.OnMark) && NobodyHolds(s.OnBall) && NobodyHolds(s.OnTouch) }
  predicate MayStrike(s: ControlState, l: Lineup, b: Balls, ball: int) { 0 <= ball < 16 && ball != s.Ball && l.AnyBall && Table.IsInPlay(b[ball]) && NoHandHolds(s) }
  predicate MayMove(s: ControlState, l: Lineup, ball: int32) { 0 <= ball < 16 && BallSet.Has(l.Movable, ball) && !s.Pulled && NoHandHolds(s) }
  // The cue at rest again, when a hand takes hold of it to aim it and no hand holds the pull.
  function Rested(s: ControlState): ControlState { s.(Pull := 0, Pulled := false, OnPull := NoHold(), Turning := 0) }
  function RestedUnlessHeld(s: ControlState): ControlState { if s.Pulled && NobodyHolds(s.OnPull) then Rested(s) else s }
  function Lifted(s: ControlState, b: Balls, i: Input): ControlState requires 0 <= i.Ball < 16
  {
    var place := if Table.IsInPlay(b[i.Ball]) then b[i.Ball].Place else PlaceOf(i.(X := i.BallX, Y := i.BallY));
    s.(Carried := i.Ball, CarriedAt := place, Turning := 0, OnBall := HoldOf(Grip.Carry, i, place, 0, -1, -1))
  }

  // Nothing at all happens to a hand that goes down between shots, while a ball is carried, or while it holds something already.
  ghost predicate MayTake(s: ControlState, i: Input) { s.Stage == ControlStage.Aiming && s.Carried == NoBall && !IsBusy(s, i.Hand) }
  lemma T44_TakesNothing(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && !MayTake(s, i) ensures Next(s, l, b, i) == (s, Controls.Nothing()) { NothingNews(s, l, b); }

  // On the spin ball: the mouse puts the mark at the pointer and holds it, a finger takes hold of it where it is, and a double tap puts
  // it in the centre.
  lemma T44_OnTheSpinBall(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && MayTake(s, i) && i.On == Spot.SpinBall
    ensures Next(s, l, b, i).1 == Controls.Nothing()
    ensures var n := Next(s, l, b, i).0;
      (!NobodyHolds(s.OnMark) ==> n == s)
      && (NobodyHolds(s.OnMark) && i.With == HandKind.Finger ==> n == if i.Again then s.(Mark := Vec(0, 0)) else s.(OnMark := HoldOf(Grip.Spin, i, s.Mark, 0, -1, -1)))
      && (NobodyHolds(s.OnMark) && i.With != HandKind.Finger ==> n == s.(OnMark := HoldOf(Grip.Spin, i, s.Mark, 0, -1, -1), Mark := n.Mark) && MarkIs(n.Mark, 2 * (PlaceOf(i).X / PX), 2 * (PlaceOf(i).Y / PX)))
  { NothingNews(s, l, b); var m := Controls.Doubled(PlaceOf(i)); ReachedIs(m); hide Reached, MarkIs; }
  // On the power bar: a finger holds the pull from where it is.
  lemma T44_OnThePowerBar(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && MayTake(s, i) && i.On == Spot.PowerBar
    ensures Next(s, l, b, i) == (if i.With == HandKind.Finger && s.Ball != NoBall && NobodyHolds(s.OnPull) then s.(Pulled := true, OnPull := HoldOf(Grip.Bar, i, s.Cue, s.Pull, -1, -1)) else s, Controls.Nothing())
  { NothingNews(s, l, b); }
  // The left button: on the cue it aims it. On a ball it puts the cue there, if the ball may be struck, and lifts it, if it may be moved;
  // or else it calls the pocket it is on.
  lemma T44_LeftButton(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && MayTake(s, i) && i.With == HandKind.Left && i.On != Spot.SpinBall && i.On != Spot.PowerBar
    ensures var n := Next(s, l, b, i); if i.On == Spot.Cue then n == (if s.Ball == NoBall || !NobodyHolds(s.OnAim) then s else RestedUnlessHeld(s).(OnAim := HoldOf(Grip.Point, i, s.Cue, 0, -1, i.Pocket)), Controls.Nothing())
      else var on := if MayStrike(s, l, b, i.Ball) then CueOn(s, l, b, i.Ball) else s;
        if MayMove(on, l, i.Ball) then n == (Lifted(on, b, i), Controls.Nothing()) else n == (on, Called(s, l, i.Pocket))
  { NothingNews(s, l, b); hide FirstCue; }
  // The cue on another ball: laid by the game's own rule, with nothing pulled. The spin mark stays.
  function CueOn(s: ControlState, l: Lineup, b: Balls, ball: int): ControlState requires Ready(b) && 0 <= ball < 16 && Table.IsInPlay(b[ball])
  { s.(Stage := ControlStage.Aiming, Ball := ball, Place := b[ball].Place, Cue := FirstCue(l, b, ball), Pull := 0, Pulled := false, Carried := NoBall, OnAim := NoHold(), OnPull := NoHold(), OnMark := NoHold(), OnBall := NoHold(), OnTouch := NoHold(), Turning := 0) }
  function Called(s: ControlState, l: Lineup, pocket: int32): Sent { if l.Calls && 0 <= pocket < 6 then Controls.Nothing().(Kind := SentKind.CallPocket, Shot := s.Shot, Pocket := pocket) else Controls.Nothing() }
  // The right button: on the cue it pulls it. On another ball it points the cue at that (TheHand.T44_PointsAtABall says how).
  lemma T44_RightButton(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && MayTake(s, i) && i.With == HandKind.Right && i.On != Spot.SpinBall && i.On != Spot.PowerBar
    ensures var n := Next(s, l, b, i).0; Next(s, l, b, i).1 == Controls.Nothing() && if s.Ball == NoBall then n == s
      else if i.On == Spot.Cue then n == if NobodyHolds(s.OnPull) then s.(Pulled := true, OnPull := HoldOf(Grip.Pull, i, s.Cue, s.Pull, -1, -1)) else s
      else if 0 <= i.Ball < 16 && i.Ball != s.Ball && Table.IsInPlay(b[i.Ball]) && NobodyHolds(s.OnAim) then n == RestedUnlessHeld(s).(Cue := n.Cue) else n == s
  { NothingNews(s, l, b); hide CueAlong; }
  // A finger: it lifts the ball the cue is on, or one in a pocket, if that may be moved. On the cue it waits to see which way it goes.
  // Anywhere else it turns the cue; and a second one can only tap.
  lemma T44_Finger(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Press && MayTake(s, i) && i.With == HandKind.Finger && i.On != Spot.SpinBall && i.On != Spot.PowerBar
    ensures Next(s, l, b, i).1 == Controls.Nothing()
    ensures var n := Next(s, l, b, i).0;
      if MayMove(s, l, i.Ball) && (i.Ball == s.Ball || !Table.IsInPlay(b[i.Ball])) then n == Lifted(s, b, i)
      else if i.On == Spot.Cue && s.Ball != NoBall && NobodyHolds(s.OnTouch) then n == s.(OnTouch := HoldOf(Grip.OnCue, i, s.Cue, 0, -1, i.Pocket))
      else if s.Ball != NoBall && NobodyHolds(s.OnAim) then n == RestedUnlessHeld(s).(OnAim := HoldOf(Grip.Turn, i, s.Cue, 0, i.Ball, i.Pocket).(Last := Vectors.Less(PlaceOf(i), s.Place)))
      else n == if NobodyHolds(s.OnTouch) then s.(OnTouch := HoldOf(Grip.Tap, i, s.Cue, 0, i.Ball, i.Pocket)) else s
  { NothingNews(s, l, b); }

  // ---- what it does as it moves ----

  // What it holds stays held, from the place it was taken at. It counts as moved once a finger has been more than 8 px away, or the
  // mouse has been anywhere else at all.
  function Moved(h: Hold, at: Vec): Hold requires Near(at) && Near(h.From) { h.(Moved := h.Moved || if h.Finger then Vectors.Length(Vectors.Less(at, h.From)) > 8 * PX else at != h.From) }
  lemma T44_StaysHeld(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag
    ensures var n := Next(s, l, b, i).0;
      (Has(s.OnAim, i.Hand) ==> n.OnAim == Moved(s.OnAim, PlaceOf(i)).(Last := n.OnAim.Last))
      && (Has(s.OnPull, i.Hand) ==> n.OnPull == Moved(s.OnPull, PlaceOf(i)))
      && (Has(s.OnMark, i.Hand) ==> n.OnMark == Moved(s.OnMark, PlaceOf(i)))
      && (Has(s.OnBall, i.Hand) ==> n.OnBall == Moved(s.OnBall, PlaceOf(i)))
  { NothingNews(s, l, b); hide PullTo, BarPull, Reached, CueAlong, Swept, Controls.Carry; }

  // The pull: as far as the hand has gone along the cue, a finger's a quarter more; or 12 px for each 11 of the power bar. From none to
  // 120 px.
  function Full(pull: int): int { if pull < 0 then 0 else if pull > FULL then FULL else pull }
  function GoneAlong(from: Vec, at: Vec, cue: Vec): int { Cut((at.X - from.X) * cue.X + (at.Y - from.Y) * cue.Y, 150 * PX) }
  function PulledTo(h: Hold, at: Vec, cue: Vec): int { if h.Grip == Grip.Bar then Full(h.Pull + Cut((at.Y - h.From.Y) * 12, 11)) else if h.Finger then Full(Cut(GoneAlong(h.From, at, cue) * 5, 4)) else Full(GoneAlong(h.From, at, cue)) }
  lemma T44_PullsWithTheHand(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnPull, i.Hand)
    ensures Next(s, l, b, i).0.Pull == PulledTo(s.OnPull, PlaceOf(i), s.Cue)
  { NothingNews(s, l, b); if s.OnPull.Grip == Grip.Bar { BarPullIs(s.OnPull, PlaceOf(i)); } else { PullIs(s.OnPull, PlaceOf(i), s.Cue); } hide PullTo, BarPull, GoneAlong, Vectors.Length; }
  lemma BarPullIs(h: Hold, at: Vec) requires Near(at) && Near(h.From) && 0 <= h.Pull <= FULL ensures BarPull(h, at) == Full(h.Pull + Cut((at.Y - h.From.Y) * 12, 11)) {}
  lemma PullIs(h: Hold, at: Vec, cue: Vec) requires IsCue(cue) && Near(at) && Near(h.From) ensures PullTo(h, at, cue) == Full(if h.Finger then Cut(GoneAlong(h.From, at, cue) * 5, 4) else GoneAlong(h.From, at, cue))
  {
    CueWithin(cue); var way := Vectors.Less(at, h.From);
    var d := Controls.Dot(way, cue);
    assert d == (at.X - h.From.X) * cue.X + (at.Y - h.From.Y) * cue.Y;
  }

  // The spin mark: at the pointer, or half as far as the finger has gone; but never out of its circle, 13 px in radius. Outside that it
  // is where the line from the centre crosses the edge, each side cut to whole pixels.
  ghost predicate CutTo(mark: int, part: int, square: int) { mark % 2 == 0 && (part >= 0 ==> mark >= 0) && (part <= 0 ==> mark <= 0) && mark * mark * square <= 26 * 26 * (part * part) < (Size(mark) + 2) * (Size(mark) + 2) * square }
  ghost predicate MarkIs(mark: Vec, x: int, y: int) { var square := x * x + y * y; if square <= 26 * 26 then mark.X == x && mark.Y == y else CutTo(mark.X, x, square) && CutTo(mark.Y, y, square) }
  lemma T44_MarksWithTheHand(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnMark, i.Hand)
    ensures var at, h := PlaceOf(i), s.OnMark; if h.Finger then MarkIs(Next(s, l, b, i).0.Mark, h.Was.X + at.X / PX - h.From.X / PX, h.Was.Y + at.Y / PX - h.From.Y / PX) else MarkIs(Next(s, l, b, i).0.Mark, 2 * (at.X / PX), 2 * (at.Y / PX))
  { NothingNews(s, l, b); var at, h := PlaceOf(i), s.OnMark; ReachedIs(if h.Finger then Controls.HalfWay(h, at) else Controls.Doubled(at)); hide Reached, MarkIs, Vectors.Length; }
  lemma ReachedIs(m: Vec) requires NearMark(m) ensures MarkIs(Reached(m), m.X, m.Y)
  {
    ProductWithin(m.X, m.X, 0x4000, 0x4000); ProductWithin(m.Y, m.Y, 0x4000, 0x4000);
    var square := m.X * m.X + m.Y * m.Y;
    if square > 676 { FirstBound(m.X, m.Y, square); FirstBound(m.Y, m.X, square); AtEdgeIs(m.X, m.Y, square, 13); AtEdgeIs(m.Y, m.X, square, 13); hide Controls.AtEdge, CutTo; }
  }
  lemma AtEdgeIs(part: int32, other: int, square: int64, most: int32)
    requires Within(part, 0x4000) && 676 < square <= 0x2000_0000 && 0 <= most <= 13 && square == part * part + other * other && 676 * (part * part) < (2 * most + 2) * (2 * most + 2) * square
    ensures CutTo(Controls.AtEdge(part, square, most), part, square)
    decreases most
  {
    ProductWithin(part, part, 0x4000, 0x4000); ProductWithin(4 * most * most, square, 676, 0x2000_0000);
    assert 26 * 26 * part * part == 676 * (part * part);
    var r := Controls.AtEdge(part, square, most);
    if most == 0 { }
    else if 4 * most * most * square <= 676 * (part * part) {
      assert r == if part < 0 then -2 * most else 2 * most;
      assert (2 * most) * (2 * most) == 4 * most * most && (-2 * most) * (-2 * most) == 4 * most * most;
    } else {
      assert (2 * (most - 1) + 2) * (2 * (most - 1) + 2) == 4 * most * most;
      AtEdgeIs(part, other, square, most - 1);
      assert r == Controls.AtEdge(part, square, most - 1);
    }
  }
  // At first it is inside the bound: the whole reach is no less than any part.
  lemma FirstBound(part: int, other: int, square: int) requires square == part * part + other * other && square > 0 ensures 676 * (part * part) < 28 * 28 * square { assert other * other >= 0 && part * part >= 0; }

  // A finger on the cue: under 6 px it waits. Then it pulls the cue if it has gone at least as far along it as across, or else turns it;
  // if another hand is doing that already, it can only tap.
  function Positive(v: int): int { if v < 0 then -v else v }
  lemma T44_Decides(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnTouch, i.Hand)
    ensures var n, at := Next(s, l, b, i).0, PlaceOf(i); var h := Moved(s.OnTouch, at); var way, cue := Vectors.Less(at, h.From), s.Cue;
      if h.Grip != Grip.OnCue || Vectors.Length(way) < 6 * PX then n == s.(OnTouch := h)
      else if Positive(way.X * cue.X + way.Y * cue.Y) >= Positive(way.X * cue.Y - way.Y * cue.X) then
        n == if NobodyHolds(s.OnPull) then s.(OnTouch := NoHold(), Pulled := true, OnPull := h.(Grip := Grip.Pull, Pull := 0), Pull := PulledTo(h.(Grip := Grip.Pull, Pull := 0), at, cue)) else s.(OnTouch := h.(Grip := Grip.Tap))
      else if NobodyHolds(s.OnAim) then n == RestedUnlessHeld(s.(OnTouch := NoHold())).(OnAim := n.OnAim, Cue := n.Cue) && n.OnAim == h.(Grip := Grip.Turn, Was := cue, Last := n.OnAim.Last)
      else n == s.(OnTouch := h.(Grip := Grip.Tap))
  {
    NothingNews(s, l, b);
    var at := PlaceOf(i); var h := Moved(s.OnTouch, at); var way := Vectors.Less(at, h.From);
    PullIs(h, at, s.Cue); PullIs(h.(Grip := Grip.Pull, Pull := 0), at, s.Cue);
    assert GoesAlong(way, s.Cue) == (Positive(way.X * s.Cue.X + way.Y * s.Cue.Y) >= Positive(way.X * s.Cue.Y - way.Y * s.Cue.X)) by { reveal GoesAlong(); CueWithin(s.Cue); }
    hide PullTo, GoneAlong, Swept, Vectors.Length, Positive;
  }

  // ---- and as it comes up ----

  // A cue that is let go of strikes (T44_StrikeSent), unless a finger has pulled it less than 4 px: then it goes back. A ball is put
  // down (T44_BallSent), or goes back. A hand that never moved was a tap: it puts the cue on the ball, or calls the pocket.
  function Tapped(s: ControlState, l: Lineup, b: Balls, h: Hold): (ControlState, Sent) requires Ready(b) { if h.Moved then (s, Controls.Nothing()) else if MayStrike(s, l, b, h.Ball) then (CueOn(s, l, b, h.Ball), Controls.Nothing()) else (s, Called(s, l, h.Pocket)) }
  lemma T44_LetsGo(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Release
    ensures var n := Next(s, l, b, i);
      (!IsBusy(s, i.Hand) ==> n == (s, Controls.Nothing()))
      && (Has(s.OnAim, i.Hand) ==> n == Tapped(s.(OnAim := NoHold()), l, b, s.OnAim))
      && (Has(s.OnTouch, i.Hand) ==> n == Tapped(s.(OnTouch := NoHold()), l, b, s.OnTouch))
      && (Has(s.OnMark, i.Hand) ==> n == (s.(OnMark := NoHold()), Controls.Nothing()))
      && (Has(s.OnPull, i.Hand) && n.1.Kind != SentKind.Strike ==> n == (Rested(s), Controls.Nothing()))
      && (Has(s.OnBall, i.Hand) && n.1.Kind != SentKind.PlaceBall ==> n == (s.(OnBall := NoHold(), Carried := NoBall), Controls.Nothing()))
      && (Has(s.OnBall, i.Hand) && n.1.Kind == SentKind.PlaceBall ==> n.0 == s.(OnBall := NoHold(), Stage := ControlStage.Placed))
      && (n.1.Kind == SentKind.Strike ==> n.0 == Rested(s).(Stage := ControlStage.Struck, OnAim := NoHold(), OnMark := NoHold(), OnTouch := NoHold(), OnBall := NoHold()))
  { NothingNews(s, l, b); hide FirstCue, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, Placing.IsAllowed; }

  // ---- the keys that pull ----

  // The down arrow pulls the cue 2 px further, up to 120; the up arrow lets it 2 px forward, and at the last of it takes the shot back.
  // They go on as the key repeats. A key that was down before the shot does nothing, nor does any while a ball is carried.
  ghost predicate KeyWorks(s: ControlState, key: int32) { CueLies(s) && key !in s.Stale }
  function Pressed(s: ControlState, key: int32): ControlState { s.(Down := s.Down + {key}) }
  lemma T44_KeysPull(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.KeyDown
    ensures var n, d := Next(s, l, b, i).0, Pressed(s, KeyNumber(i.Key));
      if !KeyWorks(s, KeyNumber(i.Key)) then n == d
      else if i.Key == ControlKey.Down then n == if s.Pull + PX < FULL then d.(Pulled := true, Pull := Full(s.Pull + 2 * PX)) else d
      else if i.Key == ControlKey.Up then n == if !s.Pulled then d else if s.Pull <= 2 * PX then Rested(d) else d.(Pull := s.Pull - 2 * PX)
      else if i.Key == ControlKey.Shoot then Next(s, l, b, i).1.Kind != SentKind.Strike ==> n == if 4 in s.Down || !s.Pulled || s.Pull == 0 then d else Rested(d)
      else if i.Key == ControlKey.Left || i.Key == ControlKey.Right then (KeyNumber(i.Key) in s.Down ==> n == d) && (KeyNumber(i.Key) !in s.Down && s.Pulled ==> n == Rested(d))
      else n == Rested(d)
  { NothingNews(s, l, b); hide TurnedBy, Angle, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled; }
  function KeyNumber(k: ControlKey): int32 { match k case Left => 0 case Right => 1 case Up => 2 case Down => 3 case Shoot => 4 case _ => 5 }

  // ---- before the first shot ----

  lemma T44_AtFirst() ensures var none := Hold(Grip.None, 0, false, Vec(0, 0), Vec(0, 0), Vec(0, 0), 0, false, -1, -1);
      Controls.Start() == ControlState(ControlStage.Off, 0, -1, Vec(0, 0), Vec(-150 * PX, 0), 0, false, Vec(0, 0), -1, Vec(0, 0), none, none, none, none, none, {}, {}, 0, false, 0, CueView(0, -1, Vec(-150 * PX, 0), 0, Vec(0, 0)))
  {}
}
