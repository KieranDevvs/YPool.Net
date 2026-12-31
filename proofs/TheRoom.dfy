include "RulesOfTheTable.dfy"
// A room's tables together, written from docs/physics-verification-plan.md (T40, T43, T45 and T46), not from the code.
module TheRoom {
  import opened TheTable
  import opened TableReached
  import opened RulesOfTheTable
  import R = TheRules

  const TABLES := 255

  // What a game came to: "recorded once for each of them", if it was rated and somebody won.
  datatype Result = Result(table: int, opening: int, game: int, whose: map<int, Player>, winner: set<int>, counts: bool)
  datatype News = News(result: Result, who: set<Player>) // and who hasn't heard it yet
  datatype Room = Room(tables: map<int, Table>, openings: int, results: int, news: map<int, News>)

  ghost predicate Open(r: Room)
  {
    0 <= r.results && forall n :: n in r.tables ==> 1 <= n <= TABLES && Reached(r.tables[n]) && !Gone(r.tables[n])
  }
  // Results are numbered from 1 up, and only one that there has been is waiting for anybody.
  ghost predicate NewsFits(r: Room) { forall k :: k in r.news ==> 1 <= k <= r.results }
  ghost predicate UpTo(r: Room, now: int) { forall n :: n in r.tables ==> r.tables[n].now <= now }

  // T45: "When a game ends, everyone there is told who won, or that nobody did, and so is a player whose seat was being kept
  // (T36), or who counted as there but lost their connection before the news reached them".
  function Hearers(t: Table): set<Player> requires Running(t) { People(t.there) + t.play.whose.Values }
  function ResultOf(n: int, t: Table): Result requires t.last.Last?
  {
    Result(n, t.opening, t.last.number, t.last.whose, t.last.winner, t.settings.rated && t.last.winner != {})
  }
  // Table n has changed. T43: "A table closes and forgets everything as soon as nobody is there and T34 isn't keeping a game."
  function Changed(r: Room, n: int, before: Table, after: Table): Room
    requires Running(before) && !Running(after) ==> after.last.Last?
  {
    var put := r.(tables := if Gone(after) then r.tables - {n} else r.tables[n := after]);
    if Running(before) && !Running(after) then put.(results := r.results + 1, news := r.news[r.results + 1 := News(ResultOf(n, after), Hearers(before))]) else put
  }

