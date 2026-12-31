include "Kernel.dfy"
include "Movement.dfy"

// T44 and T29's sending: the controls are the player's own. Each theorem is about Controls.Next, whatever the controls' state, the
// table and the input: so about every run of them.
module RulesOfTheControls {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Controls
  import Aiming
  import BallSet
  import Placing
  import Pockets
  import PoolRules
  import Table
  import Vectors
  import WholeShot

  // What a screen shows of the controls.
  predicate SameShown(a: ControlState, b: ControlState)
  {
    a.Ball == b.Ball && a.Place == b.Place && a.Cue == b.Cue && a.Pull == b.Pull && a.Pulled == b.Pulled && a.Mark == b.Mark && a.Carried == b.Carried && a.CarriedAt == b.CarriedAt
  }
  // The shot they are lining up goes on, and the ball to strike is where it was.
  predicate GoesOn(s: ControlState, l: Lineup, b: Balls)
  {
    s.Stage != ControlStage.Off && l.Shot == s.Shot && (s.Stage == ControlStage.Struck || (NoBall <= s.Ball < Table.Count && BallToStrike(s.Ball, l, b) == s.Ball && (s.Ball == NoBall || b[s.Ball].Place == s.Place)))
  }
  lemma NothingNews(s: ControlState, l: Lineup, b: Balls) requires Sane(s) && Ready(b) && GoesOn(s, l, b) ensures Follow(s, l, b) == s {}
  function KeyOf(turning: int): int { if turning < 0 then 0 else 1 }

  // ---- only the player's own hand ----

  // Letting go of a key, losing the keyboard and telling the other screens move nothing. Time only does while an arrow key is
  // down that was pressed in this shot (T44_KeyIsDown), and nothing is pulled or carried; and then only the cue turns.
  lemma T44_OnlyTheHand(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b)
    ensures i.Kind == InputKind.KeyUp || i.Kind == InputKind.LoseKeys || i.Kind == InputKind.Tell || (i.Kind == InputKind.Tick && (s.Turning == 0 || s.Pulled || s.Carried != NoBall))
      ==> SameShown(Next(s, l, b, i).0, s)
    ensures i.Kind == InputKind.Tick ==> Next(s, l, b, i).0 == s.(Cue := Next(s, l, b, i).0.Cue)
  { NothingNews(s, l, b); hide TurnedBy, Angle; }

