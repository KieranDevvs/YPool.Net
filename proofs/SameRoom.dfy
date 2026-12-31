include "SameTable.dfy"
include "TheRoom.dfy"
// The game's code for a room (RoomRules in Kernel.dfy) does exactly what the rules in TheRoom.dfy say, and any run of
// commands, shots and time at a table goes through the code as it goes by the rules.
module SameRoom {
  import opened CSharp
  import opened KernelTypes
  import Scoring
  import opened SameTable
  import SameJudge
  import PoolRules
  import TableRules
  import RoomRules
  import R = TheRules
  import T = TheTable
  import TR = TableReached
  import RT = RulesOfTheTable
  import W = TheRoom

  function AsResult(r: Result): W.Result { W.Result(r.Table, r.Opening, r.Game, Have(r.Player0 != 0, r.Player0, r.Player1 != 0, r.Player1), Scoring.AsOne(r.Winner), r.Rated) }
  function AsNews(u: Untold): W.News { W.News(AsResult(u.Result), u.Who) }
  function AsRoom(r: RoomState): W.Room
  {
    W.Room(map n | n in r.Tables :: AsTable(r.Tables[n]), r.Openings, r.Results, map k | k in r.News :: AsNews(r.News[k]))
  }
  ghost predicate ValidRoom(r: RoomState, now: int64)
  {
    && RoomRules.Sane(r, now) && r.Openings >= 0
    && forall n :: n in r.Tables ==> 1 <= n <= 255 && Valid(r.Tables[n]) && !TableRules.IsClosed(r.Tables[n])
  }
  lemma RoomIsOpen(r: RoomState, now: int64)
    requires ValidRoom(r, now)
    ensures W.Open(AsRoom(r)) && W.UpTo(AsRoom(r), now)
  { forall n | n in r.Tables ensures !T.Gone(AsTable(r.Tables[n])) { SameClosed(r.Tables[n]); } }

  // ---- one thing at one table ----

  datatype Event = Asked(c: TableCommand, f: TableFacts) | Stopped(shot: Shot) | Time(now: int64)
  ghost predicate MayHappen(t: TableState, e: Event)
  {
    match e
    case Asked(c, f) => Means(c) && c.Opening == t.Opening
    case Stopped(s) => t.Game.Phase == RulesPhase.Moving && Scoring.ValidShot(t.Game, s)
    case Time(now) => t.Now <= now <= TableRules.LastTime
  }
  function AsEvent(e: Event): RT.Event requires e.Asked? ==> Means(e.c)
  {
    match e case Asked(c, f) => RT.Asked(c.Player, AsCommand(c), AsFacts(f)) case Stopped(s) => RT.Stopped(Scoring.AsShot(s)) case Time(now) => RT.Time(now)
  }
  // What the shell around the kernel calls for each.
  function After(t: TableState, e: Event): TableState
    requires Valid(t) && MayHappen(t, e)
  {
    match e
    case Asked(c, f) => var why := TableRules.WhyNot(t, c, f); if why == Refusal.None then TableRules.Do(t, c, f) else TableRules.Refuse(t, c, why)
    case Stopped(s) => TableRules.ShotOver(t, s).0
    case Time(now) => TableRules.Advance(t, now)
  }
  lemma SameNext(t: TableState, e: Event)
    requires Valid(t) && MayHappen(t, e)
    ensures Valid(After(t, e)) && AsTable(After(t, e)) == RT.Next(AsTable(t), AsEvent(e))
  {
    match e
    case Asked(c, f) =>
      SameAnswer(t, c, f);
      if TableRules.WhyNot(t, c, f) == Refusal.None { SameDo(t, c, f); } else { SameTurnedAway(t, c, f); }
    case Stopped(s) =>
      SameShotOver(t, s);
      assert T.Running(AsTable(t)) && AsTable(t).play.game.stage == R.Moving;
      SameJudge.SameJudging(t.Game, s);
    case Time(now) => SameAdvance(t, now);
  }