  lemma EndsWithAResult(t: Table, e: Event)
    requires Reached(t) && Running(t) && Next(t, e).play.None?
    ensures Next(t, e).last.Last?
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { EndsAsked(t, p, c, f); }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { EndsLater(t, now); }
  }
  lemma EndsAsked(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && Allowed(t, p, c, f) && Done(t, p, c, f).play.None?
    ensures Done(t, p, c, f).last.Last?
  {
    if c.Boot? { BootEnds(t, c.who); }
    else if c.Leave? { LeaveEnds(t, p); }
    else if c.LeaveRoom? { if p in t.there { LeaveEnds(t, p); } }
    else if c.Moves? { MoveEndsNone(t, p, c, f); }
    else if c.Rerack? || c.Resign? || c.Ask? || c.Answer? || c.EndAlone? { GameEnds(t, p, c, f); }
    else { OtherEnds(t, p, c, f); }
  }
  lemma MoveEndsNone(t: Table, p: Player, c: Command, f: Facts) requires Reached(t) && Running(t) && c.Moves? && Allowed(t, p, c, f) ensures !Done(t, p, c, f).play.None?
  { hide R.Step; assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), c.move, f); }
  lemma GameEnds(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && (c.Rerack? || c.Resign? || c.Ask? || c.Answer? || c.EndAlone?) && Allowed(t, p, c, f) && Done(t, p, c, f).play.None?
    ensures Done(t, p, c, f).last.Last?
  { hide R.Step; }
  lemma OtherEnds(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && (c.Come? || c.Accept? || c.Decline? || c.Sit? || c.Stand? || c.Start? || c.Confirm? || c.SetPrivacy? || c.Invite?) && Allowed(t, p, c, f) && Done(t, p, c, f).play.None?
    ensures Done(t, p, c, f).last.Last?
  { hide R.Step; }
  lemma LeaveEnds(t: Table, p: Player) requires Reached(t) && Running(t) && p in t.there && Leaves(t, p).play.None? ensures Leaves(t, p).last.Last? {}
  lemma BootEnds(t: Table, who: Player) requires Reached(t) && Running(t) && Boots(t, who).play.None? ensures Boots(t, who).last.Last? {}
  lemma EndsLater(t: Table, now: int)
    requires Reached(t) && Running(t) && t.now <= now && Later(t, now).play.None?
    ensures Later(t, now).last.Last?
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if t.play.game.stage != R.Confirming && !(Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES)) && OnTheClock(t) && TurnEnds(t) <= now
    { Passed(t); EndsLater(TurnPasses(Wait(t, TurnEnds(t))), now); }
  }

  // Something happens at table n.
  ghost function Happens(r: Room, n: int, e: Event): Room
    requires Open(r) && n in r.tables
  {
    NextIsReached(r.tables[n], e);
    if Running(r.tables[n]) && Next(r.tables[n], e).play.None? then EndsWithAResult(r.tables[n], e); Changed(r, n, r.tables[n], Next(r.tables[n], e)) else Changed(r, n, r.tables[n], Next(r.tables[n], e))
  }
  lemma HappensIsOpen(r: Room, n: int, e: Event)
    requires Open(r) && n in r.tables
    ensures Open(Happens(r, n, e))
  { NextIsReached(r.tables[n], e); }
  // ... at that time: whatever was due there comes first.
  ghost function HappensAt(r: Room, n: int, e: Event, now: int): (after: Room)
    requires Open(r)
    ensures Open(after)
  {
    if n !in r.tables then r else
    HappensIsOpen(r, n, Time(now));
    var ready := Happens(r, n, Time(now));
    if n !in ready.tables then ready else HappensIsOpen(ready, n, e); Happens(ready, n, e)
  }

  // The least of them.
  ghost function Lowest(s: set<int>): (n: int)
    requires s != {} && forall m :: m in s ==> m >= 1
    ensures n in s && forall m :: m in s ==> n <= m
  {
    LeastOf(s);
    var n :| n in s && forall m :: m in s ==> n <= m; n
  }
  lemma LeastOf(s: set<int>)
    requires s != {} && forall m :: m in s ==> m >= 1
    ensures exists n :: n in s && forall m :: m in s ==> n <= m
    decreases s
  {
    var a :| a in s;
    if exists b :: b in s && b < a {
      var rest := s - {a};
      var b :| b in s && b < a;
      assert b in rest;
      LeastOf(rest);
      var n :| n in rest && forall m :: m in rest ==> n <= m;
      assert n <= b;
      forall m | m in s ensures n <= m { if m != a { assert m in rest; } }
    } else { assert forall m :: m in s ==> a <= m; }
  }

  // T43: "A table opens when its maker asks, if the room has one free, public, with the settings they picked and them as host."
  function Free(r: Room): set<int> { set n | 1 <= n <= TABLES && n !in r.tables }
  ghost function OpenOne(r: Room, settings: Settings, maker: Player, now: int): Room
  {
    if Free(r) == {} then r
    else r.(tables := r.tables[Lowest(Free(r)) := Opens(AfterNumber(r.openings), settings, maker, now)], openings := AfterNumber(r.openings))
  }
  // "Play Now takes a player to the lowest-numbered table they may watch or play at and aren't at already, or opens a rated
  // 8-ball one, with today's other settings [no timer, forfeits], if there is none."
  const USUAL := Settings(false, false, true, Untimed, true)
  ghost function MayComeTo(r: Room, p: Player, now: int): set<int>
    requires Open(r) && UpTo(r, now)
  { set n | n in r.tables && !Gone(Later(r.tables[n], now)) && MayCome(Later(r.tables[n], now), p) }
  ghost function PlaysNow(r: Room, p: Player, now: int): Room
    requires Open(r) && UpTo(r, now)
  {
    if MayComeTo(r, p, now) == {} then OpenOne(r, USUAL, p, now) else HappensAt(r, Lowest(MayComeTo(r, p, now)), Asked(p, Come, Facts(false, false, false, 0)), now)
  }
  // "Losing the connection counts as leaving, in every rule": whoever leaves the room leaves every table.
  ghost function LeavesFrom(r: Room, p: Player, n: int, now: int): Room
    requires Open(r) && 1 <= n
    decreases TABLES + 1 - n
  {
    if n > TABLES then r else LeavesFrom(HappensAt(r, n, Asked(p, LeaveRoom, Facts(false, false, false, 0)), now), p, n + 1, now)
  }
  function Hears(r: Room, k: int, p: Player): Room
  {
    if k !in r.news then r else if r.news[k].who - {p} == {} then r.(news := r.news - {k}) else r.(news := r.news[k := r.news[k].(who := r.news[k].who - {p})])
  }
}
