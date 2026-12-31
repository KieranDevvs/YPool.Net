include "TheRules.dfy"
// The rules around the game, written from docs/physics-verification-plan.md (T33 to T37, T40, T42 and T43), not from the
// code. SameTable.dfy proves that the game's own code does exactly this; RulesOfTheTable.dfy proves the plan's rules from it
// one by one.
module TheTable {
  import R = TheRules

  type Player = int
  datatype Privacy = Public | Protected | Private
  datatype Timer = Untimed | Seconds(count: int)
  datatype Settings = Settings(nineBall: bool, training: bool, rated: bool, timer: Timer, forfeits: bool)

  // Times are in milliseconds.
  const THREE_MINUTES := 180_000
  const DELAY := 1_000        // T33's stated delay
  const CONFIRMING := 10_000  // T35's stated delay for both tables to confirm a start

  datatype Request = Request(number: int, toLeave: bool)

  // The game being played, if there is one.
  datatype Play = None | Play(
    number: int,
    game: R.Game,
    whose: map<int, Player>,   // each seat's player: whoever last sat in it since the game started
    confirmed: set<int>,       // the seats whose tables have confirmed the start
    turn: int,                 // the number of the turn: one for each shot and each choice of a group
    since: int,                // when that turn became theirs
    kept: map<int, int>,       // how long each seat's player has kept the other waiting
    asked: map<int, Request>,  // the open requests to cancel, by the seat that asked
    refused: set<int>,         // the seats that can't ask again yet
    first: int,                // the seat with the first shot
    struck: bool,              // a shot has been struck
    again: bool)               // same rack and draw as the last game

  // The last game, until the next one starts.
  datatype Last = Never | Last(number: int, whose: map<int, Player>, first: int, struck: bool, winner: set<int>)

  datatype Table = Table(
    opening: int,
    settings: Settings,
    now: int,
    privacy: Privacy,
    there: seq<Player>,        // who is at the table, whoever has been there longest first
    host: set<Player>,         // one, unless nobody is there
    invited: set<Player>,
    barred: set<Player>,
    told: set<Player>,         // those of them who know it
    unaware: set<Player>,      // those of them who counted as invited, were away, and still think they do
    invitations: map<Player, set<Player>>, // unanswered: who to, and who from
    seated: map<int, Player>,
    pressed: map<int, int>,    // the seats that have pressed start, and when
    emptied: int,              // when the second of the two seats emptied, if both are empty
    play: Play,
    last: Last,
    games: int, turns: int, requests: int) // the last numbers given out

  function Other(seat: int): int { 1 - seat }
  function AfterNumber(n: int): int { if n == 0x7FFF_FFFF then 1 else n + 1 }
  function SeatsOf(settings: Settings): set<int> { if settings.training then {0} else {0, 1} }

  predicate Running(t: Table) { t.play.Play? }
  // "from the moment both tables have confirmed its start until it ends"
  predicate Confirmed(t: Table) { t.play.Play? && t.play.game.stage != R.Confirming }
  predicate Seated(t: Table, p: Player) { p in t.seated.Values }
  // T36: "In a rated game, a seat is its player's until the game ends."
  predicate HasPlace(t: Table, p: Player) { Running(t) && t.settings.rated && p in t.play.whose.Values }

  // T43: "A table closes and forgets everything as soon as nobody is there and T34 isn't keeping a game."
  predicate Gone(t: Table) { t.there == [] && !(t.settings.rated && Running(t)) }

  // ---- T33: the clock ----

  // "the table's setting (five to 99 seconds, as today's box for it takes)"; T38: training has no clock, and isn't rated.
  predicate Offered(s: Settings) { (s.timer.Seconds? ==> 5 <= s.timer.count <= 99) && (s.training ==> !s.rated && s.timer == Untimed) }

  predicate WaitsForAMove(t: Table) { t.play.Play? && t.play.game.stage in {R.Aiming, R.Choosing} }
  // "Every shot, and every choice of group, gets the full time ... the table's setting, or three minutes for a shot with
  // ball in hand". "On an untimed table it never passes for that".
  predicate OnTheClock(t: Table) { WaitsForAMove(t) && !t.settings.training && t.settings.timer.Seconds? }
  function FullTime(t: Table): int requires OnTheClock(t) { if t.play.game.ballInHand then THREE_MINUTES else 1000 * t.settings.timer.count }
  function TurnEnds(t: Table): int requires OnTheClock(t) { t.play.since + FullTime(t) }

