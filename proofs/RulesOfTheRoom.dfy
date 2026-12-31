include "TheRoom.dfy"
include "RulesOfSeats.dfy"
// The plan's rules for a room as a whole (T40, T43, T45 and T46), one theorem each.
module RulesOfTheRoom {
  import opened TheTable
  import opened TableReached
  import opened RulesOfTheTable
  import opened RulesOfEnding
  import opened TheRoom
  import S = RulesOfSeats
  import R = TheRules

  // ---- T46: "Nothing that happens at one table changes anything at another" ----

  lemma T46_EachAlone(r: Room, n: int, e: Event, now: int, other: int)
    requires Open(r) && other != n
    ensures (other in HappensAt(r, n, e, now).tables <==> other in r.tables) && (other in r.tables ==> HappensAt(r, n, e, now).tables[other] == r.tables[other])
  {}
  // And what becomes of a table depends on nothing but itself and what happens there.
  lemma T46_OnlyItself(r: Room, s: Room, n: int, e: Event, now: int)
    requires Open(r) && Open(s) && n in r.tables && n in s.tables && r.tables[n] == s.tables[n]
    ensures (n in HappensAt(r, n, e, now).tables <==> n in HappensAt(s, n, e, now).tables)
    ensures n in HappensAt(r, n, e, now).tables ==> HappensAt(r, n, e, now).tables[n] == HappensAt(s, n, e, now).tables[n]
  {}

  // ---- T43 ----

  // "A table opens when its maker asks, if the room has one free, public, with the settings they picked and them as host."
  ghost predicate TheFirst(n: int, s: set<int>) { n in s && forall m :: m in s ==> n <= m }
  lemma T43_Opens(r: Room, settings: Settings, maker: Player, now: int) returns (n: int)
    requires Offered(settings)
    ensures Free(r) == {} ==> OpenOne(r, settings, maker, now) == r
    ensures Free(r) != {} ==> TheFirst(n, Free(r)) && n in OpenOne(r, settings, maker, now).tables
    ensures Free(r) != {} ==> var t := OpenOne(r, settings, maker, now).tables[n]; t.privacy == Public && t.settings == settings && t.host == {maker} && t.there == [maker]
    ensures Free(r) != {} ==> forall m :: m in r.tables ==> m in OpenOne(r, settings, maker, now).tables && OpenOne(r, settings, maker, now).tables[m] == r.tables[m]
  { n := 0; if Free(r) != {} { n := Lowest(Free(r)); } }
  // "Play Now takes a player to the lowest-numbered table they may watch or play at and aren't at already, or opens a rated
  // 8-ball one".
  lemma T43_PlayNow(r: Room, p: Player, now: int) returns (n: int)
    requires Open(r) && UpTo(r, now)
    ensures MayComeTo(r, p, now) == {} ==> PlaysNow(r, p, now) == OpenOne(r, USUAL, p, now)
    ensures MayComeTo(r, p, now) != {} ==> TheFirst(n, MayComeTo(r, p, now)) && n in PlaysNow(r, p, now).tables && p in PlaysNow(r, p, now).tables[n].there
    ensures MayComeTo(r, p, now) != {} ==> forall m :: m in r.tables && m != n ==> m in PlaysNow(r, p, now).tables && PlaysNow(r, p, now).tables[m] == r.tables[m]
  {
    var may := MayComeTo(r, p, now);
    n := 0;
    if may != {} {
      n := Lowest(may);
      CameTo(r, p, n, now);
      forall m | m in r.tables && m != n ensures m in PlaysNow(r, p, now).tables && PlaysNow(r, p, now).tables[m] == r.tables[m]
      { T46_EachAlone(r, n, Asked(p, Come, Facts(false, false, false, 0)), now, m); }
      hide HappensAt, Open;
    }
  }
  lemma CameTo(r: Room, p: Player, n: int, now: int)
    requires Open(r) && UpTo(r, now) && n in MayComeTo(r, p, now)
    ensures var after := HappensAt(r, n, Asked(p, Come, Facts(false, false, false, 0)), now); n in after.tables && after.tables[n] == Comes(Later(r.tables[n], now), p) && p in after.tables[n].there
  {
    LaterIsReached(r.tables[n], now);
    HappensIsOpen(r, n, Time(now));
    var t := Later(r.tables[n], now);
    assert n in Happens(r, n, Time(now)).tables && Happens(r, n, Time(now)).tables[n] == t;
    assert Allowed(t, p, Come, Facts(false, false, false, 0));
    assert Comes(t, p).there == t.there + [p];
    hide Later, Reached;
  }
  // "Losing the connection counts as leaving, in every rule": afterwards they are at no table, and nobody's invitation to
  // them is open.
  lemma T43_LeavesEveryTable(r: Room, p: Player, from: int, now: int)
    requires Open(r) && 1 <= from && forall n :: n in r.tables && n < from ==> p !in r.tables[n].there && p !in r.tables[n].invitations
    ensures Open(LeavesFrom(r, p, from, now))
    ensures forall n :: n in LeavesFrom(r, p, from, now).tables ==> p !in LeavesFrom(r, p, from, now).tables[n].there && p !in LeavesFrom(r, p, from, now).tables[n].invitations
    decreases TABLES + 1 - from
  {
    if from <= TABLES {
      var e := Asked(p, LeaveRoom, Facts(false, false, false, 0));
      var next := HappensAt(r, from, e, now);
      forall n | n in next.tables && n < from + 1 ensures p !in next.tables[n].there && p !in next.tables[n].invitations
      { if n == from { LeftThere(r, p, from, now); } else { T46_EachAlone(r, from, e, now, n); } }
      T43_LeavesEveryTable(next, p, from + 1, now);
    }
  }
  lemma LeftThere(r: Room, p: Player, n: int, now: int)
    requires Open(r) && n in r.tables
    ensures var after := HappensAt(r, n, Asked(p, LeaveRoom, Facts(false, false, false, 0)), now); n in after.tables ==> p !in after.tables[n].there && p !in after.tables[n].invitations
  {
    HappensIsOpen(r, n, Time(now));
    var ready := Happens(r, n, Time(now));
    if n in ready.tables {
      var t := ready.tables[n];
      assert Allowed(t, p, LeaveRoom, Facts(false, false, false, 0));
      if p in t.there { LeavesIs(t, p); NotThere(t, p); }
    }
  }
  lemma NotThere(t: Table, p: Player)
    requires Reached(t) && p in t.there
    ensures p !in Leaves(t, p).there
  {
    if Seated(t, p) { StandsUpIs(t, p); WithoutIs(StandsUp(t, p).there, p); } else { WithoutIs(t.there, p); }
  }