  // The key that turns the cue is down, and went down in this shot.
  ghost predicate KeyIsDown(s: ControlState) { s.Turning != 0 ==> KeyOf(s.Turning) in s.Down && KeyOf(s.Turning) !in s.Stale }
  lemma T44_KeyIsDown(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && KeyIsDown(s)
    ensures KeyIsDown(Next(s, l, b, i).0)
  {
    var now := Follow(s, l, b);
    TurnsNoMore(s, l, b);
    if i.Kind == InputKind.Press { PressTurnsNoMore(now, l, b, i); }
    else if i.Kind == InputKind.Drag { DragTurnsNoMore(now, l, i.Hand, PlaceOf(i)); }
    else if i.Kind == InputKind.Release { ReleaseTurnsNoMore(now, l, b, i.Hand); }
    else if i.Kind == InputKind.KeyDown { KeyDownTurns(now, b, i); }
    else { hide TurnedBy, Angle, FirstCue; }
  }
  // It may stop the cue's turning, and starts none.
  ghost predicate NoNewTurning(n: ControlState, s: ControlState) { (n.Turning == 0 || n.Turning == s.Turning) && n.Down == s.Down && n.Stale == s.Stale }
  lemma TurnsNoMore(s: ControlState, l: Lineup, b: Balls) requires Sane(s) && Ready(b) && KeyIsDown(s) ensures KeyIsDown(Follow(s, l, b)) { hide FirstCue; }
  lemma PressTurnsNoMore(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) ensures NoNewTurning(Controls.Press(s, l, b, i).0, s) { hide CueAlong, Reached, FirstCue; }
  lemma DragTurnsNoMore(s: ControlState, l: Lineup, hand: int32, at: Vec) requires Sane(s) && Near(at) ensures NoNewTurning(Controls.Drag(s, l, hand, at), s) { hide CueAlong, Reached, Swept, PullTo, BarPull, Controls.Carry; }
  lemma ReleaseTurnsNoMore(s: ControlState, l: Lineup, b: Balls, hand: int32) requires Sane(s) && Ready(b) ensures NoNewTurning(Controls.Release(s, l, b, hand).0, s) { hide TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, FirstCue, Placing.IsAllowed; }
  lemma KeyDownTurns(s: ControlState, b: Balls, i: Input) requires Sane(s) && Ready(b) && KeyIsDown(s) ensures KeyIsDown(Controls.KeyDown(s, b, i).0) { hide TurnedBy, Angle, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled; }

  // The server's answer moves nothing the player holds: it only comes to a ball that was put down, or a shot that was struck.
  lemma T44_Answers(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Answer
    ensures s.Stage == ControlStage.Aiming ==> Next(s, l, b, i).0 == s
    ensures s.Stage == ControlStage.Placed ==> Next(s, l, b, i).0 == s.(Stage := ControlStage.Aiming, Carried := NoBall)
    ensures s.Stage == ControlStage.Struck ==> LaidAfresh(Next(s, l, b, i).0, l, b)
    ensures Next(s, l, b, i).1 == Controls.Nothing()
  { NothingNews(s, l, b); hide FirstCue; }

  // ---- each hand what it took hold of, and nothing else ----

  lemma T44_DragsItsOwn(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag
    ensures var n := Next(s, l, b, i).0;
      (!IsBusy(s, i.Hand) ==> n == s)
      && (Has(s.OnAim, i.Hand) ==> n == s.(Cue := n.Cue, OnAim := n.OnAim))
      && (Has(s.OnPull, i.Hand) ==> n == s.(Pull := n.Pull, OnPull := n.OnPull))
      && (Has(s.OnMark, i.Hand) ==> n == s.(Mark := n.Mark, OnMark := n.OnMark))
      && (Has(s.OnBall, i.Hand) ==> n == s.(CarriedAt := n.CarriedAt, OnBall := n.OnBall))
    ensures Next(s, l, b, i).1 == Controls.Nothing()
  { NothingNews(s, l, b); hide PullTo, BarPull, Reached, CueAlong, Swept, Controls.Carry; }

  // A carried ball goes just as far as the hand does, but for a break no further than a hair short of the line.
  lemma T44_AsFarAsTheHand(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.Drag && Has(s.OnBall, i.Hand)
    ensures var n, at := Next(s, l, b, i).0, PlaceOf(i);
      n.CarriedAt.Y - s.OnBall.Was.Y == at.Y - s.OnBall.From.Y
      && (!l.BehindLine || s.OnBall.Was.X + at.X - s.OnBall.From.X < 154 * Unit ==> n.CarriedAt.X - s.OnBall.Was.X == at.X - s.OnBall.From.X)
      && (l.BehindLine && s.OnBall.Was.X + at.X - s.OnBall.From.X >= 154 * Unit ==> n.CarriedAt.X == 154 * Unit - 1)
      && n.OnBall.From == s.OnBall.From && n.OnBall.Was == s.OnBall.Was
  { NothingNews(s, l, b); }

  // ---- the game lays the cue only when it should ----

  // As the game lays it: on the ball to strike, by the stated rule, nothing pulled, held or carried.
  ghost predicate Lies(s: ControlState, l: Lineup, b: Balls) requires Ready(b)
  {
    Untouched(s) && s.Carried == NoBall && s.Stage == ControlStage.Aiming && s.Shot == l.Shot
    && (s.Ball == NoBall || (0 <= s.Ball < Table.Count && Table.IsInPlay(b[s.Ball]) && s.Place == b[s.Ball].Place && s.Cue == FirstCue(l, b, s.Ball)))
    && (!l.AnyBall ==> s.Ball == NoBall || s.Ball == PoolRules.CueBall)
  }
  ghost predicate LaidAfresh(s: ControlState, l: Lineup, b: Balls) requires Ready(b) { Lies(s, l, b) && s.Mark == Vec(0, 0) }

  // News of the table changes the controls only when the shot stops being theirs, one becomes theirs (or they sit down to one), or
  // the ball to strike is placed or changed.
  lemma T44_TheGameLaysTheCue(s: ControlState, l: Lineup, b: Balls)
    requires Sane(s) && Ready(b)
    ensures var n := Follow(s, l, b);
      (l.Shot == 0 ==> n.Stage == ControlStage.Off && Untouched(n) && n.Carried == NoBall)
      && (l.Shot != 0 && l.Shot != s.Shot ==> LaidAfresh(n, l, b) && n.Told == NoView() && n.Stale == s.Down)
      && (l.Shot != 0 && l.Shot == s.Shot && !GoesOn(s, l, b) ==> Lies(n, l, b) && n.Mark == s.Mark)
      && (l.Shot != 0 && GoesOn(s, l, b) ==> n == s)
  { hide FirstCue; }

  // ---- losing the shot, or a touch ----

  // The shot stops being theirs: whatever they held goes back, and nothing comes of it, whatever happens next.
  lemma T44_ShotLost(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && l.Shot == 0
    ensures Next(s, l, b, i).1 == Controls.Nothing() && Next(s, l, b, i).0.Stage == ControlStage.Off && Untouched(Next(s, l, b, i).0) && Next(s, l, b, i).0.Carried == NoBall
  {}

  lemma NothingToLetGo(s: ControlState, l: Lineup, b: Balls, hand: int32) requires Sane(s) && Ready(b) && Untouched(s) ensures Controls.Release(s, l, b, hand) == (s, Controls.Nothing()) {}
  lemma KeyDownKinds(s: ControlState, b: Balls, i: Input) requires Sane(s) && Ready(b) ensures Controls.KeyDown(s, b, i).1.Kind == SentKind.Nothing || Controls.KeyDown(s, b, i).1.Kind == SentKind.Strike { hide TurnedBy, Angle, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled; }

  // Another shot becomes theirs: what they held for the last one doesn't strike or place a ball in it.
  lemma T44_AnotherShot(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && l.Shot != 0 && l.Shot != s.Shot
    ensures Next(s, l, b, i).1.Kind in {SentKind.Nothing, SentKind.CallPocket, SentKind.Show} && (Next(s, l, b, i).1.Kind == SentKind.CallPocket ==> i.Kind == InputKind.Press)
  {
    T44_TheGameLaysTheCue(s, l, b);
    var now := Follow(s, l, b);
    if i.Kind == InputKind.Press { PressSends(now, l, b, i); }
    else if i.Kind == InputKind.Release { NothingToLetGo(now, l, b, i.Hand); }
    else if i.Kind == InputKind.KeyDown { KeyDownSends(now, b, i); KeyDownKinds(now, b, i); }
    hide TurnedBy, Angle, FirstCue, Follow, Controls.Press, Controls.Drag, Controls.Release, Controls.KeyDown, TipOf, Aiming.Ahead, Aiming.IsPulled, Lies, SpinOf;
  }

  lemma T44_TouchTaken(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b) && i.Kind == InputKind.TakeAway
    ensures var n := Next(s, l, b, i).0;
      !IsBusy(n, i.Hand)
      && (!IsBusy(s, i.Hand) ==> n == s)
      && (Has(s.OnAim, i.Hand) ==> n == s.(OnAim := NoHold(), Cue := s.OnAim.Was))
      && (Has(s.OnPull, i.Hand) ==> n == s.(OnPull := NoHold(), Pull := 0, Pulled := false, Turning := 0))
      && (Has(s.OnMark, i.Hand) ==> n == s.(OnMark := NoHold(), Mark := s.OnMark.Was))
      && (Has(s.OnBall, i.Hand) ==> n == s.(OnBall := NoHold(), Carried := NoBall))
      && (Has(s.OnTouch, i.Hand) ==> n == s.(OnTouch := NoHold()))
    ensures Next(s, l, b, i).1 == Controls.Nothing()
  { NothingNews(s, l, b); }

  // ---- sent when, and only when, it is made, and as shown ----

  // Letting go of a pulled cue, or a fresh press of the space bar.
  ghost predicate LetsFly(s: ControlState, i: Input)
  {
    s.Stage == ControlStage.Aiming && s.Carried == NoBall && s.Ball != NoBall && s.Pulled
    && ((i.Kind == InputKind.Release && Has(s.OnPull, i.Hand) && !(s.OnPull.Finger && s.Pull < 4 * Unit))
      || (i.Kind == InputKind.KeyDown && i.Key == ControlKey.Shoot && 4 !in s.Down && 4 !in s.Stale && s.Pull != 0))
  }

  lemma T44_StrikeSent(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b)
    ensures Next(s, l, b, i).1.Kind == SentKind.Strike <==> LetsFly(s, i) && Aiming.IsPulled(TipOf(s.Cue, s.Pull))
    ensures Next(s, l, b, i).1.Kind == SentKind.Strike ==>
      Next(s, l, b, i).1 == Controls.Nothing().(Kind := SentKind.Strike, Shot := s.Shot, Ball := s.Ball, At := TipOf(s.Cue, s.Pull), Spin := SpinOf(s.Mark), Hint := Aiming.Ahead(b, s.Ball, TipOf(s.Cue, s.Pull)).Ball)
      && Next(s, l, b, i).0.Stage == ControlStage.Struck
  {
    NothingNews(s, l, b);
    if i.Kind == InputKind.Press { PressSends(s, l, b, i); }
    else if i.Kind == InputKind.Release { ReleaseSends(s, l, b, i.Hand); }
    else if i.Kind == InputKind.KeyDown { KeyDownSends(s, b, i); }
    else { hide TurnedBy, Angle, FirstCue, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, Controls.Drag; }
  }
  function AsShown(s: ControlState, b: Balls): Sent requires Sane(s) && Ready(b) && s.Ball != NoBall
  {
    Controls.Nothing().(Kind := SentKind.Strike, Shot := s.Shot, Ball := s.Ball, At := TipOf(s.Cue, s.Pull), Spin := SpinOf(s.Mark), Hint := Aiming.Ahead(b, s.Ball, TipOf(s.Cue, s.Pull)).Ball)
  }
  lemma PressSends(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) ensures Controls.Press(s, l, b, i).1.Kind == SentKind.Nothing || Controls.Press(s, l, b, i).1.Kind == SentKind.CallPocket { hide CueAlong, Reached, FirstCue; }
  lemma ReleaseSends(s: ControlState, l: Lineup, b: Balls, hand: int32) requires Sane(s) && Ready(b)
    ensures var r := Controls.Release(s, l, b, hand);
      (r.1.Kind == SentKind.Strike <==> Has(s.OnPull, hand) && !(s.OnPull.Finger && s.Pull < 4 * Unit) && Aiming.IsPulled(TipOf(s.Cue, s.Pull)))
      && (r.1.Kind == SentKind.Strike ==> r.1 == AsShown(s, b) && r.0.Stage == ControlStage.Struck)
  { hide TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, FirstCue, Placing.IsAllowed; }
  lemma KeyDownSends(s: ControlState, b: Balls, i: Input) requires Sane(s) && Ready(b)
    ensures var r := Controls.KeyDown(s, b, i);
      (r.1.Kind == SentKind.Strike <==> i.Key == ControlKey.Shoot && 4 !in s.Down && 4 !in s.Stale && CueLies(s) && s.Pulled && s.Pull != 0 && Aiming.IsPulled(TipOf(s.Cue, s.Pull)))
      && (r.1.Kind == SentKind.Strike ==> r.1 == AsShown(s, b) && r.0.Stage == ControlStage.Struck)
  { hide TurnedBy, Angle, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled; }

  // A ball is put down by the hand that carried it: if it was moved, and may go there.
  lemma T44_BallSent(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b)
    ensures Next(s, l, b, i).1.Kind == SentKind.PlaceBall <==>
      i.Kind == InputKind.Release && Has(s.OnBall, i.Hand) && s.OnBall.Moved && s.CarriedAt != s.OnBall.Was && BallSet.Has(l.Movable, s.Carried) && Placing.IsAllowed(b, s.Carried, s.CarriedAt, l.BehindLine)
    ensures Next(s, l, b, i).1.Kind == SentKind.PlaceBall ==>
      Next(s, l, b, i).1 == Controls.Nothing().(Kind := SentKind.PlaceBall, Shot := s.Shot, Ball := s.Carried, At := s.CarriedAt) && Next(s, l, b, i).0.Stage == ControlStage.Placed
  { NothingNews(s, l, b); hide TurnedBy, Angle, CueAlong, Swept, PullTo, BarPull, Reached, Controls.Carry, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, FirstCue, Placing.IsAllowed; }

  // A pocket is called by the mouse's left button on it, or by a tap of a finger; and only if one is to be.
  lemma T44_PocketCalled(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && GoesOn(s, l, b)
    ensures Next(s, l, b, i).1.Kind == SentKind.CallPocket ==>
      Next(s, l, b, i).1 == Controls.Nothing().(Kind := SentKind.CallPocket, Shot := s.Shot, Pocket := Next(s, l, b, i).1.Pocket) && l.Calls && 0 <= Next(s, l, b, i).1.Pocket < 6
      && ((i.Kind == InputKind.Press && i.With == HandKind.Left && Next(s, l, b, i).1.Pocket == i.Pocket)
        || (i.Kind == InputKind.Release && ((Has(s.OnAim, i.Hand) && !s.OnAim.Moved && Next(s, l, b, i).1.Pocket == s.OnAim.Pocket) || (Has(s.OnTouch, i.Hand) && !s.OnTouch.Moved && Next(s, l, b, i).1.Pocket == s.OnTouch.Pocket))))
  { NothingNews(s, l, b); hide TurnedBy, Angle, CueAlong, Swept, PullTo, BarPull, Reached, Controls.Carry, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, FirstCue, Placing.IsAllowed; }

  // A click without a drag moves no ball: a hold counts as moved only once its own hand has dragged it.
  lemma T44_AClickMovesNoBall(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b) && Next(s, l, b, i).0.OnBall.Grip != Grip.None && Next(s, l, b, i).0.OnBall.Moved
    ensures GoesOn(s, l, b) && ((s.OnBall.Grip != Grip.None && s.OnBall.Moved) || (i.Kind == InputKind.Drag && Has(s.OnBall, i.Hand) && PlaceOf(i) != s.OnBall.From))
  { hide TurnedBy, Angle, CueAlong, Swept, PullTo, BarPull, Reached, Controls.Carry, TipOf, SpinOf, Aiming.Ahead, FirstCue, Placing.IsAllowed; }

  // ---- T16: the other screens ----

  // The cue as the server lays it for the others when a shot begins is the one the shooter's own screen lays, if both last had it
  // on the same ball (outside training there is only the cue ball).
  lemma T16_LaidAlike(s: ControlState, l: Lineup, b: Balls, last: int32)
    requires Sane(s) && Ready(b) && l.Shot != 0 && l.Shot != s.Shot && NoBall <= last < Table.Count && (l.AnyBall ==> last == s.Ball)
    ensures ViewOf(Follow(s, l, b)) == FirstView(l, b, last)
  { hide FirstCue; }

  // What gets to the others in the end: the server's view of the cue, and then the messages still on their way, in order.
  function InTheEnd(now: CueView, coming: seq<CueView>): CueView decreases |coming| { if coming == [] then now else InTheEnd(Heard(now, coming[0]), coming[1..]) }
  lemma OneMore(now: CueView, coming: seq<CueView>, one: CueView) ensures InTheEnd(now, coming + [one]) == Heard(InTheEnd(now, coming), one) decreases |coming|
  { if coming == [] { assert [] + [one] == [one]; assert [one][1..] == []; assert InTheEnd(now, [one]) == InTheEnd(Heard(now, one), []); } else { assert (coming + [one])[1..] == coming[1..] + [one]; OneMore(Heard(now, coming[0]), coming[1..], one); } }
  lemma KeepsShot(now: CueView, coming: seq<CueView>) ensures InTheEnd(now, coming).Shot == now.Shot decreases |coming| { if coming != [] { KeepsShot(Heard(now, coming[0]), coming[1..]); } }

  // The others will have what the shooter's screen told them last, if that was for the shot that is on.
  ghost predicate WillHave(s: ControlState, now: CueView, coming: seq<CueView>) { s.Told.Shot == now.Shot != 0 ==> InTheEnd(now, coming) == s.Told }
  function Messages(m: Sent): seq<CueView> { if m.Kind == SentKind.Show then [m.View] else [] }

  // That stays so, whatever the player does,
  lemma T16_StaysSo(s: ControlState, l: Lineup, b: Balls, i: Input, now: CueView, coming: seq<CueView>)
    requires Sane(s) && Ready(b) && WillHave(s, now, coming)
    ensures WillHave(Next(s, l, b, i).0, now, coming + Messages(Next(s, l, b, i).1))
  {
    OnlyTellTells(s, l, b, i);
    var (n, m) := Next(s, l, b, i);
    KeepsShot(now, coming);
    if m.Kind == SentKind.Show { OneMore(now, coming, m.View); } else { assert coming + [] == coming; }
    hide Next, InTheEnd;
  }
  lemma OnlyTellTells(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Sane(s) && Ready(b)
    ensures var (n, m) := Next(s, l, b, i); if m.Kind == SentKind.Show then n.Told == m.View == ViewOf(n) && i.Kind == InputKind.Tell else n.Told == s.Told || n.Told == NoView()
  {
    var now := Follow(s, l, b);
    assert now.Told == s.Told || now.Told == NoView() by { hide FirstCue; }
    if i.Kind == InputKind.Press { PressTold(now, l, b, i); }
    else if i.Kind == InputKind.Drag { DragTold(now, l, i.Hand, PlaceOf(i)); }
    else if i.Kind == InputKind.Release { ReleaseTold(now, l, b, i.Hand); }
    else if i.Kind == InputKind.KeyDown { KeyDownTold(now, b, i); }
    else { hide TurnedBy, Angle, FirstCue; }
  }
  lemma PressTold(s: ControlState, l: Lineup, b: Balls, i: Input) requires Sane(s) && Ready(b) ensures Controls.Press(s, l, b, i).0.Told == s.Told && Controls.Press(s, l, b, i).1.Kind != SentKind.Show { hide CueAlong, Reached, FirstCue; }
  lemma DragTold(s: ControlState, l: Lineup, hand: int32, at: Vec) requires Sane(s) && Near(at) ensures Controls.Drag(s, l, hand, at).Told == s.Told { hide CueAlong, Reached, Swept, PullTo, BarPull, Controls.Carry; }
  lemma ReleaseTold(s: ControlState, l: Lineup, b: Balls, hand: int32) requires Sane(s) && Ready(b) ensures Controls.Release(s, l, b, hand).0.Told == s.Told && Controls.Release(s, l, b, hand).1.Kind != SentKind.Show { hide TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled, FirstCue, Placing.IsAllowed; }
  lemma KeyDownTold(s: ControlState, b: Balls, i: Input) requires Sane(s) && Ready(b) ensures Controls.KeyDown(s, b, i).0.Told == s.Told && Controls.KeyDown(s, b, i).1.Kind != SentKind.Show { hide TurnedBy, Angle, TipOf, SpinOf, Aiming.Ahead, Aiming.IsPulled; }

  // as a message arrives,
  lemma T16_Arrives(s: ControlState, now: CueView, coming: seq<CueView>)
    requires coming != [] && WillHave(s, now, coming)
    ensures WillHave(s, Heard(now, coming[0]), coming[1..])
  {}
  // and as the server goes on to another shot, whose number the shooter's screen hasn't told of yet.
  lemma T16_AnotherShot(s: ControlState, next: CueView, coming: seq<CueView>)
    requires next.Shot != s.Told.Shot
    ensures WillHave(s, next, coming)
  {}
  // So each time the shooter's screen has told them (as it does over and over), the others have it as the shooter sees it, once
  // that arrives.
  lemma T16_AsTheShooterSeesIt(s: ControlState, l: Lineup, b: Balls, i: Input, now: CueView, coming: seq<CueView>)
    requires Sane(s) && Ready(b) && WillHave(s, now, coming) && GoesOn(s, l, b) && s.Stage == ControlStage.Aiming && i.Kind == InputKind.Tell && now.Shot == s.Shot
    ensures var (n, m) := Next(s, l, b, i); n == s.(Told := n.Told) && InTheEnd(now, coming + Messages(m)) == ViewOf(n)
  {
    T16_StaysSo(s, l, b, i, now, coming);
    NothingNews(s, l, b);
    hide InTheEnd;
  }
}