  // T42: any table, whatever happens there and in whatever order, is in the code what the rules make of it.
  ghost predicate CanHappen(t: TableState, es: seq<Event>)
    requires Valid(t)
    decreases |es|
  { es == [] || (MayHappen(t, es[0]) && (SameNext(t, es[0]); CanHappen(After(t, es[0]), es[1..]))) }
  ghost function InTheCode(t: TableState, es: seq<Event>): TableState
    requires Valid(t) && CanHappen(t, es)
    decreases |es|
  { if es == [] then t else SameNext(t, es[0]); InTheCode(After(t, es[0]), es[1..]) }
  ghost function ByTheRules(t: T.Table, es: seq<Event>): T.Table
    requires TR.Reached(t) && forall e :: e in es ==> e.Asked? ==> Means(e.c)
    decreases |es|
  { if es == [] then t else RT.NextIsReached(t, AsEvent(es[0])); ByTheRules(RT.Next(t, AsEvent(es[0])), es[1..]) }
  lemma T42_AnyTable(t: TableState, es: seq<Event>)
    requires Valid(t) && CanHappen(t, es)
    ensures forall e :: e in es ==> e.Asked? ==> Means(e.c)
    ensures Valid(InTheCode(t, es)) && AsTable(InTheCode(t, es)) == ByTheRules(AsTable(t), es)
    decreases |es|
  { if es != [] { SameNext(t, es[0]); T42_AnyTable(After(t, es[0]), es[1..]); assert es == [es[0]] + es[1..]; } }

  // ---- the room ----