  // ---- T40 and T45: results ----

  // Every game that ends adds one result, for the two whose game it was, and nothing else does.
  lemma T40_OneResult(r: Room, n: int, e: Event)
    requires Open(r) && n in r.tables
    ensures var t, after := r.tables[n], Happens(r, n, e);
      if Running(t) && Next(t, e).play.None? then
        after.results == r.results + 1 && after.results in after.news && after.news[after.results].result.whose == t.play.whose && after.news[after.results].result.game == t.play.number
        && after.news[after.results].result.table == n && after.news[after.results].result.winner == S.Winner(t, e) <= {0, 1}
        && (after.news[after.results].result.counts <==> t.settings.rated && after.news[after.results].result.winner != {})
      else after.results == r.results && after.news == r.news
  { if Running(r.tables[n]) && Next(r.tables[n], e).play.None? { S.T40_TheTwoWhoStarted(r.tables[n], e); S.T40_TheWinner(r.tables[n], e); S.T43_SettingsStay(r.tables[n], e); } }
  // "everyone there is told who won, or that nobody did, and so is a player whose seat was being kept, or who counted as
  // there but lost their connection before the news reached them".
  lemma T45_EveryoneHears(r: Room, n: int, e: Event, p: Player)
    requires Open(r) && n in r.tables && Running(r.tables[n]) && Next(r.tables[n], e).play.None?
    requires p in r.tables[n].there || p in r.tables[n].play.whose.Values
    ensures var after := Happens(r, n, e); after.results in after.news && p in after.news[after.results].who
  {}
  // All that can happen in a room: something at a table, a table opened, Play Now, somebody leaving, or a result reaching
  // somebody's screen.
  datatype Happening = AtTable(n: int, e: Event, now: int) | Opened(settings: Settings, maker: Player, now: int) | PlayedNow(p: Player, now: int)
    | LeftTheRoom(p: Player, now: int) | Heard(k: int, p: Player)
  ghost predicate CanBe(r: Room, h: Happening)
  { match h case Opened(settings, _, _) => Offered(settings) case PlayedNow(_, now) => UpTo(r, now) case _ => true }
  ghost function Afterwards(r: Room, h: Happening): Room
    requires Open(r) && CanBe(r, h)
  {
    match h
    case AtTable(n, e, now) => HappensAt(r, n, e, now)
    case Opened(settings, maker, now) => OpenOne(r, settings, maker, now)
    case PlayedNow(p, now) => PlaysNow(r, p, now)
    case LeftTheRoom(p, now) => LeavesFrom(r, p, 1, now)
    case Heard(k, p) => Hears(r, k, p)
  }
  // Nothing takes a result from a player before their screen has it...
  ghost predicate AllKept(r: Room, after: Room) { r.results <= after.results && NewsFits(after) && forall k :: k in r.news ==> k in after.news && after.news[k] == r.news[k] }
  lemma T45_UntilTheyHave(r: Room, h: Happening)
    requires Open(r) && NewsFits(r) && CanBe(r, h)
    ensures Open(Afterwards(r, h)) && NewsFits(Afterwards(r, h))
    ensures forall k, p: Player :: k in r.news && p in r.news[k].who && h != Heard(k, p) ==>
      k in Afterwards(r, h).news && p in Afterwards(r, h).news[k].who && Afterwards(r, h).news[k].result == r.news[k].result
  {
    match h
    case AtTable(n, e, now) => KeptAt(r, n, e, now);
    case Opened(settings, maker, now) => OpenedOne(r, settings, maker, now);
    case PlayedNow(p, now) => if MayComeTo(r, p, now) == {} { OpenedOne(r, USUAL, p, now); } else { KeptAt(r, Lowest(MayComeTo(r, p, now)), Asked(p, Come, Facts(false, false, false, 0)), now); }
    case LeftTheRoom(p, now) => KeptFrom(r, p, 1, now);
    case Heard(k, p) => forall j, q: Player | j in r.news && q in r.news[j].who && h != Heard(j, q) ensures j in Hears(r, k, p).news && q in Hears(r, k, p).news[j].who && Hears(r, k, p).news[j].result == r.news[j].result { T45_OthersKeepTheirs(r, k, p, j, q); }
  }
  lemma KeptAt(r: Room, n: int, e: Event, now: int)
    requires Open(r) && NewsFits(r)
    ensures Open(HappensAt(r, n, e, now)) && AllKept(r, HappensAt(r, n, e, now))
  {
    if n in r.tables {
      KeptThere(r, n, Time(now)); HappensIsOpen(r, n, Time(now));
      if n in Happens(r, n, Time(now)).tables { KeptThere(Happens(r, n, Time(now)), n, e); }
    }
    hide Happens, Open;
  }
  lemma KeptThere(r: Room, n: int, e: Event) requires Open(r) && NewsFits(r) && n in r.tables ensures AllKept(r, Happens(r, n, e)) {}
  lemma OpenedOne(r: Room, settings: Settings, maker: Player, now: int)
    requires Open(r) && Offered(settings)
    ensures Open(OpenOne(r, settings, maker, now)) && OpenOne(r, settings, maker, now).news == r.news && OpenOne(r, settings, maker, now).results == r.results
  { if Free(r) != {} { OpensIsReached(AfterNumber(r.openings), settings, maker, now); } }
  lemma KeptFrom(r: Room, p: Player, n: int, now: int)
    requires Open(r) && NewsFits(r) && 1 <= n
    ensures Open(LeavesFrom(r, p, n, now)) && AllKept(r, LeavesFrom(r, p, n, now))
    decreases TABLES + 1 - n
  {
    if n <= TABLES {
      var e := Asked(p, LeaveRoom, Facts(false, false, false, 0));
      KeptAt(r, n, e, now);
      KeptFrom(HappensAt(r, n, e, now), p, n + 1, now);
    }
    hide HappensAt, Open;
  }
  lemma T45_OthersKeepTheirs(r: Room, k: int, p: Player, j: int, q: Player)
    requires j in r.news && q in r.news[j].who && (k != j || p != q)
    ensures j in Hears(r, k, p).news && q in Hears(r, k, p).news[j].who && Hears(r, k, p).news[j].result == r.news[j].result
  { if k == j { assert q in r.news[k].who - {p}; } }
  // ... and then it is theirs no more, so they aren't told twice.
  lemma T45_Once(r: Room, k: int, p: Player)
    ensures k in Hears(r, k, p).news ==> p !in Hears(r, k, p).news[k].who
  {}
}
