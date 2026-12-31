include "TheBalls.dfy"
// A whole room, its tables and their balls: whatever players send, however time goes by and however the balls roll, the code does
// just what the rules say, and every table's balls are what its rules think they are. (T15, T16, T18, T25, T42 and T46.)
module TheRoomAndItsBalls {
  import opened CSharp
  import opened KernelTypes
  import opened SameTable
  import opened SameRoom
  import opened TheTableAndItsBalls
  import InStep
  import PoolRules
  import RoomRules
  import RT = RulesOfTheTable
  import Scoring
  import T = TheTable
  import Table
  import TablePlay
  import TheShotIsLegal
  import TR = TableReached
  import TableRules
  import W = TheRoom
  import WhatIsShown
  import WholeShot

  ghost predicate GoodBalls(r: RoomState, balls: map<int32, TableBalls>) { forall n :: n in r.Tables ==> n in balls && Good(r.Tables[n], balls[n]) }
  ghost predicate GoodRoom(r: RoomState, balls: map<int32, TableBalls>, now: int64) { ValidRoom(r, now) && GoodBalls(r, balls) }
  lemma Later(r: RoomState, balls: map<int32, TableBalls>, now: int64, then_: int64) requires GoodRoom(r, balls, now) && now <= then_ <= TableRules.LastTime ensures GoodRoom(r, balls, then_) { hide Good, Valid, TableRules.Sane, TableRules.Due, TableRules.IsClosed; }

  // Only table n changes.
  ghost predicate OnlyAt(r: RoomState, after: RoomState, n: int32) { forall m :: m != n ==> (m in after.Tables <==> m in r.Tables) && (m in after.Tables ==> after.Tables[m] == r.Tables[m]) }
  lemma OneTable(r: RoomState, balls: map<int32, TableBalls>, after: RoomState, n: int32, b: TableBalls)
    requires GoodBalls(r, balls) && OnlyAt(r, after, n) && (n in after.Tables ==> Good(after.Tables[n], b))
    ensures GoodBalls(after, balls[n := b])
  { hide Good; forall m | m in after.Tables ensures m in balls[n := b] && Good(after.Tables[m], balls[n := b][m]) {} }

  // ---- time ----