  // ---- T34: ending early ----

  // "by not moving on an untimed table or by being away on a timed one"; "Only time the waiting player has spent in their
  // own seat counts".
  predicate KeepsWaiting(t: Table, seat: int)
  {
    && Confirmed(t) && !t.settings.training && seat in {0, 1} && Other(seat) in t.seated
    && if t.settings.timer.Seconds? then seat !in t.seated else WaitsForAMove(t) && t.play.game.shooter == seat
  }
  // "for three minutes, plus the delay T33 allows", "but do neither while balls are moving".
  predicate MayEndAlone(t: Table, seat: int)
    requires t.play.Play? ==> t.play.kept.Keys == {0, 1}
  {
    WaitsForAMove(t) && !t.settings.training && seat in {0, 1} && seat in t.seated && t.play.kept[Other(seat)] >= THREE_MINUTES + DELAY
  }
  // "If both players have left a rated game, it waits three minutes for either to come back, then is cancelled."
  predicate Deserted(t: Table) { Confirmed(t) && t.settings.rated && t.seated == map[] }

  // Time goes by, and nothing else happens.
  function Wait(t: Table, now: int): (after: Table)
    requires t.play.Play? ==> t.play.kept.Keys == {0, 1}
    ensures Whole(t) && t.now <= now ==> Whole(after)
  {
    if t.play.None? then t.(now := now)
    else t.(now := now, play := t.play.(kept := map seat | seat in {0, 1} :: t.play.kept[seat] + if KeepsWaiting(t, seat) then now - t.now else 0))
  }