  lemma SameHearers(t: TableState)
    requires Valid(t) && TableRules.IsRunning(t)
    ensures RoomRules.Hearers(t) == W.Hearers(AsTable(t))
  {
    var whose := AsTable(t).play.whose;
    if t.Seat0.Owner != 0 { assert 0 in whose && whose[0] == t.Seat0.Owner; }
    if t.Seat1.Owner != 0 { assert 1 in whose && whose[1] == t.Seat1.Owner; }
    forall p ensures p in RoomRules.Hearers(t) <==> p in W.Hearers(AsTable(t)) {}
  }
  lemma SameResult(n: int32, t: TableState)
    requires Valid(t) && AsTable(t).last.Last? && !TableRules.IsRunning(t)
    ensures AsResult(RoomRules.ResultOf(n, t)) == W.ResultOf(n, AsTable(t))
  {}
  lemma InTime(t: TableState) requires Valid(t) ensures TableRules.Sane(t) && t.Now < TableRules.Due(t) {}
  lemma SameRunning(t: TableState) ensures TableRules.IsRunning(t) <==> T.Running(AsTable(t)) {}
  // Putting one table in, or taking it out.
  lemma PutIn(r: RoomState, n: int32, t: TableState, now: int64)
    requires ValidRoom(r, now) && 1 <= n <= 255 && Valid(t) && t.Now <= now && !TableRules.IsClosed(t)
    ensures ValidRoom(r.(Tables := r.Tables[n := t]), now) && AsRoom(r.(Tables := r.Tables[n := t])).tables == AsRoom(r).tables[n := AsTable(t)]
  {
    InTime(t);
    hide Valid, AsTable, TableRules.Sane, TableRules.Due, TableRules.IsClosed;
    var a, b := AsRoom(r.(Tables := r.Tables[n := t])).tables, AsRoom(r).tables[n := AsTable(t)];
    assert a.Keys == b.Keys;
    assert forall m :: m in a ==> a[m] == b[m];
  }
  lemma TakeOut(r: RoomState, n: int32, now: int64)
    requires ValidRoom(r, now)
    ensures ValidRoom(r.(Tables := r.Tables - {n}), now) && AsRoom(r.(Tables := r.Tables - {n})).tables == AsRoom(r).tables - {n}
  {
    hide Valid, AsTable, TableRules.Sane, TableRules.Due, TableRules.IsClosed;
    var a, b := AsRoom(r.(Tables := r.Tables - {n})).tables, AsRoom(r).tables - {n};
    assert a.Keys == b.Keys;
    assert forall m :: m in a ==> a[m] == b[m];
  }
  lemma Tell(r: RoomState, k: int64, u: Untold)
    ensures AsRoom(r.(News := r.News[k := u])).news == AsRoom(r).news[k := AsNews(u)]
  {
    hide AsTable;
    var a, b := AsRoom(r.(News := r.News[k := u])).news, AsRoom(r).news[k := AsNews(u)];
    assert a.Keys == b.Keys;
    assert forall m :: m in a ==> a[m] == b[m];
  }
  lemma SamePut(r: RoomState, n: int32, before: TableState, after: TableState, now: int64)
    requires ValidRoom(r, now) && 1 <= n <= 255 && Valid(before) && Valid(after) && after.Now <= now && r.Results < RoomRules.LastResult
    requires TableRules.IsRunning(before) && !TableRules.IsRunning(after) ==> AsTable(after).last.Last?
    ensures T.Running(AsTable(before)) && !T.Running(AsTable(after)) ==> AsTable(after).last.Last?
    ensures ValidRoom(RoomRules.Put(r, n, before, after), now)
    ensures AsRoom(RoomRules.Put(r, n, before, after)) == W.Changed(AsRoom(r), n, AsTable(before), AsTable(after))
  {
    SameClosed(after); SameRunning(before); SameRunning(after);
    var put := if TableRules.IsClosed(after) then r.(Tables := r.Tables - {n}) else r.(Tables := r.Tables[n := after]);
    if TableRules.IsClosed(after) { TakeOut(r, n, now); } else { PutIn(r, n, after, now); }
    if TableRules.IsRunning(before) && !TableRules.IsRunning(after) {
      SameHearers(before); SameResult(n, after);
      Tell(put, r.Results + 1, Untold(RoomRules.ResultOf(n, after), RoomRules.Hearers(before)));
    }
    hide Valid, AsTable, TableRules.Sane, TableRules.Due, TableRules.IsClosed, TableRules.IsRunning, T.Gone, T.Running, RoomRules.ResultOf, RoomRules.Hearers, W.ResultOf, W.Hearers;
  }
  lemma SameHappens(r: RoomState, n: int32, e: Event, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && MayHappen(r.Tables[n], e) && After(r.Tables[n], e).Now <= now && r.Results < RoomRules.LastResult
    ensures W.Open(AsRoom(r))
    ensures var after := RoomRules.Put(r, n, r.Tables[n], After(r.Tables[n], e)); ValidRoom(after, now) && AsRoom(after) == W.Happens(AsRoom(r), n, AsEvent(e))
  {
    RoomIsOpen(r, now);
    var t := r.Tables[n];
    SameNext(t, e);
    if TableRules.IsRunning(t) && !TableRules.IsRunning(After(t, e)) { W.EndsWithAResult(AsTable(t), AsEvent(e)); }
    SamePut(r, n, t, After(t, e), now);
  }
  lemma SameTime(r: RoomState, n: int32, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Results < RoomRules.LastResult
    ensures W.Open(AsRoom(r)) && ValidRoom(RoomRules.Advance(r, n, now), now) && AsRoom(RoomRules.Advance(r, n, now)) == W.Happens(AsRoom(r), n, RT.Time(now))
    ensures n in RoomRules.Advance(r, n, now).Tables ==> RoomRules.Advance(r, n, now).Tables[n] == TableRules.Advance(r.Tables[n], now)
  { SameHappens(r, n, Time(now), now); }

  // T32, T46: a command for a table does there what the rules say, and it is refused exactly when the rules don't allow it.
  lemma SameDoing(r: RoomState, n: int32, c: TableCommand, f: TableFacts, now: int64)
    requires ValidRoom(r, now) && Means(c) && r.Results < RoomRules.LastResult - 1 && (n in r.Tables ==> c.Opening == r.Tables[n].Opening)
    ensures W.Open(AsRoom(r)) && ValidRoom(RoomRules.Do(r, n, c, f, now).0, now)
    ensures AsRoom(RoomRules.Do(r, n, c, f, now).0) == W.HappensAt(AsRoom(r), n, RT.Asked(c.Player, AsCommand(c), AsFacts(f)), now)
  {
    RoomIsOpen(r, now);
    if n in r.Tables {
      SameTime(r, n, now);
      var ready := RoomRules.Advance(r, n, now);
      if n in ready.Tables {
        OpeningStays(r.Tables[n], now);
        SameHappens(ready, n, Asked(c, f), now) by { StaysAt(ready.Tables[n], c, f); }
      }
    }
  }
  lemma OpeningStays(t: TableState, now: int64)
    requires Valid(t) && t.Now <= now <= TableRules.LastTime
    ensures TableRules.Advance(t, now).Opening == t.Opening
  { SameAdvance(t, now); OpeningLater(AsTable(t), now); }
  lemma OpeningLater(t: T.Table, now: int)
    requires TR.Reached(t) && t.now <= now
    ensures T.Later(t, now).opening == t.opening
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  {
    if t.play.Play? && t.play.game.stage != R.Confirming && !(T.Deserted(t) && t.emptied + T.THREE_MINUTES <= now && !(T.OnTheClock(t) && T.TurnEnds(t) < t.emptied + T.THREE_MINUTES)) && T.OnTheClock(t) && T.TurnEnds(t) <= now
    { RT.Passed(t); OpeningLater(T.TurnPasses(T.Wait(t, T.TurnEnds(t))), now); }
  }
  lemma StaysAt(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && Means(c) && c.Opening == t.Opening
    ensures After(t, Asked(c, f)).Now == t.Now
  {}

  lemma LowestIs(s: set<int>, n: int)
    requires n in s && forall m :: m in s ==> n <= m && m >= 1
    ensures W.Lowest(s) == n
  {}
  lemma SameFree(r: RoomState, from: int32)
    requires 1 <= from <= 256 && (forall n :: 1 <= n < from ==> n in r.Tables)
    ensures var n := RoomRules.FreeTable_Loop1(r, from); if W.Free(AsRoom(r)) == {} then n == 0 else n == W.Lowest(W.Free(AsRoom(r)))
    decreases 256 - from
  {
    var free := W.Free(AsRoom(r));
    if from <= 255 { if from in r.Tables { SameFree(r, from + 1); } else { assert from in free; LowestIs(free, from); } }
    else { assert free == {} by { if n :| n in free { assert n in AsRoom(r).tables; } } }
  }
  lemma SameOpening(r: RoomState, settings: TableSettings, maker: int32, now: int64)
    requires ValidRoom(r, now) && TableRules.IsOffered(settings) && maker != 0
    ensures ValidRoom(RoomRules.OpenTable(r, settings, maker, now), now)
    ensures AsRoom(RoomRules.OpenTable(r, settings, maker, now)) == W.OpenOne(AsRoom(r), AsSettings(settings), maker, now)
  {
    SameFree(r, 1);
    var opening := TableRules.After(r.Openings);
    SameOpen(opening, settings, maker, now);
    var n := RoomRules.FreeTable(r);
    if n != 0 {
      var t := TableRules.Open(opening, settings, maker, now);
      assert t.Now == now && !TableRules.IsClosed(t);
      PutIn(r.(Openings := opening), n, t, now);
    }
    hide Valid, AsTable, TableRules.Sane, TableRules.Due, TableRules.IsClosed, TableRules.Open, T.Opens, RoomRules.FreeTable;
  }
  lemma SameMayCome(t: TableState, p: int32)
    requires Valid(t) && p != 0
    ensures RoomRules.MayCome(t, p) <==> !T.Gone(AsTable(t)) && T.MayCome(AsTable(t), p)
  { SameAnswer(t, RoomRules.Come(p, t.Opening), RoomRules.Nothing()); }
  lemma SameTableFor(r: RoomState, p: int32, now: int64, from: int32)
    requires ValidRoom(r, now) && p != 0 && 1 <= from <= 256 && W.Open(AsRoom(r)) && W.UpTo(AsRoom(r), now)
    requires forall n :: 1 <= n < from ==> n !in W.MayComeTo(AsRoom(r), p, now)
    ensures var may := W.MayComeTo(AsRoom(r), p, now); var n := RoomRules.TableFor_Loop1(r, p, now, from); if may == {} then n == 0 else n == W.Lowest(may)
    decreases 256 - from
  {
    hide Valid, AsTable, TableRules.Sane, TableRules.Due, TableRules.IsClosed, T.Gone, T.MayCome, T.Later, RoomRules.MayCome, TableRules.Advance, TR.Reached;
    var may := W.MayComeTo(AsRoom(r), p, now);
    if from <= 255 {
      ThisOne(r, p, now, from);
      if from in may { forall m | m in may ensures from <= m { assert m in r.Tables; } LowestIs(may, from); } else { SameTableFor(r, p, now, from + 1); }
    } else { assert may == {} by { if n :| n in may { assert n in r.Tables; } } }
  }
  lemma ThisOne(r: RoomState, p: int32, now: int64, n: int32)
    requires ValidRoom(r, now) && p != 0 && W.Open(AsRoom(r)) && W.UpTo(AsRoom(r), now)
    ensures n in W.MayComeTo(AsRoom(r), p, now) <==> n in r.Tables && RoomRules.MayCome(TableRules.Advance(r.Tables[n], now), p)
  {
    if n in r.Tables {
      SameAdvance(r.Tables[n], now); SameMayCome(TableRules.Advance(r.Tables[n], now), p);
      assert AsRoom(r).tables[n] == AsTable(r.Tables[n]);
    }
    hide Valid, AsTable, TableRules.IsClosed, T.Gone, T.MayCome, T.Later, RoomRules.MayCome, TableRules.Advance, TR.Reached;
  }
  // T43: Play Now.
  lemma SamePlayNow(r: RoomState, p: int32, now: int64)
    requires ValidRoom(r, now) && p != 0 && r.Results < RoomRules.LastResult - 1
    ensures W.Open(AsRoom(r)) && W.UpTo(AsRoom(r), now)
    ensures ValidRoom(RoomRules.PlayNow(r, p, now), now) && AsRoom(RoomRules.PlayNow(r, p, now)) == W.PlaysNow(AsRoom(r), p, now)
  {
    RoomIsOpen(r, now);
    SameTableFor(r, p, now, 1);
    var n := RoomRules.TableFor(r, p, now);
    if n == 0 { SameOpening(r, RoomRules.PlayNowSettings(), p, now); }
    else { SameDoing(r, n, RoomRules.Come(p, r.Tables[n].Opening), RoomRules.Nothing(), now); }
  }
  lemma NotOpen(r: RoomState, n: int32, c: TableCommand, f: TableFacts, now: int64)
    requires ValidRoom(r, now) && c.Player != 0 && n !in r.Tables && r.Results < RoomRules.LastResult - 1
    ensures RoomRules.Do(r, n, c, f, now).0 == r
  {}
  // T43: leaving the room.
  // One table, and then the rest.
  function LeaveOne(r: RoomState, p: int32, now: int64, n: int32): RoomState
    requires RoomRules.Sane(r, now) && p != 0 && r.Results < RoomRules.LastResult - 1
  { if n in r.Tables then RoomRules.Do(r, n, RoomRules.Leave(p, r.Tables[n].Opening), RoomRules.Nothing(), now).0 else r }
  lemma SameLeaveOne(r: RoomState, p: int32, now: int64, n: int32)
    requires ValidRoom(r, now) && p != 0 && r.Results < RoomRules.LastResult - 1
    ensures W.Open(AsRoom(r)) && ValidRoom(LeaveOne(r, p, now, n), now) && LeaveOne(r, p, now, n).Results <= r.Results + 2
    ensures AsRoom(LeaveOne(r, p, now, n)) == W.HappensAt(AsRoom(r), n, RT.Asked(p, T.LeaveRoom, T.Facts(false, false, false, 0)), now)
  {
    RoomIsOpen(r, now);
    LeavingIs(p, if n in r.Tables then r.Tables[n].Opening else 0);
    if n in r.Tables { SameDoing(r, n, RoomRules.Leave(p, r.Tables[n].Opening), RoomRules.Nothing(), now); }
    else { NothingThere(r, n, RT.Asked(p, T.LeaveRoom, T.Facts(false, false, false, 0)), now); }
    hide *;
    reveal LeaveOne, ValidRoom;
  }
  lemma LeavingIs(p: int32, opening: int32)
    requires p != 0
    ensures var c := RoomRules.Leave(p, opening); Means(c) && c.Player == p && c.Opening == opening && AsCommand(c) == T.LeaveRoom && AsFacts(RoomRules.Nothing()) == T.Facts(false, false, false, 0)
  {}
  lemma NothingThere(r: RoomState, n: int32, e: RT.Event, now: int64)
    requires n !in r.Tables && W.Open(AsRoom(r))
    ensures W.HappensAt(AsRoom(r), n, e, now) == AsRoom(r)
  {}
  lemma LoopOnce(r: RoomState, p: int32, now: int64, from: int32)
    requires RoomRules.Sane(r, now) && p != 0 && 1 <= from <= 255 && r.Results < RoomRules.LastResult - 2 * (256 - from)
    requires RoomRules.Sane(LeaveOne(r, p, now, from), now) && LeaveOne(r, p, now, from).Results <= r.Results + 2
    ensures RoomRules.LeaveRoom_Loop1(r, p, now, from) == RoomRules.LeaveRoom_Loop1(LeaveOne(r, p, now, from), p, now, from + 1)
  { hide RoomRules.Sane, RoomRules.Do; }
  lemma RulesOnce(r: W.Room, p: int, n: int, now: int)
    requires W.Open(r) && 1 <= n <= 255
    ensures W.LeavesFrom(r, p, n, now) == W.LeavesFrom(W.HappensAt(r, n, RT.Asked(p, T.LeaveRoom, T.Facts(false, false, false, 0)), now), p, n + 1, now)
  { hide W.Open, W.HappensAt; }
  lemma SameLeaving(r: RoomState, p: int32, now: int64, from: int32)
    requires ValidRoom(r, now) && p != 0 && 1 <= from <= 256 && r.Results < RoomRules.LastResult - 2 * (256 - from)
    ensures W.Open(AsRoom(r)) && ValidRoom(RoomRules.LeaveRoom_Loop1(r, p, now, from), now)
    ensures AsRoom(RoomRules.LeaveRoom_Loop1(r, p, now, from)) == W.LeavesFrom(AsRoom(r), p, from, now)
    decreases 256 - from
  {
    RoomIsOpen(r, now);
    if from <= 255 {
      SameLeaveOne(r, p, now, from);
      LoopOnce(r, p, now, from);
      RulesOnce(AsRoom(r), p, from, now);
      SameLeaving(LeaveOne(r, p, now, from), p, now, from + 1);
      hide *;
      reveal ValidRoom;
    }
  }
  // THE THEOREM: whoever leaves the room, or loses the connection to it, leaves every table, first to last.
  lemma T43_LeavesTheRoom(r: RoomState, p: int32, now: int64)
    requires ValidRoom(r, now) && p != 0 && r.Results < RoomRules.LastResult - 510
    ensures W.Open(AsRoom(r)) && ValidRoom(RoomRules.LeaveRoom(r, p, now), now) && AsRoom(RoomRules.LeaveRoom(r, p, now)) == W.LeavesFrom(AsRoom(r), p, 1, now)
  { SameLeaving(r, p, now, 1); }
  // T18, for the room.
  lemma SameShotIsOver(r: RoomState, n: int32, shot: Shot, now: int64)
    requires ValidRoom(r, now) && n in r.Tables && r.Tables[n].Now == now && r.Tables[n].Game.Phase == RulesPhase.Moving && Scoring.ValidShot(r.Tables[n].Game, shot) && r.Results < RoomRules.LastResult
    ensures W.Open(AsRoom(r))
    ensures ValidRoom(RoomRules.ShotOver(r, n, shot, now).0, now) && AsRoom(RoomRules.ShotOver(r, n, shot, now).0) == W.Happens(AsRoom(r), n, RT.Stopped(Scoring.AsShot(shot)))
  { SameHappens(r, n, Stopped(shot), now); }
  lemma SameHeard(r: RoomState, k: int64, p: int32)
    ensures AsRoom(RoomRules.Heard(r, k, p)) == W.Hears(AsRoom(r), k, p)
  { var a, b := AsRoom(RoomRules.Heard(r, k, p)), W.Hears(AsRoom(r), k, p); assert a.news == b.news; }
}