  lemma AfterTime(r: RoomState, balls: map<int32, TableBalls>, n: int32, now: int64)
    requires GoodRoom(r, balls, now) && n in r.Tables && r.Results < RoomRules.LastResult
    ensures var ready := RoomRules.Advance(r, n, now); GoodRoom(ready, balls, now) && OnlyAt(r, ready, n) && ready.Results <= r.Results + 1 && (n in ready.Tables ==> ready.Tables[n] == TableRules.Advance(r.Tables[n], now) && ready.Tables[n].Now == now)
    ensures W.Open(AsRoom(r)) && AsRoom(RoomRules.Advance(r, n, now)) == W.Happens(AsRoom(r), n, RT.Time(now))
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, OnlyAt, TableRules.LastTime;
    var ready := RoomRules.Advance(r, n, now);
    SameTime(r, n, now);
    assert Valid(r.Tables[n]) && r.Tables[n].Now <= now;
    TablePlay.InARoom(r, n, now);
    T16_TimeGoesBy(r.Tables[n], balls[n], now);
    assert OnlyAt(r, ready, n) by { reveal RoomRules.Advance; }
    OneTable(r, balls, ready, n, balls[n]);
    assert balls[n := balls[n]] == balls;
  }

  // ---- a command ----

  // What the rules have to know of the balls to judge it, as they are by then.
  ghost function TrueFacts(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, now: int64): TableFacts
    requires Good(t, b) && t.Now <= now <= TableRules.LastTime
  { T16_TimeGoesBy(t, b, now); TablePlay.Facts(TableRules.Advance(t, now), b, c, aim, outside) }

  // At a table that is up to date.
  lemma AtATable(r: RoomState, balls: map<int32, TableBalls>, n: int32, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws, now: int64)
    requires GoodRoom(r, balls, now) && n in r.Tables && r.Tables[n].Now == now && r.Results < RoomRules.LastResult - 1 && c.Player != 0 && TablePlay.Shown() && TablePlay.AreDraws(draws)
    ensures TablePlay.Fine(r.Tables[n].Game, balls[n])
    ensures var t := r.Tables[n]; var f := TablePlay.Facts(t, balls[n], c, aim, outside); var (after, why) := RoomRules.Do(r, n, c, f, now);
      why == TableRules.WhyNot(t, c, f) && ValidRoom(after, now) && OnlyAt(r, after, n)
      && (n in after.Tables ==> if why == Refusal.None then IsAsked(t, balls[n], c, aim, outside, draws) && after.Tables[n] == Then(t, balls[n], c, aim, outside, draws).0 && Good(after.Tables[n], Then(t, balls[n], c, aim, outside, draws).1) else Good(after.Tables[n], balls[n]))
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, OnlyAt, TableRules.LastTime, Good, TableRules.Nobody, Then, IsAsked;
    var t, b := r.Tables[n], balls[n];
    var f := TablePlay.Facts(t, b, c, aim, outside);
    TablePlay.ItsTable(r, n, c, f, now);
    T16_AfterACommand(t, b, c, aim, outside, draws);
    JustThisOne(r, n, c, f, now);
    StaysAValidRoom(r, n, c, f, now);
  }
  lemma JustThisOne(r: RoomState, n: int32, c: TableCommand, f: TableFacts, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Tables[n].Now == now && r.Results < RoomRules.LastResult - 1 && c.Player != 0
    ensures OnlyAt(r, RoomRules.Do(r, n, c, f, now).0, n)
  { TablePlay.AtOnce(r, n, now); hide *; reveal OnlyAt, RoomRules.Do, ValidRoom, RoomRules.Sane; }
  // Also if the command means nothing, or is for a table that has closed since: it is refused, and nothing changes.
  lemma StaysAValidRoom(r: RoomState, n: int32, c: TableCommand, f: TableFacts, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Tables[n].Now == now && r.Results < RoomRules.LastResult - 1 && c.Player != 0
    ensures ValidRoom(RoomRules.Do(r, n, c, f, now).0, now)
    ensures !(Means(c) && c.Opening == r.Tables[n].Opening) ==> RoomRules.Do(r, n, c, f, now).0 == r && RoomRules.Do(r, n, c, f, now).1 != Refusal.None
  {
    if Means(c) && c.Opening == r.Tables[n].Opening { SameDoing(r, n, c, f, now); }
    else {
      var t := r.Tables[n];
      NotMadeOut(t, c, f);
      TablePlay.AtOnce(r, n, now);
      TablePlay.ItsTable(r, n, c, f, now);
      hide *; reveal RoomRules.Do, ValidRoom, RoomRules.Sane, RoomRules.Put;
      var after := RoomRules.Do(r, n, c, f, now).0;
      assert after == RoomRules.Put(r, n, t, t);
      assert r.Tables[n := t] == r.Tables;
    }
  }
  lemma NotMadeOut(t: TableState, c: TableCommand, f: TableFacts) requires Valid(t) && c.Player != 0 && !(Means(c) && c.Opening == t.Opening)
    ensures TableRules.WhyNot(t, c, f) != Refusal.None && TableRules.Refuse(t, c, TableRules.WhyNot(t, c, f)) == t
  { if c.Opening != t.Opening { assert TableRules.WhyNot(t, c, f) == Refusal.Closed; } else { NoMeaning(t, c, f); assert c.Kind != TableCommandKind.Come && c.Kind != TableCommandKind.Accept; } }

  // THE THEOREM: a command, whatever it says. The room stays in good order, no other table changes, and what happens is what the
  // rules say, judged by the balls as they are.
  lemma T42_ACommand(r: RoomState, balls: map<int32, TableBalls>, b: TableBalls, n: int32, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws, now: int64)
    requires GoodRoom(r, balls, now) && (n in r.Tables ==> b == balls[n]) && r.Results < RoomRules.LastResult - 3 && c.Player != 0 && TablePlay.AreDraws(draws)
    ensures TablePlay.Shown() && W.Open(AsRoom(r)) && (n in r.Tables ==> TablePlay.Fine(r.Tables[n].Game, b))
    ensures var (after, now_, why) := TablePlay.Do(r, b, n, c, aim, outside, draws, now); GoodRoom(after, balls[n := now_], now) && OnlyAt(r, after, n)
    ensures var after := TablePlay.Do(r, b, n, c, aim, outside, draws, now).0;
      if n in r.Tables && Means(c) && c.Opening == r.Tables[n].Opening then AsRoom(after) == W.HappensAt(AsRoom(r), n, RT.Asked(c.Player, AsCommand(c), AsFacts(TrueFacts(r.Tables[n], b, c, aim, outside, now))), now)
      else if n in r.Tables then after == RoomRules.Advance(r, n, now) else after == r
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, TableRules.LastTime, RoomRules.LastResult, TableRules.Nobody;
    WhatIsShown.ItIsShown();
    RoomIsOpen(r, now);
    if n in r.Tables {
      var t := r.Tables[n];
      assert Valid(t) && TablePlay.Fine(t.Game, b) by { reveal Good; }
      AfterTime(r, balls, n, now);
      var ready := RoomRules.Advance(r, n, now);
      if n in ready.Tables {
        AtATable(ready, balls, n, c, aim, outside, draws, now);
        var f := TablePlay.Facts(ready.Tables[n], b, c, aim, outside);
        var done := RoomRules.Do(ready, n, c, f, now).0;
        ThenAtOnce(r, n, c, f, now);
        OpeningStays(t, now);
        StaysAValidRoom(ready, n, c, f, now);
        assert f == TrueFacts(t, b, c, aim, outside, now) by { reveal TrueFacts; }
        if Means(c) && c.Opening == t.Opening { SameDoing(r, n, c, f, now); }
        var (after, b', why) := TablePlay.Do(r, b, n, c, aim, outside, draws, now);
        assert after == done && (n in after.Tables ==> Good(after.Tables[n], b')) by { reveal TablePlay.Do, Then; }
        assert OnlyAt(r, after, n) by { reveal OnlyAt; }
        OneTable(r, balls, after, n, b');
      } else {
        reveal TablePlay.Do;
        OneTable(r, balls, ready, n, b);
        ClosedByThen(r, n, now, RT.Asked(c.Player, if Means(c) then AsCommand(c) else T.LeaveRoom, AsFacts(TrueFacts(t, b, c, aim, outside, now))));
      }
    } else {
      reveal TablePlay.Do, OnlyAt;
      OneTable(r, balls, r, n, b);
    }
  }
  lemma ThenAtOnce(r: RoomState, n: int32, c: TableCommand, f: TableFacts, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Results < RoomRules.LastResult - 3 && c.Player != 0 && RoomRules.Sane(RoomRules.Advance(r, n, now), now) && n in RoomRules.Advance(r, n, now).Tables && RoomRules.Advance(r, n, now).Tables[n].Now == now
    requires ValidRoom(RoomRules.Advance(r, n, now), now)
    ensures RoomRules.Do(r, n, c, f, now) == RoomRules.Do(RoomRules.Advance(r, n, now), n, c, f, now)
  { TablePlay.AtOnce(RoomRules.Advance(r, n, now), n, now); hide *; reveal RoomRules.Do, ValidRoom; }
  // Once a table has closed, nothing that comes for it does anything.
  lemma ClosedByThen(r: RoomState, n: int32, now: int64, e: RT.Event)
    requires ValidRoom(r, now) && n in r.Tables && r.Results < RoomRules.LastResult - 3 && n !in RoomRules.Advance(r, n, now).Tables
    ensures W.Open(AsRoom(r)) && W.HappensAt(AsRoom(r), n, e, now) == AsRoom(RoomRules.Advance(r, n, now))
  { RoomIsOpen(r, now); SameTime(r, n, now); hide *; reveal W.HappensAt, AsRoom; }

  // ---- a tick ----

  ghost predicate CanRoll(b: TableBalls) { WholeShot.Legal(b.Balls) && WholeShot.Legal(b.Racked) && TablePlay.IsDeal(b.Deal) && TablePlay.IsStroke(b.Stroke) }
  // THE THEOREM: a tick. Until the balls are still nothing happens but time; then the shot is judged by what happened in it,
  // and it is one the rules know.
  lemma T42_ATick(r: RoomState, balls: map<int32, TableBalls>, b: TableBalls, n: int32, log: ContactLog, logged: int32, now: int64)
    requires GoodRoom(r, balls, now) && (n in r.Tables ==> b == balls[n]) && r.Results < RoomRules.LastResult - 3
    ensures TablePlay.Shown() && W.Open(AsRoom(r)) && (n in r.Tables ==> TablePlay.Fine(r.Tables[n].Game, b) && (r.Tables[n].Game.Phase == RulesPhase.Moving ==> InStep.CanJudge(r.Tables[n].Game)) && CanRoll(b))
    ensures var (moves, after, b', _, _) := TablePlay.Tick(r, b, n, log, logged, now); GoodRoom(after, balls[n := b'], now) && OnlyAt(r, after, n)
    ensures var (moves, after, b', _, _) := TablePlay.Tick(r, b, n, log, logged, now);
      if n !in r.Tables then after == r
      else if moves || n !in RoomRules.Advance(r, n, now).Tables || RoomRules.Advance(r, n, now).Tables[n].Game.Phase != RulesPhase.Moving then after == RoomRules.Advance(r, n, now)
      else var rolled := TablePlay.Roll(b, log, 0).1; var shot := TablePlay.ShotOf(rolled);
        WholeShot.AllStill(rolled.Balls) && Scoring.ValidShot(RoomRules.Advance(r, n, now).Tables[n].Game, shot) && AsRoom(after) == W.HappensAt(AsRoom(r), n, RT.Stopped(Scoring.AsShot(shot)), now)
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, TableRules.LastTime, RoomRules.LastResult, TableRules.Nobody;
    WhatIsShown.ItIsShown();
    RoomIsOpen(r, now);
    if n in r.Tables {
      var t := r.Tables[n];
      assert Valid(t) && TablePlay.Fine(t.Game, b) by { reveal Good; }
      FacesOf(t);
      assert CanRoll(b) by { reveal CanRoll, TablePlay.Fine; }
      AfterTime(r, balls, n, now);
      var ready := RoomRules.Advance(r, n, now);
      if n in ready.Tables && ready.Tables[n].Game.Phase == RulesPhase.Moving {
        var there := ready.Tables[n];
        assert Valid(there) && TablePlay.Fine(there.Game, b) by { reveal Good; }
        FacesOf(there);
        ATick(there, b, log, 0);
        reveal RolledOn;
        var (goesOn, rolled, _, _) := TablePlay.Roll(b, log, 0);
        if goesOn { reveal TablePlay.Tick; OneTable(r, balls, ready, n, rolled); }
        else {
          T15_JudgedAsItWas(there, rolled);
          var shot := TablePlay.ShotOf(rolled);
          SameShotIsOver(ready, n, shot, now);
          var over := RoomRules.ShotOver(ready, n, shot, now);
          ShotIsThere(ready, n, shot, now);
          JudgedAt(r, n, shot, now);
          reveal TablePlay.Tick;
          assert OnlyAt(r, over.0, n) by { reveal OnlyAt; }
          OneTable(r, balls, over.0, n, TablePlay.Judged(rolled, over.1));
        }
      } else { reveal TablePlay.Tick; OneTable(r, balls, ready, n, b); }
    } else { reveal TablePlay.Tick, OnlyAt; OneTable(r, balls, r, n, b); }
  }
  lemma ShotIsThere(r: RoomState, n: int32, shot: Shot, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Tables[n].Now == now && InStep.CanJudge(r.Tables[n].Game) && Scoring.ValidShot(r.Tables[n].Game, shot) && r.Results < RoomRules.LastResult
    ensures var (after, back) := RoomRules.ShotOver(r, n, shot, now); OnlyAt(r, after, n) && back == TableRules.ShotOver(r.Tables[n], shot).1 && (n in after.Tables ==> after.Tables[n] == TableRules.ShotOver(r.Tables[n], shot).0)
  { hide *; reveal RoomRules.ShotOver, OnlyAt, RoomRules.Sane, ValidRoom, Scoring.ValidShot, InStep.CanJudge; }
  lemma JudgedAt(r: RoomState, n: int32, shot: Shot, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Results < RoomRules.LastResult - 3 && n in RoomRules.Advance(r, n, now).Tables && ValidRoom(RoomRules.Advance(r, n, now), now)
    ensures W.Open(AsRoom(r)) && W.Open(AsRoom(RoomRules.Advance(r, n, now))) && n in AsRoom(RoomRules.Advance(r, n, now)).tables
    ensures W.HappensAt(AsRoom(r), n, RT.Stopped(Scoring.AsShot(shot)), now) == W.Happens(AsRoom(RoomRules.Advance(r, n, now)), n, RT.Stopped(Scoring.AsShot(shot)))
  { RoomIsOpen(r, now); RoomIsOpen(RoomRules.Advance(r, n, now), now); SameTime(r, n, now); hide *; reveal W.HappensAt, AsRoom; }

  // ---- tables open, and players leave the room ----

  // The balls of each table that is open: as they were, or racked for show if it has just opened. A closed one's are forgotten.
  ghost function Kept(after: RoomState, r: RoomState, balls: map<int32, TableBalls>): map<int32, TableBalls>
    requires TablePlay.Shown() && r.Tables.Keys <= balls.Keys
  { map n | n in after.Tables :: if n in r.Tables then balls[n] else TablePlay.Opened(after.Tables[n].Settings) }

  lemma NewTable(opening: int32, settings: TableSettings, maker: int32, now: int64)
    requires TablePlay.Shown() && TableRules.IsOffered(settings) && maker != 0 && 0 <= now <= TableRules.LastTime && opening >= 0
    ensures var t := TableRules.Open(opening, settings, maker, now); t.Settings == settings && Good(t, TablePlay.Opened(settings))
  { SameOpen(opening, settings, maker, now); JustOpened(settings); hide TablePlay.Shown, TheShotIsLegal.RackOnly, TR.Reached; }

  lemma T43_Opens(r: RoomState, balls: map<int32, TableBalls>, settings: TableSettings, maker: int32, now: int64)
    requires GoodRoom(r, balls, now) && TableRules.IsOffered(settings) && maker != 0
    ensures TablePlay.Shown() && r.Tables.Keys <= balls.Keys
    ensures var after := RoomRules.OpenTable(r, settings, maker, now); GoodRoom(after, Kept(after, r, balls), now) && AsRoom(after) == W.OpenOne(AsRoom(r), AsSettings(settings), maker, now)
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, RoomRules.OpenTable, Kept, TableRules.After, TableRules.Nobody, Add32;
    WhatIsShown.ItIsShown();
    SameOpening(r, settings, maker, now);
    NewTable(TableRules.After(r.Openings), settings, maker, now);
  }

  // A command that says nothing of the balls: coming, leaving.
  lemma SaysNothing(r: RoomState, balls: map<int32, TableBalls>, n: int32, c: TableCommand, f: TableFacts, now: int64)
    requires GoodRoom(r, balls, now) && n in r.Tables && r.Results < RoomRules.LastResult - 3 && Means(c) && c.Opening == r.Tables[n].Opening && c.Kind in {TableCommandKind.Come, TableCommandKind.LeaveRoom}
    ensures var after := RoomRules.Do(r, n, c, f, now).0; GoodRoom(after, balls, now) && OnlyAt(r, after, n) && after.Tables.Keys <= r.Tables.Keys && after.Results <= r.Results + 2
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, TableRules.LastTime, RoomRules.LastResult, TableRules.Nobody, Means, Accepted;
    var t := r.Tables[n];
    assert Valid(t) by { reveal Good; }
    AfterTime(r, balls, n, now);
    SameDoing(r, n, c, f, now);
    var ready := RoomRules.Advance(r, n, now);
    var after := RoomRules.Do(r, n, c, f, now).0;
    if n in ready.Tables {
      var there := ready.Tables[n];
      assert Valid(there) by { reveal Good; }
      ThenAtOnce(r, n, c, f, now);
      TablePlay.ItsTable(ready, n, c, f, now);
      JustThisOne(ready, n, c, f, now);
      if TableRules.WhyNot(there, c, f) == Refusal.None { SaidNothing(there, balls[n], c, f); } else { ARefusal(there, balls[n], c, f); }
      assert OnlyAt(ready, after, n) && OnlyAt(r, ready, n);
      assert OnlyAt(r, after, n) by { reveal OnlyAt; }
      assert n in after.Tables ==> Good(after.Tables[n], balls[n]);
    } else { assert after == ready by { reveal RoomRules.Do; } }
    OneTable(r, balls, after, n, balls[n]);
    assert balls[n := balls[n]] == balls;
    reveal OnlyAt;
  }
  lemma SaidNothing(t: TableState, b: TableBalls, c: TableCommand, f: TableFacts)
    requires Good(t, b) && Accepted(t, c, f) && c.Kind in {TableCommandKind.Come, TableCommandKind.LeaveRoom} ensures Good(TableRules.Do(t, c, f), b)
  { hide *; reveal LikeTime, Accepted, Valid, TableRules.Nobody, Good; Around(t, c, f); StaysValid(t, c, f); GoodThen(t, b, TableRules.Do(t, c, f)); }

  lemma T43_PlaysNow(r: RoomState, balls: map<int32, TableBalls>, player: int32, now: int64)
    requires GoodRoom(r, balls, now) && player != 0 && r.Results < RoomRules.LastResult - 3
    ensures TablePlay.Shown() && r.Tables.Keys <= balls.Keys && W.Open(AsRoom(r)) && W.UpTo(AsRoom(r), now)
    ensures var after := RoomRules.PlayNow(r, player, now); GoodRoom(after, Kept(after, r, balls), now) && AsRoom(after) == W.PlaysNow(AsRoom(r), player, now)
  {
    hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, RoomRules.PlayNow, TableRules.Nobody, RoomRules.LastResult;
    WhatIsShown.ItIsShown();
    SamePlayNow(r, player, now);
    var n := RoomRules.TableFor(r, player, now);
    var after := RoomRules.PlayNow(r, player, now);
    if n == 0 { UsualIsOffered(); T43_Opens(r, balls, RoomRules.PlayNowSettings(), player, now); }
    else {
      var c := RoomRules.Come(player, r.Tables[n].Opening);
      assert Means(c) && c.Kind == TableCommandKind.Come && c.Opening == r.Tables[n].Opening by { reveal RoomRules.Come, Means; }
      SaysNothing(r, balls, n, c, RoomRules.Nothing(), now);
      reveal Kept;
    }
  }
  lemma UsualIsOffered() ensures TableRules.IsOffered(RoomRules.PlayNowSettings()) {}

  lemma LeavesFrom(r: RoomState, balls: map<int32, TableBalls>, player: int32, now: int64, from: int32)
    requires GoodRoom(r, balls, now) && player != 0 && 1 <= from <= 256 && r.Results < RoomRules.LastResult - 2 * (256 - from) - 3
    ensures var after := RoomRules.LeaveRoom_Loop1(r, player, now, from); GoodRoom(after, balls, now) && after.Tables.Keys <= r.Tables.Keys
    decreases 256 - from
  {
    hide *; reveal GoodRoom, ValidRoom, TableRules.Nobody, RoomRules.LastResult, RoomRules.TableCount;
    if from <= 255 {
      LeavingIs(player, if from in r.Tables then r.Tables[from].Opening else 0);
      SameLeaveOne(r, player, now, from);
      assert GoodRoom(LeaveOne(r, player, now, from), balls, now) && LeaveOne(r, player, now, from).Tables.Keys <= r.Tables.Keys by {
        reveal LeaveOne;
        if from in r.Tables { var c := RoomRules.Leave(player, r.Tables[from].Opening); assert c.Kind == TableCommandKind.LeaveRoom by { reveal RoomRules.Leave; } SaysNothing(r, balls, from, c, RoomRules.Nothing(), now); }
      }
      LoopOnce(r, player, now, from);
      LeavesFrom(LeaveOne(r, player, now, from), balls, player, now, from + 1);
    } else { reveal RoomRules.LeaveRoom_Loop1; }
  }
  lemma T43_LeavesIt(r: RoomState, balls: map<int32, TableBalls>, player: int32, now: int64)
    requires GoodRoom(r, balls, now) && player != 0 && r.Results < RoomRules.LastResult - 513
    ensures W.Open(AsRoom(r))
    ensures var after := RoomRules.LeaveRoom(r, player, now); GoodRoom(after, balls, now) && after.Tables.Keys <= r.Tables.Keys && AsRoom(after) == W.LeavesFrom(AsRoom(r), player, 1, now)
  { hide *; reveal GoodRoom, RoomRules.LeaveRoom, RoomRules.LastResult; T43_LeavesTheRoom(r, player, now); LeavesFrom(r, balls, player, now, 1); }

  // ---- a room's whole life ----

  // What can come to a room: what a player sends to table n, a tick or the time at table n, a table opened, Play Now, a player who
  // leaves, and a screen that has shown a result. And what whoever runs the room calls for each.
  datatype Happening =
    | Sent(n: int32, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws) | Ticked(n: int32, log: ContactLog, logged: int32) | Timed(n: int32)
    | Opened(settings: TableSettings, maker: int32) | PlayedNow(player: int32) | LeftIt(player: int32) | HeardIt(number: int64, player: int32)

  // All they have to see to: players' numbers aren't 0, the settings are among those offered, and the draws are in their ranges.
  // (And fewer than two million million million games have ended there.)
  ghost predicate MayCome(r: RoomState, h: Happening)
  {
    && r.Results < RoomRules.LastResult - 600
    && match h
       case Sent(_, c, _, _, draws) => c.Player != 0 && TablePlay.AreDraws(draws)
       case Opened(settings, maker) => TableRules.IsOffered(settings) && maker != 0
       case PlayedNow(player) => player != 0
       case LeftIt(player) => player != 0
       case _ => true
  }
  // The balls of a table nobody has: anything.
  ghost function BallsAt(r: RoomState, balls: map<int32, TableBalls>, n: int32): TableBalls requires TablePlay.Shown() { if n in balls then balls[n] else TablePlay.Opened(RoomRules.PlayNowSettings()) }

  ghost function {:opaque} After(r: RoomState, balls: map<int32, TableBalls>, now: int64, h: Happening): (after: (RoomState, map<int32, TableBalls>))
    requires GoodRoom(r, balls, now) && MayCome(r, h)
    ensures GoodRoom(after.0, after.1, now)
  {
    WhatIsShown.ItIsShown();
    hide *; reveal MayCome, GoodRoom, GoodBalls, ValidRoom, BallsAt, RoomRules.LastResult, RoomRules.Sane, TableRules.Nobody, RoomRules.TableCount, InStep.CanJudge, PoolRules.LosingFoul;
    match h
    case Sent(n, c, aim, outside, draws) => T42_ACommand(r, balls, BallsAt(r, balls, n), n, c, aim, outside, draws, now); var (after, b, _) := TablePlay.Do(r, BallsAt(r, balls, n), n, c, aim, outside, draws, now); (after, balls[n := b])
    case Ticked(n, log, logged) => T42_ATick(r, balls, BallsAt(r, balls, n), n, log, logged, now); var (_, after, b, _, _) := TablePlay.Tick(r, BallsAt(r, balls, n), n, log, logged, now); (after, balls[n := b])
    case Timed(n) => if n in r.Tables then AfterTime(r, balls, n, now); (RoomRules.Advance(r, n, now), balls) else (r, balls)
    case Opened(settings, maker) => T43_Opens(r, balls, settings, maker, now); var after := RoomRules.OpenTable(r, settings, maker, now); (after, Kept(after, r, balls))
    case PlayedNow(player) => T43_PlaysNow(r, balls, player, now); var after := RoomRules.PlayNow(r, player, now); (after, Kept(after, r, balls))
    case LeftIt(player) => T43_LeavesIt(r, balls, player, now); (RoomRules.LeaveRoom(r, player, now), balls)
    case HeardIt(number, player) => HeardOnly(r, balls, number, player, now); (RoomRules.Heard(r, number, player), balls)
  }
  lemma HeardOnly(r: RoomState, balls: map<int32, TableBalls>, number: int64, player: int32, now: int64) requires GoodRoom(r, balls, now) ensures GoodRoom(RoomRules.Heard(r, number, player), balls, now)
  { hide *; reveal GoodRoom, GoodBalls, ValidRoom, RoomRules.Sane, RoomRules.Heard; }

  // It can all happen, one after another, each no earlier than the one before.
  ghost predicate CanRun(r: RoomState, balls: map<int32, TableBalls>, now: int64, run: seq<(int64, Happening)>)
    requires GoodRoom(r, balls, now)
    decreases |run|
  {
    run == [] || (now <= run[0].0 <= TableRules.LastTime && MayCome(r, run[0].1)
      && (Later(r, balls, now, run[0].0); var (after, then_) := After(r, balls, run[0].0, run[0].1); CanRun(after, then_, run[0].0, run[1..])))
  }
  ghost function AtTheEnd(r: RoomState, balls: map<int32, TableBalls>, now: int64, run: seq<(int64, Happening)>): (RoomState, map<int32, TableBalls>)
    requires GoodRoom(r, balls, now) && CanRun(r, balls, now, run)
    decreases |run|
  {
    if run == [] then (r, balls) else Later(r, balls, now, run[0].0); var (after, then_) := After(r, balls, run[0].0, run[0].1); AtTheEnd(after, then_, run[0].0, run[1..])
  }
  function LastOf(now: int64, run: seq<(int64, Happening)>): int64 { if run == [] then now else run[|run| - 1].0 }

  lemma ANewRoom(now: int64) requires 0 <= now <= TableRules.LastTime ensures GoodRoom(RoomRules.Open(), map[], now) {}

  // THE THEOREM (T16, T42, T46): from the moment a room opens, whatever comes and in whatever order, it stays in good order: at every
  // table, just the balls its rules have on the table are there, and while they move all that has been told of the shot is true.
  // (What each thing does, and that it is what the rules say, is said by T42_ACommand, T42_ATick, AfterTime, T43_Opens,
  // T43_PlaysNow, T43_LeavesIt and SameHeard, which hold in every room in good order.)
  lemma T42_AnyRoom(run: seq<(int64, Happening)>)
    requires GoodRoom(RoomRules.Open(), map[], 0) && CanRun(RoomRules.Open(), map[], 0, run)
    ensures var (r, balls) := AtTheEnd(RoomRules.Open(), map[], 0, run); GoodRoom(r, balls, LastOf(0, run))
  { AnyRun(RoomRules.Open(), map[], 0, run); }
  lemma AnyRun(r: RoomState, balls: map<int32, TableBalls>, now: int64, run: seq<(int64, Happening)>)
    requires GoodRoom(r, balls, now) && CanRun(r, balls, now, run)
    ensures var (end, then_) := AtTheEnd(r, balls, now, run); GoodRoom(end, then_, LastOf(now, run))
    decreases |run|
  {
    hide *; reveal CanRun, AtTheEnd, LastOf;
    if run != [] {
      Later(r, balls, now, run[0].0);
      var (after, then_) := After(r, balls, run[0].0, run[0].1);
      AnyRun(after, then_, run[0].0, run[1..]);
    }
  }

  // ---- how a game is dealt ----

  // The same but for the deal.
  ghost predicate SameButTheDeal(a: TableBalls, b: TableBalls) { a == b.(Deal := a.Deal) }

  // THE THEOREM (T25): until both tables have confirmed the start, all that anyone is sent is the same however the game is dealt.
  lemma T25_NobodyKnows(t: TableState, a: TableBalls, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, one: Draws, other: Draws)
    requires Good(t, a) && Good(t, b) && SameButTheDeal(a, b) && !TableRules.IsConfirmed(t) && c.Player != 0 && TablePlay.Shown() && TablePlay.AreDraws(one) && TablePlay.AreDraws(other)
    ensures TablePlay.Seen(t, a) == TablePlay.Seen(t, b) && TablePlay.Facts(t, a, c, aim, outside) == TablePlay.Facts(t, b, c, aim, outside)
    ensures TableRules.WhyNot(t, c, TablePlay.Facts(t, a, c, aim, outside)) == Refusal.None ==> var (after, x), (same, y) := Then(t, a, c, aim, outside, one), Then(t, b, c, aim, outside, other);
      after == same && (!TableRules.IsConfirmed(after) ==> SameButTheDeal(x, y) && TablePlay.Seen(after, x) == TablePlay.Seen(after, y))
  {
    hide TableRules.WhyNot, TableRules.Do, WholeShot.Legal, WholeShot.AllStill;
    if TableRules.WhyNot(t, c, TablePlay.Facts(t, a, c, aim, outside)) == Refusal.None {
      ItFollows(t, a, c, aim, outside, one); ItFollows(t, b, c, aim, outside, other);
      assert t.Game.Phase != RulesPhase.Aiming;
    }
  }
}