  // Nothing that happens by itself is late.
  predicate UpToDate(t: Table)
  {
    && (t.play.Play? && t.play.game.stage == R.Confirming ==> t.now < t.play.since + CONFIRMING)
    && (Deserted(t) ==> t.now < t.emptied + THREE_MINUTES)
    && (OnTheClock(t) ==> t.now < TurnEnds(t))
  }
  // All that happens by itself, each at its own time.
  function Later(t: Table, now: int): (after: Table)
    requires Whole(t) && t.now <= now && UpToDate(t)
    ensures Whole(after) && after.now == now && UpToDate(after)
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  {
    if t.play.None? then Wait(t, now)
    else if t.play.game.stage == R.Confirming then
      // T35: "or a table doesn't within a stated delay, the game is cancelled, with no winner"
      var at := t.play.since + CONFIRMING;
      if at <= now then Later(Finish(Wait(t, at), {}), now) else Wait(t, now)
    else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) then
      Later(Finish(Wait(t, t.emptied + THREE_MINUTES), {}), now)
    else if OnTheClock(t) && TurnEnds(t) <= now then
      // T33: "the turn passes, with ball in hand, exactly when that runs out"
      Later(TurnPasses(Wait(t, TurnEnds(t))), now)
    else Wait(t, now)
  }
  function TurnPasses(t: Table): (after: Table)
    requires Whole(t) && OnTheClock(t)
    ensures Whole(after) && after.play.Play? && after.play.since == t.now == after.now
  {
    NewTurn(NoRequests(t), R.Step(t.play.game, R.TimeOut))
  }

  // A turn begins, and has its full time from now.
  function NewTurn(t: Table, game: R.Game): Table requires t.play.Play?
  {
    t.(play := t.play.(game := game, turn := AfterNumber(t.turns), since := t.now), turns := AfterNumber(t.turns))
  }
  // T34: "A request lapses when ... a shot is struck or judged, a turn's time runs out, a seat changes hands, or the game ends."
  function NoRequests(t: Table): Table requires t.play.Play? { t.(play := t.play.(asked := map[])) }

  // ---- the end of a game ----

  // T34: "a player who had asked to cancel so that they could leave, and whose request was agreed to or still open, leaves
  // then, but nobody else has to."
  function Finish(t: Table, winner: set<int>): (after: Table)
    requires Whole(t) && t.play.Play?
    ensures Whole(after) && after.play.None? && after.now == t.now
  {
    var ended := t.(play := None, last := Last(t.play.number, t.play.whose, t.play.first, t.play.struck, winner));
    var one := if 0 in t.play.asked && t.play.asked[0].toLeave then TakenOff(ended, t.play.whose[0]) else ended;
    if 1 in t.play.asked && t.play.asked[1].toLeave then TakenOff(one, t.play.whose[1]) else one
  }

  // Someone is no longer at the table. T43: "Standing up or leaving frees a seat"; "if they leave, whoever has been there
  // longest takes over"; T35: a press counts only until "a seat changed".
  function TakenOff(t: Table, p: Player): (after: Table)
    ensures Whole(t) ==> Whole(after)
    ensures after.play == t.play && after.now == t.now
  {
    if p !in t.there then t else
    var up := if Seated(t, p) then StoodUp(t, p) else t;
    var there := Without(t.there, p);
    var host := if there == [] then {} else if p in t.host then {there[0]} else t.host;
    up.(there := there, host := host, invited := up.invited + host)
  }
  function Without(s: seq<Player>, p: Player): seq<Player>
  {
    if s == [] then [] else if s[0] == p then s[1..] else [s[0]] + Without(s[1..], p)
  }
  function StoodUp(t: Table, p: Player): Table
  {
    t.(seated := map seat | seat in t.seated && t.seated[seat] != p :: t.seated[seat], pressed := map[], emptied := t.now)
  }

  // ---- what the server finds out about a command for itself ----
  datatype Facts = Facts(
    fits: bool,     // the strike is one the controls can make (T19), or the ball's new spot is free
    isBreak: bool,  // "every other ball is exactly where it was racked"
    reaches: bool,  // an invitation would reach the player (T43)
    draw: int)      // the seat drawn for the first turn (T25)

  datatype Move = Strike(ball: int) | Place(ball: int) | Call(pocket: int) | Choose(colour: R.Colour)

  // What a player at this table, or on their way to it, can ask.
  datatype Command =
    | Come | Accept | Decline | Leave
    | LeaveRoom                              // or lose the connection: "Losing the connection counts as leaving, in every rule"
    | Sit(seat: int) | Stand
    | Start(against: Player)
    | Confirm(game: int)                     // by their table, by itself
    | Moves(game: int, turn: int, move: Move)
    | Rerack(game: int)
    | Resign(game: int)
    | Ask(game: int, toLeave: bool)
    | Answer(game: int, request: int, yes: bool)
    | EndAlone(game: int, over: Player, forfeit: bool)
    | SetPrivacy(privacy: Privacy) | Invite(who: Player) | Boot(who: Player)

  function SeatOf(t: Table, p: Player): int { if 0 in t.seated && t.seated[0] == p then 0 else 1 }

  // T43: "Private: only they can do either"; "A boot bars a player from that table until they are invited again"; "T36 comes
  // before all of this".
  predicate MayCome(t: Table, p: Player)
  {
    p !in t.there && (HasPlace(t, p) || (p !in t.barred && (t.privacy == Private ==> p in t.invited)))
  }
  // T43: "Public: anyone can watch or take a free seat. Protected: anyone can watch, only the host and the invited can sit."
  // "A player holds at most one seat at a table." T36: "Nobody else can play ... in their name, and if they drop out they can
  // always come back to it."
  predicate MaySit(t: Table, p: Player, seat: int)
  {
    && p in t.there && !Seated(t, p) && seat in SeatsOf(t.settings) && seat !in t.seated
    && if Running(t) && t.settings.rated then seat in t.play.whose && t.play.whose[seat] == p else t.privacy != Public ==> p in t.invited
  }
  // T35: "no game is running, both seats are taken by two different players"; "A press counts only against the opponent it
  // was made against". T38: training starts when they press start.
  predicate MayStart(t: Table, p: Player, against: Player)
  {
    Seated(t, p) && !Running(t) && (!t.settings.training ==> Other(SeatOf(t, p)) in t.seated && t.seated[Other(SeatOf(t, p))] == against)
  }
  predicate InGame(t: Table, p: Player, game: int) { Seated(t, p) && Confirmed(t) && t.play.number == game }

  // T19 and T38, for a move by the player in that seat.
  predicate MoveAllowed(g: R.Game, seat: int, move: Move, fits: bool)
    requires R.Legal(g)
  {
    && g.shooter == seat
    && match move
       case Strike(ball) => g.stage == R.Aiming && fits && if g.training then ball in g.table else ball == R.CUE
       case Place(ball) => g.stage == R.Aiming && fits && if g.training then ball in R.Rack(g.nineBall) else ball == R.CUE && g.ballInHand
       case Call(pocket) => g.stage == R.Aiming && 0 <= pocket < R.POCKETS && R.EightIsRight(g)
       case Choose(_) => g.stage == R.Choosing
  }

  predicate Allowed(t: Table, p: Player, c: Command, f: Facts)
    requires Whole(t)
  {
    && !Gone(t)
    && match c
       case Come => MayCome(t, p)
       // T43: "accept it, which brings them to the table, or decline it".
       case Accept => p in t.invitations && (p in t.there || MayCome(t, p))
       case Decline => p in t.invitations
       case Leave => p in t.there
       case LeaveRoom => true
       case Sit(seat) => MaySit(t, p, seat)
       case Stand => Seated(t, p)
       case Start(against) => MayStart(t, p, against)
       case Confirm(game) => Seated(t, p) && Running(t) && t.play.number == game && t.play.game.stage == R.Confirming && SeatOf(t, p) !in t.play.confirmed
       // T32: "accepted if and only if the player sent it during that same turn and these rules allow it at that moment".
       case Moves(game, turn, move) => InGame(t, p, game) && t.play.turn == turn && MoveAllowed(t.play.game, SeatOf(t, p), move, f.fits)
       // T38: "re-rack at any time".
       case Rerack(game) => InGame(t, p, game) && t.settings.training
       // T34: "Players resign only for themselves."
       case Resign(game) => InGame(t, p, game)
       // T34: "A player can have only one request open, and once their opponent has refused can ask again only after another
       // shot has been struck or a new game has started."
       case Ask(game, _) => InGame(t, p, game) && !t.settings.training && SeatOf(t, p) !in t.play.asked && SeatOf(t, p) !in t.play.refused
       case Answer(game, request, _) => InGame(t, p, game) && !t.settings.training && Other(SeatOf(t, p)) in t.play.asked && t.play.asked[Other(SeatOf(t, p))].number == request
       // T34: "the other can cancel alone, or forfeit them if the table allows it".
       case EndAlone(game, over, forfeit) => InGame(t, p, game) && MayEndAlone(t, SeatOf(t, p)) && t.play.whose[Other(SeatOf(t, p))] == over && (forfeit ==> t.settings.forfeits)
       // T43: "Only the host invites, boots or sets the privacy, and they can't boot themselves"; "invite any other player".
       case SetPrivacy(_) => p in t.host
       case Invite(who) => p in t.host && who != p && f.reaches
       // T43: "Nobody, player or watcher, can be booted from a table while a rated game runs there".
       case Boot(who) => p in t.host && who != p && !(t.settings.rated && Confirmed(t))
  }

  // What it does. (A command that isn't allowed changes nothing.)
  function Done(t: Table, p: Player, c: Command, f: Facts): Table
    requires Whole(t) && Allowed(t, p, c, f)
  {
    match c
    case Come => Comes(t, p)
    case Accept => if p in t.there then Answered(t, p) else Comes(t, p)
    case Decline => Answered(t, p)
    case Leave => Leaves(t, p)
    // T43: an invitation goes "when they ... leave the room".
    case LeaveRoom => Answered(if p in t.there then Leaves(t, p) else t, p)
    case Sit(seat) => Sits(t, p, seat)
    case Stand => StandsUp(t, p)
    case Start(_) => Presses(t, SeatOf(t, p), f.draw)
    case Confirm(_) => Confirms(t, SeatOf(t, p))
    case Moves(_, _, move) => Moved(t, SeatOf(t, p), move, f)
    case Rerack(_) => NewTurn(t, R.Step(t.play.game, R.Rerack))
    // T24: "Whoever resigns or is forfeited loses; a cancelled game has no winner." T38: training has no winner.
    case Resign(_) => Finish(t, if t.settings.training then {} else {Other(SeatOf(t, p))})
    case Ask(_, toLeave) => t.(play := t.play.(asked := t.play.asked[SeatOf(t, p) := Request(AfterNumber(t.requests), toLeave)]), requests := AfterNumber(t.requests))
    // T34: "a yes to a request to cancel ends the game there and then". "A request lapses when it is refused".
    case Answer(_, _, yes) =>
      if yes then Finish(t, {})
      else t.(play := t.play.(asked := t.play.asked - {Other(SeatOf(t, p))}, refused := t.play.refused + {Other(SeatOf(t, p))}))
    case EndAlone(_, _, forfeit) => Finish(t, if forfeit then {SeatOf(t, p)} else {})
    // T43: "A change of privacy removes nobody already there."
    case SetPrivacy(privacy) => t.(privacy := privacy)
    // T43: "they count as invited from the moment they were invited until they are booted or the table closes".
    case Invite(who) => t.(invited := t.invited + {who}, barred := t.barred - {who}, told := t.told - {who}, unaware := t.unaware - {who},
                           invitations := t.invitations[who := (if who in t.invitations then t.invitations[who] else {}) + t.host])
    case Boot(who) => Boots(t, who)
  }

  // T43: "they notice nothing until they try to come in": a player who is turned away learns that they were booted.
  function TurnedAway(t: Table, p: Player, c: Command): Table
  {
    if (c.Come? || (c.Accept? && p in t.invitations)) && !Gone(t) && p !in t.there && !HasPlace(t, p) && p in t.barred then t.(told := t.told + {p}, unaware := t.unaware - {p}) else t
  }

  function Answered(t: Table, p: Player): Table { t.(invitations := t.invitations - {p}) }

  // T43: an invitation goes when they "come to the table"; "if nobody is there, the first to come in" is the host; "so, from
  // then on, does anyone who has hosted or sat there" count as invited.
  function Comes(t: Table, p: Player): Table
  {
    Answered(t, p).(there := t.there + [p], host := if t.there == [] then {p} else t.host, invited := t.invited + if t.there == [] then {p} else {})
  }
  // T35: "If a player stands up or leaves before their table has [confirmed] ..., the game is cancelled, with no winner."
  function StandsUp(t: Table, p: Player): Table
    requires Whole(t) && Seated(t, p)
  {
    var off := if Running(t) && t.play.game.stage == R.Confirming && SeatOf(t, p) !in t.play.confirmed then Finish(t, {}) else t;
    StoodUp(off, p)
  }
  function Leaves(t: Table, p: Player): Table
    requires Whole(t) && p in t.there
  {
    TakenOff(if Seated(t, p) then StandsUp(t, p) else t, p)
  }

  function Sits(t: Table, p: Player, seat: int): Table
    requires Whole(t) && MaySit(t, p, seat)
  {
    var sat := t.(seated := t.seated[seat := p], pressed := map[], invited := t.invited + {p});
    if !Running(t) then sat
    else if seat in t.play.whose && t.play.whose[seat] == p then
      // T34: "The three minutes start again when the player they are counted against ..., on a timed table, comes back."
      if t.settings.timer.Seconds? then sat.(play := t.play.(kept := t.play.kept[seat := 0])) else sat
    else
      // "Someone new takes on its group and fouls, with a full clock, and any right to cancel or forfeit over the player
      // before them ends." "Only time the waiting player has spent in their own seat counts". Their own table confirms too.
      var taken := sat.(play := t.play.(whose := t.play.whose[seat := p], kept := map[0 := 0, 1 := 0], asked := map[],
                                        refused := t.play.refused - {seat}, confirmed := if Confirmed(t) then t.play.confirmed else t.play.confirmed - {seat}));
      if !Confirmed(t) || (WaitsForAMove(t) && t.play.game.shooter == seat) then NewTurn(taken, t.play.game) else taken
  }

  // T35: "both have pressed start since the last game ended or a seat changed (in an unrated game, one of them is enough)";
  // a press "lapses after three minutes".
  predicate Counts(t: Table, seat: int) { seat in t.pressed && t.now < t.pressed[seat] + THREE_MINUTES }
  function Presses(t: Table, seat: int, draw: int): Table
    requires Whole(t) && !Running(t)
  {
    if t.settings.training || !t.settings.rated || Counts(t, Other(seat)) then Starts(t, draw) else t.(pressed := t.pressed[seat := t.now])
  }

  // T25: "If the same two play again at that table, the first turn goes to the player who didn't have it last time, however
  // that game went ...; but after a game of theirs that was cancelled before anyone struck, it stays with the same player,
  // and so do the rack and the break's draw."
  predicate SameTwo(t: Table) { !t.settings.training && t.last.Last? && t.seated.Keys == {0, 1} && t.last.whose.Values == t.seated.Values }
  predicate CalledOff(last: Last) requires last.Last? { !last.struck && last.winner == {} }
  function FirstTurn(t: Table, draw: int): int
    requires SameTwo(t) ==> t.last.first in t.last.whose
  {
    if t.settings.training then 0
    else if !SameTwo(t) then (if draw == 0 then 0 else 1)
    else
      var hadIt := t.last.whose[t.last.first];
      if (t.seated[0] == hadIt) == CalledOff(t.last) then 0 else 1
  }
  function Starts(t: Table, draw: int): Table
    requires Whole(t) && !Running(t)
  {
    var first := FirstTurn(t, draw);
    t.(play := Play(AfterNumber(t.games), R.Start(t.settings.nineBall, t.settings.training, first), t.seated, {}, AfterNumber(t.turns), t.now,
                    map[0 := 0, 1 := 0], map[], {}, first, false, SameTwo(t) && CalledOff(t.last)),
       last := Never, pressed := map[], games := AfterNumber(t.games), turns := AfterNumber(t.turns))
  }
  // T35: "Nobody can strike, and no clock runs, until both players' tables have confirmed the start".
  function Confirms(t: Table, seat: int): Table
    requires Whole(t) && Running(t)
  {
    if Other(seat) in t.play.confirmed then NewTurn(t.(play := t.play.(confirmed := {0, 1})), R.Step(t.play.game, R.Ready))
    else t.(play := t.play.(confirmed := t.play.confirmed + {seat}))
  }

  function Moved(t: Table, seat: int, move: Move, f: Facts): Table
    requires Whole(t) && Running(t) && seat in {0, 1} && MoveAllowed(t.play.game, seat, move, f.fits)
  {
    // T34: "The three minutes start again when the player they are counted against strikes or chooses a group".
    var anew := t.(play := t.play.(kept := t.play.kept[seat := 0]));
    match move
    // "once their opponent has refused can ask again only after another shot has been struck"
    case Strike(ball) => anew.(play := anew.play.(game := R.Step(t.play.game, R.Strike(seat, ball, f.isBreak)), struck := true, asked := map[], refused := {}))
    case Place(ball) => t.(play := t.play.(game := R.Step(t.play.game, R.Place(seat, ball))))
    case Call(pocket) => t.(play := t.play.(game := R.Step(t.play.game, R.Call(seat, pocket))))
    // T32: "the choice made starts a full clock for the shot".
    case Choose(colour) => NewTurn(anew, R.Step(t.play.game, R.Choose(seat, colour)))
  }

  // T18: "Each strike is judged exactly once, when every ball has stopped".
  function ShotIsOver(t: Table, s: R.Shot): Table
    requires Whole(t) && Running(t) && t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s)
  {
    var judged := R.Step(t.play.game, R.Stopped(s));
    if judged.stage == R.Over then Finish(t, judged.winner) else NewTurn(NoRequests(t), judged)
  }

  // T43: "A boot bars a player from that table until they are invited again; if they are there, it takes them off at once,
  // tells them and empties their seat, and if they aren't, they notice nothing until they try to come in." T35: a start is off
  // if a player "is booted before both have" confirmed it.
  function Boots(t: Table, who: Player): Table
    requires Whole(t)
  {
    var here := who in t.there;
    var barred := t.(invited := t.invited - {who}, barred := t.barred + {who}, told := if here then t.told + {who} else t.told,
                    unaware := if !here && who in t.invited then t.unaware + {who} else t.unaware);
    var off := if Running(t) && !Confirmed(t) && who in t.play.whose.Values then Finish(barred, {}) else barred;
    if here then TakenOff(Answered(off, who), who) else off
  }

  // T43: "A table opens when its maker asks, ... with the settings they picked and them as host."
  function Opens(opening: int, settings: Settings, maker: Player, now: int): Table
  {
    Table(opening, settings, now, Public, [maker], {maker}, {maker}, {}, {}, {}, map[], map[], map[], now, None, Never, 0, 0, 0)
  }

  // ---- Which tables there can be. ----
  ghost predicate Whole(t: Table)
  {
    && Offered(t.settings)
    && t.seated.Keys <= SeatsOf(t.settings) && t.pressed.Keys <= {0, 1}
    && (t.play.Play? ==>
        && R.Legal(t.play.game) && t.play.game.stage != R.Over
        && t.play.game.training == t.settings.training && t.play.game.nineBall == t.settings.nineBall
        && t.play.whose.Keys == SeatsOf(t.settings) && t.play.kept.Keys == {0, 1} && t.play.asked.Keys <= t.play.whose.Keys
        && t.play.since <= t.now && t.play.first in t.play.whose
        && (t.play.game.stage in {R.Moving, R.Choosing} ==> t.play.game.ballInHand == t.settings.training))
    && (t.last.Last? ==> t.last.first in t.last.whose && t.last.whose.Keys == SeatsOf(t.settings))
    && t.emptied <= t.now
  }
}
