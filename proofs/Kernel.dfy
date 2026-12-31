// Made from the C# kernel by YPool.ProofTranslator (README.md says how). Don't edit: change the C# and run it again.
include "Arithmetic.dfy"
module CSharp {
  import Arithmetic
  // C#'s int and long as whole numbers that stay in range, and its operators: each requires that nothing overflows.
  type int32 = x: int | -0x8000_0000 <= x < 0x8000_0000
  type int64 = x: int | -0x8000_0000_0000_0000 <= x < 0x8000_0000_0000_0000
  type int128 = x: int | -0x8000_0000_0000_0000_0000_0000_0000_0000 <= x < 0x8000_0000_0000_0000_0000_0000_0000_0000
  predicate In32(x: int) { -0x8000_0000 <= x < 0x8000_0000 }
  predicate In64(x: int) { -0x8000_0000_0000_0000 <= x < 0x8000_0000_0000_0000 }

  function Add32(a: int, b: int): int32 requires In32(a + b) { a + b }
  function Sub32(a: int, b: int): int32 requires In32(a - b) { a - b }
  function Mul32(a: int, b: int): int32 requires In32(a * b) { a * b }
  function Neg32(a: int): int32 requires In32(-a) { -a }
  function Div32(a: int, b: int): int32 requires b != 0 && In32(Truncated(a, b)) { Truncated(a, b) }
  function Rem32(a: int, b: int): int32 requires b != 0 && In32(Truncated(a, b)) && In32(a - Truncated(a, b) * b) { a - Truncated(a, b) * b }
  function To32(a: int): int32 requires In32(a) { a }
  function Add64(a: int, b: int): int64 requires In64(a + b) { a + b }
  function Sub64(a: int, b: int): int64 requires In64(a - b) { a - b }
  function Mul64(a: int, b: int): int64 requires In64(a * b) { a * b }
  function Neg64(a: int): int64 requires In64(-a) { -a }
  predicate In128(x: int) { -0x8000_0000_0000_0000_0000_0000_0000_0000 <= x < 0x8000_0000_0000_0000_0000_0000_0000_0000 }
  function Add128(a: int, b: int): int128 requires In128(a + b) { a + b }
  function Sub128(a: int, b: int): int128 requires In128(a - b) { a - b }
  function Mul128(a: int, b: int): int128 requires In128(a * b) { a * b }
  function Div64(a: int, b: int): int64 requires b != 0 && In64(Truncated(a, b)) { Truncated(a, b) }
  function Rem64(a: int, b: int): int64 requires b != 0 && In64(Truncated(a, b)) && In64(a - Truncated(a, b) * b) { a - Truncated(a, b) * b }

  // C#'s / rounds towards zero; Dafny's rounds down when b > 0.
  function Truncated(a: int, b: int): int requires b != 0 { Arithmetic.Cut(a, b) }

  function Power2(n: int): (p: int) requires 0 <= n ensures p > 0 decreases n { if n == 0 then 1 else 2 * Power2(n - 1) }
  function Shr32(a: int, n: int): int32 requires 0 <= n < 32 && In32(a / Power2(n)) { a / Power2(n) }
  function Shr64(a: int, n: int): int64 requires 0 <= n < 64 && In64(a / Power2(n)) { a / Power2(n) }
  function Shl32(a: int, n: int): int32 requires 0 <= n < 32 && In32(a * Power2(n)) { a * Power2(n) }
  function Shl64(a: int, n: int): int64 requires 0 <= n < 64 && In64(a * Power2(n)) { a * Power2(n) }

  // What C#'s double gives as a whole number's root, where the search for the exact root starts. Opaque and with no
  // promise on it, so nothing proved here depends on a double being right.
  opaque function RootGuess(value: int): int64 { if value <= 0 then 0 else Halved(value, 0, 0x8000_0000) }
  function Halved(value: int, low: int, high: int): int64
    requires 0 <= low < high <= 0x8000_0000
    decreases high - low
  {
    if high - low == 1 then low else if ((low + high) / 2) * ((low + high) / 2) <= value then Halved(value, (low + high) / 2, high) else Halved(value, low, (low + high) / 2)
  }

  // ImmutableArray's Remove: the first of them goes, and the rest close up.
  function WithoutFirst<T(==)>(items: seq<T>, item: T): seq<T> { if items == [] then [] else if items[0] == item then items[1..] else [items[0]] + WithoutFirst(items[1..], item) }

  // uint, for sets of balls.
  function ShiftLeft(a: bv32, n: int): bv32 requires 0 <= n < 32 { a << n }
  function ShiftRight(a: bv32, n: int): bv32 requires 0 <= n < 32 { a >> n }
}
module KernelTypes {
  import opened CSharp

  datatype Aim = Aim(Tip: Vec, Offset: Vec, Hint: int32, Place: Vec)

  datatype Ball = Ball(Place: Vec, Motion: Motion, Slide: Slide, Pocket: int32)

  datatype BallGroup = None | Solids | Stripes
  function BallGroup_ToInt(value: BallGroup): int32 {
    match value
    case None => 0
    case Solids => 1024
    case Stripes => 2048
  }

  type Balls = items: seq<Ball> | |items| == 16 witness *

  datatype Boost = Boost(On: bool, Pending: bool, Factor: int32)

  datatype Contact = Contact(Kind: ContactKind, Ball: int32, Other: int32)

  datatype ContactKind = None | Cushion | Ball | Pocket
  function ContactKind_ToInt(value: ContactKind): int32 {
    match value
    case None => 0
    case Cushion => 1
    case Ball => 2
    case Pocket => 3
  }

  type ContactLog = items: seq<Contact> | |items| == 272 witness *

  datatype ControlKey = Left | Right | Up | Down | Shoot | Back
  function ControlKey_ToInt(value: ControlKey): int32 {
    match value
    case Left => 0
    case Right => 1
    case Up => 2
    case Down => 3
    case Shoot => 4
    case Back => 5
  }

  datatype ControlStage = Off | Aiming | Placed | Struck
  function ControlStage_ToInt(value: ControlStage): int32 {
    match value
    case Off => 0
    case Aiming => 1
    case Placed => 2
    case Struck => 3
  }

  datatype ControlState = ControlState(Stage: ControlStage, Shot: int32, Ball: int32, Place: Vec, Cue: Vec, Pull: int32, Pulled: bool, Mark: Vec, Carried: int32, CarriedAt: Vec, OnAim: Hold, OnPull: Hold, OnMark: Hold, OnBall: Hold, OnTouch: Hold, Down: set<int32>, Stale: set<int32>, Turning: int32, Fast: bool, Since: int64, Told: CueView)

  datatype CueView = CueView(Shot: int32, Ball: int32, Cue: Vec, Pull: int32, Mark: Vec)

  datatype Deal = Deal(Spots: Numbers, Right: Numbers, Down: Numbers, Power: int32)

  datatype DrawnBall = DrawnBall(Where: Whereabouts, Centre: Vec)

  datatype Draws = Draws(Order: Numbers, Right: Numbers, Down: Numbers, Power: int32)

  datatype GameKind = EightBall | NineBall
  function GameKind_ToInt(value: GameKind): int32 {
    match value
    case EightBall => 0
    case NineBall => 1
  }

  datatype Grip = None | Point | Turn | Pull | Bar | Spin | Carry | OnCue | Tap
  function Grip_ToInt(value: Grip): int32 {
    match value
    case None => 0
    case Point => 1
    case Turn => 2
    case Pull => 3
    case Bar => 4
    case Spin => 5
    case Carry => 6
    case OnCue => 7
    case Tap => 8
  }

  datatype HandKind = Left | Right | Finger
  function HandKind_ToInt(value: HandKind): int32 {
    match value
    case Left => 0
    case Right => 1
    case Finger => 2
  }

  datatype Hold = Hold(Grip: Grip, Hand: int32, Finger: bool, From: Vec, Last: Vec, Was: Vec, Pull: int32, Moved: bool, Ball: int32, Pocket: int32)

  datatype Input = Input(Kind: InputKind, Hand: int32, With: HandKind, Again: bool, On: Spot, X: int32, Y: int32, Ball: int32, BallX: int32, BallY: int32, Pocket: int32, Key: ControlKey, Fast: bool, Now: int64, Speed: TurnSpeed)

  datatype InputKind = Press | Drag | Release | TakeAway | KeyDown | KeyUp | LoseKeys | Tick | Answer | Tell
  function InputKind_ToInt(value: InputKind): int32 {
    match value
    case Press => 0
    case Drag => 1
    case Release => 2
    case TakeAway => 3
    case KeyDown => 4
    case KeyUp => 5
    case LoseKeys => 6
    case Tick => 7
    case Answer => 8
    case Tell => 9
  }

  datatype Judgement = Judgement(State: RulesState, Respot: bv32)

  datatype Lineup = Lineup(Shot: int32, AnyBall: bool, Movable: bv32, BehindLine: bool, Calls: bool, Target: int32)

  datatype Meeting = Meeting(Time: int32, Contact: Contact)

  datatype Motion = Motion(Velocity: Vec, Roll: Vec, Spin: int32, Sliding: bool)

  datatype Notice = None | Invited | Declined | Booted | WontCancel
  function Notice_ToInt(value: Notice): int32 {
    match value
    case None => 0
    case Invited => 1
    case Declined => 2
    case Booted => 3
    case WontCancel => 4
  }

  type Numbers = items: seq<int32> | |items| == 10 witness *

  datatype RailBall = RailBall(Ball: int32, X: int32)

  type RailLine = items: seq<RailBall> | |items| == 16 witness *

  type RailQueue = items: seq<int32> | |items| == 16 witness *

  datatype RailState = RailState(Line: RailLine, Out: int32, Queue: RailQueue, Waiting: int32, Ticks: int32)

  datatype Refusal = None | Closed | AlreadyThere | NotThere | Barred | NotInvited | NoSuchSeat | AlreadySeated | NotSeated | SeatTaken | SeatKept | GameRunning | NobodyOpposite | NoGame | TooLate | NotAllowed | AskedAlready | RefusedAlready | NoRequest | NotYet | NoForfeits | NotHost | Yourself | NotReached | NoInvitation | RatedGameRunning
  function Refusal_ToInt(value: Refusal): int32 {
    match value
    case None => 0
    case Closed => 1
    case AlreadyThere => 2
    case NotThere => 3
    case Barred => 4
    case NotInvited => 5
    case NoSuchSeat => 6
    case AlreadySeated => 7
    case NotSeated => 8
    case SeatTaken => 9
    case SeatKept => 10
    case GameRunning => 11
    case NobodyOpposite => 12
    case NoGame => 13
    case TooLate => 14
    case NotAllowed => 15
    case AskedAlready => 16
    case RefusedAlready => 17
    case NoRequest => 18
    case NotYet => 19
    case NoForfeits => 20
    case NotHost => 21
    case Yourself => 22
    case NotReached => 23
    case NoInvitation => 24
    case RatedGameRunning => 25
  }

  datatype Report = Report(FirstHit: int32, Cushion: bool, Potted: bv32, EightPocket: int32)

  datatype Result = Result(Table: int32, Opening: int32, Game: int32, Player0: int32, Player1: int32, Winner: int32, Rated: bool)

  datatype RoomState = RoomState(Tables: map<int32, TableState>, Openings: int32, Results: int64, News: map<int64, Untold>)

  datatype RulesPhase = Over | Confirming | Aiming | Moving | ChoosingGroup
  function RulesPhase_ToInt(value: RulesPhase): int32 {
    match value
    case Over => 0
    case Confirming => 1
    case Aiming => 2
    case Moving => 3
    case ChoosingGroup => 4
  }

  datatype RulesState = RulesState(Kind: GameKind, Training: bool, Phase: RulesPhase, Turn: int32, Group0: BallGroup, BallInHand: bool, CalledPocket: int32, Fouls0: int32, Fouls1: int32, OnTable: bv32, Break: bool, FoulBeforeChoice: bool, Winner: int32)

  datatype Seat = Seat(Sitter: int32, Owner: int32, Pressed: int64, Confirmed: bool, Kept: int64, Request: int32, ToLeave: bool, Refused: bool)

  datatype Sent = Sent(Kind: SentKind, Shot: int32, Ball: int32, At: Vec, Spin: Vec, Hint: int32, Pocket: int32, View: CueView)

  datatype SentKind = Nothing | Strike | PlaceBall | CallPocket | Show
  function SentKind_ToInt(value: SentKind): int32 {
    match value
    case Nothing => 0
    case Strike => 1
    case PlaceBall => 2
    case CallPocket => 3
    case Show => 4
  }

  datatype Shot = Shot(FirstHit: int32, Cushion: bool, Potted: bv32, EightPocket: int32, RackUntouched: bool)

  datatype Sight = Sight(Ball: int32, End: Vec)

  datatype Slide = Slide(Ticks: int32, NextMark: int32, LastVelocity: Vec, LastRoll: Vec, MarkVelocity: Vec, MarkRoll: Vec)

  datatype Spot = Table | Cue | SpinBall | PowerBar
  function Spot_ToInt(value: Spot): int32 {
    match value
    case Table => 0
    case Cue => 1
    case SpinBall => 2
    case PowerBar => 3
  }

  datatype Stroke = Stroke(Boost: Boost, Report: Report, Struck: int32, Tick: int32)

  datatype TableBalls = TableBalls(Balls: Balls, Racked: Balls, Deal: Deal, Stroke: Stroke)

  datatype TableCommand = TableCommand(Kind: TableCommandKind, Player: int32, Opening: int32, Game: int32, Turn: int32, Other: int32, Choice: int32, ToLeave: bool)

  datatype TableCommandKind = Come | Accept | Decline | Leave | LeaveRoom | Sit | Stand | Start | Confirm | Strike | PlaceBall | CallPocket | ChooseGroup | Rerack | Resign | AskToCancel | Agree | Refuse | CancelAlone | Forfeit | SetPrivacy | Invite | Boot
  function TableCommandKind_ToInt(value: TableCommandKind): int32 {
    match value
    case Come => 0
    case Accept => 1
    case Decline => 2
    case Leave => 3
    case LeaveRoom => 4
    case Sit => 5
    case Stand => 6
    case Start => 7
    case Confirm => 8
    case Strike => 9
    case PlaceBall => 10
    case CallPocket => 11
    case ChooseGroup => 12
    case Rerack => 13
    case Resign => 14
    case AskToCancel => 15
    case Agree => 16
    case Refuse => 17
    case CancelAlone => 18
    case Forfeit => 19
    case SetPrivacy => 20
    case Invite => 21
    case Boot => 22
  }

  datatype TableFacts = TableFacts(Fits: bool, IsBreak: bool, Reaches: bool, Draw: int32)

  datatype TablePrivacy = Public | Protected | Private
  function TablePrivacy_ToInt(value: TablePrivacy): int32 {
    match value
    case Public => 0
    case Protected => 1
    case Private => 2
  }

  datatype TableSettings = TableSettings(Kind: GameKind, Training: bool, Rated: bool, Timer: int32, Forfeits: bool)

  datatype TableState = TableState(Opening: int32, Settings: TableSettings, Now: int64, Privacy: TablePrivacy, Host: int32, There: seq<int32>, Invited: set<int32>, Barred: set<int32>, Told: set<int32>, Unaware: set<int32>, Invitations: map<int32, set<int32>>, Seat0: Seat, Seat1: Seat, Game: RulesState, GameNumber: int32, Turn: int32, Since: int64, Empty: int64, First: int32, Struck: bool, Last0: int32, Last1: int32, SameStart: bool, Requests: int32)

  datatype TurnSpeed = TurnSpeed(Tap: int32, Most: int32, Delay: int32, Ramp: int32)

  datatype Untold = Untold(Result: Result, Who: set<int32>)

  datatype Vec = Vec(X: int32, Y: int32)

  datatype Whereabouts = Unseen | OnTable | OnRail
  function Whereabouts_ToInt(value: Whereabouts): int32 {
    match value
    case Unseen => 0
    case OnTable => 1
    case OnRail => 2
  }
}

module AngleTables {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  function Cosines(place: int): int32
    requires 0 <= place < 512
  {
    if place < 256 then
      if place < 128 then
        if place < 64 then
          if place < 32 then
            if place < 16 then
              if place < 8 then
                if place < 4 then
                  if place < 2 then
                    if place < 1 then
                      65536
                    else
                      65531
                  else
                    if place < 3 then
                      65516
                    else
                      65492
                else
                  if place < 6 then
                    if place < 5 then
                      65457
                    else
                      65413
                  else
                    if place < 7 then
                      65358
                    else
                      65294
              else
                if place < 12 then
                  if place < 10 then
                    if place < 9 then
                      65220
                    else
                      65137
                  else
                    if place < 11 then
                      65043
                    else
                      64940
                else
                  if place < 14 then
                    if place < 13 then
                      64827
                    else
                      64704
                  else
                    if place < 15 then
                      64571
                    else
                      64429
            else
              if place < 24 then
                if place < 20 then
                  if place < 18 then
                    if place < 17 then
                      64277
                    else
                      64115
                  else
                    if place < 19 then
                      63944
                    else
                      63763
                else
                  if place < 22 then
                    if place < 21 then
                      63572
                    else
                      63372
                  else
                    if place < 23 then
                      63162
                    else
                      62943
              else
                if place < 28 then
                  if place < 26 then
                    if place < 25 then
                      62714
                    else
                      62476
                  else
                    if place < 27 then
                      62228
                    else
                      61971
                else
                  if place < 30 then
                    if place < 29 then
                      61705
                    else
                      61429
                  else
                    if place < 31 then
                      61145
                    else
                      60851
          else
            if place < 48 then
              if place < 40 then
                if place < 36 then
                  if place < 34 then
                    if place < 33 then
                      60547
                    else
                      60235
                  else
                    if place < 35 then
                      59914
                    else
                      59583
                else
                  if place < 38 then
                    if place < 37 then
                      59244
                    else
                      58896
                  else
                    if place < 39 then
                      58538
                    else
                      58172
              else
                if place < 44 then
                  if place < 42 then
                    if place < 41 then
                      57798
                    else
                      57414
                  else
                    if place < 43 then
                      57022
                    else
                      56621
                else
                  if place < 46 then
                    if place < 45 then
                      56212
                    else
                      55794
                  else
                    if place < 47 then
                      55368
                    else
                      54934
            else
              if place < 56 then
                if place < 52 then
                  if place < 50 then
                    if place < 49 then
                      54491
                    else
                      54040
                  else
                    if place < 51 then
                      53581
                    else
                      53114
                else
                  if place < 54 then
                    if place < 53 then
                      52639
                    else
                      52156
                  else
                    if place < 55 then
                      51665
                    else
                      51166
              else
                if place < 60 then
                  if place < 58 then
                    if place < 57 then
                      50660
                    else
                      50146
                  else
                    if place < 59 then
                      49624
                    else
                      49095
                else
                  if place < 62 then
                    if place < 61 then
                      48559
                    else
                      48015
                  else
                    if place < 63 then
                      47464
                    else
                      46906
        else
          if place < 96 then
            if place < 80 then
              if place < 72 then
                if place < 68 then
                  if place < 66 then
                    if place < 65 then
                      46341
                    else
                      45769
                  else
                    if place < 67 then
                      45190
                    else
                      44604
                else
                  if place < 70 then
                    if place < 69 then
                      44011
                    else
                      43412
                  else
                    if place < 71 then
                      42806
                    else
                      42194
              else
                if place < 76 then
                  if place < 74 then
                    if place < 73 then
                      41576
                    else
                      40951
                  else
                    if place < 75 then
                      40320
                    else
                      39683
                else
                  if place < 78 then
                    if place < 77 then
                      39040
                    else
                      38391
                  else
                    if place < 79 then
                      37736
                    else
                      37076
            else
              if place < 88 then
                if place < 84 then
                  if place < 82 then
                    if place < 81 then
                      36410
                    else
                      35738
                  else
                    if place < 83 then
                      35062
                    else
                      34380
                else
                  if place < 86 then
                    if place < 85 then
                      33692
                    else
                      33000
                  else
                    if place < 87 then
                      32303
                    else
                      31600
              else
                if place < 92 then
                  if place < 90 then
                    if place < 89 then
                      30893
                    else
                      30182
                  else
                    if place < 91 then
                      29466
                    else
                      28745
                else
                  if place < 94 then
                    if place < 93 then
                      28020
                    else
                      27291
                  else
                    if place < 95 then
                      26558
                    else
                      25821
          else
            if place < 112 then
              if place < 104 then
                if place < 100 then
                  if place < 98 then
                    if place < 97 then
                      25080
                    else
                      24335
                  else
                    if place < 99 then
                      23586
                    else
                      22834
                else
                  if place < 102 then
                    if place < 101 then
                      22078
                    else
                      21320
                  else
                    if place < 103 then
                      20557
                    else
                      19792
              else
                if place < 108 then
                  if place < 106 then
                    if place < 105 then
                      19024
                    else
                      18253
                  else
                    if place < 107 then
                      17479
                    else
                      16703
                else
                  if place < 110 then
                    if place < 109 then
                      15924
                    else
                      15143
                  else
                    if place < 111 then
                      14359
                    else
                      13573
            else
              if place < 120 then
                if place < 116 then
                  if place < 114 then
                    if place < 113 then
                      12785
                    else
                      11996
                  else
                    if place < 115 then
                      11204
                    else
                      10411
                else
                  if place < 118 then
                    if place < 117 then
                      9616
                    else
                      8820
                  else
                    if place < 119 then
                      8022
                    else
                      7224
              else
                if place < 124 then
                  if place < 122 then
                    if place < 121 then
                      6424
                    else
                      5623
                  else
                    if place < 123 then
                      4821
                    else
                      4019
                else
                  if place < 126 then
                    if place < 125 then
                      3216
                    else
                      2412
                  else
                    if place < 127 then
                      1608
                    else
                      804
      else
        if place < 192 then
          if place < 160 then
            if place < 144 then
              if place < 136 then
                if place < 132 then
                  if place < 130 then
                    if place < 129 then
                      0
                    else
                      (-803)
                  else
                    if place < 131 then
                      (-1607)
                    else
                      (-2411)
                else
                  if place < 134 then
                    if place < 133 then
                      (-3215)
                    else
                      (-4018)
                  else
                    if place < 135 then
                      (-4820)
                    else
                      (-5622)
              else
                if place < 140 then
                  if place < 138 then
                    if place < 137 then
                      (-6423)
                    else
                      (-7223)
                  else
                    if place < 139 then
                      (-8021)
                    else
                      (-8819)
                else
                  if place < 142 then
                    if place < 141 then
                      (-9615)
                    else
                      (-10410)
                  else
                    if place < 143 then
                      (-11203)
                    else
                      (-11995)
            else
              if place < 152 then
                if place < 148 then
                  if place < 146 then
                    if place < 145 then
                      (-12784)
                    else
                      (-13572)
                  else
                    if place < 147 then
                      (-14358)
                    else
                      (-15142)
                else
                  if place < 150 then
                    if place < 149 then
                      (-15923)
                    else
                      (-16702)
                  else
                    if place < 151 then
                      (-17478)
                    else
                      (-18252)
              else
                if place < 156 then
                  if place < 154 then
                    if place < 153 then
                      (-19023)
                    else
                      (-19791)
                  else
                    if place < 155 then
                      (-20556)
                    else
                      (-21319)
                else
                  if place < 158 then
                    if place < 157 then
                      (-22077)
                    else
                      (-22833)
                  else
                    if place < 159 then
                      (-23585)
                    else
                      (-24334)
          else
            if place < 176 then
              if place < 168 then
                if place < 164 then
                  if place < 162 then
                    if place < 161 then
                      (-25079)
                    else
                      (-25820)
                  else
                    if place < 163 then
                      (-26557)
                    else
                      (-27290)
                else
                  if place < 166 then
                    if place < 165 then
                      (-28019)
                    else
                      (-28744)
                  else
                    if place < 167 then
                      (-29465)
                    else
                      (-30181)
              else
                if place < 172 then
                  if place < 170 then
                    if place < 169 then
                      (-30892)
                    else
                      (-31599)
                  else
                    if place < 171 then
                      (-32302)
                    else
                      (-32999)
                else
                  if place < 174 then
                    if place < 173 then
                      (-33691)
                    else
                      (-34379)
                  else
                    if place < 175 then
                      (-35061)
                    else
                      (-35737)
            else
              if place < 184 then
                if place < 180 then
                  if place < 178 then
                    if place < 177 then
                      (-36409)
                    else
                      (-37075)
                  else
                    if place < 179 then
                      (-37735)
                    else
                      (-38390)
                else
                  if place < 182 then
                    if place < 181 then
                      (-39039)
                    else
                      (-39682)
                  else
                    if place < 183 then
                      (-40319)
                    else
                      (-40950)
              else
                if place < 188 then
                  if place < 186 then
                    if place < 185 then
                      (-41575)
                    else
                      (-42193)
                  else
                    if place < 187 then
                      (-42805)
                    else
                      (-43411)
                else
                  if place < 190 then
                    if place < 189 then
                      (-44010)
                    else
                      (-44603)
                  else
                    if place < 191 then
                      (-45189)
                    else
                      (-45768)
        else
          if place < 224 then
            if place < 208 then
              if place < 200 then
                if place < 196 then
                  if place < 194 then
                    if place < 193 then
                      (-46340)
                    else
                      (-46905)
                  else
                    if place < 195 then
                      (-47463)
                    else
                      (-48014)
                else
                  if place < 198 then
                    if place < 197 then
                      (-48558)
                    else
                      (-49094)
                  else
                    if place < 199 then
                      (-49623)
                    else
                      (-50145)
              else
                if place < 204 then
                  if place < 202 then
                    if place < 201 then
                      (-50659)
                    else
                      (-51165)
                  else
                    if place < 203 then
                      (-51664)
                    else
                      (-52155)
                else
                  if place < 206 then
                    if place < 205 then
                      (-52638)
                    else
                      (-53113)
                  else
                    if place < 207 then
                      (-53580)
                    else
                      (-54039)
            else
              if place < 216 then
                if place < 212 then
                  if place < 210 then
                    if place < 209 then
                      (-54490)
                    else
                      (-54933)
                  else
                    if place < 211 then
                      (-55367)
                    else
                      (-55793)
                else
                  if place < 214 then
                    if place < 213 then
                      (-56211)
                    else
                      (-56620)
                  else
                    if place < 215 then
                      (-57021)
                    else
                      (-57413)
              else
                if place < 220 then
                  if place < 218 then
                    if place < 217 then
                      (-57797)
                    else
                      (-58171)
                  else
                    if place < 219 then
                      (-58537)
                    else
                      (-58895)
                else
                  if place < 222 then
                    if place < 221 then
                      (-59243)
                    else
                      (-59582)
                  else
                    if place < 223 then
                      (-59913)
                    else
                      (-60234)
          else
            if place < 240 then
              if place < 232 then
                if place < 228 then
                  if place < 226 then
                    if place < 225 then
                      (-60546)
                    else
                      (-60850)
                  else
                    if place < 227 then
                      (-61144)
                    else
                      (-61428)
                else
                  if place < 230 then
                    if place < 229 then
                      (-61704)
                    else
                      (-61970)
                  else
                    if place < 231 then
                      (-62227)
                    else
                      (-62475)
              else
                if place < 236 then
                  if place < 234 then
                    if place < 233 then
                      (-62713)
                    else
                      (-62942)
                  else
                    if place < 235 then
                      (-63161)
                    else
                      (-63371)
                else
                  if place < 238 then
                    if place < 237 then
                      (-63571)
                    else
                      (-63762)
                  else
                    if place < 239 then
                      (-63943)
                    else
                      (-64114)
            else
              if place < 248 then
                if place < 244 then
                  if place < 242 then
                    if place < 241 then
                      (-64276)
                    else
                      (-64428)
                  else
                    if place < 243 then
                      (-64570)
                    else
                      (-64703)
                else
                  if place < 246 then
                    if place < 245 then
                      (-64826)
                    else
                      (-64939)
                  else
                    if place < 247 then
                      (-65042)
                    else
                      (-65136)
              else
                if place < 252 then
                  if place < 250 then
                    if place < 249 then
                      (-65219)
                    else
                      (-65293)
                  else
                    if place < 251 then
                      (-65357)
                    else
                      (-65412)
                else
                  if place < 254 then
                    if place < 253 then
                      (-65456)
                    else
                      (-65491)
                  else
                    if place < 255 then
                      (-65515)
                    else
                      (-65530)
    else
      if place < 384 then
        if place < 320 then
          if place < 288 then
            if place < 272 then
              if place < 264 then
                if place < 260 then
                  if place < 258 then
                    if place < 257 then
                      (-65536)
                    else
                      (-65530)
                  else
                    if place < 259 then
                      (-65515)
                    else
                      (-65491)
                else
                  if place < 262 then
                    if place < 261 then
                      (-65456)
                    else
                      (-65412)
                  else
                    if place < 263 then
                      (-65357)
                    else
                      (-65293)
              else
                if place < 268 then
                  if place < 266 then
                    if place < 265 then
                      (-65219)
                    else
                      (-65136)
                  else
                    if place < 267 then
                      (-65042)
                    else
                      (-64939)
                else
                  if place < 270 then
                    if place < 269 then
                      (-64826)
                    else
                      (-64703)
                  else
                    if place < 271 then
                      (-64570)
                    else
                      (-64428)
            else
              if place < 280 then
                if place < 276 then
                  if place < 274 then
                    if place < 273 then
                      (-64276)
                    else
                      (-64114)
                  else
                    if place < 275 then
                      (-63943)
                    else
                      (-63762)
                else
                  if place < 278 then
                    if place < 277 then
                      (-63571)
                    else
                      (-63371)
                  else
                    if place < 279 then
                      (-63161)
                    else
                      (-62942)
              else
                if place < 284 then
                  if place < 282 then
                    if place < 281 then
                      (-62713)
                    else
                      (-62475)
                  else
                    if place < 283 then
                      (-62227)
                    else
                      (-61970)
                else
                  if place < 286 then
                    if place < 285 then
                      (-61704)
                    else
                      (-61428)
                  else
                    if place < 287 then
                      (-61144)
                    else
                      (-60850)
          else
            if place < 304 then
              if place < 296 then
                if place < 292 then
                  if place < 290 then
                    if place < 289 then
                      (-60546)
                    else
                      (-60234)
                  else
                    if place < 291 then
                      (-59913)
                    else
                      (-59582)
                else
                  if place < 294 then
                    if place < 293 then
                      (-59243)
                    else
                      (-58895)
                  else
                    if place < 295 then
                      (-58537)
                    else
                      (-58171)
              else
                if place < 300 then
                  if place < 298 then
                    if place < 297 then
                      (-57797)
                    else
                      (-57413)
                  else
                    if place < 299 then
                      (-57021)
                    else
                      (-56620)
                else
                  if place < 302 then
                    if place < 301 then
                      (-56211)
                    else
                      (-55793)
                  else
                    if place < 303 then
                      (-55367)
                    else
                      (-54933)
            else
              if place < 312 then
                if place < 308 then
                  if place < 306 then
                    if place < 305 then
                      (-54490)
                    else
                      (-54039)
                  else
                    if place < 307 then
                      (-53580)
                    else
                      (-53113)
                else
                  if place < 310 then
                    if place < 309 then
                      (-52638)
                    else
                      (-52155)
                  else
                    if place < 311 then
                      (-51664)
                    else
                      (-51165)
              else
                if place < 316 then
                  if place < 314 then
                    if place < 313 then
                      (-50659)
                    else
                      (-50145)
                  else
                    if place < 315 then
                      (-49623)
                    else
                      (-49094)
                else
                  if place < 318 then
                    if place < 317 then
                      (-48558)
                    else
                      (-48014)
                  else
                    if place < 319 then
                      (-47463)
                    else
                      (-46905)
        else
          if place < 352 then
            if place < 336 then
              if place < 328 then
                if place < 324 then
                  if place < 322 then
                    if place < 321 then
                      (-46340)
                    else
                      (-45768)
                  else
                    if place < 323 then
                      (-45189)
                    else
                      (-44603)
                else
                  if place < 326 then
                    if place < 325 then
                      (-44010)
                    else
                      (-43411)
                  else
                    if place < 327 then
                      (-42805)
                    else
                      (-42193)
              else
                if place < 332 then
                  if place < 330 then
                    if place < 329 then
                      (-41575)
                    else
                      (-40950)
                  else
                    if place < 331 then
                      (-40319)
                    else
                      (-39682)
                else
                  if place < 334 then
                    if place < 333 then
                      (-39039)
                    else
                      (-38390)
                  else
                    if place < 335 then
                      (-37735)
                    else
                      (-37075)
            else
              if place < 344 then
                if place < 340 then
                  if place < 338 then
                    if place < 337 then
                      (-36409)
                    else
                      (-35737)
                  else
                    if place < 339 then
                      (-35061)
                    else
                      (-34379)
                else
                  if place < 342 then
                    if place < 341 then
                      (-33691)
                    else
                      (-32999)
                  else
                    if place < 343 then
                      (-32302)
                    else
                      (-31599)
              else
                if place < 348 then
                  if place < 346 then
                    if place < 345 then
                      (-30892)
                    else
                      (-30181)
                  else
                    if place < 347 then
                      (-29465)
                    else
                      (-28744)
                else
                  if place < 350 then
                    if place < 349 then
                      (-28019)
                    else
                      (-27290)
                  else
                    if place < 351 then
                      (-26557)
                    else
                      (-25820)
          else
            if place < 368 then
              if place < 360 then
                if place < 356 then
                  if place < 354 then
                    if place < 353 then
                      (-25079)
                    else
                      (-24334)
                  else
                    if place < 355 then
                      (-23585)
                    else
                      (-22833)
                else
                  if place < 358 then
                    if place < 357 then
                      (-22077)
                    else
                      (-21319)
                  else
                    if place < 359 then
                      (-20556)
                    else
                      (-19791)
              else
                if place < 364 then
                  if place < 362 then
                    if place < 361 then
                      (-19023)
                    else
                      (-18252)
                  else
                    if place < 363 then
                      (-17478)
                    else
                      (-16702)
                else
                  if place < 366 then
                    if place < 365 then
                      (-15923)
                    else
                      (-15142)
                  else
                    if place < 367 then
                      (-14358)
                    else
                      (-13572)
            else
              if place < 376 then
                if place < 372 then
                  if place < 370 then
                    if place < 369 then
                      (-12784)
                    else
                      (-11995)
                  else
                    if place < 371 then
                      (-11203)
                    else
                      (-10410)
                else
                  if place < 374 then
                    if place < 373 then
                      (-9615)
                    else
                      (-8819)
                  else
                    if place < 375 then
                      (-8021)
                    else
                      (-7223)
              else
                if place < 380 then
                  if place < 378 then
                    if place < 377 then
                      (-6423)
                    else
                      (-5622)
                  else
                    if place < 379 then
                      (-4820)
                    else
                      (-4018)
                else
                  if place < 382 then
                    if place < 381 then
                      (-3215)
                    else
                      (-2411)
                  else
                    if place < 383 then
                      (-1607)
                    else
                      (-803)
      else
        if place < 448 then
          if place < 416 then
            if place < 400 then
              if place < 392 then
                if place < 388 then
                  if place < 386 then
                    if place < 385 then
                      0
                    else
                      804
                  else
                    if place < 387 then
                      1608
                    else
                      2412
                else
                  if place < 390 then
                    if place < 389 then
                      3216
                    else
                      4019
                  else
                    if place < 391 then
                      4821
                    else
                      5623
              else
                if place < 396 then
                  if place < 394 then
                    if place < 393 then
                      6424
                    else
                      7224
                  else
                    if place < 395 then
                      8022
                    else
                      8820
                else
                  if place < 398 then
                    if place < 397 then
                      9616
                    else
                      10411
                  else
                    if place < 399 then
                      11204
                    else
                      11996
            else
              if place < 408 then
                if place < 404 then
                  if place < 402 then
                    if place < 401 then
                      12785
                    else
                      13573
                  else
                    if place < 403 then
                      14359
                    else
                      15143
                else
                  if place < 406 then
                    if place < 405 then
                      15924
                    else
                      16703
                  else
                    if place < 407 then
                      17479
                    else
                      18253
              else
                if place < 412 then
                  if place < 410 then
                    if place < 409 then
                      19024
                    else
                      19792
                  else
                    if place < 411 then
                      20557
                    else
                      21320
                else
                  if place < 414 then
                    if place < 413 then
                      22078
                    else
                      22834
                  else
                    if place < 415 then
                      23586
                    else
                      24335
          else
            if place < 432 then
              if place < 424 then
                if place < 420 then
                  if place < 418 then
                    if place < 417 then
                      25080
                    else
                      25821
                  else
                    if place < 419 then
                      26558
                    else
                      27291
                else
                  if place < 422 then
                    if place < 421 then
                      28020
                    else
                      28745
                  else
                    if place < 423 then
                      29466
                    else
                      30182
              else
                if place < 428 then
                  if place < 426 then
                    if place < 425 then
                      30893
                    else
                      31600
                  else
                    if place < 427 then
                      32303
                    else
                      33000
                else
                  if place < 430 then
                    if place < 429 then
                      33692
                    else
                      34380
                  else
                    if place < 431 then
                      35062
                    else
                      35738
            else
              if place < 440 then
                if place < 436 then
                  if place < 434 then
                    if place < 433 then
                      36410
                    else
                      37076
                  else
                    if place < 435 then
                      37736
                    else
                      38391
                else
                  if place < 438 then
                    if place < 437 then
                      39040
                    else
                      39683
                  else
                    if place < 439 then
                      40320
                    else
                      40951
              else
                if place < 444 then
                  if place < 442 then
                    if place < 441 then
                      41576
                    else
                      42194
                  else
                    if place < 443 then
                      42806
                    else
                      43412
                else
                  if place < 446 then
                    if place < 445 then
                      44011
                    else
                      44604
                  else
                    if place < 447 then
                      45190
                    else
                      45769
        else
          if place < 480 then
            if place < 464 then
              if place < 456 then
                if place < 452 then
                  if place < 450 then
                    if place < 449 then
                      46341
                    else
                      46906
                  else
                    if place < 451 then
                      47464
                    else
                      48015
                else
                  if place < 454 then
                    if place < 453 then
                      48559
                    else
                      49095
                  else
                    if place < 455 then
                      49624
                    else
                      50146
              else
                if place < 460 then
                  if place < 458 then
                    if place < 457 then
                      50660
                    else
                      51166
                  else
                    if place < 459 then
                      51665
                    else
                      52156
                else
                  if place < 462 then
                    if place < 461 then
                      52639
                    else
                      53114
                  else
                    if place < 463 then
                      53581
                    else
                      54040
            else
              if place < 472 then
                if place < 468 then
                  if place < 466 then
                    if place < 465 then
                      54491
                    else
                      54934
                  else
                    if place < 467 then
                      55368
                    else
                      55794
                else
                  if place < 470 then
                    if place < 469 then
                      56212
                    else
                      56621
                  else
                    if place < 471 then
                      57022
                    else
                      57414
              else
                if place < 476 then
                  if place < 474 then
                    if place < 473 then
                      57798
                    else
                      58172
                  else
                    if place < 475 then
                      58538
                    else
                      58896
                else
                  if place < 478 then
                    if place < 477 then
                      59244
                    else
                      59583
                  else
                    if place < 479 then
                      59914
                    else
                      60235
          else
            if place < 496 then
              if place < 488 then
                if place < 484 then
                  if place < 482 then
                    if place < 481 then
                      60547
                    else
                      60851
                  else
                    if place < 483 then
                      61145
                    else
                      61429
                else
                  if place < 486 then
                    if place < 485 then
                      61705
                    else
                      61971
                  else
                    if place < 487 then
                      62228
                    else
                      62476
              else
                if place < 492 then
                  if place < 490 then
                    if place < 489 then
                      62714
                    else
                      62943
                  else
                    if place < 491 then
                      63162
                    else
                      63372
                else
                  if place < 494 then
                    if place < 493 then
                      63572
                    else
                      63763
                  else
                    if place < 495 then
                      63944
                    else
                      64115
            else
              if place < 504 then
                if place < 500 then
                  if place < 498 then
                    if place < 497 then
                      64277
                    else
                      64429
                  else
                    if place < 499 then
                      64571
                    else
                      64704
                else
                  if place < 502 then
                    if place < 501 then
                      64827
                    else
                      64940
                  else
                    if place < 503 then
                      65043
                    else
                      65137
              else
                if place < 508 then
                  if place < 506 then
                    if place < 505 then
                      65220
                    else
                      65294
                  else
                    if place < 507 then
                      65358
                    else
                      65413
                else
                  if place < 510 then
                    if place < 509 then
                      65457
                    else
                      65492
                  else
                    if place < 511 then
                      65516
                    else
                      65531
  }

  function Tangents(place: int): int32
    requires 0 <= place < 256
  {
    if place < 128 then
      if place < 64 then
        if place < 32 then
          if place < 16 then
            if place < 8 then
              if place < 4 then
                if place < 2 then
                  if place < 1 then
                    0
                  else
                    804
                else
                  if place < 3 then
                    1609
                  else
                    2414
              else
                if place < 6 then
                  if place < 5 then
                    3220
                  else
                    4026
                else
                  if place < 7 then
                    4834
                  else
                    5644
            else
              if place < 12 then
                if place < 10 then
                  if place < 9 then
                    6455
                  else
                    7268
                else
                  if place < 11 then
                    8083
                  else
                    8901
              else
                if place < 14 then
                  if place < 13 then
                    9721
                  else
                    10545
                else
                  if place < 15 then
                    11372
                  else
                    12202
          else
            if place < 24 then
              if place < 20 then
                if place < 18 then
                  if place < 17 then
                    13036
                  else
                    13874
                else
                  if place < 19 then
                    14717
                  else
                    15564
              else
                if place < 22 then
                  if place < 21 then
                    16416
                  else
                    17273
                else
                  if place < 23 then
                    18136
                  else
                    19005
            else
              if place < 28 then
                if place < 26 then
                  if place < 25 then
                    19880
                  else
                    20762
                else
                  if place < 27 then
                    21650
                  else
                    22546
              else
                if place < 30 then
                  if place < 29 then
                    23449
                  else
                    24360
                else
                  if place < 31 then
                    25280
                  else
                    26208
        else
          if place < 48 then
            if place < 40 then
              if place < 36 then
                if place < 34 then
                  if place < 33 then
                    27146
                  else
                    28093
                else
                  if place < 35 then
                    29050
                  else
                    30018
              else
                if place < 38 then
                  if place < 37 then
                    30996
                  else
                    31986
                else
                  if place < 39 then
                    32988
                  else
                    34002
            else
              if place < 44 then
                if place < 42 then
                  if place < 41 then
                    35030
                  else
                    36071
                else
                  if place < 43 then
                    37126
                  else
                    38196
              else
                if place < 46 then
                  if place < 45 then
                    39281
                  else
                    40382
                else
                  if place < 47 then
                    41500
                  else
                    42636
          else
            if place < 56 then
              if place < 52 then
                if place < 50 then
                  if place < 49 then
                    43790
                  else
                    44963
                else
                  if place < 51 then
                    46156
                  else
                    47369
              else
                if place < 54 then
                  if place < 53 then
                    48605
                  else
                    49863
                else
                  if place < 55 then
                    51145
                  else
                    52451
            else
              if place < 60 then
                if place < 58 then
                  if place < 57 then
                    53784
                  else
                    55144
                else
                  if place < 59 then
                    56532
                  else
                    57950
              else
                if place < 62 then
                  if place < 61 then
                    59398
                  else
                    60880
                else
                  if place < 63 then
                    62395
                  else
                    63947
      else
        if place < 96 then
          if place < 80 then
            if place < 72 then
              if place < 68 then
                if place < 66 then
                  if place < 65 then
                    65536
                  else
                    67165
                else
                  if place < 67 then
                    68835
                  else
                    70548
              else
                if place < 70 then
                  if place < 69 then
                    72308
                  else
                    74116
                else
                  if place < 71 then
                    75974
                  else
                    77887
            else
              if place < 76 then
                if place < 74 then
                  if place < 73 then
                    79856
                  else
                    81885
                else
                  if place < 75 then
                    83977
                  else
                    86135
              else
                if place < 78 then
                  if place < 77 then
                    88365
                  else
                    90670
                else
                  if place < 79 then
                    93054
                  else
                    95523
          else
            if place < 88 then
              if place < 84 then
                if place < 82 then
                  if place < 81 then
                    98082
                  else
                    100736
                else
                  if place < 83 then
                    103493
                  else
                    106358
              else
                if place < 86 then
                  if place < 85 then
                    109340
                  else
                    112447
                else
                  if place < 87 then
                    115687
                  else
                    119071
            else
              if place < 92 then
                if place < 90 then
                  if place < 89 then
                    122609
                  else
                    126314
                else
                  if place < 91 then
                    130198
                  else
                    134276
              else
                if place < 94 then
                  if place < 93 then
                    138564
                  else
                    143081
                else
                  if place < 95 then
                    147847
                  else
                    152884
        else
          if place < 112 then
            if place < 104 then
              if place < 100 then
                if place < 98 then
                  if place < 97 then
                    158218
                  else
                    163878
                else
                  if place < 99 then
                    169896
                  else
                    176309
              else
                if place < 102 then
                  if place < 101 then
                    183161
                  else
                    190499
                else
                  if place < 103 then
                    198380
                  else
                    206870
            else
              if place < 108 then
                if place < 106 then
                  if place < 105 then
                    216043
                  else
                    225990
                else
                  if place < 107 then
                    236817
                  else
                    248648
              else
                if place < 110 then
                  if place < 109 then
                    261634
                  else
                    275959
                else
                  if place < 111 then
                    291845
                  else
                    309568
          else
            if place < 120 then
              if place < 116 then
                if place < 114 then
                  if place < 113 then
                    329472
                  else
                    351993
                else
                  if place < 115 then
                    377693
                  else
                    407305
              else
                if place < 118 then
                  if place < 117 then
                    441808
                  else
                    482534
                else
                  if place < 119 then
                    531352
                  else
                    590958
            else
              if place < 124 then
                if place < 122 then
                  if place < 121 then
                    665398
                  else
                    761030
                else
                  if place < 123 then
                    888450
                  else
                    1066730
              else
                if place < 126 then
                  if place < 125 then
                    1334016
                  else
                    1779314
                else
                  if place < 127 then
                    2669641
                  else
                    5340086
    else
      if place < 192 then
        if place < 160 then
          if place < 144 then
            if place < 136 then
              if place < 132 then
                if place < 130 then
                  if place < 129 then
                    (-2147483647)
                  else
                    (-5340085)
                else
                  if place < 131 then
                    (-2669640)
                  else
                    (-1779313)
              else
                if place < 134 then
                  if place < 133 then
                    (-1334015)
                  else
                    (-1066729)
                else
                  if place < 135 then
                    (-888449)
                  else
                    (-761029)
            else
              if place < 140 then
                if place < 138 then
                  if place < 137 then
                    (-665397)
                  else
                    (-590957)
                else
                  if place < 139 then
                    (-531351)
                  else
                    (-482533)
              else
                if place < 142 then
                  if place < 141 then
                    (-441807)
                  else
                    (-407304)
                else
                  if place < 143 then
                    (-377692)
                  else
                    (-351992)
          else
            if place < 152 then
              if place < 148 then
                if place < 146 then
                  if place < 145 then
                    (-329471)
                  else
                    (-309567)
                else
                  if place < 147 then
                    (-291844)
                  else
                    (-275958)
              else
                if place < 150 then
                  if place < 149 then
                    (-261633)
                  else
                    (-248647)
                else
                  if place < 151 then
                    (-236816)
                  else
                    (-225989)
            else
              if place < 156 then
                if place < 154 then
                  if place < 153 then
                    (-216042)
                  else
                    (-206869)
                else
                  if place < 155 then
                    (-198379)
                  else
                    (-190498)
              else
                if place < 158 then
                  if place < 157 then
                    (-183160)
                  else
                    (-176308)
                else
                  if place < 159 then
                    (-169895)
                  else
                    (-163877)
        else
          if place < 176 then
            if place < 168 then
              if place < 164 then
                if place < 162 then
                  if place < 161 then
                    (-158217)
                  else
                    (-152883)
                else
                  if place < 163 then
                    (-147846)
                  else
                    (-143080)
              else
                if place < 166 then
                  if place < 165 then
                    (-138563)
                  else
                    (-134275)
                else
                  if place < 167 then
                    (-130197)
                  else
                    (-126313)
            else
              if place < 172 then
                if place < 170 then
                  if place < 169 then
                    (-122608)
                  else
                    (-119070)
                else
                  if place < 171 then
                    (-115686)
                  else
                    (-112446)
              else
                if place < 174 then
                  if place < 173 then
                    (-109339)
                  else
                    (-106357)
                else
                  if place < 175 then
                    (-103492)
                  else
                    (-100735)
          else
            if place < 184 then
              if place < 180 then
                if place < 178 then
                  if place < 177 then
                    (-98081)
                  else
                    (-95522)
                else
                  if place < 179 then
                    (-93053)
                  else
                    (-90669)
              else
                if place < 182 then
                  if place < 181 then
                    (-88364)
                  else
                    (-86134)
                else
                  if place < 183 then
                    (-83976)
                  else
                    (-81884)
            else
              if place < 188 then
                if place < 186 then
                  if place < 185 then
                    (-79855)
                  else
                    (-77886)
                else
                  if place < 187 then
                    (-75973)
                  else
                    (-74115)
              else
                if place < 190 then
                  if place < 189 then
                    (-72307)
                  else
                    (-70547)
                else
                  if place < 191 then
                    (-68834)
                  else
                    (-67164)
      else
        if place < 224 then
          if place < 208 then
            if place < 200 then
              if place < 196 then
                if place < 194 then
                  if place < 193 then
                    (-65535)
                  else
                    (-63946)
                else
                  if place < 195 then
                    (-62394)
                  else
                    (-60879)
              else
                if place < 198 then
                  if place < 197 then
                    (-59397)
                  else
                    (-57949)
                else
                  if place < 199 then
                    (-56531)
                  else
                    (-55143)
            else
              if place < 204 then
                if place < 202 then
                  if place < 201 then
                    (-53783)
                  else
                    (-52450)
                else
                  if place < 203 then
                    (-51144)
                  else
                    (-49862)
              else
                if place < 206 then
                  if place < 205 then
                    (-48604)
                  else
                    (-47368)
                else
                  if place < 207 then
                    (-46155)
                  else
                    (-44962)
          else
            if place < 216 then
              if place < 212 then
                if place < 210 then
                  if place < 209 then
                    (-43789)
                  else
                    (-42635)
                else
                  if place < 211 then
                    (-41499)
                  else
                    (-40381)
              else
                if place < 214 then
                  if place < 213 then
                    (-39280)
                  else
                    (-38195)
                else
                  if place < 215 then
                    (-37125)
                  else
                    (-36070)
            else
              if place < 220 then
                if place < 218 then
                  if place < 217 then
                    (-35029)
                  else
                    (-34001)
                else
                  if place < 219 then
                    (-32987)
                  else
                    (-31985)
              else
                if place < 222 then
                  if place < 221 then
                    (-30995)
                  else
                    (-30017)
                else
                  if place < 223 then
                    (-29049)
                  else
                    (-28092)
        else
          if place < 240 then
            if place < 232 then
              if place < 228 then
                if place < 226 then
                  if place < 225 then
                    (-27145)
                  else
                    (-26207)
                else
                  if place < 227 then
                    (-25279)
                  else
                    (-24359)
              else
                if place < 230 then
                  if place < 229 then
                    (-23448)
                  else
                    (-22545)
                else
                  if place < 231 then
                    (-21649)
                  else
                    (-20761)
            else
              if place < 236 then
                if place < 234 then
                  if place < 233 then
                    (-19879)
                  else
                    (-19004)
                else
                  if place < 235 then
                    (-18135)
                  else
                    (-17272)
              else
                if place < 238 then
                  if place < 237 then
                    (-16415)
                  else
                    (-15563)
                else
                  if place < 239 then
                    (-14716)
                  else
                    (-13873)
          else
            if place < 248 then
              if place < 244 then
                if place < 242 then
                  if place < 241 then
                    (-13035)
                  else
                    (-12201)
                else
                  if place < 243 then
                    (-11371)
                  else
                    (-10544)
              else
                if place < 246 then
                  if place < 245 then
                    (-9720)
                  else
                    (-8900)
                else
                  if place < 247 then
                    (-8082)
                  else
                    (-7267)
            else
              if place < 252 then
                if place < 250 then
                  if place < 249 then
                    (-6454)
                  else
                    (-5643)
                else
                  if place < 251 then
                    (-4833)
                  else
                    (-4025)
              else
                if place < 254 then
                  if place < 253 then
                    (-3219)
                  else
                    (-2413)
                else
                  if place < 255 then
                    (-1608)
                  else
                    (-803)
  }
}

module BallSet {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  const None: bv32 := (0x0 as bv32)

  opaque function Has(balls: bv32, ball: int32): (result: bool)
    requires 0 <= ball < 32
  {
    ((((ShiftRight(balls, ball)) & (0x1 as bv32))) != (0x0 as bv32))
  }

  opaque function Only(ball: int32): (result: bv32)
    requires 0 <= ball < 32
  {
    ShiftLeft((0x1 as bv32), ball)
  }

  opaque function IsEmpty(balls: bv32): (result: bool)
  {
    (balls == (0x0 as bv32))
  }

  opaque function Both(first: bv32, second: bv32): (result: bv32)
  {
    (first & second)
  }

  opaque function Either(first: bv32, second: bv32): (result: bv32)
  {
    (first | second)
  }

  opaque function Without(balls: bv32, removed: bv32): (result: bv32)
  {
    (balls & !(removed))
  }

  opaque function Lowest(balls: bv32): (result: bv32)
  {
    (balls & ((!(balls) + (0x1 as bv32))))
  }

  opaque function Same(first: bv32, second: bv32): (result: bool)
  {
    (first == second)
  }

  function Meet(first: bv32, second: bv32): (result: bool)
  {
    !(IsEmpty(Both(first, second)))
  }
}

module CushionTables {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  const Count: int32 := 22

  function FromX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            45
          else
            52
        else
          if place < 3 then
            291
          else
            if place < 4 then
              503
            else
              291
      else
        if place < 8 then
          if place < 6 then
            52
          else
            if place < 7 then
              35
            else
              43
        else
          if place < 9 then
            35
          else
            if place < 10 then
              43
            else
              263
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            280
          else
            495
        else
          if place < 14 then
            503
          else
            if place < 15 then
              503
            else
              495
      else
        if place < 19 then
          if place < 17 then
            280
          else
            if place < 18 then
              263
            else
              263
        else
          if place < 20 then
            280
          else
            if place < 21 then
              280
            else
              263
  }

  function FromY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            52
          else
            253
        else
          if place < 3 then
            253
          else
            if place < 4 then
              52
            else
              45
      else
        if place < 8 then
          if place < 6 then
            45
          else
            if place < 7 then
              43
            else
              35
        else
          if place < 9 then
            255
          else
            if place < 10 then
              263
            else
              261
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            261
          else
            253
        else
          if place < 14 then
            245
          else
            if place < 15 then
              53
            else
              45
      else
        if place < 19 then
          if place < 17 then
            37
          else
            if place < 18 then
              37
            else
              261
        else
          if place < 20 then
            261
          else
            if place < 21 then
              37
            else
              37
  }

  function AlongX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            1
        else
          if place < 3 then
            1
          else
            if place < 4 then
              0
            else
              1
      else
        if place < 8 then
          if place < 6 then
            1
          else
            if place < 7 then
              1
            else
              1
        else
          if place < 9 then
            1
          else
            if place < 10 then
              1
            else
              2
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-2)
          else
            1
        else
          if place < 14 then
            1
          else
            if place < 15 then
              1
            else
              1
      else
        if place < 19 then
          if place < 17 then
            (-2)
          else
            if place < 18 then
              2
            else
              (-11)
        else
          if place < 20 then
            11
          else
            if place < 21 then
              11
            else
              (-11)
  }

  function AlongY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            1
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              1
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              1
            else
              1
        else
          if place < 9 then
            (-1)
          else
            if place < 10 then
              (-1)
            else
              13
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            13
          else
            1
        else
          if place < 14 then
            1
          else
            if place < 15 then
              (-1)
            else
              (-1)
      else
        if place < 19 then
          if place < 17 then
            (-13)
          else
            if place < 18 then
              (-13)
            else
              (-8)
        else
          if place < 20 then
            (-8)
          else
            if place < 21 then
              8
            else
              8
  }

  function FacingX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            1
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              (-1)
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              1
            else
              (-1)
        else
          if place < 9 then
            1
          else
            if place < 10 then
              (-1)
            else
              13
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-13)
          else
            1
        else
          if place < 14 then
            (-1)
          else
            if place < 15 then
              (-1)
            else
              1
      else
        if place < 19 then
          if place < 17 then
            (-13)
          else
            if place < 18 then
              13
            else
              8
        else
          if place < 20 then
            (-8)
          else
            if place < 21 then
              (-8)
            else
              8
  }

  function FacingY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            (-1)
        else
          if place < 3 then
            (-1)
          else
            if place < 4 then
              0
            else
              1
      else
        if place < 8 then
          if place < 6 then
            1
          else
            if place < 7 then
              (-1)
            else
              1
        else
          if place < 9 then
            1
          else
            if place < 10 then
              (-1)
            else
              (-2)
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-2)
          else
            (-1)
        else
          if place < 14 then
            1
          else
            if place < 15 then
              (-1)
            else
              1
      else
        if place < 19 then
          if place < 17 then
            2
          else
            if place < 18 then
              2
            else
              (-11)
        else
          if place < 20 then
            (-11)
          else
            if place < 21 then
              11
            else
              11
  }

  function Length(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            194
          else
            200
        else
          if place < 3 then
            205
          else
            if place < 4 then
              194
            else
              205
      else
        if place < 8 then
          if place < 6 then
            200
          else
            if place < 7 then
              20
            else
              20
        else
          if place < 9 then
            20
          else
            if place < 10 then
              20
            else
              173
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            173
          else
            20
        else
          if place < 14 then
            20
          else
            if place < 15 then
              20
            else
              20
      else
        if place < 19 then
          if place < 17 then
            173
          else
            if place < 18 then
              173
            else
              185
        else
          if place < 20 then
            185
          else
            if place < 21 then
              185
            else
              185
  }

  function NormalX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            65536
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              (-65536)
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              46345
            else
              (-46345)
        else
          if place < 9 then
            46345
          else
            if place < 10 then
              (-46345)
            else
              64776
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-64776)
          else
            46345
        else
          if place < 14 then
            (-46345)
          else
            if place < 15 then
              (-46345)
            else
              46345
      else
        if place < 19 then
          if place < 17 then
            (-64776)
          else
            if place < 18 then
              64776
            else
              38557
        else
          if place < 20 then
            (-38557)
          else
            if place < 21 then
              (-38557)
            else
              38557
  }

  function NormalY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            (-65536)
        else
          if place < 3 then
            (-65536)
          else
            if place < 4 then
              0
            else
              65536
      else
        if place < 8 then
          if place < 6 then
            65536
          else
            if place < 7 then
              (-46345)
            else
              46345
        else
          if place < 9 then
            46345
          else
            if place < 10 then
              (-46345)
            else
              (-9965)
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-9965)
          else
            (-46345)
        else
          if place < 14 then
            46345
          else
            if place < 15 then
              (-46345)
            else
              46345
      else
        if place < 19 then
          if place < 17 then
            9965
          else
            if place < 18 then
              9965
            else
              (-53016)
        else
          if place < 20 then
            (-53016)
          else
            if place < 21 then
              53016
            else
              53016
  }

  function Slack(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            1024
          else
            1024
        else
          if place < 3 then
            1024
          else
            if place < 4 then
              1024
            else
              1024
      else
        if place < 8 then
          if place < 6 then
            1024
          else
            if place < 7 then
              1448
            else
              1448
        else
          if place < 9 then
            1448
          else
            if place < 10 then
              1448
            else
              13469
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            13469
          else
            1448
        else
          if place < 14 then
            1448
          else
            if place < 15 then
              1448
            else
              1448
      else
        if place < 19 then
          if place < 17 then
            13469
          else
            if place < 18 then
              13469
            else
              13928
        else
          if place < 20 then
            13928
          else
            if place < 21 then
              13928
            else
              13928
  }

  function Behind(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            8192
          else
            8192
        else
          if place < 3 then
            8192
          else
            if place < 4 then
              8192
            else
              8192
      else
        if place < 8 then
          if place < 6 then
            8192
          else
            if place < 7 then
              8192
            else
              8192
        else
          if place < 9 then
            8192
          else
            if place < 10 then
              8192
            else
              106496
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            106496
          else
            8192
        else
          if place < 14 then
            8192
          else
            if place < 15 then
              8192
            else
              8192
      else
        if place < 19 then
          if place < 17 then
            106496
          else
            if place < 18 then
              106496
            else
              65536
        else
          if place < 20 then
            65536
          else
            if place < 21 then
              65536
            else
              65536
  }

  function TipAt(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            (-1)
          else
            (-1)
        else
          if place < 3 then
            (-1)
          else
            if place < 4 then
              (-1)
            else
              (-1)
      else
        if place < 8 then
          if place < 6 then
            (-1)
          else
            if place < 7 then
              1
            else
              1
        else
          if place < 9 then
            1
          else
            if place < 10 then
              1
            else
              (-1)
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            (-1)
          else
            0
        else
          if place < 14 then
            0
          else
            if place < 15 then
              0
            else
              0
      else
        if place < 19 then
          if place < 17 then
            (-1)
          else
            if place < 18 then
              (-1)
            else
              1
        else
          if place < 20 then
            1
          else
            if place < 21 then
              1
            else
              1
  }

  function PastX(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              0
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              1
            else
              0
        else
          if place < 9 then
            1
          else
            if place < 10 then
              0
            else
              0
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            0
          else
            0
        else
          if place < 14 then
            (-1)
          else
            if place < 15 then
              (-1)
            else
              0
      else
        if place < 19 then
          if place < 17 then
            0
          else
            if place < 18 then
              0
            else
              0
        else
          if place < 20 then
            0
          else
            if place < 21 then
              0
            else
              0
  }

  function PastY(place: int): int32
    requires 0 <= place < 22
  {
    if place < 11 then
      if place < 5 then
        if place < 2 then
          if place < 1 then
            0
          else
            0
        else
          if place < 3 then
            0
          else
            if place < 4 then
              0
            else
              0
      else
        if place < 8 then
          if place < 6 then
            0
          else
            if place < 7 then
              0
            else
              1
        else
          if place < 9 then
            0
          else
            if place < 10 then
              (-1)
            else
              0
    else
      if place < 16 then
        if place < 13 then
          if place < 12 then
            0
          else
            (-1)
        else
          if place < 14 then
            0
          else
            if place < 15 then
              0
            else
              1
      else
        if place < 19 then
          if place < 17 then
            0
          else
            if place < 18 then
              0
            else
              (-1)
        else
          if place < 20 then
            (-1)
          else
            if place < 21 then
              1
            else
              1
  }
}

module Fix {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes

  const One: int32 := 65536

  const MaxValue: int32 := 2147483647

  const MinValue: int32 := (-2147483648)

  const MaxRoot: int64 := 2097151

  function Abs(value: int32): (result: int32)
    requires value != MinValue
    ensures result == Size(value)
  {
    (if (value < 0) then Neg32(value) else value)
  }

  function Least(first: int32, second: int32): (result: int32)
  {
    (if (first <= second) then first else second)
  }

  function Most(first: int32, second: int32): (result: int32)
  {
    (if (first >= second) then first else second)
  }

  opaque function Times(first: int32, second: int32): (result: int32)
    requires Fits(first, second)
    ensures Within(result, 0x4000_0000)
    ensures Within(first, One) ==> Within(result, Size(second))
    ensures Within(second, One) ==> Within(result, Size(first))
    ensures Within(first, 2 * One) ==> Within(result, 2 * Size(second))
    ensures Within(second, 2 * One) ==> Within(result, 2 * Size(first))
    ensures Within(first, 4 * One) ==> Within(result, 4 * Size(second))
    ensures (first >= 0 && second >= 0) || (first <= 0 && second <= 0) ==> result >= 0
    ensures (first >= 0 && second <= 0) || (first <= 0 && second >= 0) ==> result <= 0
  {
    TimesBounds(first, second);
    To32((((Mul64((first), second)) / 65536)))
  }

  opaque function Times64(first: int64, second: int64): (result: int64)
    requires Within(first, 0x8000_0000) && Within(second, 0x8000_0000)
    ensures Within(result, 0x4000_0000_0000)
    ensures Within(first, 2 * One) ==> Within(result, 2 * Size(second))
    ensures Within(second, 2 * One) ==> Within(result, 2 * Size(first))
    ensures (first >= 0 && second >= 0) || (first <= 0 && second <= 0) ==> result >= 0
    ensures (first >= 0 && second <= 0) || (first <= 0 && second >= 0) ==> result <= 0
  {
    WideBounds(first, second);
    ((Mul64(first, second)) / 65536)
  }

  opaque function Over(value: int32, divisor: int32): (result: int32)
    ensures divisor != 0 && Size(value) <= Size(divisor) ==> Within(result, One)
    ensures divisor != 0 && Size(value) <= 2 * Size(divisor) ==> Within(result, 2 * One)
    ensures divisor != 0 && Size(value) <= 4 * Size(divisor) ==> Within(result, 4 * One)
    ensures divisor > 0 && value >= 0 ==> result >= 0
    ensures divisor > 0 && value <= 0 ==> result <= 0
  {
    OverBounds(value, divisor);
    assert divisor != 0 ==> Within(Cut(value * Unit, divisor), 0x8000_0000_0000);
    if (divisor == 0) then
      MaxValue
    else
      var quotient := Div64((Mul64((value), 65536)), divisor);
      (if (quotient > MaxValue) then MaxValue else (if (quotient < MinValue) then MinValue else To32(quotient)))
  }

  opaque function WholeRoot(value: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
  {
    RootFrom(value, RootGuess(value))
  }

  function RootFrom_Loop2(value: int64, guess: int64, root: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    requires 0 <= root <= 0x7fff_ffff && root * root <= value
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
    decreases 0x7fff_ffff - root
  {
    RootsBelow(root);
    if ((root < 2147483647) && (Mul64((Add64(root, 1)), (Add64(root, 1))) <= value)) then
      var root := Add64(root, 1);
      RootFrom_Loop2(value, guess, root)
    else
      root
  }

  function RootFrom_Loop1(value: int64, guess: int64, root: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    requires 0 <= root <= 0x7fff_ffff
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
    decreases root
  {
    RootsBelow(root);
    if (Mul64(root, root) > value) then
      var root := Sub64(root, 1);
      RootFrom_Loop1(value, guess, root)
    else
      RootFrom_Loop2(value, guess, root)
  }

  function RootFrom(value: int64, guess: int64): (result: int64)
    requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    ensures IsRoot(result, value) && result <= 0x7fff_ffff
  {
    var root := (if (guess < 0) then 0 else (if (guess > 2147483647) then 2147483647 else guess));
    RootFrom_Loop1(value, guess, root)
  }

  opaque function Root(value: int64): (result: int32)
    ensures 0 <= result <= 0x1fff_ff00
    ensures result == 0 <==> value <= 0
    ensures result % 256 == 0
    ensures 0 <= value < 0x400_0000_0000 ==> IsRoot(result / 256, value)
    ensures value >= 0x3ff_ffc0_0001 ==> result == 0x1fff_ff00
  {
    if (value <= 0) then
      0
    else
      if (value >= 4398042316801) then
        536870656
      else
        var root := WholeRoot(value);
        RootUnder(root, value, MaxRoot);
        To32((Mul64(root, 256)))
  }

  function Whole(value: int32): (result: int32)
  {
    (value / 65536)
  }
}

module Angles {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import AngleTables
  import Fix

  const Pi: int32 := 205887

  const HalfPi: int32 := 102944

  const UnitsPerPi: int32 := 8388608

  const QuarterTurn: int32 := 4194304

  function Cos(angle: int32): (result: int32)
    requires Within(angle, 8 * Pi)
    ensures Within(result, Unit)
  {
    AngleTables.Cosines(TableIndex(Add32(ToUnits(angle), 16384)))
  }

  function Sin(angle: int32): (result: int32)
    requires Within(angle, 8 * Pi)
    ensures Within(result, Unit)
  {
    AngleTables.Cosines(TableIndex(Add32(Sub32(ToUnits(angle), QuarterTurn), 16384)))
  }

  function TableIndex(units: int32): (result: int32)
    ensures 0 <= result < 512
  {
    var place := Rem32(((units / 32768)), 512);
    (if (place < 0) then Add32(place, 512) else place)
  }

  function ToUnits(angle: int32): (result: int32)
    requires Within(angle, 8 * Pi)
    ensures Within(result, 0x3000_0000)
    ensures Within(angle, HalfPi + 1) ==> Within(result, 0x40_0100)
  {
    reveal Fix.Times(), Fix.Over();
    ScaledWithin(angle, UnitsPerPi, Pi, HalfPi + 1, 0x40_0100);
    Fix.Over(Fix.Times(angle, UnitsPerPi), Pi)
  }

  function FromUnits(units: int32): (result: int32)
    requires Within(units, 0x100_0000)
    ensures Within(result, 2 * Pi)
    ensures Within(units, QuarterTurn) ==> Within(result, HalfPi + 1)
  {
    reveal Fix.Times(), Fix.Over();
    CutThenTimesWithin(units, UnitsPerPi, Pi, 0x100_0000, 2 * Unit, 2 * Pi);
    CutThenTimesWithin(units, UnitsPerPi, Pi, QuarterTurn, Unit / 2, HalfPi);
    Fix.Times(Fix.Over(units, UnitsPerPi), Pi)
  }

  function Of(y: int32, x: int32): (result: int32)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000)
    ensures Within(result, 2 * Pi)
  {
    if (x == 0) then
      (if (y == 0) then 0 else FromUnits((if (y > 0) then QuarterTurn else (-4194304))))
    else
      var slope := ToUnits(OfSlope(Fix.Over(y, x)));
      var angle := (if ((((slope > 0) && (y < 0))) || (((slope < 0) && (y > 0)))) then Neg32(slope) else slope);
      if (x > 0) then
        FromUnits(angle)
      else
        var turned := FromUnits((if (y >= 0) then Add32(angle, UnitsPerPi) else Sub32(angle, UnitsPerPi)));
        (if (turned >= 0) then Sub32(411774, turned) else Sub32((-411774), turned))
  }

  function OfSlope_Loop1(slope: int32, low: int32, high: int32, middle: int32): (result: int32)
    requires 0 <= low <= middle <= high <= 255 && middle == (low + high) / 2
    requires if slope >= 0 then high <= 127 else low >= 128
    ensures Within(result, HalfPi + 1)
    decreases high - low
  {
    if ((((slope > AngleTables.Tangents(middle)) && (middle < high))) || (((slope < AngleTables.Tangents(middle)) && (middle > low)))) then
      var (low, high) :=
        if (slope > AngleTables.Tangents(middle)) then
          var low := Add32(middle, 1);
          (low, high)
        else
          var high := Sub32(middle, 1);
          (low, high);
      var middle := Div32((Add32(low, high)), 2);
      OfSlope_Loop1(slope, low, high, middle)
    else
      FromUnits((if (slope >= 0) then Mul32(middle, 32768) else Sub32((Mul32(middle, 32768)), UnitsPerPi)))
  }

  function OfSlope(slope: int32): (result: int32)
    ensures Within(result, HalfPi + 1)
  {
    var low := (if (slope >= 0) then 0 else 128);
    var high := (if (slope >= 0) then 127 else 255);
    var middle := Div32((Add32(low, high)), 2);
    OfSlope_Loop1(slope, low, high, middle)
  }

  function Between(vector: Vec, other: Vec): (result: int32)
    requires Within(vector.X, 0x4000_0000) && Within(vector.Y, 0x4000_0000) && Within(other.X, 0x4000_0000) && Within(other.Y, 0x4000_0000)
    ensures Within(result, 2 * Pi)
  {
    var difference := Sub32(Of(other.Y, other.X), Of(vector.Y, vector.X));
    (if (difference > Pi) then Sub32(difference, 411774) else (if (difference < (-205887)) then Add32(411774, difference) else difference))
  }

  function Turned(vector: Vec, angle: int32): (result: Vec)
    requires Within(vector.X, 0x1000_0000) && Within(vector.Y, 0x1000_0000) && Within(angle, 8 * Pi)
    ensures Within(result.X, Size(vector.X) + Size(vector.Y)) && Within(result.Y, Size(vector.X) + Size(vector.Y))
  {
    var cos := Cos(angle);
    var sin := Sin(angle);
    Vec(Sub32(Fix.Times(vector.X, cos), Fix.Times(vector.Y, sin)), Add32(Fix.Times(vector.X, sin), Fix.Times(vector.Y, cos)))
  }
}

module PoolRules {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import BallSet

  const CueBall: int32 := 0

  const EightBall: int32 := 6

  const NineBall: int32 := 9

  const UsualPocket: int32 := 1

  const PocketCount: int32 := 6

  const LosingFoul: int32 := 3

  const CueBallSet: bv32 := (0x1 as bv32)

  const EightBallSet: bv32 := (0x40 as bv32)

  const NineBallSet: bv32 := (0x200 as bv32)

  const SolidsSet: bv32 := (0x29AA as bv32)

  const StripesSet: bv32 := (0xD614 as bv32)

  const ColouredSet: bv32 := (0xFFBE as bv32)

  const EightBallRack: bv32 := (0xFFFF as bv32)

  const NineBallRack: bv32 := (0x3FF as bv32)

  function BallsOf(group: BallGroup): (result: bv32)
  {
    (if group == BallGroup.Solids then SolidsSet else if group == BallGroup.Stripes then StripesSet else (0x0 as bv32))
  }

  function OtherGroup(group: BallGroup): (result: BallGroup)
  {
    (if group == BallGroup.Solids then BallGroup.Stripes else if group == BallGroup.Stripes then BallGroup.Solids else BallGroup.None)
  }

  function GroupOf(state: RulesState, seat: int32): (result: BallGroup)
  {
    (if (seat == 0) then state.Group0 else OtherGroup(state.Group0))
  }

  function OtherSeat(seat: int32): (result: int32)
  {
    (if (seat == 0) then 1 else 0)
  }

  function RightBalls(state: RulesState): (result: bv32)
  {
    if (state.Kind == GameKind.NineBall) then
      BallSet.Lowest(BallSet.Without(state.OnTable, CueBallSet))
    else
      var group := GroupOf(state, state.Turn);
      var own := BallSet.Both(state.OnTable, BallsOf(group));
      if !(BallSet.IsEmpty(own)) then
        own
      else
        var coloured := BallSet.Both(state.OnTable, ColouredSet);
        (if ((group == BallGroup.None) && !(BallSet.IsEmpty(coloured))) then coloured else BallSet.Both(state.OnTable, EightBallSet))
  }

  function CallsPocket(state: RulesState): (result: bool)
  {
    ((!(state.Training) && (state.Kind == GameKind.EightBall)) && BallSet.Same(RightBalls(state), EightBallSet))
  }

  function IsFoul(state: RulesState, shot: Shot): (result: bool)
    requires -1 <= shot.FirstHit < 32
  {
    ((((shot.FirstHit < 0) || !(BallSet.Has(RightBalls(state), shot.FirstHit))) || BallSet.Has(shot.Potted, CueBall)) || ((((state.Kind == GameKind.NineBall) && !(shot.Cushion)) && BallSet.IsEmpty(shot.Potted))))
  }

  function Start(kind: GameKind, training: bool, firstTurn: int32): (result: RulesState)
  {
    RulesState(kind, training, (if training then RulesPhase.Aiming else RulesPhase.Confirming), (if training then 0 else firstTurn), BallGroup.None, true, (-1), 0, 0, (if (kind == GameKind.NineBall) then NineBallRack else EightBallRack), false, false, (-1))
  }

  function Confirm(state: RulesState): (result: RulesState)
  {
    (if (state.Phase == RulesPhase.Confirming) then state.(Phase := RulesPhase.Aiming) else state)
  }

  function MayMove(state: RulesState, seat: int32, phase: RulesPhase): (result: bool)
  {
    ((state.Phase == phase) && (state.Turn == seat))
  }

  function MayStrike(state: RulesState, seat: int32, ball: int32): (result: bool)
    requires 0 <= ball < 32
  {
    (MayMove(state, seat, RulesPhase.Aiming) && ((if state.Training then BallSet.Has(state.OnTable, ball) else (ball == CueBall))))
  }

  function MayPlace(state: RulesState, seat: int32, ball: int32): (result: bool)
    requires 0 <= ball < 32
  {
    (MayMove(state, seat, RulesPhase.Aiming) && ((if state.Training then BallSet.Has((if (state.Kind == GameKind.NineBall) then NineBallRack else EightBallRack), ball) else (state.BallInHand && (ball == CueBall)))))
  }

  function Movable(state: RulesState): (result: bv32)
  {
    (if state.Training then ((if (state.Kind == GameKind.NineBall) then NineBallRack else EightBallRack)) else (if state.BallInHand then CueBallSet else (0x0 as bv32)))
  }

  function MayCall(state: RulesState, seat: int32, pocket: int32): (result: bool)
  {
    (((MayMove(state, seat, RulesPhase.Aiming) && CallsPocket(state)) && (pocket >= 0)) && (pocket < PocketCount))
  }

  function MayChoose(state: RulesState, seat: int32, group: BallGroup): (result: bool)
  {
    (MayMove(state, seat, RulesPhase.ChoosingGroup) && (((group == BallGroup.Solids) || (group == BallGroup.Stripes))))
  }

  function Strike(state: RulesState, seat: int32, ball: int32, isBreak: bool): (result: RulesState)
    requires 0 <= ball < 32
  {
    (if MayStrike(state, seat, ball) then state.(Phase := RulesPhase.Moving, BallInHand := state.Training, Break := isBreak) else state)
  }

  function Place(state: RulesState, seat: int32, ball: int32): (result: RulesState)
    requires 0 <= ball < 32
  {
    (if MayPlace(state, seat, ball) then state.(OnTable := BallSet.Either(state.OnTable, BallSet.Only(ball))) else state)
  }

  function CallPocket(state: RulesState, seat: int32, pocket: int32): (result: RulesState)
  {
    (if MayCall(state, seat, pocket) then state.(CalledPocket := pocket) else state)
  }

  function ChooseGroup(state: RulesState, seat: int32, group: BallGroup): (result: RulesState)
  {
    if !(MayChoose(state, seat, group)) then
      state
    else
      var chosen := state.(Group0 := (if (state.Turn == 0) then group else OtherGroup(group)));
      NextShot(chosen, (if state.FoulBeforeChoice then OtherSeat(state.Turn) else state.Turn), state.FoulBeforeChoice)
  }

  function TimeOut(state: RulesState): (result: RulesState)
  {
    (if (!(state.Training) && (((state.Phase == RulesPhase.Aiming) || (state.Phase == RulesPhase.ChoosingGroup)))) then NextShot(state, OtherSeat(state.Turn), true) else state)
  }

  function Resign(state: RulesState, seat: int32): (result: RulesState)
  {
    (if (state.Phase == RulesPhase.Over) then state else End(state, (if state.Training then (-1) else OtherSeat(seat))))
  }

  function Cancel(state: RulesState): (result: RulesState)
  {
    (if (state.Phase == RulesPhase.Over) then state else End(state, (-1)))
  }

  function Rerack(state: RulesState): (result: RulesState)
  {
    (if (state.Training && (state.Phase != RulesPhase.Over)) then Start(state.Kind, true, 0) else state)
  }

  function Judge(state: RulesState, shot: Shot): (result: Judgement)
    requires -1 <= shot.FirstHit < 32
    requires state.Phase == RulesPhase.Moving ==> 0 <= state.Fouls0 < LosingFoul && 0 <= state.Fouls1 < LosingFoul
  {
    if (state.Phase != RulesPhase.Moving) then
      Judgement(state, (0x0 as bv32))
    else
      var left := state.(OnTable := BallSet.Without(state.OnTable, shot.Potted), Break := false);
      if state.Training then
        Judgement(left.(Phase := RulesPhase.Aiming), (0x0 as bv32))
      else
        (if (state.Kind == GameKind.NineBall) then JudgeNineBall(state, shot, left) else JudgeEightBall(state, shot, left))
  }

  function JudgeEightBall(state: RulesState, shot: Shot, left: RulesState): (result: Judgement)
    requires -1 <= shot.FirstHit < 32
  {
    var foul := IsFoul(state, shot);
    if BallSet.Has(shot.Potted, EightBall) then
      var wins := ((!(foul) && CallsPocket(state)) && (shot.EightPocket == state.CalledPocket));
      Judgement(End(left, (if wins then state.Turn else OtherSeat(state.Turn))), (0x0 as bv32))
    else
      var respot := (if (foul && ((BallSet.Has(shot.Potted, CueBall) || ((state.Break && shot.RackUntouched))))) then CueBallSet else (0x0 as bv32));
      var after := left.(OnTable := BallSet.Either(left.OnTable, respot));
      var solids := BallSet.Meet(shot.Potted, SolidsSet);
      var stripes := BallSet.Meet(shot.Potted, StripesSet);
      if (state.Group0 != BallGroup.None) then
        var own := BallSet.Meet(shot.Potted, BallsOf(GroupOf(state, state.Turn)));
        Judgement(NextShot(after, (if (!(foul) && own) then state.Turn else OtherSeat(state.Turn)), foul), respot)
      else
        if (solids && stripes) then
          Judgement(after.(Phase := RulesPhase.ChoosingGroup, FoulBeforeChoice := foul), respot)
        else
          var after :=
            if ((((solids || stripes)) && !(state.Break)) && (shot.FirstHit != EightBall)) then
              var group := (if solids then BallGroup.Solids else BallGroup.Stripes);
              var after := after.(Group0 := (if (state.Turn == 0) then group else OtherGroup(group)));
              after
            else
              after;
          Judgement(NextShot(after, (if (!(foul) && ((solids || stripes))) then state.Turn else OtherSeat(state.Turn)), foul), respot)
  }

  function JudgeNineBall(state: RulesState, shot: Shot, left: RulesState): (result: Judgement)
    requires -1 <= shot.FirstHit < 32
    requires 0 <= state.Fouls0 < LosingFoul && 0 <= state.Fouls1 < LosingFoul
  {
    var nine := BallSet.Has(shot.Potted, NineBall);
    if !(IsFoul(state, shot)) then
      var cleared := SetFouls(left, state.Turn, 0);
      Judgement((if nine then End(cleared, state.Turn) else NextShot(cleared, (if !(BallSet.IsEmpty(shot.Potted)) then state.Turn else OtherSeat(state.Turn)), false)), (0x0 as bv32))
    else
      var fouls := Add32(((if (state.Turn == 0) then state.Fouls0 else state.Fouls1)), 1);
      var counted := SetFouls(left, state.Turn, fouls);
      if (fouls == LosingFoul) then
        Judgement(End(counted, OtherSeat(state.Turn)), (0x0 as bv32))
      else
        var respot := BallSet.Either((if nine then NineBallSet else (0x0 as bv32)), (if (BallSet.Has(shot.Potted, CueBall) || ((state.Break && shot.RackUntouched))) then CueBallSet else (0x0 as bv32)));
        Judgement(NextShot(counted.(OnTable := BallSet.Either(counted.OnTable, respot)), OtherSeat(state.Turn), true), respot)
  }

  function SetFouls(state: RulesState, seat: int32, fouls: int32): (result: RulesState)
  {
    (if (seat == 0) then state.(Fouls0 := fouls) else state.(Fouls1 := fouls))
  }

  function NextShot(state: RulesState, seat: int32, ballInHand: bool): (result: RulesState)
  {
    var next := state.(Phase := RulesPhase.Aiming, Turn := seat, BallInHand := ballInHand, FoulBeforeChoice := false);
    next.(CalledPocket := (if CallsPocket(next) then UsualPocket else (-1)))
  }

  function End(state: RulesState, winner: int32): (result: RulesState)
  {
    state.(Phase := RulesPhase.Over, Winner := winner, BallInHand := false, CalledPocket := (-1), FoulBeforeChoice := false)
  }
}

module Rail {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix

  const Room: int32 := 16

  const Start: int32 := 60

  const Speed: int32 := 5

  const Interval: int32 := 40

  const EndOfRail: int32 := 470

  const Width: int32 := 20

  ghost predicate Orderly(rail: RailState) { 0 <= rail.Out && 0 <= rail.Waiting && rail.Out + rail.Waiting <= Room && 0 <= rail.Ticks <= Interval && (forall i :: 0 <= i < rail.Out ==> InPlace(rail.Line[i], i)) && (forall i, j :: 0 <= i < j < rail.Out ==> Follows(rail.Line[i], rail.Line[j])) && (rail.Out > 0 ==> Ahead(rail.Line[rail.Out - 1], rail.Out - 1, rail.Ticks)) }

  ghost predicate InPlace(ball: RailBall, i: int) { Start <= ball.X <= EndOfRail - Width * i }

  ghost predicate Follows(ball: RailBall, next: RailBall) { ball.X - next.X >= Width }

  ghost predicate Ahead(last: RailBall, i: int, ticks: int) { last.X >= Start + Speed * ticks || last.X == EndOfRail - Width * i }

  function PlaceOf(number: int32): (result: int32)
    requires 0 <= number < Room
    ensures result == EndOfRail - Width * number
  {
    Sub32(EndOfRail, Mul32(Width, number))
  }

  function Tick(rail: RailState): (result: RailState)
    requires Orderly(rail)
    ensures Orderly(result)
  {
    var rolled := rail.(Line := Rolled(rail.Line, rail.Out));
    if (rail.Ticks < Interval) then
      rolled.(Ticks := Add32(rail.Ticks, 1))
    else
      (if (rail.Waiting == 0) then rolled.(Ticks := 0) else Released(rolled))
  }

  function Rolled_Loop1(line: RailLine, count: int32, ball: int32): (result: RailLine)
    requires 0 <= ball && count <= Room && (forall i :: ball <= i < count ==> InPlace(line[i], i))
    ensures forall i :: 0 <= i < Room ==> result[i] == if ball <= i < count then line[i].(X := if line[i].X + Speed < PlaceOf(i) then line[i].X + Speed else PlaceOf(i)) else line[i]
    decreases Room - ball
  {
    if (ball < count) then
      assert InPlace(line[ball], ball);
      var line := line[ball := line[ball].(X := Fix.Least(Add32(line[ball].X, Speed), PlaceOf(ball)))];
      var ball := Add32(ball, 1);
      Rolled_Loop1(line, count, ball)
    else
      line
  }

  function Rolled(line: RailLine, count: int32): (result: RailLine)
    requires 0 <= count <= Room && (forall i :: 0 <= i < count ==> InPlace(line[i], i))
    ensures forall i :: 0 <= i < Room ==> result[i] == if i < count then line[i].(X := if line[i].X + Speed < PlaceOf(i) then line[i].X + Speed else PlaceOf(i)) else line[i]
  {
    var ball := 0;
    Rolled_Loop1(line, count, ball)
  }

  function Released(rail: RailState): (result: RailState)
    requires 0 < rail.Waiting <= Room && 0 <= rail.Out < Room
    ensures result.Line == rail.Line[rail.Out := RailBall(rail.Queue[rail.Waiting - 1], Start)] && result == rail.(Line := result.Line, Out := rail.Out + 1, Waiting := rail.Waiting - 1, Ticks := 0)
  {
    var line := rail.Line;
    var line := line[rail.Out := RailBall(rail.Queue[Sub32(rail.Waiting, 1)], Start)];
    rail.(Line := line, Out := Add32(rail.Out, 1), Waiting := Sub32(rail.Waiting, 1), Ticks := 0)
  }

  function HasDropped(ball: Ball): (result: bool)
  {
    ((ball.Pocket >= 0) && (ball.Pocket < 6))
  }

  function Follow_Loop1(rail: RailState, before: Balls, after: Balls, ball: int32): (result: RailState)
    requires 0 <= ball <= Room && Orderly(rail)
    ensures Orderly(result)
    decreases Room - ball
  {
    if (ball < Room) then
      var rail :=
        if (HasDropped(before[ball]) != HasDropped(after[ball])) then
          var rail := (if HasDropped(after[ball]) then Add(rail, ball) else Take(rail, ball));
          rail
        else
          rail;
      var ball := Add32(ball, 1);
      Follow_Loop1(rail, before, after, ball)
    else
      rail
  }

  function Follow(rail: RailState, before: Balls, after: Balls): (result: RailState)
    requires Orderly(rail)
    ensures Orderly(result)
  {
    var ball := 0;
    Follow_Loop1(rail, before, after, ball)
  }

  function Add(rail: RailState, ball: int32): (result: RailState)
    requires Orderly(rail)
    ensures Orderly(result)
  {
    if (Add32(rail.Out, rail.Waiting) >= Room) then
      rail
    else
      var queue := rail.Queue;
      var queue := queue[rail.Waiting := ball];
      rail.(Queue := queue, Waiting := Add32(rail.Waiting, 1))
  }

  function Take(rail: RailState, ball: int32): (result: RailState)
    requires Orderly(rail)
    ensures Orderly(result)
  {
    var number := NumberOf(rail, ball);
    if (number < rail.Out) then
      Without(rail, number)
    else
      var place := PlaceInQueue(rail, ball);
      (if (place < rail.Waiting) then rail.(Queue := ClosedQueue(rail.Queue, place, rail.Waiting), Waiting := Sub32(rail.Waiting, 1)) else rail)
  }

  function NumberOf_Loop1(rail: RailState, ball: int32, number: int32): (result: int32)
    requires Orderly(rail) && 0 <= number <= rail.Out && (forall i :: 0 <= i < number ==> rail.Line[i].Ball != ball)
    ensures 0 <= result <= rail.Out && (result < rail.Out ==> rail.Line[result].Ball == ball) && (forall i :: 0 <= i < result ==> rail.Line[i].Ball != ball)
    decreases rail.Out - number
  {
    if (number < rail.Out) then
      if (rail.Line[number].Ball == ball) then
        number
      else
        var number := Add32(number, 1);
        NumberOf_Loop1(rail, ball, number)
    else
      rail.Out
  }

  function NumberOf(rail: RailState, ball: int32): (result: int32)
    requires Orderly(rail)
    ensures 0 <= result <= rail.Out && (result < rail.Out ==> rail.Line[result].Ball == ball) && (forall i :: 0 <= i < result ==> rail.Line[i].Ball != ball)
  {
    var number := 0;
    NumberOf_Loop1(rail, ball, number)
  }

  function PlaceInQueue_Loop1(rail: RailState, ball: int32, place: int32): (result: int32)
    requires Orderly(rail) && 0 <= place <= rail.Waiting && (forall i :: 0 <= i < place ==> rail.Queue[i] != ball)
    ensures 0 <= result <= rail.Waiting && (result < rail.Waiting ==> rail.Queue[result] == ball) && (forall i :: 0 <= i < result ==> rail.Queue[i] != ball)
    decreases rail.Waiting - place
  {
    if (place < rail.Waiting) then
      if (rail.Queue[place] == ball) then
        place
      else
        var place := Add32(place, 1);
        PlaceInQueue_Loop1(rail, ball, place)
    else
      rail.Waiting
  }

  function PlaceInQueue(rail: RailState, ball: int32): (result: int32)
    requires Orderly(rail)
    ensures 0 <= result <= rail.Waiting && (result < rail.Waiting ==> rail.Queue[result] == ball) && (forall i :: 0 <= i < result ==> rail.Queue[i] != ball)
  {
    var place := 0;
    PlaceInQueue_Loop1(rail, ball, place)
  }

  function ClosedQueue_Loop1(queue: RailQueue, place: int32, count: int32, ball: int32): (result: RailQueue)
    requires 0 <= ball < count <= Room
    ensures forall i :: 0 <= i < Room ==> result[i] == MovedUp(queue, ball, count, i)
    decreases Room - ball
  {
    if (ball < Sub32(count, 1)) then
      var queue := queue[ball := queue[Add32(ball, 1)]];
      var ball := Add32(ball, 1);
      ClosedQueue_Loop1(queue, place, count, ball)
    else
      queue
  }

  ghost function MovedUp(queue: RailQueue, place: int, count: int, i: int): int32 requires 0 <= i < Room && 0 < count <= Room { if place <= i < count - 1 then queue[i + 1] else queue[i] }

  function ClosedQueue(queue: RailQueue, place: int32, count: int32): (result: RailQueue)
    requires 0 <= place < count <= Room
    ensures forall i :: 0 <= i < Room ==> result[i] == MovedUp(queue, place, count, i)
  {
    var ball := place;
    ClosedQueue_Loop1(queue, place, count, ball)
  }

  function Strike(rail: RailState): (result: RailState)
    requires Orderly(rail)
    ensures Orderly(result)
  {
    rail.(Ticks := 0)
  }

  ghost function Closed(line: RailLine, number: int, count: int, i: int): RailBall requires 0 <= i < Room && 0 < count <= Room { if number <= i < count - 1 then Forward(line[i + 1], i) else line[i] }

  lemma ClosedIsOrderly(rail: RailState, number: int, after: RailState) requires Orderly(rail) && 0 <= number < rail.Out && after.Out == rail.Out - 1 && after.Waiting == rail.Waiting && after.Ticks == rail.Ticks && (forall i :: 0 <= i < Room ==> after.Line[i] == Closed(rail.Line, number, rail.Out, i)) ensures Orderly(after) { forall i | 0 <= i < after.Out ensures InPlace(after.Line[i], i) { assert after.Line[i] == Closed(rail.Line, number, rail.Out, i); assert InPlace(rail.Line[i], i) && InPlace(rail.Line[i + 1], i + 1); } forall i, j | 0 <= i < j < after.Out ensures Follows(after.Line[i], after.Line[j]) { ClosedFollows(rail, number, after, i, j); } if after.Out > 0 { var last: int := after.Out - 1; assert after.Line[last] == Closed(rail.Line, number, rail.Out, last); assert InPlace(rail.Line[last], last) && InPlace(rail.Line[last + 1], last + 1); assert Follows(rail.Line[last], rail.Line[last + 1]); } }

  lemma ClosedFollows(rail: RailState, number: int, after: RailState, i: int, j: int) requires Orderly(rail) && 0 <= number < rail.Out && 0 <= i < j < rail.Out - 1 && after.Line[i] == Closed(rail.Line, number, rail.Out, i) && after.Line[j] == Closed(rail.Line, number, rail.Out, j) ensures Follows(after.Line[i], after.Line[j]) { assert InPlace(rail.Line[i], i) && InPlace(rail.Line[i + 1], i + 1) && InPlace(rail.Line[j], j) && InPlace(rail.Line[j + 1], j + 1); assert Follows(rail.Line[i], rail.Line[j]) && Follows(rail.Line[i], rail.Line[i + 1]) && Follows(rail.Line[i], rail.Line[j + 1]) && Follows(rail.Line[j], rail.Line[j + 1]) && Follows(rail.Line[i + 1], rail.Line[j + 1]); }

  function Without(rail: RailState, number: int32): (result: RailState)
    requires Orderly(rail) && 0 <= number < rail.Out
    ensures Orderly(result) && result.Out == rail.Out - 1 && result.Waiting == rail.Waiting
  {
    ClosedIsOrderly(rail, number, rail.(Line := ClosedUp(rail.Line, number, rail.Out), Out := rail.Out - 1));
    rail.(Line := ClosedUp(rail.Line, number, rail.Out), Out := Sub32(rail.Out, 1))
  }

  function ClosedUp_Loop1(line: RailLine, number: int32, count: int32, ball: int32): (result: RailLine)
    requires 0 <= ball < count <= Room && (forall i :: ball <= i < count ==> InPlace(line[i], i))
    ensures forall i :: 0 <= i < Room ==> result[i] == Closed(line, ball, count, i)
    decreases Room - ball
  {
    if (ball < Sub32(count, 1)) then
      var line := line[ball := Forward(line[Add32(ball, 1)], ball)];
      var ball := Add32(ball, 1);
      ClosedUp_Loop1(line, number, count, ball)
    else
      line
  }

  function ClosedUp(line: RailLine, number: int32, count: int32): (result: RailLine)
    requires 0 <= number < count <= Room && (forall i :: 0 <= i < count ==> InPlace(line[i], i))
    ensures forall i :: 0 <= i < Room ==> result[i] == Closed(line, number, count, i)
  {
    var ball := number;
    ClosedUp_Loop1(line, number, count, ball)
  }

  function Forward(ball: RailBall, to: int32): (result: RailBall)
    requires 0 <= to < Room - 1
  {
    (if (ball.X == PlaceOf(Add32(to, 1))) then ball.(X := PlaceOf(to)) else ball)
  }
}

module TableRules {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import PoolRules

  const Nobody: int32 := 0

  const BallInHandTime: int64 := 180000

  const Delay: int64 := 1000

  const Patience: int64 := 181000

  const ComeBackTime: int64 := 180000

  const PressTime: int64 := 180000

  const ConfirmTime: int64 := 10000

  const ShortestTimer: int32 := 5

  const LongestTimer: int32 := 99

  const Never: int64 := 9223372036854775807

  const LastTime: int64 := 2305843009213693952

  const NotPressed: int64 := (-1)

  const SolidsNamed: int32 := 1024

  const StripesNamed: int32 := 2048

  const BallCount: int32 := 16

  function IsOffered(settings: TableSettings): (result: bool)
  {
    (if settings.Training then (!(settings.Rated) && (settings.Timer == 0)) else ((settings.Timer == 0) || (((settings.Timer >= ShortestTimer) && (settings.Timer <= LongestTimer)))))
  }

  function Open(opening: int32, settings: TableSettings, maker: int32, now: int64): (result: TableState)
    requires 0 <= now <= LastTime && IsOffered(settings)
    ensures Sane(result) && result.Now == now < Due(result)
  {
    TableState(opening, settings, now, TablePrivacy.Public, maker, ([] + [maker]), ({} + {maker}), {}, {}, {}, map[], Idle(Nobody), Idle(Nobody), NoGame(settings), 0, 0, now, now, 0, false, Nobody, Nobody, false, 0)
  }

  function IsClosed(table: TableState): (result: bool)
  {
    ((table.There == []) && !(((table.Settings.Rated && IsRunning(table)))))
  }

  function IsRunning(table: TableState): (result: bool)
  {
    (table.Game.Phase != RulesPhase.Over)
  }

  function IsConfirmed(table: TableState): (result: bool)
  {
    (IsRunning(table) && (table.Game.Phase != RulesPhase.Confirming))
  }

  function IsWaiting(table: TableState): (result: bool)
  {
    ((table.Game.Phase == RulesPhase.Aiming) || (table.Game.Phase == RulesPhase.ChoosingGroup))
  }

  function SeatAt(table: TableState, seat: int32): (result: Seat)
    requires seat in {0, 1}
  {
    (if (seat == 0) then table.Seat0 else table.Seat1)
  }

  function SeatOf(table: TableState, player: int32): (result: int32)
    ensures -1 <= result <= 1
  {
    (if (player == Nobody) then (-1) else (if (table.Seat0.Sitter == player) then 0 else (if (table.Seat1.Sitter == player) then 1 else (-1))))
  }

  function HasPlace(table: TableState, player: int32): (result: bool)
  {
    ((((player != Nobody) && table.Settings.Rated) && IsRunning(table)) && (((table.Seat0.Owner == player) || (table.Seat1.Owner == player))))
  }

  function TurnTime(table: TableState): (result: int64)
    requires 0 <= table.Settings.Timer <= LongestTimer
    ensures 0 <= result <= BallInHandTime
  {
    (if table.Game.BallInHand then BallInHandTime else Mul64((table.Settings.Timer), 1000))
  }

  function HasClock(table: TableState): (result: bool)
  {
    ((!(table.Settings.Training) && (table.Settings.Timer > 0)) && IsWaiting(table))
  }

  function IsDeserted(table: TableState): (result: bool)
  {
    (((table.Settings.Rated && IsConfirmed(table)) && (table.Seat0.Sitter == Nobody)) && (table.Seat1.Sitter == Nobody))
  }

  ghost predicate Sane(table: TableState) { 0 <= table.Now <= LastTime && 0 <= table.Since <= table.Now && 0 <= table.Empty <= table.Now && 0 <= table.Seat0.Kept <= table.Now && 0 <= table.Seat1.Kept <= table.Now && IsOffered(table.Settings) }

  function Due(table: TableState): (result: int64)
    requires Sane(table)
    ensures 0 < result <= Never
  {
    (if (table.Game.Phase == RulesPhase.Confirming) then Add64(table.Since, ConfirmTime) else Earlier(TurnEnds(table), GivenUp(table)))
  }

  function TurnEnds(table: TableState): (result: int64)
    requires Sane(table)
    ensures table.Since < result <= Never
  {
    (if HasClock(table) then Add64(table.Since, TurnTime(table)) else Never)
  }

  function GivenUp(table: TableState): (result: int64)
    requires Sane(table)
    ensures table.Empty < result <= Never
  {
    (if IsDeserted(table) then Add64(table.Empty, ComeBackTime) else Never)
  }

  function KeepsWaiting(table: TableState, seat: int32): (result: bool)
    requires seat in {0, 1}
  {
    (((!(table.Settings.Training) && IsConfirmed(table)) && (SeatAt(table, PoolRules.OtherSeat(seat)).Sitter != Nobody)) && ((if (table.Settings.Timer > 0) then (SeatAt(table, seat).Sitter == Nobody) else (IsWaiting(table) && (table.Game.Turn == seat)))))
  }

  function MayEndAlone(table: TableState, seat: int32): (result: bool)
    requires seat in {0, 1}
  {
    (((!(table.Settings.Training) && IsWaiting(table)) && (SeatAt(table, seat).Sitter != Nobody)) && (SeatAt(table, PoolRules.OtherSeat(seat)).Kept >= Patience))
  }

  function HasPressed(table: TableState, seat: int32): (result: bool)
    requires seat in {0, 1} && Sane(table)
  {
    ((SeatAt(table, seat).Pressed >= 0) && (Sub64(table.Now, SeatAt(table, seat).Pressed) < PressTime))
  }

  function Advance_Loop1(table: TableState, now: int64): (result: TableState)
    requires Sane(table) && table.Now <= now <= LastTime && table.Now < Due(table)
    ensures Sane(result) && result.Now == now && now < Due(result)
    decreases if Due(table) <= now then now - table.Since + 1 else 0
  {
    if (Due(table) <= now) then
      var table := Elapse(Pass(table, Due(table)));
      Advance_Loop1(table, now)
    else
      Pass(table, now)
  }

  function Advance(table: TableState, now: int64): (result: TableState)
    requires Sane(table) && table.Now <= now <= LastTime && table.Now < Due(table)
    ensures Sane(result) && result.Now == now && now < Due(result)
  {
    Advance_Loop1(table, now)
  }

  function Pass(table: TableState, now: int64): (result: TableState)
    requires Sane(table) && table.Now <= now <= LastTime
    ensures Sane(result) && result.Now == now && Due(result) == Due(table) && result.Since == table.Since
  {
    table.(Now := now, Seat0 := (if KeepsWaiting(table, 0) then table.Seat0.(Kept := Add64(table.Seat0.Kept, (Sub64(now, table.Now)))) else table.Seat0), Seat1 := (if KeepsWaiting(table, 1) then table.Seat1.(Kept := Add64(table.Seat1.Kept, (Sub64(now, table.Now)))) else table.Seat1))
  }

  function Elapse(table: TableState): (result: TableState)
    requires Sane(table) && Due(table) == table.Now
    ensures Sane(result) && result.Now == table.Now < Due(result) && (Due(result) == Never || result.Since == table.Now)
  {
    (if ((table.Game.Phase == RulesPhase.Confirming) || (GivenUp(table) <= table.Now)) then End(table, PoolRules.Cancel(table.Game)) else NewTurn(WithoutRequests(table).(Game := PoolRules.TimeOut(table.Game))))
  }

  function WhyNot(table: TableState, command: TableCommand, facts: TableFacts): (result: Refusal)
    requires Sane(table)
  {
    if ((command.Opening != table.Opening) || IsClosed(table)) then
      Refusal.Closed
    else
      (if command.Kind == TableCommandKind.Come then WhyNotCome(table, command.Player) else if command.Kind == TableCommandKind.Accept then (if !((command.Player in table.Invitations)) then Refusal.NoInvitation else (if (command.Player in table.There) then Refusal.None else WhyNotCome(table, command.Player))) else if command.Kind == TableCommandKind.Decline then (if (command.Player in table.Invitations) then Refusal.None else Refusal.NoInvitation) else if command.Kind == TableCommandKind.Leave then (if (command.Player in table.There) then Refusal.None else Refusal.NotThere) else if command.Kind == TableCommandKind.LeaveRoom then Refusal.None else if command.Kind == TableCommandKind.Sit then WhyNotSit(table, command.Player, command.Choice) else if command.Kind == TableCommandKind.SetPrivacy then WhyNotSetPrivacy(table, command) else if command.Kind == TableCommandKind.Invite then WhyNotInvite(table, command, facts) else if command.Kind == TableCommandKind.Boot then WhyNotBoot(table, command) else WhyNotPlay(table, command, facts))
  }

  function WhyNotCome(table: TableState, player: int32): (result: Refusal)
  {
    (if (player in table.There) then Refusal.AlreadyThere else (if HasPlace(table, player) then Refusal.None else (if (player in table.Barred) then Refusal.Barred else (if ((table.Privacy == TablePrivacy.Private) && !((player in table.Invited))) then Refusal.NotInvited else Refusal.None))))
  }

  function WhyNotSit(table: TableState, player: int32, seat: int32): (result: Refusal)
  {
    if !((player in table.There)) then
      Refusal.NotThere
    else
      if ((seat < 0) || (seat > ((if table.Settings.Training then 0 else 1)))) then
        Refusal.NoSuchSeat
      else
        if (SeatOf(table, player) >= 0) then
          Refusal.AlreadySeated
        else
          if (SeatAt(table, seat).Sitter != Nobody) then
            Refusal.SeatTaken
          else
            if (table.Settings.Rated && IsRunning(table)) then
              (if (SeatAt(table, seat).Owner == player) then Refusal.None else Refusal.SeatKept)
            else
              (if ((table.Privacy != TablePrivacy.Public) && !((player in table.Invited))) then Refusal.NotInvited else Refusal.None)
  }

  function WhyNotPlay(table: TableState, command: TableCommand, facts: TableFacts): (result: Refusal)
    requires Sane(table)
  {
    var seat := SeatOf(table, command.Player);
    if (seat < 0) then
      (if (command.Player in table.There) then Refusal.NotSeated else Refusal.NotThere)
    else
      if (command.Kind == TableCommandKind.Stand) then
        Refusal.None
      else
        if (command.Kind == TableCommandKind.Start) then
          (if IsRunning(table) then Refusal.GameRunning else (if (!(table.Settings.Training) && (((command.Other == Nobody) || (SeatAt(table, PoolRules.OtherSeat(seat)).Sitter != command.Other)))) then Refusal.NobodyOpposite else Refusal.None))
        else
          if (!(IsRunning(table)) || (command.Game != table.GameNumber)) then
            Refusal.NoGame
          else
            if (command.Kind == TableCommandKind.Confirm) then
              (if ((table.Game.Phase == RulesPhase.Confirming) && !(SeatAt(table, seat).Confirmed)) then Refusal.None else Refusal.NotAllowed)
            else
              if !(IsConfirmed(table)) then
                Refusal.NoGame
              else
                (if command.Kind == TableCommandKind.Resign then Refusal.None else if command.Kind == TableCommandKind.Rerack then (if table.Settings.Training then Refusal.None else Refusal.NotAllowed) else if (((command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall) || command.Kind == TableCommandKind.CallPocket) || command.Kind == TableCommandKind.ChooseGroup) then WhyNotMove(table, command, facts, seat) else (if table.Settings.Training then Refusal.NotAllowed else WhyNotCancel(table, command, seat)))
  }

  function WhyNotMove(table: TableState, command: TableCommand, facts: TableFacts, seat: int32): (result: Refusal)
    requires seat in {0, 1}
  {
    if (command.Turn != table.Turn) then
      Refusal.TooLate
    else
      var allowed := (if command.Kind == TableCommandKind.Strike then ((IsBall(command.Choice) && PoolRules.MayStrike(table.Game, seat, command.Choice)) && facts.Fits) else if command.Kind == TableCommandKind.PlaceBall then ((IsBall(command.Choice) && PoolRules.MayPlace(table.Game, seat, command.Choice)) && facts.Fits) else if command.Kind == TableCommandKind.CallPocket then PoolRules.MayCall(table.Game, seat, command.Choice) else PoolRules.MayChoose(table.Game, seat, GroupNamed(command.Choice)));
      (if allowed then Refusal.None else Refusal.NotAllowed)
  }

  function WhyNotCancel(table: TableState, command: TableCommand, seat: int32): (result: Refusal)
    requires seat in {0, 1}
  {
    var other := SeatAt(table, PoolRules.OtherSeat(seat));
    (if command.Kind == TableCommandKind.AskToCancel then (if (SeatAt(table, seat).Request != 0) then Refusal.AskedAlready else (if SeatAt(table, seat).Refused then Refusal.RefusedAlready else Refusal.None)) else if (command.Kind == TableCommandKind.Agree || command.Kind == TableCommandKind.Refuse) then (if ((other.Request != 0) && (other.Request == command.Choice)) then Refusal.None else Refusal.NoRequest) else (if (!(MayEndAlone(table, seat)) || (command.Other != other.Owner)) then Refusal.NotYet else (if ((command.Kind == TableCommandKind.Forfeit) && !(table.Settings.Forfeits)) then Refusal.NoForfeits else Refusal.None)))
  }

  function IsHost(table: TableState, player: int32): (result: bool)
  {
    ((player != Nobody) && (table.Host == player))
  }

  function WhyNotSetPrivacy(table: TableState, command: TableCommand): (result: Refusal)
  {
    (if !(IsHost(table, command.Player)) then Refusal.NotHost else (if ((command.Choice < 0) || (command.Choice > 2)) then Refusal.NotAllowed else Refusal.None))
  }

  function WhyNotInvite(table: TableState, command: TableCommand, facts: TableFacts): (result: Refusal)
  {
    (if !(IsHost(table, command.Player)) then Refusal.NotHost else (if (command.Other == command.Player) then Refusal.Yourself else (if ((command.Other == Nobody) || !(facts.Reaches)) then Refusal.NotReached else Refusal.None)))
  }

  function WhyNotBoot(table: TableState, command: TableCommand): (result: Refusal)
  {
    (if !(IsHost(table, command.Player)) then Refusal.NotHost else (if ((command.Other == command.Player) || (command.Other == Nobody)) then Refusal.Yourself else (if (table.Settings.Rated && IsConfirmed(table)) then Refusal.RatedGameRunning else Refusal.None)))
  }

  function Do(table: TableState, command: TableCommand, facts: TableFacts): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && command.Player != Nobody && WhyNot(table, command, facts) == Refusal.None
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    var player := command.Player;
    var seat := SeatOf(table, player);
    (if command.Kind == TableCommandKind.Come then Come(table, player) else if command.Kind == TableCommandKind.Accept then (if (player in table.There) then WithoutInvitation(table, player) else Come(table, player)) else if command.Kind == TableCommandKind.Decline then WithoutInvitation(table, player) else if command.Kind == TableCommandKind.Leave then Leave(table, player) else if command.Kind == TableCommandKind.LeaveRoom then WithoutInvitation((if (player in table.There) then Leave(table, player) else table), player) else if command.Kind == TableCommandKind.Sit then Sit(table, player, command.Choice) else if command.Kind == TableCommandKind.Stand then Stand(table, seat) else if command.Kind == TableCommandKind.Start then Press(table, seat, facts.Draw) else if command.Kind == TableCommandKind.Confirm then Confirm(table, seat) else if command.Kind == TableCommandKind.Strike then Strike(table, seat, command.Choice, facts.IsBreak) else if command.Kind == TableCommandKind.PlaceBall then table.(Game := PoolRules.Place(table.Game, seat, command.Choice)) else if command.Kind == TableCommandKind.CallPocket then table.(Game := PoolRules.CallPocket(table.Game, seat, command.Choice)) else if command.Kind == TableCommandKind.ChooseGroup then NewTurn(NoLongerKept(table, seat).(Game := PoolRules.ChooseGroup(table.Game, seat, GroupNamed(command.Choice)))) else if command.Kind == TableCommandKind.Rerack then NewTurn(table.(Game := PoolRules.Rerack(table.Game))) else if command.Kind == TableCommandKind.Resign then End(table, PoolRules.Resign(table.Game, seat)) else if command.Kind == TableCommandKind.AskToCancel then Ask(table, seat, command.ToLeave) else if (command.Kind == TableCommandKind.Agree || command.Kind == TableCommandKind.CancelAlone) then End(table, PoolRules.Cancel(table.Game)) else if command.Kind == TableCommandKind.Refuse then WithSeat(table, PoolRules.OtherSeat(seat), WithoutRequest(SeatAt(table, PoolRules.OtherSeat(seat))).(Refused := true)) else if command.Kind == TableCommandKind.Forfeit then End(table, PoolRules.Resign(table.Game, PoolRules.OtherSeat(seat))) else if command.Kind == TableCommandKind.SetPrivacy then table.(Privacy := PrivacyNamed(command.Choice)) else if command.Kind == TableCommandKind.Invite then Invite(table, command.Other) else Boot(table, command.Other))
  }

  function Refuse(table: TableState, command: TableCommand, why: Refusal): (result: TableState)
    ensures Sane(table) ==> Sane(result)
  {
    (if (why == Refusal.Barred) then table.(Told := (table.Told + {command.Player}), Unaware := (table.Unaware - {command.Player})) else table)
  }

  function ShotOver(table: TableState, shot: Shot): (result: (TableState, bv32))
    requires Sane(table) && table.Now < Due(table) && table.Game.Phase == RulesPhase.Moving && -1 <= shot.FirstHit < 32
    requires 0 <= table.Game.Fouls0 < PoolRules.LosingFoul && 0 <= table.Game.Fouls1 < PoolRules.LosingFoul
    ensures Sane(result.0) && result.0.Now == table.Now < Due(result.0)
  {
    var judged := PoolRules.Judge(table.Game, shot);
    ((if (judged.State.Phase == RulesPhase.Over) then End(table, judged.State) else NewTurn(WithoutRequests(table).(Game := judged.State))), judged.Respot)
  }

  function Come(table: TableState, player: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    WithoutInvitation(table, player).(There := (table.There + [player]), Host := (if (table.There == []) then player else table.Host), Invited := (if (table.There == []) then (table.Invited + {player}) else table.Invited))
  }

  function Leave(table: TableState, player: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    TakeOff((if (SeatOf(table, player) >= 0) then Stand(table, SeatOf(table, player)) else table), player)
  }

  function Stand(table: TableState, seat: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1}
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    EmptySeat((if ((table.Game.Phase == RulesPhase.Confirming) && !(SeatAt(table, seat).Confirmed)) then End(table, PoolRules.Cancel(table.Game)) else table), seat)
  }

  function EmptySeat(table: TableState, seat: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1}
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    WithSeat(WithoutPresses(table), seat, SeatAt(WithoutPresses(table), seat).(Sitter := Nobody)).(Empty := table.Now)
  }

  function TakeOff(table: TableState, player: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    if !((player in table.There)) then
      table
    else
      var up := (if (SeatOf(table, player) >= 0) then EmptySeat(table, SeatOf(table, player)) else table);
      var there := WithoutFirst(up.There, player);
      if (there == []) then
        up.(There := there, Host := Nobody)
      else
        (if (up.Host == player) then up.(There := there, Host := there[0], Invited := (up.Invited + {there[0]})) else up.(There := there))
  }

  function Sit(table: TableState, player: int32, seat: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && player != Nobody
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    var sat := WithoutPresses(table).(Invited := (table.Invited + {player}));
    var mine := SeatAt(sat, seat);
    if !(IsRunning(table)) then
      WithSeat(sat, seat, mine.(Sitter := player))
    else
      if (mine.Owner == player) then
        WithSeat(sat, seat, mine.(Sitter := player, Kept := (if (table.Settings.Timer > 0) then 0 else mine.Kept)))
      else
        var other := SeatAt(sat, PoolRules.OtherSeat(seat));
        var taken := WithSeat(WithSeat(sat, seat, Seat(player, player, NotPressed, (IsConfirmed(table) && mine.Confirmed), 0, 0, false, false)), PoolRules.OtherSeat(seat), WithoutRequest(other).(Kept := 0));
        (if ((table.Game.Phase == RulesPhase.Confirming) || ((IsWaiting(table) && (table.Game.Turn == seat)))) then NewTurn(taken) else taken)
  }

  function Press(table: TableState, seat: int32, draw: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && !IsRunning(table)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    if ((table.Settings.Training || !(table.Settings.Rated)) || HasPressed(table, PoolRules.OtherSeat(seat))) then
      Start(table, (if (draw == 0) then 0 else 1))
    else
      WithSeat(table, seat, SeatAt(table, seat).(Pressed := table.Now))
  }

  function Start(table: TableState, draw: int32): (result: TableState)
    requires Sane(table) && draw in {0, 1}
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    var again := ((PlayedLast(table) && !(table.Struck)) && (table.Game.Winner < 0));
    var hadFirst := (if (table.First == 0) then table.Last0 else table.Last1);
    var first := (if table.Settings.Training then 0 else (if !(PlayedLast(table)) then draw else (if (((hadFirst == table.Seat0.Sitter)) == again) then 0 else 1)));
    NewTurn(table.(Game := PoolRules.Start(table.Settings.Kind, table.Settings.Training, first), GameNumber := After(table.GameNumber), Seat0 := Idle(table.Seat0.Sitter).(Owner := table.Seat0.Sitter), Seat1 := Idle(table.Seat1.Sitter).(Owner := table.Seat1.Sitter), First := first, Struck := false, SameStart := again))
  }

  function PlayedLast(table: TableState): (result: bool)
  {
    (!(table.Settings.Training) && (((((table.Last0 == table.Seat0.Sitter) && (table.Last1 == table.Seat1.Sitter))) || (((table.Last0 == table.Seat1.Sitter) && (table.Last1 == table.Seat0.Sitter))))))
  }

  function Confirm(table: TableState, seat: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && SeatAt(table, seat).Sitter != Nobody
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    var confirmed := WithSeat(table, seat, SeatAt(table, seat).(Confirmed := true));
    (if SeatAt(table, PoolRules.OtherSeat(seat)).Confirmed then NewTurn(confirmed.(Game := PoolRules.Confirm(table.Game))) else confirmed)
  }

  function Strike(table: TableState, seat: int32, ball: int32, isBreak: bool): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && 0 <= ball < 32 && PoolRules.MayStrike(table.Game, seat, ball)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    var struck := NoLongerKept(WithoutRequests(table), seat);
    struck.(Game := PoolRules.Strike(table.Game, seat, ball, isBreak), Struck := true, Seat0 := struck.Seat0.(Refused := false), Seat1 := struck.Seat1.(Refused := false))
  }

  function Ask(table: TableState, seat: int32, toLeave: bool): (result: TableState)
    requires Sane(table) && table.Now < Due(table) && seat in {0, 1}
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    WithSeat(table, seat, SeatAt(table, seat).(Request := After(table.Requests), ToLeave := toLeave)).(Requests := After(table.Requests))
  }

  function Invite(table: TableState, player: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    table.(Invited := (table.Invited + {player}), Barred := (table.Barred - {player}), Told := (table.Told - {player}), Unaware := (table.Unaware - {player}), Invitations := table.Invitations[player := (if (player in table.Invitations) then (table.Invitations[player] + {table.Host}) else ({} + {table.Host}))])
  }

  function Boot(table: TableState, player: int32): (result: TableState)
    requires Sane(table) && table.Now < Due(table)
    ensures Sane(result) && result.Now == table.Now < Due(result)
  {
    var there := (player in table.There);
    var barred := table.(Invited := (table.Invited - {player}), Barred := (table.Barred + {player}), Told := (if there then (table.Told + {player}) else table.Told), Unaware := (if (!(there) && (player in table.Invited)) then (table.Unaware + {player}) else table.Unaware));
    var off := (if ((table.Game.Phase == RulesPhase.Confirming) && (((table.Seat0.Owner == player) || (table.Seat1.Owner == player)))) then End(barred, PoolRules.Cancel(table.Game)) else barred);
    (if there then TakeOff(WithoutInvitation(off, player), player) else off)
  }

  function End(table: TableState, game: RulesState): (result: TableState)
    requires Sane(table) && game.Phase == RulesPhase.Over
    ensures Sane(result) && result.Now == table.Now < Due(result) && Due(result) == Never
  {
    var ended := table.(Game := game, Last0 := table.Seat0.Owner, Last1 := table.Seat1.Owner, Seat0 := Idle(table.Seat0.Sitter), Seat1 := Idle(table.Seat1.Sitter));
    var first := (if table.Seat0.ToLeave then TakeOff(ended, table.Seat0.Owner) else ended);
    (if table.Seat1.ToLeave then TakeOff(first, table.Seat1.Owner) else first)
  }

  function Idle(sitter: int32): (result: Seat)
  {
    Seat(sitter, Nobody, NotPressed, false, 0, 0, false, false)
  }

  function NoGame(settings: TableSettings): (result: RulesState)
  {
    PoolRules.Cancel(PoolRules.Start(settings.Kind, settings.Training, 0))
  }

  function WithSeat(table: TableState, seat: int32, value: Seat): (result: TableState)
    requires seat in {0, 1}
  {
    (if (seat == 0) then table.(Seat0 := value) else table.(Seat1 := value))
  }

  function WithoutPresses(table: TableState): (result: TableState)
  {
    table.(Seat0 := table.Seat0.(Pressed := NotPressed), Seat1 := table.Seat1.(Pressed := NotPressed))
  }

  function WithoutRequest(seat: Seat): (result: Seat)
  {
    seat.(Request := 0, ToLeave := false)
  }

  function WithoutRequests(table: TableState): (result: TableState)
  {
    table.(Seat0 := WithoutRequest(table.Seat0), Seat1 := WithoutRequest(table.Seat1))
  }

  function WithoutInvitation(table: TableState, player: int32): (result: TableState)
  {
    table.(Invitations := (table.Invitations - {player}))
  }

  function NoLongerKept(table: TableState, seat: int32): (result: TableState)
    requires seat in {0, 1}
  {
    WithSeat(table, seat, SeatAt(table, seat).(Kept := 0))
  }

  function NewTurn(table: TableState): (result: TableState)
  {
    table.(Turn := After(table.Turn), Since := table.Now)
  }

  function After(number: int32): (result: int32)
  {
    (if (number == 2147483647) then 1 else Add32(number, 1))
  }

  function Earlier(first: int64, second: int64): (result: int64)
  {
    (if (first < second) then first else second)
  }

  function IsBall(choice: int32): (result: bool)
  {
    ((choice >= 0) && (choice < BallCount))
  }

  function GroupNamed(choice: int32): (result: BallGroup)
  {
    (if (choice == SolidsNamed) then BallGroup.Solids else (if (choice == StripesNamed) then BallGroup.Stripes else BallGroup.None))
  }

  function PrivacyNamed(choice: int32): (result: TablePrivacy)
  {
    (if (choice == 1) then TablePrivacy.Protected else (if (choice == 2) then TablePrivacy.Private else TablePrivacy.Public))
  }
}

module RoomRules {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import PoolRules
  import TableRules

  const TableCount: int32 := 255

  const LastResult: int64 := 2305843009213693952

  function PlayNowSettings(): (result: TableSettings)
    ensures TableRules.IsOffered(result)
  {
    TableSettings(GameKind.EightBall, false, true, 0, true)
  }

  function Open(): (result: RoomState)
  {
    RoomState(map[], 0, 0, map[])
  }

  function FreeTable_Loop1(room: RoomState, number: int32): (result: int32)
    requires 1 <= number <= TableCount + 1
    ensures 0 <= result <= TableCount && (result != 0 ==> result !in room.Tables)
    decreases TableCount + 1 - number
  {
    if (number <= TableCount) then
      if !((number in room.Tables)) then
        number
      else
        var number := Add32(number, 1);
        FreeTable_Loop1(room, number)
    else
      0
  }

  ghost predicate Sane(room: RoomState, now: int64) { 0 <= now <= TableRules.LastTime && 0 <= room.Results && forall n :: n in room.Tables ==> TableRules.Sane(room.Tables[n]) && room.Tables[n].Now <= now && room.Tables[n].Now < TableRules.Due(room.Tables[n]) }

  function FreeTable(room: RoomState): (result: int32)
    ensures 0 <= result <= TableCount && (result != 0 ==> result !in room.Tables)
  {
    var number := 1;
    FreeTable_Loop1(room, number)
  }

  function TableFor_Loop1(room: RoomState, player: int32, now: int64, number: int32): (result: int32)
    requires 1 <= number <= TableCount + 1 && Sane(room, now)
    ensures 0 <= result <= TableCount && (result != 0 ==> result in room.Tables)
    decreases TableCount + 1 - number
  {
    if (number <= TableCount) then
      if ((number in room.Tables) && MayCome(TableRules.Advance(room.Tables[number], now), player)) then
        number
      else
        var number := Add32(number, 1);
        TableFor_Loop1(room, player, now, number)
    else
      0
  }

  function TableFor(room: RoomState, player: int32, now: int64): (result: int32)
    requires Sane(room, now)
    ensures 0 <= result <= TableCount && (result != 0 ==> result in room.Tables)
  {
    var number := 1;
    TableFor_Loop1(room, player, now, number)
  }

  function MayCome(table: TableState, player: int32): (result: bool)
    requires TableRules.Sane(table)
  {
    (TableRules.WhyNot(table, Come(player, table.Opening), Nothing()) == Refusal.None)
  }

  function OpenTable(room: RoomState, settings: TableSettings, maker: int32, now: int64): (result: RoomState)
    requires Sane(room, now) && TableRules.IsOffered(settings) && maker != TableRules.Nobody
    ensures Sane(result, now) && result.Results == room.Results
  {
    var number := FreeTable(room);
    if (number == 0) then
      room
    else
      var opening := TableRules.After(room.Openings);
      room.(Tables := room.Tables[number := TableRules.Open(opening, settings, maker, now)], Openings := opening)
  }

  function PlayNow(room: RoomState, player: int32, now: int64): (result: RoomState)
    requires Sane(room, now) && player != TableRules.Nobody && room.Results < LastResult - 1
    ensures Sane(result, now)
  {
    var number := TableFor(room, player, now);
    (if (number == 0) then OpenTable(room, PlayNowSettings(), player, now) else Do(room, number, Come(player, room.Tables[number].Opening), Nothing(), now).0)
  }

  function Advance(room: RoomState, number: int32, now: int64): (result: RoomState)
    requires Sane(room, now) && number in room.Tables && room.Results < LastResult
    ensures Sane(result, now) && room.Results <= result.Results <= room.Results + 1
  {
    Put(room, number, room.Tables[number], TableRules.Advance(room.Tables[number], now))
  }

  function Do(room: RoomState, number: int32, command: TableCommand, facts: TableFacts, now: int64): (result: (RoomState, Refusal))
    requires Sane(room, now) && command.Player != TableRules.Nobody && room.Results < LastResult - 1
    ensures Sane(result.0, now) && room.Results <= result.0.Results <= room.Results + 2
  {
    if !((number in room.Tables)) then
      (room, Refusal.Closed)
    else
      var ready := Advance(room, number, now);
      if !((number in ready.Tables)) then
        (ready, Refusal.Closed)
      else
        var table := ready.Tables[number];
        var why := TableRules.WhyNot(table, command, facts);
        (Put(ready, number, table, (if (why == Refusal.None) then TableRules.Do(table, command, facts) else TableRules.Refuse(table, command, why))), why)
  }

  function ShotOver(room: RoomState, number: int32, shot: Shot, now: int64): (result: (RoomState, bv32))
    requires Sane(room, now) && number in room.Tables && room.Results < LastResult && room.Tables[number].Now == now
    requires room.Tables[number].Game.Phase == RulesPhase.Moving && -1 <= shot.FirstHit < 32
    requires 0 <= room.Tables[number].Game.Fouls0 < PoolRules.LosingFoul && 0 <= room.Tables[number].Game.Fouls1 < PoolRules.LosingFoul
    ensures Sane(result.0, now) && room.Results <= result.0.Results <= room.Results + 1
  {
    var over := TableRules.ShotOver(room.Tables[number], shot);
    (Put(room, number, room.Tables[number], over.0), over.1)
  }

  function LeaveRoom_Loop1(room: RoomState, player: int32, now: int64, number: int32): (result: RoomState)
    requires 1 <= number <= TableCount + 1 && Sane(room, now) && player != TableRules.Nobody && room.Results < LastResult - 2 * (TableCount + 1 - number)
    ensures Sane(result, now)
    decreases TableCount + 1 - number
  {
    if (number <= TableCount) then
      var room :=
        if (number in room.Tables) then
          var room := Do(room, number, Leave(player, room.Tables[number].Opening), Nothing(), now).0;
          room
        else
          room;
      var number := Add32(number, 1);
      LeaveRoom_Loop1(room, player, now, number)
    else
      room
  }

  function LeaveRoom(room: RoomState, player: int32, now: int64): (result: RoomState)
    requires Sane(room, now) && player != TableRules.Nobody && room.Results < LastResult - 2 * TableCount
    ensures Sane(result, now)
  {
    var number := 1;
    LeaveRoom_Loop1(room, player, now, number)
  }

  function Heard(room: RoomState, number: int64, player: int32): (result: RoomState)
    ensures result.Results == room.Results && result.Tables == room.Tables
  {
    if !((number in room.News)) then
      room
    else
      var left := (room.News[number].Who - {player});
      room.(News := (if (left == {}) then (room.News - {number}) else room.News[number := room.News[number].(Who := left)]))
  }

  function Put(room: RoomState, number: int32, before: TableState, after: TableState): (result: RoomState)
    requires 0 <= room.Results < LastResult
    ensures result.Results == room.Results + (if TableRules.IsRunning(before) && !TableRules.IsRunning(after) then 1 else 0)
    ensures result.Tables == (if TableRules.IsClosed(after) then room.Tables - {number} else room.Tables[number := after])
  {
    var put := room.(Tables := (if TableRules.IsClosed(after) then (room.Tables - {number}) else room.Tables[number := after]));
    (if (TableRules.IsRunning(before) && !(TableRules.IsRunning(after))) then put.(Results := Add64(room.Results, 1), News := room.News[Add64(room.Results, 1) := Untold(ResultOf(number, after), Hearers(before))]) else put)
  }

  function ResultOf(number: int32, table: TableState): (result: Result)
  {
    Result(number, table.Opening, table.GameNumber, table.Last0, table.Last1, table.Game.Winner, (table.Settings.Rated && (table.Game.Winner >= 0)))
  }

  function Hearers(table: TableState): (result: set<int32>)
  {
    ((((set it | it in table.There) + {table.Seat0.Owner}) + {table.Seat1.Owner}) - {0})
  }

  function Come(player: int32, opening: int32): (result: TableCommand)
  {
    TableCommand(TableCommandKind.Come, player, opening, 0, 0, 0, 0, false)
  }

  function Leave(player: int32, opening: int32): (result: TableCommand)
  {
    TableCommand(TableCommandKind.LeaveRoom, player, opening, 0, 0, 0, 0, false)
  }

  function Nothing(): (result: TableFacts)
  {
    TableFacts(false, false, false, 0)
  }
}

module Screens {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import PoolRules
  import TableRules

  function Seen(table: TableState, viewer: int32): (result: TableState)
  {
    ForViewer((if (viewer in table.There) then FromInside(table) else FromOutside(table)), viewer)
  }

  function FromInside(table: TableState): (result: TableState)
  {
    Plain(table).(Game := (if (table.Game.Phase == RulesPhase.Confirming) then table.Game.(Turn := 0) else table.Game))
  }

  function FromOutside(table: TableState): (result: TableState)
  {
    Plain(table).(Game := (if TableRules.IsRunning(table) then PoolRules.Start(table.Settings.Kind, table.Settings.Training, 0) else TableRules.NoGame(table.Settings)), Seat0 := TableRules.Idle(table.Seat0.Sitter).(Owner := table.Seat0.Owner), Seat1 := TableRules.Idle(table.Seat1.Sitter).(Owner := table.Seat1.Owner), GameNumber := 0, Turn := 0, Since := 0)
  }

  function Plain(table: TableState): (result: TableState)
  {
    table.(Empty := 0, First := 0, Struck := false, Last0 := 0, Last1 := 0, SameStart := false, Requests := 0)
  }

  function ForViewer(table: TableState, viewer: int32): (result: TableState)
  {
    table.(Invited := Only(viewer, ((viewer in table.Invited) || (viewer in table.Unaware))), Barred := Only(viewer, (viewer in table.Told)), Told := Only(viewer, (viewer in table.Told)), Unaware := {}, Invitations := (if (viewer in table.Invitations) then map[][viewer := table.Invitations[viewer]] else map[]))
  }

  function ShowsBalls(seen: TableState): (result: bool)
  {
    ((seen.GameNumber > 1) || (((seen.GameNumber == 1) && (seen.Game.Phase != RulesPhase.Confirming))))
  }

  function Only(viewer: int32, isIn: bool): (result: set<int32>)
  {
    (if isIn then ({} + {viewer}) else {})
  }

  function TimeShown(seen: TableState, elapsed: int64): (result: int64)
    requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime
    ensures 0 <= result
  {
    if !(TableRules.HasClock(seen)) then
      0
    else
      var left := Sub64(Sub64(Sub64(TableRules.TurnEnds(seen), seen.Now), 1000), elapsed);
      (if (left > 0) then left else 0)
  }

  function Offers(seen: TableState, command: TableCommand, fits: bool, elapsed: int64): (result: bool)
    requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime && seen.Now + elapsed <= TableRules.LastTime
  {
    ((TableRules.WhyNot(TableRules.Pass(seen, Add64(seen.Now, elapsed)), command, TableFacts(fits, false, true, 0)) == Refusal.None) && (((!(IsMove(command.Kind)) || !(TableRules.HasClock(seen))) || (TimeShown(seen, elapsed) > 0))))
  }

  function IsMove(kind: TableCommandKind): (result: bool)
  {
    ((((kind == TableCommandKind.Strike) || (kind == TableCommandKind.PlaceBall)) || (kind == TableCommandKind.CallPocket)) || (kind == TableCommandKind.ChooseGroup))
  }

  function AsksFirst(seen: TableState, viewer: int32, kind: TableCommandKind): (result: bool)
  {
    (((((((((kind == TableCommandKind.Resign) || (kind == TableCommandKind.Leave)) || (kind == TableCommandKind.Stand)) || (kind == TableCommandKind.LeaveRoom))) && seen.Settings.Rated) && TableRules.IsRunning(seen)) && (TableRules.SeatOf(seen, viewer) >= 0)) && TableRules.SeatAt(seen, TableRules.SeatOf(seen, viewer)).Confirmed)
  }

  function Told(before: TableState, command: TableCommand, viewer: int32): (result: Notice)
    requires command.Kind == TableCommandKind.Refuse ==> TableRules.SeatOf(before, command.Player) >= 0
  {
    if (viewer == 0) then
      Notice.None
    else
      (if command.Kind == TableCommandKind.Invite then (if (command.Other == viewer) then Notice.Invited else Notice.None) else if command.Kind == TableCommandKind.Decline then (if ((command.Player in before.Invitations) && (viewer in before.Invitations[command.Player])) then Notice.Declined else Notice.None) else if command.Kind == TableCommandKind.Boot then (if ((command.Other == viewer) && (viewer in before.There)) then Notice.Booted else Notice.None) else if command.Kind == TableCommandKind.Refuse then (if (TableRules.SeatAt(before, PoolRules.OtherSeat(TableRules.SeatOf(before, command.Player))).Owner == viewer) then Notice.WontCancel else Notice.None) else Notice.None)
  }
}

module Vectors {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix

  function Bounded(vector: Vec): (result: bool)
  {
    ((((vector.X >= (-536870912)) && (vector.X <= 536870912)) && (vector.Y >= (-536870912))) && (vector.Y <= 536870912))
  }

  function IsZero(vector: Vec): (result: bool)
  {
    ((vector.X == 0) && (vector.Y == 0))
  }

  function Norm(vector: Vec): (result: int64)
    requires Bounded(vector)
    ensures 0 <= result <= 0x8000_0000_0000
  {
    Add64(Fix.Times64(vector.X, vector.X), Fix.Times64(vector.Y, vector.Y))
  }

  function Length(vector: Vec): (result: int32)
    requires Bounded(vector)
    ensures 0 <= result <= 0x1fff_ff00
    ensures Size(vector.X) <= result + 256 && Size(vector.Y) <= result + 256
    ensures result == 0 || result >= 256
    ensures result <= Size(vector.X) + Size(vector.Y)
  {
    reveal Fix.Times64();
    LengthReaches(vector.X, vector.Y, Fix.Root(Norm(vector)));
    Fix.Root(Norm(vector))
  }

  function Dot(vector: Vec, other: Vec): (result: int64)
    requires Bounded(vector) && Bounded(other)
    ensures Within(result, 0x8000_0000_0000)
  {
    Add64(Fix.Times64(vector.X, other.X), Fix.Times64(vector.Y, other.Y))
  }

  function Over(vector: Vec, length: int32): (result: Vec)
  {
    (if (length == 0) then Vec(0, 0) else Vec(Fix.Over(vector.X, length), Fix.Over(vector.Y, length)))
  }

  function Direction(vector: Vec): (result: Vec)
    requires Bounded(vector)
    ensures Within(result.X, 2 * Unit) && Within(result.Y, 2 * Unit)
  {
    Over(vector, Length(vector))
  }

  function Scale(vector: Vec, factor: int32): (result: Vec)
    requires Fits(vector.X, factor) && Fits(vector.Y, factor)
  {
    Vec(Fix.Times(vector.X, factor), Fix.Times(vector.Y, factor))
  }

  function Add(vector: Vec, other: Vec): (result: Vec)
    requires Bounded(vector) && Bounded(other)
  {
    Vec(Add32(vector.X, other.X), Add32(vector.Y, other.Y))
  }

  function Less(vector: Vec, other: Vec): (result: Vec)
    requires Bounded(vector) && Bounded(other)
  {
    Vec(Sub32(vector.X, other.X), Sub32(vector.Y, other.Y))
  }

  function Back(vector: Vec): (result: Vec)
    requires Bounded(vector)
  {
    Vec(Neg32(vector.X), Neg32(vector.Y))
  }

  function Shorten(vector: Vec, amount: int32): (result: Vec)
    requires Bounded(vector) && 0 <= amount
  {
    ShortenFrom(vector, Length(vector), amount)
  }

  function ShortenFrom(vector: Vec, length: int32, amount: int32): (result: Vec)
    requires Bounded(vector) && 0 <= length <= 0x1fff_ff00 && 0 <= amount
    requires length == 0 || (Size(vector.X) <= 2 * length && Size(vector.Y) <= 2 * length) || (length <= 0x80_0000 && Size(vector.X) <= 4 * length && Size(vector.Y) <= 4 * length)
    ensures length <= 0x80_0000 ==> Within(result.X, 4 * length) && Within(result.Y, 4 * length)
  {
    (if (length <= amount) then Vec(0, 0) else Scale(Over(vector, length), Sub32(length, amount)))
  }

  function Along(vector: Vec, other: Vec): (result: int32)
    requires Within(vector.X, 0x1000_0000) && Within(vector.Y, 0x1000_0000) && Bounded(other)
  {
    var direction := Direction(other);
    Add32(Fix.Times(vector.X, direction.X), Fix.Times(vector.Y, direction.Y))
  }

  function Cosine(vector: Vec, other: Vec): (result: int32)
    requires Bounded(vector) && Bounded(other)
    ensures Within(result, 8 * Unit)
  {
    var first := Direction(vector);
    var second := Direction(other);
    Add32(Fix.Times(first.X, second.X), Fix.Times(first.Y, second.Y))
  }

  function SameDirection(vector: Vec, other: Vec): (result: bool)
    requires Bounded(vector) && Bounded(other)
  {
    (Fix.Abs(Sub32(65536, Cosine(vector, other))) < 1000)
  }

  function OppositeDirection(vector: Vec, other: Vec): (result: bool)
    requires Bounded(vector) && Bounded(other)
  {
    (Fix.Abs(Add32(65536, Cosine(vector, other))) < 1000)
  }
}

module Friction {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix
  import Vectors

  const FastestVelocity: int32 := 4194304

  const FastestRoll: int32 := 8388608

  const MostSpin: int32 := 8388608

  const Linear: int32 := 19258

  const Reduced: int32 := 7703

  const Rotation: int32 := 806

  const Side: int32 := 1964

  const SpinTransfer: int32 := 19660

  const LongestSlide: int32 := 4096

  function SoundVelocity(velocity: Vec): (result: bool)
  {
    ((((velocity.X >= (-4194304)) && (velocity.X <= FastestVelocity)) && (velocity.Y >= (-4194304))) && (velocity.Y <= FastestVelocity))
  }

  function Sound(ball: Motion): (result: bool)
  {
    ((((((SoundVelocity(ball.Velocity) && (ball.Roll.X >= (-8388608))) && (ball.Roll.X <= FastestRoll)) && (ball.Roll.Y >= (-8388608))) && (ball.Roll.Y <= FastestRoll)) && (ball.Spin >= (-8388608))) && (ball.Spin <= MostSpin))
  }

  function SoundSlide(slide: Slide): (result: bool)
  {
    ((((slide.Ticks >= 0) && (slide.Ticks <= LongestSlide)) && (slide.NextMark >= 1)) && (slide.NextMark <= 8192))
  }

  function IsGoing(ball: Motion): (result: bool)
    requires Sound(ball)
  {
    ((!(Vectors.IsZero(ball.Velocity)) || (Vectors.Length(ball.Roll) > 0)) || (ball.Spin != 0))
  }

  function Keep(value: int32, most: int32): (result: int32)
    requires 0 <= most
    ensures Within(result, most)
    ensures Within(value, most) ==> result == value
  {
    (if (value > most) then most else (if (value < Neg32(most)) then Neg32(most) else value))
  }

  function KeptVelocity(velocity: Vec): (result: Vec)
  {
    Vec(Keep(velocity.X, FastestVelocity), Keep(velocity.Y, FastestVelocity))
  }

  function Kept(velocity: Vec, roll: Vec, spin: int32, sliding: bool): (result: Motion)
    ensures Sound(result)
  {
    Motion(KeptVelocity(velocity), Vec(Keep(roll.X, FastestRoll), Keep(roll.Y, FastestRoll)), Keep(spin, MostSpin), sliding)
  }

  function LessSpin(spin: int32, amount: int32): (result: int32)
    requires Within(spin, MostSpin) && 0 <= amount
    ensures Size(result) <= Size(spin)
  {
    (if (spin >= 0) then ((if (spin <= amount) then 0 else Sub32(spin, amount))) else ((if (Neg32(spin) <= amount) then 0 else Add32(spin, amount))))
  }

  function Tick(ball: Motion, slide: Slide): (result: (Motion, Slide))
    requires Sound(ball) && SoundSlide(slide)
    ensures Sound(result.0) && SoundSlide(result.1)
  {
    var spin := LessSpin(ball.Spin, Side);
    if !(IsGoing(ball)) then
      (ball.(Spin := spin), slide.(Ticks := 0, NextMark := 1))
    else
      if !(ball.Sliding) then
        var slower := Vectors.Shorten(ball.Velocity, Rotation);
        (Kept(slower, slower, spin, false), slide.(Ticks := 0, NextMark := 1))
      else
        var next := SlideStep(ball.Velocity, ball.Roll, spin);
        var goneOn := ((ball.Velocity == slide.LastVelocity) && (ball.Roll == slide.LastRoll));
        var ticks := (if goneOn then slide.Ticks else 0);
        var nextMark := (if goneOn then slide.NextMark else 1);
        if !(next.Sliding) then
          (next, slide.(Ticks := ticks, NextMark := nextMark))
        else
          if (((ticks > 0) && (next.Velocity == slide.MarkVelocity)) && (next.Roll == slide.MarkRoll)) then
            var round := (!(Vectors.IsZero(next.Velocity)) || !(Vectors.IsZero(next.Roll)));
            ((if round then next.(Roll := next.Velocity, Sliding := false) else next), Slide(ticks, nextMark, next.Velocity, next.Roll, slide.MarkVelocity, slide.MarkRoll))
          else
            if (ticks >= LongestSlide) then
              (next.(Roll := next.Velocity, Sliding := false), slide.(Ticks := 0, NextMark := 1))
            else
              var ticks := Add32(ticks, 1);
              (if ((ticks == nextMark) && (nextMark <= LongestSlide)) then (next, Slide(ticks, Mul32(nextMark, 2), next.Velocity, next.Roll, next.Velocity, next.Roll)) else (next, Slide(ticks, nextMark, next.Velocity, next.Roll, slide.MarkVelocity, slide.MarkRoll)))
  }

  function SlideStep(velocity: Vec, roll: Vec, spin: int32): (result: Motion)
    requires Sound(Motion(velocity, roll, spin, true))
    ensures Sound(result)
  {
    var opposite := Vectors.OppositeDirection(velocity, roll);
    var rollSpeed := Vectors.Length(roll);
    if ((Vectors.SameDirection(velocity, roll) || opposite) || (rollSpeed == 0)) then
      var (along, rollAlong) := (if opposite then (Vectors.Shorten(velocity, Reduced), Vectors.Shorten(roll, Linear)) else SlideAlong(velocity, roll, Sub32(rollSpeed, Vectors.Length(velocity))));
      Kept(along, rollAlong, spin, (((along.X / 256) != (rollAlong.X / 256)) || ((along.Y / 256) != (rollAlong.Y / 256))))
    else
      var given := Traded(velocity);
      var taken := Traded(roll);
      var step := Vectors.Less(taken, given);
      if (Mul64(4, Vectors.Norm(step)) >= Vectors.Norm(Vectors.Less(velocity, roll))) then
        var middle := Vectors.Scale(Vectors.Add(velocity, roll), 32768);
        Kept(middle, middle, spin, false)
      else
        var turned := Vectors.Less(roll, step);
        (if Vectors.SameDirection(turned, velocity) then Kept(velocity, Vectors.Scale(Vectors.Direction(velocity), Vectors.Length(turned)), spin, true) else Kept(Vectors.Add(velocity, step), turned, spin, true))
  }

  function SlideAlong(velocity: Vec, roll: Vec, excess: int32): (result: (Vec, Vec))
    requires Sound(Motion(velocity, roll, 0, true)) && Within(excess, 0x1fff_ff00)
    ensures Vectors.Bounded(result.0) && Vectors.Bounded(result.1)
  {
    if ((excess < 0) && (Neg32(excess) <= 26961)) then
      var both := Vectors.Shorten(velocity, Linear);
      (both, both)
    else
      if (excess < 0) then
        var slower := Vectors.Shorten(velocity, Reduced);
        (slower, Lengthened((if Vectors.IsZero(roll) then Vectors.Direction(slower) else roll), Linear))
      else
        if (excess <= 26961) then
          var both := Vectors.Shorten(velocity, Reduced);
          (both, both)
        else
          (Lengthened(velocity, Reduced), Vectors.Shorten(roll, Linear))
  }

  function Lengthened(vector: Vec, amount: int32): (result: Vec)
    requires Within(vector.X, FastestRoll) && Within(vector.Y, FastestRoll) && 0 <= amount <= Unit
    ensures Within(result.X, FastestRoll + 2 * Unit) && Within(result.Y, FastestRoll + 2 * Unit)
  {
    Vectors.Add(vector, Vectors.Scale(Vectors.Direction(vector), amount))
  }

  function Traded(vector: Vec): (result: Vec)
    requires Within(vector.X, FastestRoll) && Within(vector.Y, FastestRoll)
    ensures Within(result.X, 2 * FastestRoll) && Within(result.Y, 2 * FastestRoll)
  {
    var length := Vectors.Length(vector);
    var part := (if ((length == 0) || (SpinTransfer < Fix.Over(65536, length))) then Vectors.Over(vector, length) else Vectors.Scale(vector, SpinTransfer));
    Vectors.Scale(part, Linear)
  }
}

module Bounces {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Angles
  import Fix
  import Friction
  import Vectors

  const KeptByBall: int32 := 55536

  const Half: int32 := 32768

  const Tenth: int32 := 6553

  const Quarter: int32 := 16384

  const RollLoss: int32 := 393216

  const SpinGiven: int32 := 524288

  const BoostX: int32 := 28246016

  const BoostY: int32 := 11272192

  const EighthTurn: int32 := 46464

  function BoostFor(velocity: Vec): (result: int32)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    ensures 0 <= result <= 3 * Unit
  {
    var speed := Fix.Whole(Vectors.Length(velocity));
    (if (speed > 5) then Add32(65536, Mul32((Sub32(speed, 5)), 579)) else 65536)
  }

  function OffBall(ball: Motion, toOther: Vec, otherVelocity: Vec, boosted: bool, factor: int32): (result: Motion)
    requires Friction.Sound(ball) && Within(otherVelocity.X, Friction.FastestVelocity) && Within(otherVelocity.Y, Friction.FastestVelocity)
    requires Vectors.Bounded(toOther) && 0 <= factor <= 3 * Unit
    ensures Friction.Sound(result)
  {
    var direction := Vectors.Direction(toOther);
    var push := Vectors.Scale(direction, To32((Sub64(Vectors.Dot(ball.Velocity, direction), Vectors.Dot(otherVelocity, direction)))));
    var velocity := Friction.KeptVelocity(Vectors.Less(ball.Velocity, push));
    var velocity :=
      if (boosted && (((Vectors.Norm(ball.Velocity) < 5) || (Vectors.Cosine(ball.Velocity, velocity) <= EighthTurn)))) then
        var velocity := Friction.KeptVelocity(Vectors.Scale(velocity, (if (Vectors.Norm(velocity) >= 65536) then factor else Mul32(factor, SlowPart(velocity)))));
        velocity
      else
        velocity;
    var impulse := Fix.Abs(Vectors.Along(velocity, push));
    var normal := Vectors.Direction(Vectors.Direction(push));
    var rollLoss := Vectors.Along(Vectors.Scale(normal, Fix.Times(impulse, Half)), ball.Roll);
    var roll := (if (rollLoss > 0) then Vectors.Shorten(ball.Roll, rollLoss) else ball.Roll);
    var spin := Friction.LessSpin(ball.Spin, Fix.Times(Tenth, impulse));
    var velocity := Vectors.Scale(velocity, KeptByBall);
    (if (Vectors.Norm(velocity) < 5) then Friction.Kept(Vec(0, 0), Vec(0, 0), spin, ball.Sliding) else Friction.Kept(velocity, roll, spin, ball.Sliding))
  }

  function Pair(first: Motion, second: Motion, apart: Vec, boostA: bool, boostB: bool, factor: int32): (result: (Motion, Motion))
    requires Friction.Sound(first) && Friction.Sound(second) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    requires 0 <= factor <= 3 * Unit
    ensures Friction.Sound(result.0) && Friction.Sound(result.1)
    ensures !boostA && !boostB ==> Going(Vectors.Less(result.0.Velocity, result.1.Velocity), apart) <= 0
  {
    var offA := OffBall(first, apart, second.Velocity, boostA, factor);
    var offB := OffBall(second, Vectors.Back(apart), first.Velocity, boostB, factor);
    if (boostA || boostB) then
      (offA, offB)
    else
      var (velocityA, velocityB) := Parted(offA.Velocity, offB.Velocity, apart);
      (offA.(Velocity := velocityA), offB.(Velocity := velocityB))
  }

  function Parted(first: Vec, second: Vec, apart: Vec): (result: (Vec, Vec))
    requires Friction.SoundVelocity(first) && Friction.SoundVelocity(second) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    ensures Friction.SoundVelocity(result.0) && Friction.SoundVelocity(result.1)
    ensures Going(Vectors.Less(result.0, result.1), apart) <= 0
    ensures Going(Vectors.Less(first, second), apart) <= 0 ==> result == (first, second)
  {
    var closing := Going(Vectors.Less(first, second), apart);
    if (closing <= 0) then
      (first, second)
    else
      Difference(first.X, second.X, apart.X);
      Difference(first.Y, second.Y, apart.Y);
      assert Going(Vectors.Less(Vec(0, 0), Vec(0, 0)), apart) == 0;
      if Vectors.IsZero(first) then
        var held := Held(second, Vectors.Back(apart), closing);
        Difference(first.X, held.X, apart.X);
        Difference(first.Y, held.Y, apart.Y);
        (if Friction.SoundVelocity(held) then (first, held) else (first, first))
      else
        var slowed := Held(first, apart, closing);
        Difference(slowed.X, second.X, apart.X);
        Difference(slowed.Y, second.Y, apart.Y);
        (if Friction.SoundVelocity(slowed) then (slowed, second) else (Vec(0, 0), Vec(0, 0)))
  }

  function SlowPart(velocity: Vec): (result: int32)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    ensures 0 <= result <= 5
  {
    var fifths := Fix.Whole(Mul32(Vectors.Length(velocity), 5));
    (if (fifths >= 5) then 0 else Sub32(5, fifths))
  }

  function InBoost(number: int32, place: Vec): (result: bool)
    requires Within(place.X, 0x1000_0000) && Within(place.Y, 0x1000_0000)
  {
    ((number < 11) && (Vectors.Length(Vectors.Less(Vec(BoostX, BoostY), place)) < 2621440))
  }

  function OffCushion(ball: Motion, normal: Vec, facing: Vec): (result: Motion)
    requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    ensures Friction.Sound(result)
    ensures Going(result.Velocity, facing) >= 0
  {
    var speed := Fix.Abs(Add32(Fix.Times(ball.Velocity.X, normal.X), Fix.Times(ball.Velocity.Y, normal.Y)));
    reveal Fix.Times();
    TimesWithin(speed, RollLoss, 0x80_0000, RollLoss, 0x300_0000);
    var rollLoss := (if Vectors.IsZero(ball.Roll) then 0 else Fix.Abs(Vectors.Along(Vectors.Scale(normal, Fix.Times(speed, RollLoss)), ball.Roll)));
    var given := Friction.Keep(ball.Spin, Fix.Times(SpinGiven, speed));
    var turned := TurnedBack(ball.Velocity, normal, Fix.Times(speed, Quarter));
    var spun := (if (given == 0) then turned else Vectors.Add(turned, Vectors.Scale(AlongCushion(normal), given)));
    var velocity := NotInto(Friction.KeptVelocity(Reversed(spun, normal)), facing);
    Friction.Kept(velocity, (if (rollLoss > 0) then Vectors.Shorten(ball.Roll, rollLoss) else ball.Roll), Sub32(ball.Spin, given), true)
  }

  function TurnedBack(velocity: Vec, normal: Vec, loss: int32): (result: Vec)
    requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss
    ensures Within(result.X, 0x200_0000) && Within(result.Y, 0x200_0000)
  {
    var length := Vectors.Length(velocity);
    (if (length == 0) then Vec(0, 0) else Vectors.ShortenFrom(Vectors.Back(Angles.Turned(velocity, Mul32(2, Angles.Between(velocity, normal)))), length, loss))
  }

  function AlongCushion(normal: Vec): (result: Vec)
    requires Within(normal.X, Unit) && Within(normal.Y, Unit)
    ensures Within(result.X, 2 * Unit) && Within(result.Y, 2 * Unit)
  {
    Vectors.Direction(Angles.Turned(normal, (-102944)))
  }

  function Reversed(velocity: Vec, normal: Vec): (result: Vec)
    requires Within(velocity.X, 0x400_0000) && Within(velocity.Y, 0x400_0000) && Within(normal.X, Unit) && Within(normal.Y, Unit)
  {
    var into := Neg64(Vectors.Dot(velocity, normal));
    (if (into > 0) then Vectors.Add(velocity, Vectors.Scale(normal, Mul32(2, To32(into)))) else velocity)
  }

  function NotInto(velocity: Vec, facing: Vec): (result: Vec)
    requires Friction.SoundVelocity(velocity) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    ensures Friction.SoundVelocity(result) && Going(result, facing) >= 0
    ensures Going(velocity, facing) >= 0 ==> result == velocity
  {
    var along := Going(velocity, facing);
    if (along >= 0) then
      velocity
    else
      Difference(0, velocity.X, facing.X);
      Difference(0, velocity.Y, facing.Y);
      var held := Held(velocity, Vectors.Back(facing), Neg64(along));
      Difference(0, held.X, facing.X);
      Difference(0, held.Y, facing.Y);
      assert Going(held, facing) >= 0;
      assert Going(Vec(0, 0), facing) == 0;
      Safe(held)
  }

  opaque function Going(vector: Vec, other: Vec): (result: int64)
    requires Within(vector.X, 0x100_0000) && Within(vector.Y, 0x100_0000) && Within(other.X, 0x200_0000) && Within(other.Y, 0x200_0000)
    ensures result == vector.X * other.X + vector.Y * other.Y
    ensures Within(vector.X, 0x80_0000) && Within(vector.Y, 0x80_0000) ==> Within(result, 0x80_0000 * Span(other))
  {
    Capped(vector.X, other.X, 0x80_0000);
    Capped(vector.Y, other.Y, 0x80_0000);
    Capped(vector.X, other.X, 0x100_0000);
    Capped(vector.Y, other.Y, 0x100_0000);
    Add64(Mul64((vector.X), other.X), Mul64((vector.Y), other.Y))
  }

  function Span(vector: Vec): (result: int32)
    requires Within(vector.X, 0x200_0000) && Within(vector.Y, 0x200_0000)
    ensures result == Size(vector.X) + Size(vector.Y)
  {
    Add32(Fix.Abs(vector.X), Fix.Abs(vector.Y))
  }

  function Held(velocity: Vec, way: Vec, excess: int64): (result: Vec)
    requires Friction.SoundVelocity(velocity) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Span(way) > 0
    requires 0 < excess <= 0x80_0000 * Span(way)
    ensures Within(result.X, 0x100_0000) && Within(result.Y, 0x100_0000)
    ensures velocity.X * way.X + velocity.Y * way.Y - excess >= result.X * way.X + result.Y * way.Y
  {
    HairsAreEnough(excess, Span(way), 0x80_0000);
    HeldBack(velocity.X, way.X, (excess + Span(way) - 1) / Span(way));
    HeldBack(velocity.Y, way.Y, (excess + Span(way) - 1) / Span(way));
    Spread((excess + Span(way) - 1) / Span(way), Size(way.X), Size(way.Y));
    var hairs := To32((Div64((Sub64(Add64(excess, Span(way)), 1)), Span(way))));
    Vec(Sub32(velocity.X, Mul32(hairs, Way(way.X))), Sub32(velocity.Y, Mul32(hairs, Way(way.Y))))
  }

  function Safe(velocity: Vec): (result: Vec)
    ensures Friction.SoundVelocity(result) && (result == velocity || result == Vec(0, 0))
  {
    (if Friction.SoundVelocity(velocity) then velocity else Vec(0, 0))
  }

  function Way(value: int32): (result: int32)
  {
    (if (value > 0) then 1 else (if (value < 0) then (-1) else 0))
  }
}

module Contacts {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Bounces
  import Fix
  import Vectors

  const Never: int32 := 131072

  const Now: int32 := 1

  const FastestClosing: int32 := 8388608

  const TouchingSquared: int64 := 26214400

  const Deep: int64 := 40960

  const Near: int32 := 1638400

  function TimeToBall(apart: Vec, closing: Vec): (result: int32)
    requires Vectors.Bounded(apart) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    ensures (1 <= result && result <= Unit) || result == Never
  {
    if (((Vectors.IsZero(closing) || (Sub32(Fix.Abs(apart.X), Fix.Abs(closing.X)) > Near)) || (Sub32(Fix.Abs(apart.Y), Fix.Abs(closing.Y)) > Near)) || !(AreClosing(apart, closing))) then
      Never
    else
      (if (Constant(apart) < (-40960)) then Now else TimeToTouch(apart, closing))
  }

  function AreClosing(apart: Vec, closing: Vec): (result: bool)
    requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    ensures result <==> apart.X * closing.X + apart.Y * closing.Y < 0
  {
    (Bounces.Going(closing, apart) < 0)
  }

  function TimeToTouch(apart: Vec, closing: Vec): (result: int32)
    requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    ensures (1 <= result && result <= Unit) || result == Never
  {
    var quadratic := Quadratic(closing);
    if (quadratic == 0) then
      Never
    else
      var half := HalfLinear(apart, closing);
      var constant := Constant(apart);
      var discriminant := Discriminant(quadratic, half, constant);
      if (discriminant < 0) then
        Never
      else
        var time := Div64(Mul64((Sub64(Mul64((-2), half), Fix.Root(discriminant))), 65536), (Mul64(2, quadratic)));
        if (((half < 0) && (time <= 0)) && (((constant <= 0) || (time == 0)))) then
          Now
        else
          (if ((time <= 0) || (time > 65536)) then Never else To32(time))
  }

  function Quadratic(closing: Vec): (result: int64)
    requires Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    ensures 0 <= result <= 0x8000_0000
  {
    reveal Fix.Times64();
    TimesWithin(closing.X, closing.X, FastestClosing, FastestClosing, 0x4000_0000);
    TimesWithin(closing.Y, closing.Y, FastestClosing, FastestClosing, 0x4000_0000);
    Vectors.Norm(closing)
  }

  function HalfLinear(apart: Vec, closing: Vec): (result: int64)
    requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    ensures Within(result, 0x9900_0000)
  {
    reveal Fix.Times64();
    TimesWithin(apart.X, closing.X, 0x99_0000, FastestClosing, 0x4c80_0000);
    TimesWithin(apart.Y, closing.Y, 0x99_0000, FastestClosing, 0x4c80_0000);
    Vectors.Dot(apart, closing)
  }

  function Constant(apart: Vec): (result: int64)
    requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000)
    ensures -TouchingSquared <= result <= 0xb6e2_0000
  {
    reveal Fix.Times64();
    TimesWithin(apart.X, apart.X, 0x99_0000, 0x99_0000, 0x5b71_0000);
    TimesWithin(apart.Y, apart.Y, 0x99_0000, 0x99_0000, 0x5b71_0000);
    Sub64(Vectors.Norm(apart), TouchingSquared)
  }

  function Discriminant(quadratic: int64, half: int64, constant: int64): (result: int64)
    requires 0 <= quadratic <= 0x8000_0000 && Within(half, 0x9900_0000) && -TouchingSquared <= constant <= 0xb6e2_0000
    ensures result == 2 * half * (2 * half) / Unit - 4 * (quadratic * constant / Unit)
  {
    ProductWithin(half, half, 0x9900_0000, 0x9900_0000);
    ProductWithin(quadratic, constant, 0x8000_0000, 0xb6e2_0000);
    FourTimes(half * half);
    Sub64(((Mul64(half, half) / 16384)), Mul64(4, ((Mul64(quadratic, constant) / 65536))))
  }
}

module Cushions {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Contacts
  import CushionTables
  import Fix
  import Friction
  import Vectors

  function Placed(place: Vec): (result: bool)
  {
    ((((place.X >= (-4194304)) && (place.X <= 62914560)) && (place.Y >= (-4194304))) && (place.Y <= 62914560))
  }

  function Normal(cushion: int32): (result: Vec)
    requires 0 <= cushion < CushionTables.Count
    ensures Within(result.X, Unit) && Within(result.Y, Unit)
  {
    Vec(CushionTables.NormalX(cushion), CushionTables.NormalY(cushion))
  }

  function Facing(cushion: int32): (result: Vec)
    requires 0 <= cushion < CushionTables.Count
    ensures Within(result.X, 13) && Within(result.Y, 13) && !Vectors.IsZero(result)
  {
    Vec(CushionTables.FacingX(cushion), CushionTables.FacingY(cushion))
  }

  function InFront(place: Vec, cushion: int32): (result: int64)
    requires Placed(place) && 0 <= cushion < CushionTables.Count
    ensures Within(result, 0x5000_0000)
  {
    Add64(Mul64(((Sub32(place.X, (Mul32(CushionTables.FromX(cushion), 65536))))), CushionTables.FacingX(cushion)), Mul64(((Sub32(place.Y, (Mul32(CushionTables.FromY(cushion), 65536))))), CushionTables.FacingY(cushion)))
  }

  function Along(place: Vec, cushion: int32): (result: int64)
    requires Placed(place) && 0 <= cushion < CushionTables.Count
    ensures Within(result, 0x5000_0000)
  {
    Add64(Mul64(((Sub32(place.X, (Mul32(CushionTables.FromX(cushion), 65536))))), CushionTables.AlongX(cushion)), Mul64(((Sub32(place.Y, (Mul32(CushionTables.FromY(cushion), 65536))))), CushionTables.AlongY(cushion)))
  }

  function Closing(velocity: Vec, cushion: int32): (result: int32)
    requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    ensures Within(result, 0x500_0000)
  {
    Neg32((Add32(Mul32(velocity.X, CushionTables.FacingX(cushion)), Mul32(velocity.Y, CushionTables.FacingY(cushion)))))
  }

  function Going(velocity: Vec, cushion: int32): (result: int32)
    requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    ensures Within(result, 0x500_0000)
  {
    Add32(Mul32(velocity.X, CushionTables.AlongX(cushion)), Mul32(velocity.Y, CushionTables.AlongY(cushion)))
  }

  function TimeToCushion(place: Vec, velocity: Vec, cushion: int32): (result: int32)
    requires Placed(place) && Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    ensures (0 <= result && result <= Unit) || result == Contacts.Never
  {
    var closing := Closing(velocity, cushion);
    var front := InFront(place, cushion);
    if (((closing <= 0) || (front > closing)) || (front < Neg32(CushionTables.Behind(cushion)))) then
      131072
    else
      var ahead := (if (front < 0) then 0 else To32(front));
      (if Meets(CrossingAt(place, velocity, cushion, closing, ahead), velocity, cushion, closing) then Fraction(ahead, closing) else 131072)
  }

  function Meets(crossing: int64, velocity: Vec, cushion: int32, closing: int32): (result: bool)
    requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    requires 0 < closing <= 0x500_0000 && Within(crossing, 0x200_0000_0000_0000)
  {
    var slack := SlackAt(cushion, closing);
    var end := EndAt(cushion, closing);
    if ((crossing < Neg64(slack)) || (crossing > Add64(end, slack))) then
      false
    else
      var atTip := ((((CushionTables.TipAt(cushion) == 0) && (crossing <= slack))) || (((CushionTables.TipAt(cushion) == 1) && (crossing >= Sub64(end, slack)))));
      (!(atTip) || !(PassesTip(velocity, cushion)))
  }

  function SlackAt(cushion: int32, closing: int32): (result: int64)
    requires 0 <= cushion < CushionTables.Count && 0 < closing <= 0x500_0000
    ensures 0 <= result <= 0x1000_0000_0000
  {
    ProductWithin(CushionTables.Slack(cushion), closing, 0x1_0000, 0x500_0000);
    Mul64((CushionTables.Slack(cushion)), closing)
  }

  function EndAt(cushion: int32, closing: int32): (result: int64)
    requires 0 <= cushion < CushionTables.Count && 0 < closing <= 0x500_0000
    ensures 0 <= result <= 0x10_0000_0000_0000
  {
    ProductWithin(CushionTables.Length(cushion) * 65536, closing, 0x100_0000, 0x500_0000);
    Mul64(Mul64(CushionTables.Length(cushion), 65536), closing)
  }

  function Fraction(ahead: int32, closing: int32): (result: int32)
    requires 0 <= ahead <= closing && 0 < closing <= 0x500_0000
    ensures 0 <= result <= Unit
    ensures result * closing <= ahead * Unit < result * closing + closing
  {
    CutBounds(ahead * Unit, closing);
    CutWithin(ahead * Unit, closing, Unit);
    To32((Div64(Mul64(ahead, 65536), closing)))
  }

  function CrossingAt(place: Vec, velocity: Vec, cushion: int32, closing: int32, ahead: int32): (result: int64)
    requires Placed(place) && Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    requires 0 < closing <= 0x500_0000 && 0 <= ahead <= closing
    ensures Within(result, 0x200_0000_0000_0000)
  {
    ProductWithin(Along(place, cushion), closing, 0x5000_0000, 0x500_0000);
    ProductWithin(Going(velocity, cushion), ahead, 0x500_0000, 0x500_0000);
    Add64(Mul64(Along(place, cushion), closing), Mul64((Going(velocity, cushion)), ahead))
  }

  function PassesTip(velocity: Vec, cushion: int32): (result: bool)
    requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
  {
    var across := Add32(Mul32(velocity.X, CushionTables.PastX(cushion)), Mul32(velocity.Y, CushionTables.PastY(cushion)));
    (Mul64((Fix.Abs(across)), 1024) <= Fix.Most(Fix.Abs(velocity.X), Fix.Abs(velocity.Y)))
  }
}

module Pockets {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Cushions
  import Vectors

  const Count: int32 := 6

  const None: int32 := (-1)

  const CaptureSquared: int64 := 841813590016

  function CentreX(place: int): int32
    requires 0 <= place < 6
  {
    if place < 3 then
      if place < 1 then
        33
      else
        if place < 2 then
          272
        else
          515
    else
      if place < 4 then
        515
      else
        if place < 5 then
          272
        else
          33
  }

  function CentreY(place: int): int32
    requires 0 <= place < 6
  {
    if place < 3 then
      if place < 1 then
        33
      else
        if place < 2 then
          20
        else
          33
    else
      if place < 4 then
        265
      else
        if place < 5 then
          278
        else
          265
  }

  function Centre(pocket: int32): (result: Vec)
    requires 0 <= pocket < Count
    ensures Cushions.Placed(result)
  {
    Vec(Mul32(CentreX(pocket), 65536), Mul32(CentreY(pocket), 65536))
  }

  function Takes(pocket: int32, place: Vec): (result: bool)
    requires Cushions.Placed(place) && 0 <= pocket < Count
  {
    (LengthSquared(Vectors.Less(Centre(pocket), place)) < CaptureSquared)
  }

  function Clear(place: Vec): (result: bool)
    requires Cushions.Placed(place)
    ensures result <==> forall pocket :: 0 <= pocket < Count ==> !Takes(pocket, place)
  {
    (((((!(Takes(0, place)) && !(Takes(1, place))) && !(Takes(2, place))) && !(Takes(3, place))) && !(Takes(4, place))) && !(Takes(5, place)))
  }

  function Catches(pocket: int32, from: Vec, to: Vec): (result: bool)
    requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Count
  {
    var way := Vectors.Less(to, from);
    var centre := Vectors.Less(Centre(pocket), from);
    var along := Product(centre, way);
    var length := LengthSquared(way);
    if (along <= 0) then
      (LengthSquared(centre) < CaptureSquared)
    else
      if (along >= length) then
        Takes(pocket, to)
      else
        var beside := Product(centre, Vec(way.Y, Neg32(way.X)));
        ProductWithin(beside, beside, 0x20_0000_0000_0000, 0x20_0000_0000_0000);
        ProductWithin(CaptureSquared, length, 0x1_0000_0000_0000, 0x20_0000_0000_0000);
        (Mul128((beside), beside) < Mul128((CaptureSquared), length))
  }

  function Catching(from: Vec, to: Vec): (result: int32)
    requires Cushions.Placed(from) && Cushions.Placed(to)
    ensures result == None || 0 <= result < Count
    ensures result == None <==> forall pocket :: 0 <= pocket < Count ==> !Catches(pocket, from, to)
    ensures result != None ==> Catches(result, from, to)
  {
    (if Catches(0, from, to) then 0 else (if Catches(1, from, to) then 1 else (if Catches(2, from, to) then 2 else (if Catches(3, from, to) then 3 else (if Catches(4, from, to) then 4 else (if Catches(5, from, to) then 5 else None))))))
  }

  function LengthSquared(vector: Vec): (result: int64)
    requires Within(vector.X, 0x400_0000) && Within(vector.Y, 0x400_0000)
    ensures 0 <= result <= 0x20_0000_0000_0000
  {
    Product(vector, vector)
  }

  function Product(vector: Vec, other: Vec): (result: int64)
    requires Within(vector.X, 0x400_0000) && Within(vector.Y, 0x400_0000) && Within(other.X, 0x400_0000) && Within(other.Y, 0x400_0000)
    ensures result == vector.X * other.X + vector.Y * other.Y
    ensures Within(result, 0x20_0000_0000_0000)
  {
    ProductWithin(vector.X, other.X, 0x400_0000, 0x400_0000);
    ProductWithin(vector.Y, other.Y, 0x400_0000, 0x400_0000);
    Add64(Mul64((vector.X), other.X), Mul64((vector.Y), other.Y))
  }
}

module Strike {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Fix
  import Friction
  import Vectors

  const Radius: int32 := 655360

  const LongestPull: int32 := 11534336

  const Force: int64 := 30

  const Thousandth: int64 := 65

  const Stick: int32 := 10289

  const StickByRadius: int32 := 102890

  const SpinForce: int64 := 163840

  const FullPower: int32 := 7864320

  const BreakSpread: int32 := 655360

  const BreakHair: int32 := 1024

  const BreakStretch: int32 := 91750

  function IsLegal(tip: Vec, offset: Vec): (result: bool)
    ensures result ==> Vectors.Bounded(tip) && Vectors.Bounded(offset)
  {
    (((Vectors.Bounded(tip) && Vectors.Bounded(offset)) && (Vectors.Length(tip) <= 12189696)) && (Vectors.Length(offset) < Radius))
  }

  function Struck(tip: Vec, offset: Vec): (result: Motion)
    requires IsLegal(tip, offset)
    ensures Friction.Sound(result)
  {
    var power := Sub32(Vectors.Length(tip), Radius);
    if (power <= 0) then
      Motion(Vec(0, 0), Vec(0, 0), 0, false)
    else
      var away := Vectors.Length(offset);
      var part := Fix.Over(away, Radius);
      var velocity := Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), Speed(power, part));
      (if (away == 0) then Friction.Kept(velocity, Vec(0, 0), 0, true) else Spun(velocity, offset, Spin(power, part)))
  }

  function Spun(velocity: Vec, offset: Vec, size: int32): (result: Motion)
    requires Within(velocity.X, 72 * Unit) && Within(velocity.Y, 72 * Unit) && Vectors.Bounded(offset) && 0 <= size <= 9 * Unit
    ensures Friction.Sound(result)
  {
    var spin := Vectors.Scale(Vectors.Direction(Vec(offset.X, Neg32(offset.Y))), size);
    Friction.Kept(velocity, Vectors.Scale(Vectors.Direction(velocity), Rolled(spin.Y)), Fix.Times(spin.X, 131072), true)
  }

  function Rolled(spin: int32): (result: int32)
    requires Within(spin, 18 * Unit)
    ensures Within(result, 181 * Unit)
  {
    reveal Fix.Times();
    ProductWithin(spin, Radius, 18 * Unit, 10 * Unit);
    Fix.Times(spin, Radius)
  }

  function Speed(power: int32, part: int32): (result: int32)
    requires 0 < power <= LongestPull && 0 <= part <= Unit
    ensures 0 <= result <= 36 * Unit
  {
    var speed := Quotient(To32((((Mul64(Mul64(power, Force), Thousandth)) / 65536))), Stick);
    (if (part == 0) then speed else Fix.Times(speed, Share(part)))
  }

  function Share(part: int32): (result: int32)
    requires 0 <= part <= Unit
    ensures 0 <= result <= Unit
  {
    reveal Fix.Times();
    ProductWithin(part, part, Unit, Unit);
    RootUnder(Fix.Root(Unit - Fix.Times(part, part)) / 256, Unit - Fix.Times(part, part), 257);
    Fix.Root(Sub32(65536, Fix.Times(part, part)))
  }

  lemma TurnIsWithin(part: int) requires 0 <= part <= Unit ensures 0 <= part * SpinForce as int / 65536 <= 163840 && 0 <= Thousandth as int * (part * SpinForce as int / 65536) / 65536 <= 162 { assert part * SpinForce as int / 65536 <= 163840; }

  lemma PulledIsWithin(product: int) requires 0 <= product <= LongestPull as int * 162 ensures 0 <= product / 65536 * 30 <= 4860 * 180 {}

  function Spin(power: int32, part: int32): (result: int32)
    requires 0 < power <= LongestPull && 0 <= part <= Unit
    ensures 0 <= result <= 9 * Unit
  {
    TurnIsWithin(part);
    var turn := To32((((Mul64(Thousandth, To32((((Mul64(part, SpinForce)) / 65536))))) / 65536)));
    ProductWithin(power, turn, LongestPull, 162);
    PulledIsWithin(power as int * turn as int);
    Quotient(Mul32(To32((((Mul64((power), turn)) / 65536))), 30), StickByRadius)
  }

  function Quotient(first: int32, second: int32): (result: int32)
    requires 0 <= first <= 0x100_0000 && 10289 <= second <= 102890
    ensures result * second <= first * Unit < result * second + second
  {
    CutBounds(first * Unit, second);
    CutWithin(first * Unit, second, 0x700_0000);
    To32((Div64(Mul64(first, 65536), second)))
  }

  function Varied(tip: Vec, offset: Vec, boosted: bool, draw: int32): (result: Vec)
    requires IsLegal(tip, offset) && 0 <= draw <= Unit
    ensures Vectors.Bounded(result)
  {
    var length := Vectors.Length(tip);
    var pulled := (if boosted then Fix.Over(length, BreakStretch) else length);
    var power := Fix.Least(Sub32(pulled, Radius), FullPower);
    if ((draw == 0) || (power < 64512)) then
      tip
    else
      var least := Add32(Fix.Most(Sub32(power, BreakSpread), 65536), BreakHair);
      var most := Sub32(Fix.Least(Add32(power, BreakSpread), FullPower), BreakHair);
      var played := Add32(least, Fix.Times(Sub32(most, least), draw));
      Vectors.Scale(tip, Fix.Over(Add32(played, Radius), pulled))
  }
}

module TableArea {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import CushionTables
  import Cushions
  import Pockets

  const Left: int32 := 2949120

  const Top: int32 := 2949120

  const Right: int32 := 32964608

  const Bottom: int32 := 16580608

  const Slack: int32 := 8192

  function Inside(place: Vec, slack: int32): (result: bool)
    requires 0 <= slack <= 0x1_0000
  {
    ((((place.X >= Sub32(Left, slack)) && (place.X <= Add32(Right, slack))) && (place.Y >= Sub32(Top, slack))) && (place.Y <= Add32(Bottom, slack)))
  }

  function Lies(place: Vec): (result: bool)
    ensures result ==> Cushions.Placed(place) && Pockets.Clear(place)
  {
    ((((((place.X >= 1245184) && (place.X <= 34668544)) && (place.Y >= 1245184)) && (place.Y <= 18284544)) && ((Inside(place, Slack) || InMouth(place)))) && Pockets.Clear(place))
  }

  function InMouth(place: Vec): (result: bool)
    requires Cushions.Placed(place)
  {
    (if (place.X <= 3538944) then InCorner(place) else (if (place.X >= 32374784) then InCorner(place) else (if (place.Y < Top) then ((if (place.Y >= 2424832) then Between(place, 20, 21) else Between(place, 16, 17))) else ((if (place.Y <= 17104896) then Between(place, 18, 19) else Between(place, 10, 11))))))
  }

  function InCorner(place: Vec): (result: bool)
    requires Cushions.Placed(place)
  {
    (if (place.X <= 3538944) then ((if (place.Y <= 3538944) then Between(place, 6, 7) else ((place.Y >= 15990784) && Between(place, 8, 9)))) else ((if (place.Y <= 3538944) then Between(place, 14, 15) else ((place.Y >= 15990784) && Between(place, 12, 13)))))
  }

  function Between(place: Vec, first: int32, second: int32): (result: bool)
    requires Cushions.Placed(place) && 0 <= first < CushionTables.Count && 0 <= second < CushionTables.Count
  {
    ((Cushions.InFront(place, first) >= Neg32(CushionTables.Behind(first))) && (Cushions.InFront(place, second) >= Neg32(CushionTables.Behind(second))))
  }
}

module Table {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Bounces
  import Contacts
  import CushionTables
  import Cushions
  import Friction
  import Pockets
  import TableArea
  import Vectors

  const Count: int32 := 16

  const InPlay: int32 := (-1)

  const Absent: int32 := 6

  const MostContacts: int32 := 256

  const ClosestSquared: int64 := 1570951397376

  ghost predicate SaneBall(ball: Ball) { Friction.Sound(ball.Motion) && Friction.SoundSlide(ball.Slide) && InPlay <= ball.Pocket <= Absent && Cushions.Placed(ball.Place) && (IsInPlay(ball) ==> TableArea.Lies(ball.Place)) }

  ghost predicate AllSane(balls: Balls) { forall i :: 0 <= i < Count ==> SaneBall(balls[i]) }

  ghost predicate PairApart(a: Ball, b: Ball) { IsInPlay(a) && IsInPlay(b) && Cushions.Placed(a.Place) && Cushions.Placed(b.Place) ==> Apart(a.Place, b.Place) }

  ghost predicate AllApart(balls: Balls) { forall i, j :: 0 <= i < j < Count ==> PairApart(balls[i], balls[j]) }

  ghost predicate OnlyMoved(before: Balls, after: Balls) { forall i :: 0 <= i < Count ==> after[i] == before[i].(Place := after[i].Place) }

  function IsInPlay(ball: Ball): (result: bool)
  {
    (ball.Pocket == InPlay)
  }

  function Apart(first: Vec, second: Vec): (result: bool)
    requires Cushions.Placed(first) && Cushions.Placed(second)
  {
    (Pockets.LengthSquared(Vectors.Less(second, first)) >= ClosestSquared)
  }

  function First_Loop1(balls: Balls, left: int32, cushion: Meeting, pair: Meeting, ball: int32): (result: Meeting)
    requires AllSane(balls) && 0 < left <= Unit && 0 <= ball <= Count
    requires 0 <= cushion.Time <= left && SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && SaneContact(balls, pair.Contact)
    ensures 0 <= result.Time <= left && SaneContact(balls, result.Contact)
    decreases Count - ball
  {
    if (ball < Count) then
      var (cushion, pair) :=
        if IsInPlay(balls[ball]) then
          var cushion := FirstCushion(balls[ball], ball, cushion);
          var pair := FirstPair(balls, ball, pair);
          (cushion, pair)
        else
          (cushion, pair);
      var ball := Add32(ball, 1);
      First_Loop1(balls, left, cushion, pair, ball)
    else
      (if ((cushion.Contact.Kind != ContactKind.None) && (cushion.Time <= pair.Time)) then cushion else pair)
  }

  ghost predicate SaneContact(balls: Balls, contact: Contact) { contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && IsInPlay(balls[contact.Ball]) && (contact.Kind == ContactKind.Cushion ==> 0 <= contact.Other < CushionTables.Count) && (contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < contact.Ball && IsInPlay(balls[contact.Other])) && contact.Kind != ContactKind.Pocket }

  function First(balls: Balls, left: int32): (result: Meeting)
    requires AllSane(balls) && 0 < left <= Unit
    ensures 0 <= result.Time <= left && SaneContact(balls, result.Contact)
  {
    var cushion := Meeting(left, Contact(ContactKind.None, 0, 0));
    var pair := Meeting(left, Contact(ContactKind.None, 0, 0));
    var ball := 0;
    First_Loop1(balls, left, cushion, pair, ball)
  }

  function FirstCushion_Loop1(ball: Ball, number: int32, first: Meeting, best: Meeting, cushion: int32): (result: Meeting)
    requires SaneBall(ball) && IsInPlay(ball) && 0 <= number < Count && 0 <= cushion <= CushionTables.Count && 0 <= best.Time <= first.Time <= Unit
    requires best == first || (0 <= best.Time < first.Time && best.Contact.Kind == ContactKind.Cushion && best.Contact.Ball == number && 0 <= best.Contact.Other < CushionTables.Count)
    ensures result == first || (0 <= result.Time < first.Time && result.Contact.Kind == ContactKind.Cushion && result.Contact.Ball == number && 0 <= result.Contact.Other < CushionTables.Count)
    decreases CushionTables.Count - cushion
  {
    if (cushion < 22) then
      var time := Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, cushion);
      var best :=
        if (time < best.Time) then
          var best := Meeting(time, Contact(ContactKind.Cushion, number, cushion));
          best
        else
          best;
      var cushion := Add32(cushion, 1);
      FirstCushion_Loop1(ball, number, first, best, cushion)
    else
      best
  }

  function FirstCushion(ball: Ball, number: int32, first: Meeting): (result: Meeting)
    requires SaneBall(ball) && IsInPlay(ball) && 0 <= number < Count && 0 <= first.Time <= Unit
    ensures result == first || (0 <= result.Time < first.Time && result.Contact.Kind == ContactKind.Cushion && result.Contact.Ball == number && 0 <= result.Contact.Other < CushionTables.Count)
  {
    if (TableArea.Inside(ball.Place, 0) && TableArea.Inside(Vectors.Add(ball.Place, ball.Motion.Velocity), 0)) then
      first
    else
      var best := first;
      var cushion := 0;
      FirstCushion_Loop1(ball, number, first, best, cushion)
  }

  function FirstPair_Loop1(balls: Balls, number: int32, first: Meeting, best: Meeting, other: int32): (result: Meeting)
    requires AllSane(balls) && 0 <= number < Count && IsInPlay(balls[number]) && 0 <= other <= number && 0 <= best.Time <= first.Time <= Unit
    requires best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == number && 0 <= best.Contact.Other < number && IsInPlay(balls[best.Contact.Other]))
    ensures result == first || (1 <= result.Time <= first.Time && result.Contact.Kind == ContactKind.Ball && result.Contact.Ball == number && 0 <= result.Contact.Other < number && IsInPlay(balls[result.Contact.Other]))
    decreases number - other
  {
    if (other < number) then
      if !(IsInPlay(balls[other])) then
        var other := Add32(other, 1);
        FirstPair_Loop1(balls, number, first, best, other)
      else
        var time := TimeBetween(balls[number], balls[other]);
        var best :=
          if (time <= best.Time) then
            var best := Meeting(time, Contact(ContactKind.Ball, number, other));
            best
          else
            best;
        var other := Add32(other, 1);
        FirstPair_Loop1(balls, number, first, best, other)
    else
      best
  }

  function FirstPair(balls: Balls, number: int32, first: Meeting): (result: Meeting)
    requires AllSane(balls) && 0 <= number < Count && IsInPlay(balls[number]) && 0 <= first.Time <= Unit
    ensures result == first || (1 <= result.Time <= first.Time && result.Contact.Kind == ContactKind.Ball && result.Contact.Ball == number && 0 <= result.Contact.Other < number && IsInPlay(balls[result.Contact.Other]))
  {
    var best := first;
    var other := 0;
    FirstPair_Loop1(balls, number, first, best, other)
  }

  function TimeBetween(first: Ball, second: Ball): (result: int32)
    requires SaneBall(first) && SaneBall(second)
    ensures (1 <= result && result <= Unit) || result == Contacts.Never
  {
    Contacts.TimeToBall(Vectors.Less(first.Place, second.Place), Vectors.Less(first.Motion.Velocity, second.Motion.Velocity))
  }

  function Tick_Loop1(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, steps: int32): (result: (Balls, Boost, ContactLog, int32))
    requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize && 0 <= left <= Unit && 0 <= steps <= MostContacts
    ensures AllSane(result.0) && AllApart(result.0) && 0 <= result.1.Factor <= 3 * Unit && 0 <= result.3 <= LogSize
    ensures Real(log, logged) ==> Real(result.2, result.3)
    decreases MostContacts - steps
  {
    if ((steps < MostContacts) && (left > 0)) then
      var (left, balls, boost, log, logged) := Step(balls, boost, log, logged, left);
      var steps := Add32(steps, 1);
      Tick_Loop1(balls, boost, log, logged, left, steps)
    else
      var balls := Slow(balls);
      (balls, boost, log, logged)
  }

  ghost predicate IsReal(contact: Contact) { 0 <= contact.Ball < Count && (contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < Count) }

  opaque ghost predicate Real(log: ContactLog, logged: int) requires 0 <= logged <= LogSize { forall i :: 0 <= i < logged ==> IsReal(log[i]) }

  function Tick(balls: Balls, boost: Boost, log: ContactLog, logged: int32): (result: (Balls, Boost, ContactLog, int32))
    requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize
    ensures AllSane(result.0) && AllApart(result.0) && 0 <= result.1.Factor <= 3 * Unit && 0 <= result.3 <= LogSize
    ensures Real(log, logged) ==> Real(result.2, result.3)
  {
    var left := 65536;
    var steps := 0;
    Tick_Loop1(balls, boost, log, logged, left, steps)
  }

  function Step(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32): (result: (int32, Balls, Boost, ContactLog, int32))
    requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize && 0 < left <= Unit
    ensures AllSane(result.1) && AllApart(result.1) && 0 <= result.2.Factor <= 3 * Unit && 0 <= result.4 <= LogSize && 0 <= result.0 <= left
    ensures Real(log, logged) ==> Real(result.3, result.4)
  {
    var first := First(balls, left);
    var before := balls;
    var balls := Move(balls, first.Time);
    var (held, balls) := Guard(before, balls);
    var (log, logged) := LogPotted(before, balls, log, logged);
    var (log, logged, balls, boost) :=
      if held then
        var (log, logged) := Note(balls, first.Contact, log, logged);
        (log, logged, balls, boost)
      else
        var (balls, boost, log, logged) := Meet(balls, boost, first.Contact, log, logged);
        (log, logged, balls, boost);
    (Sub32(left, first.Time), balls, boost, log, logged)
  }

  function Note(balls: Balls, contact: Contact, log: ContactLog, logged: int32): (result: (ContactLog, int32))
    requires 0 <= logged <= LogSize && contact.Kind != ContactKind.Pocket
    requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    ensures logged <= result.1 <= LogSize
    ensures Real(log, logged) ==> Real(result.0, result.1)
  {
    var (log, logged) :=
      if Stands(balls, contact) then
        var (log, logged) := Log(contact, log, logged);
        (log, logged)
      else
        (log, logged);
    (log, logged)
  }

  function Meet(balls: Balls, boost: Boost, contact: Contact, log: ContactLog, logged: int32): (result: (Balls, Boost, ContactLog, int32))
    requires AllSane(balls) && AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= LogSize && contact.Kind != ContactKind.Pocket
    requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    ensures AllSane(result.0) && AllApart(result.0) && 0 <= result.1.Factor <= 3 * Unit && 0 <= result.3 <= LogSize
    ensures Real(log, logged) ==> Real(result.2, result.3)
  {
    var (balls, boost, log, logged) :=
      if Stands(balls, contact) then
        var (balls, boost) := Resolve(balls, boost, contact);
        var (log, logged) := Log(contact, log, logged);
        (balls, boost, log, logged)
      else
        (balls, boost, log, logged);
    (balls, boost, log, logged)
  }

  function Stands(balls: Balls, contact: Contact): (result: bool)
    requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
  {
    (((contact.Kind != ContactKind.None) && IsInPlay(balls[contact.Ball])) && (((contact.Kind != ContactKind.Ball) || IsInPlay(balls[contact.Other]))))
  }

  const LogSize: int32 := 272

  function Log(contact: Contact, log: ContactLog, logged: int32): (result: (ContactLog, int32))
    requires 0 <= logged <= LogSize
    ensures logged <= result.1 <= LogSize
    ensures Real(log, logged) && IsReal(contact) ==> Real(result.0, result.1)
  {
    reveal Real();
    var (log, logged) :=
      if (logged < LogSize) then
        var log := log[logged := contact];
        var logged := Add32(logged, 1);
        (log, logged)
      else
        (log, logged);
    (log, logged)
  }

  function LogPotted_Loop1(before: Balls, after: Balls, log: ContactLog, logged: int32, ball: int32): (result: (ContactLog, int32))
    requires 0 <= logged <= LogSize && 0 <= ball <= Count && AllSane(before) && AllSane(after)
    ensures logged <= result.1 <= LogSize
    ensures Real(log, logged) ==> Real(result.0, result.1)
    decreases Count - ball
  {
    if (ball < Count) then
      var (log, logged) :=
        if (IsInPlay(before[ball]) && !(IsInPlay(after[ball]))) then
          var (log, logged) := Log(Contact(ContactKind.Pocket, ball, after[ball].Pocket), log, logged);
          (log, logged)
        else
          (log, logged);
      var ball := Add32(ball, 1);
      LogPotted_Loop1(before, after, log, logged, ball)
    else
      (log, logged)
  }

  function LogPotted(before: Balls, after: Balls, log: ContactLog, logged: int32): (result: (ContactLog, int32))
    requires 0 <= logged <= LogSize && AllSane(before) && AllSane(after)
    ensures logged <= result.1 <= LogSize
    ensures Real(log, logged) ==> Real(result.0, result.1)
  {
    var ball := 0;
    LogPotted_Loop1(before, after, log, logged, ball)
  }

  function Move_Loop1(balls: Balls, step: int32, ball: int32): (result: Balls)
    requires 0 <= step <= Unit && 0 <= ball <= Count && (forall i :: ball <= i < Count ==> SaneBall(balls[i]))
    ensures forall i :: 0 <= i < Count ==> result[i] == if i < ball then balls[i] else Gone(balls[i], step)
    decreases Count - ball
  {
    if (ball < Count) then
      var balls := balls[ball := Gone(balls[ball], step)];
      var ball := Add32(ball, 1);
      Move_Loop1(balls, step, ball)
    else
      balls
  }

  function Move(balls: Balls, step: int32): (result: Balls)
    requires AllSane(balls) && 0 <= step <= Unit
    ensures forall i :: 0 <= i < Count ==> result[i] == Gone(balls[i], step)
  {
    var ball := 0;
    Move_Loop1(balls, step, ball)
  }

  ghost predicate MovedBall(before: Ball, after: Ball) { Friction.Sound(after.Motion) && Friction.SoundSlide(after.Slide) && Cushions.Placed(after.Place) && InPlay <= after.Pocket <= Absent && (IsInPlay(after) ==> IsInPlay(before)) }

  function Gone(ball: Ball, step: int32): (result: Ball)
    requires SaneBall(ball) && 0 <= step <= Unit
    ensures MovedBall(ball, result)
  {
    if (!(IsInPlay(ball)) || Vectors.IsZero(ball.Motion.Velocity)) then
      ball
    else
      var place := Along(ball.Place, ball.Motion.Velocity, step);
      var pocket := Pockets.Catching(ball.Place, place);
      (if (pocket == (-1)) then ball.(Place := place) else ball.(Place := Pockets.Centre(pocket), Motion := AtRest(ball.Motion), Pocket := pocket))
  }

  function Along(place: Vec, velocity: Vec, step: int32): (result: Vec)
    requires TableArea.Lies(place) && Friction.SoundVelocity(velocity) && 0 <= step <= Unit
    ensures Cushions.Placed(result)
    ensures Within(result.X - place.X, Size(velocity.X)) && Within(result.Y - place.Y, Size(velocity.Y))
  {
    Vectors.Add(place, Vectors.Scale(velocity, step))
  }

  function AtRest(motion: Motion): (result: Motion)
    ensures Friction.Sound(result)
  {
    motion.(Velocity := Vec(0, 0), Roll := Vec(0, 0), Spin := 0)
  }

  function {:isolate_assertions} Guard_Loop1(before: Balls, after: Balls, held: bool, round: int32): (result: (bool, Balls))
    requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && 0 <= round <= Count
    ensures AllSane(result.1) && AllApart(result.1)
    ensures !result.0 ==> result.1 == after && !held
    decreases Count - round
  {
    if (round < Count) then
      var (bad, after) := HoldBad(before, after);
      if !(bad) then
        (held, after)
      else
        var held := true;
        var round := Add32(round, 1);
        Guard_Loop1(before, after, held, round)
    else
      var after := HoldAll(before, after);
      (true, after)
  }

  function Guard(before: Balls, after: Balls): (result: (bool, Balls))
    requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    ensures AllSane(result.1) && AllApart(result.1)
    ensures !result.0 ==> result.1 == after
  {
    var held := false;
    var round := 0;
    Guard_Loop1(before, after, held, round)
  }

  function HoldBad_Loop1(before: Balls, after: Balls, held: bool, ball: int32): (result: (bool, Balls))
    requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && 0 <= ball <= Count
    requires !held ==> forall i :: 0 <= i < ball ==> Settled(before, after, i)
    ensures forall i :: 0 <= i < Count ==> MovedBall(before[i], result.1[i])
    ensures held ==> result.0
    ensures !result.0 ==> result.1 == after && AllSane(after) && AllApart(after)
    decreases Count - ball
  {
    if (ball < Count) then
      assert forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]) && Cushions.Placed(after[i].Place);
      var (after, held) :=
        if (!(Stayed(before[ball], after[ball])) && !(IsFine(after, ball))) then
          var after := after[ball := Held(before[ball])];
          var held := true;
          (after, held)
        else
          (after, held);
      var ball := Add32(ball, 1);
      HoldBad_Loop1(before, after, held, ball)
    else
      SettledIsRight(held, before, after);
      (held, after)
  }

  ghost predicate Settled(before: Balls, after: Balls, i: int) requires 0 <= i < Count { Stayed(before[i], after[i]) || ((forall k :: 0 <= k < Count ==> Cushions.Placed(after[k].Place)) && IsFine(after, i)) }

  lemma SettledIsSane(before: Balls, after: Balls) requires AllSane(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> Settled(before, after, i)) ensures AllSane(after) { forall i | 0 <= i < Count ensures SaneBall(after[i]) { assert MovedBall(before[i], after[i]); assert SaneBall(before[i]); assert Settled(before, after, i); } }

  lemma SettledIsApart(before: Balls, after: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> Settled(before, after, i)) ensures AllApart(after) { forall i, j | 0 <= i < j < Count ensures PairApart(after[i], after[j]) { assert MovedBall(before[i], after[i]) && MovedBall(before[j], after[j]); assert PairApart(before[i], before[j]); assert Settled(before, after, i) && Settled(before, after, j); } }

  lemma SettledIsRight(held: bool, before: Balls, after: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (!held ==> forall i :: 0 <= i < Count ==> Settled(before, after, i)) ensures !held ==> AllSane(after) && AllApart(after) { if !held { SettledIsSane(before, after); SettledIsApart(before, after); } }

  function {:isolate_assertions} HoldBad(before: Balls, after: Balls): (result: (bool, Balls))
    requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    ensures forall i :: 0 <= i < Count ==> MovedBall(before[i], result.1[i])
    ensures !result.0 ==> result.1 == after && AllSane(after) && AllApart(after)
  {
    var held := false;
    var ball := 0;
    HoldBad_Loop1(before, after, held, ball)
  }

  ghost predicate HeldOrPotted(before: Ball, after: Ball, result: Ball) requires SaneBall(before) { result == if IsInPlay(after) then Held(before) else after }

  lemma HeldIsApart(before: Balls, after: Balls, result: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])) ensures AllApart(result) { forall i, j | 0 <= i < j < Count ensures PairApart(result[i], result[j]) { assert HeldOrPotted(before[i], after[i], result[i]) && HeldOrPotted(before[j], after[j], result[j]); assert MovedBall(before[i], after[i]) && MovedBall(before[j], after[j]); assert PairApart(before[i], before[j]); } }

  lemma HeldIsSane(before: Balls, after: Balls, result: Balls) requires AllSane(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])) ensures AllSane(result) { forall i | 0 <= i < Count ensures SaneBall(result[i]) { assert HeldOrPotted(before[i], after[i], result[i]); assert MovedBall(before[i], after[i]); assert SaneBall(before[i]); } }

  lemma HeldIsRight(before: Balls, after: Balls, result: Balls) requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i])) && (forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])) ensures AllSane(result) && AllApart(result) { HeldIsSane(before, after, result); HeldIsApart(before, after, result); }

  function {:isolate_assertions} HoldAll(before: Balls, after: Balls): (result: Balls)
    requires AllSane(before) && AllApart(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    ensures AllSane(result) && AllApart(result)
  {
    HeldIsRight(before, after, EachHeld(before, after));
    EachHeld(before, after)
  }

  function EachHeld_Loop1(before: Balls, after: Balls, ball: int32): (result: Balls)
    requires AllSane(before) && 0 <= ball <= Count
    ensures forall i :: 0 <= i < Count ==> if i >= ball then HeldOrPotted(before[i], after[i], result[i]) else result[i] == after[i]
    decreases Count - ball
  {
    if (ball < Count) then
      var after := after[ball := (if IsInPlay(after[ball]) then Held(before[ball]) else after[ball])];
      var ball := Add32(ball, 1);
      EachHeld_Loop1(before, after, ball)
    else
      after
  }

  function EachHeld(before: Balls, after: Balls): (result: Balls)
    requires AllSane(before) && (forall i :: 0 <= i < Count ==> MovedBall(before[i], after[i]))
    ensures forall i :: 0 <= i < Count ==> HeldOrPotted(before[i], after[i], result[i])
  {
    var ball := 0;
    EachHeld_Loop1(before, after, ball)
  }

  function Held(ball: Ball): (result: Ball)
    requires SaneBall(ball)
    ensures SaneBall(result)
  {
    ball.(Motion := AtRest(ball.Motion))
  }

  function Stayed(before: Ball, after: Ball): (result: bool)
  {
    (!(IsInPlay(after)) || (before.Place == after.Place))
  }

  function IsFine_Loop1(balls: Balls, number: int32, other: int32): (result: bool)
    requires 0 <= number < Count && (forall i :: 0 <= i < Count ==> Cushions.Placed(balls[i].Place)) && 0 <= other <= Count && TableArea.Lies(balls[number].Place)
    requires forall i :: 0 <= i < other && i < number && IsInPlay(balls[i]) ==> Apart(balls[i].Place, balls[number].Place)
    requires forall i :: number < i < other && IsInPlay(balls[i]) ==> Apart(balls[number].Place, balls[i].Place)
    ensures result ==> TableArea.Lies(balls[number].Place)
    ensures result ==> forall i :: 0 <= i < number && IsInPlay(balls[i]) ==> Apart(balls[i].Place, balls[number].Place)
    ensures result ==> forall i :: number < i < Count && IsInPlay(balls[i]) ==> Apart(balls[number].Place, balls[i].Place)
    decreases Count - other
  {
    if (other < Count) then
      if ((other == number) || !(IsInPlay(balls[other]))) then
        var other := Add32(other, 1);
        IsFine_Loop1(balls, number, other)
      else
        if !(((if (other < number) then Apart(balls[other].Place, balls[number].Place) else Apart(balls[number].Place, balls[other].Place)))) then
          false
        else
          var other := Add32(other, 1);
          IsFine_Loop1(balls, number, other)
    else
      true
  }

  function IsFine(balls: Balls, number: int32): (result: bool)
    requires 0 <= number < Count && (forall i :: 0 <= i < Count ==> Cushions.Placed(balls[i].Place))
    ensures result ==> TableArea.Lies(balls[number].Place)
    ensures result ==> forall i :: 0 <= i < number && IsInPlay(balls[i]) ==> Apart(balls[i].Place, balls[number].Place)
    ensures result ==> forall i :: number < i < Count && IsInPlay(balls[i]) ==> Apart(balls[number].Place, balls[i].Place)
  {
    if !(TableArea.Lies(balls[number].Place)) then
      false
    else
      var other := 0;
      IsFine_Loop1(balls, number, other)
  }

  function Resolve(balls: Balls, boost: Boost, contact: Contact): (result: (Balls, Boost))
    requires AllSane(balls) && 0 <= boost.Factor <= 3 * Unit && contact.Kind != ContactKind.None && contact.Kind != ContactKind.Pocket
    requires 0 <= contact.Ball < Count && (contact.Kind == ContactKind.Cushion ==> 0 <= contact.Other < CushionTables.Count)
    requires contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < contact.Ball && IsInPlay(balls[contact.Ball]) && IsInPlay(balls[contact.Other]) && Apart(balls[contact.Other].Place, balls[contact.Ball].Place)
    ensures AllSane(result.0) && 0 <= result.1.Factor <= 3 * Unit
    ensures forall i :: 0 <= i < Count ==> result.0[i] == balls[i].(Motion := result.0[i].Motion)
    ensures AllApart(balls) ==> AllApart(result.0)
  {
    var ball := balls[contact.Ball];
    if (contact.Kind == ContactKind.Cushion) then
      var balls := balls[contact.Ball := ball.(Motion := Bounces.OffCushion(ball.Motion, Cushions.Normal(contact.Other), Cushions.Facing(contact.Other)))];
      (balls, boost)
    else
      var other := balls[contact.Other];
      var boost :=
        if (boost.On && boost.Pending) then
          var boost := boost.(Pending := false, Factor := Bounces.BoostFor((if Vectors.IsZero(other.Motion.Velocity) then ball.Motion.Velocity else other.Motion.Velocity)));
          boost
        else
          boost;
      var (first, second) := Bounces.Pair(other.Motion, ball.Motion, Vectors.Less(ball.Place, other.Place), (boost.On && Bounces.InBoost(contact.Other, other.Place)), (boost.On && Bounces.InBoost(contact.Ball, ball.Place)), boost.Factor);
      var balls := balls[contact.Other := other.(Motion := first)];
      var balls := balls[contact.Ball := ball.(Motion := second)];
      (balls, boost)
  }

  function Slow_Loop1(balls: Balls, ball: int32): (result: Balls)
    requires AllSane(balls) && 0 <= ball <= Count
    ensures AllSane(result) && (forall i :: 0 <= i < Count ==> result[i] == if i < ball then balls[i] else Slowed(balls[i]))
    decreases Count - ball
  {
    if (ball < Count) then
      var balls := balls[ball := Slowed(balls[ball])];
      var ball := Add32(ball, 1);
      Slow_Loop1(balls, ball)
    else
      balls
  }

  function Slow(balls: Balls): (result: Balls)
    requires AllSane(balls)
    ensures AllSane(result) && (forall i :: 0 <= i < Count ==> result[i] == Slowed(balls[i]))
    ensures AllApart(balls) ==> AllApart(result)
  {
    var ball := 0;
    Slow_Loop1(balls, ball)
  }

  function Slowed(ball: Ball): (result: Ball)
    requires SaneBall(ball)
    ensures SaneBall(result) && result.Place == ball.Place && result.Pocket == ball.Pocket
  {
    if !(IsInPlay(ball)) then
      ball
    else
      var (motion, slide) := Friction.Tick(ball.Motion, ball.Slide);
      ball.(Motion := motion, Slide := slide)
  }
}

module BallView {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Rail
  import Table

  const Whole: int32 := 256

  const RailY: int32 := 317

  ghost predicate LiesOnRail(place: Vec) { Rail.Start * Unit < place.X <= Rail.PlaceOf(0) * Unit && place.Y == RailY * Unit }

  function At(balls: Balls, rail: RailState, ball: int32): (result: DrawnBall)
    requires 0 <= ball < Table.Count && Rail.Orderly(rail)
    ensures Table.IsInPlay(balls[ball]) <==> result.Where == Whereabouts.OnTable
    ensures result.Where == Whereabouts.OnTable ==> result.Centre == balls[ball].Place
    ensures result.Where == Whereabouts.OnRail ==> Rail.HasDropped(balls[ball]) && LiesOnRail(result.Centre)
    ensures result.Where == Whereabouts.OnRail ==> exists i :: 0 <= i < rail.Out && rail.Line[i].Ball == ball && result.Centre.X == rail.Line[i].X * Unit
    ensures Rail.HasDropped(balls[ball]) && result.Where == Whereabouts.Unseen ==> forall i :: 0 <= i < rail.Out && rail.Line[i].Ball == ball ==> exists j :: 0 <= j <= i && rail.Line[j] == RailBall(ball, Rail.Start)
  {
    if Table.IsInPlay(balls[ball]) then
      DrawnBall(Whereabouts.OnTable, balls[ball].Place)
    else
      var number := Rail.NumberOf(rail, ball);
      if ((!(Rail.HasDropped(balls[ball])) || (number == rail.Out)) || (rail.Line[number].X == 60)) then
        DrawnBall(Whereabouts.Unseen, balls[ball].Place)
      else
        assert Rail.InPlace(rail.Line[number], number);
        DrawnBall(Whereabouts.OnRail, Vec(Mul32(rail.Line[number].X, 65536), 20774912))
  }

  function InTick(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32, part: int32): (result: DrawnBall)
    requires 0 <= ball < Table.Count && Rail.Orderly(railBefore) && Rail.Orderly(railAfter) && 0 <= part <= Whole
  {
    Between(At(before, railBefore, ball), At(after, railAfter, ball), part)
  }

  function Between(before: DrawnBall, after: DrawnBall, part: int32): (result: DrawnBall)
    requires 0 <= part <= Whole
    ensures result.Where == after.Where
  {
    (if (before.Where != after.Where) then after else after.(Centre := Vec(PartWay(before.Centre.X, after.Centre.X, part), PartWay(before.Centre.Y, after.Centre.Y, part))))
  }

  ghost predicate IsBetween(value: int, from: int, to: int) { from <= value <= to || to <= value <= from }

  lemma PartFits(way: int, part: int) requires 0 <= part <= Whole ensures IsBetween(Cut(way * part, Whole), 0, way) && Within(way * part, Whole * Size(way)) { if way >= 0 { assert 0 <= way * part <= way * Whole; } else { assert way * Whole <= way * part <= 0; } }

  function PartWay(from: int32, to: int32, part: int32): (result: int32)
    requires 0 <= part <= Whole
    ensures IsBetween(result, from, to)
    ensures part == 0 ==> result == from
    ensures part == Whole ==> result == to
  {
    PartFits(to as int - from as int, part as int);
    To32((Add64(from, Div64(Mul64((Sub64((to), from)), part), Whole))))
  }
}

module Reports {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import BallSet
  import Table

  function Nothing(): (result: Report)
    ensures Sound(result)
  {
    Report((-1), false, (0x0 as bv32), (-1))
  }

  function With_Loop1(report: Report, log: ContactLog, logged: int32, struck: int32, entry: int32): (result: Report)
    requires 0 <= entry <= logged <= Table.LogSize && (forall i :: entry <= i < logged ==> Table.IsReal(log[i])) && Sound(report)
    ensures Sound(result)
    decreases logged - entry
  {
    if (entry < logged) then
      assert Table.IsReal(log[entry]);
      var report := WithOne(report, log[entry], struck);
      var entry := Add32(entry, 1);
      With_Loop1(report, log, logged, struck, entry)
    else
      report
  }

  function With(report: Report, log: ContactLog, logged: int32, struck: int32): (result: Report)
    requires 0 <= logged <= Table.LogSize && Table.Real(log, logged) && Sound(report)
    ensures Sound(result)
  {
    reveal Table.Real();
    var entry := 0;
    With_Loop1(report, log, logged, struck, entry)
  }

  ghost predicate Sound(report: Report) { -1 <= report.FirstHit < Table.Count }

  function WithOne(report: Report, contact: Contact, struck: int32): (result: Report)
    requires Table.IsReal(contact) && Sound(report)
    ensures Sound(result)
  {
    (if (contact.Kind == ContactKind.Cushion) then report.(Cushion := true) else (if (contact.Kind == ContactKind.Ball) then ((if (report.FirstHit >= 0) then report else report.(FirstHit := (if (contact.Ball == struck) then contact.Other else contact.Ball)))) else (if (contact.Kind == ContactKind.Pocket) then report.(Potted := BallSet.Either(report.Potted, BallSet.Only(contact.Ball)), EightPocket := (if (contact.Ball == 6) then contact.Other else report.EightPocket)) else report)))
  }
}

module Settling {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Cushions
  import Fix
  import Friction
  import Table
  import TableArea
  import Vectors

  const Passes: int32 := 16

  const Width: int32 := 1310720

  const Margin: int32 := 256

  const Furthest: int32 := 32768

  function Settle_Loop1(balls: Balls, start: Balls, pass: int32): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= pass <= Passes
    ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(start, result)
    decreases Passes - pass
  {
    if (pass < Passes) then
      var (nudged, balls) := Pass(start, balls);
      if !(nudged) then
        balls
      else
        var pass := Add32(pass, 1);
        Settle_Loop1(balls, start, pass)
    else
      balls
  }

  ghost predicate AllNear(start: Balls, balls: Balls) requires Table.AllSane(start) && Table.AllSane(balls) { forall i :: 0 <= i < Table.Count ==> IsNear(start[i].Place, balls[i].Place) }

  function Settle(balls: Balls): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls)
    ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(balls, result)
  {
    var start := balls;
    var pass := 0;
    Settle_Loop1(balls, start, pass)
  }

  function Pass_Loop1(start: Balls, balls: Balls, nudged: bool, first: int32): (result: (bool, Balls))
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= first <= Table.Count
    ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
    decreases Table.Count - first
  {
    if (first < 16) then
      var (any, balls) := PassFrom(start, balls, first);
      var nudged := (nudged || any);
      var first := Add32(first, 1);
      Pass_Loop1(start, balls, nudged, first)
    else
      (nudged, balls)
  }

  function Pass(start: Balls, balls: Balls): (result: (bool, Balls))
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls)
    ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
  {
    var nudged := false;
    var first := 0;
    Pass_Loop1(start, balls, nudged, first)
  }

  function PassFrom_Loop1(start: Balls, balls: Balls, first: int32, nudged: bool, second: int32): (result: (bool, Balls))
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= first < second <= Table.Count
    ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
    decreases Table.Count - second
  {
    if (second < 16) then
      var (balls, nudged) :=
        if TooClose(balls[first], balls[second]) then
          var step := Step(balls[first].Place, balls[second].Place);
          var balls := Nudge(start, balls, first, Vectors.Back(step));
          var balls := Nudge(start, balls, second, step);
          var nudged := true;
          (balls, nudged)
        else
          (balls, nudged);
      var second := Add32(second, 1);
      PassFrom_Loop1(start, balls, first, nudged, second)
    else
      (nudged, balls)
  }

  function PassFrom(start: Balls, balls: Balls, first: int32): (result: (bool, Balls))
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= first < Table.Count
    ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
  {
    var nudged := false;
    var second := Add32(first, 1);
    PassFrom_Loop1(start, balls, first, nudged, second)
  }

  function TooClose(first: Ball, second: Ball): (result: bool)
    requires Table.SaneBall(first) && Table.SaneBall(second)
  {
    if (!(Table.IsInPlay(first)) || !(Table.IsInPlay(second))) then
      false
    else
      var apart := Vectors.Less(second.Place, first.Place);
      (((Fix.Abs(apart.X) < Width) && (Fix.Abs(apart.Y) < Width)) && (Vectors.Length(apart) < Width))
  }

  function Step(first: Vec, second: Vec): (result: Vec)
    requires Cushions.Placed(first) && Cushions.Placed(second)
    ensures Within(result.X, Unit) && Within(result.Y, Unit)
  {
    var apart := Vectors.Less(second, first);
    var distance := Vectors.Length(apart);
    var half := Add32(Div32((Sub32(Width, distance)), 2), Margin);
    (if (distance == 0) then Vec(0, 0) else Vec(Part(apart.X, half, distance), Part(apart.Y, half, distance)))
  }

  function Part(apart: int32, half: int32, distance: int32): (result: int32)
    requires Within(half, 0x2000_0000) && Within(apart, 0x2000_0000)
    ensures Within(result, Unit)
  {
    (if ((((Fix.Abs(apart) < Width) && (half > 0)) && (half < 65536)) && (distance > 0)) then Friction.Keep(Fix.Over(Fix.Times(apart, half), distance), 65536) else 0)
  }

  function Nudge(start: Balls, balls: Balls, number: int32, step: Vec): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= number < Table.Count && Within(step.X, Unit) && Within(step.Y, Unit)
    ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(start, result)
  {
    var place := Vectors.Add(balls[number].Place, step);
    var place :=
      if IsWithin(balls[number].Place) then
        var place := Vec(Fix.Least(Fix.Most(place.X, 2949120), 32964607), Fix.Least(Fix.Most(place.Y, 2949120), 16580607));
        place
      else
        place;
    var balls := Put(start, balls, number, place);
    balls
  }

  function IsWithin(place: Vec): (result: bool)
  {
    ((TableArea.Inside(place, 0) && (place.X < 32964608)) && (place.Y < 16580608))
  }

  function Put(start: Balls, balls: Balls, number: int32, place: Vec): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= number < Table.Count
    ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(start, result)
  {
    var moved := balls;
    var moved := moved[number := balls[number].(Place := place)];
    var balls :=
      if (((Table.IsInPlay(balls[number]) && Cushions.Placed(place)) && IsNear(start[number].Place, place)) && Table.IsFine(moved, number)) then
        var balls := moved;
        balls
      else
        balls;
    balls
  }

  function IsNear(start: Vec, place: Vec): (result: bool)
    requires Cushions.Placed(start) && Cushions.Placed(place)
  {
    ((((place.X >= Sub32(start.X, Furthest)) && (place.X <= Add32(start.X, Furthest))) && (place.Y >= Sub32(start.Y, Furthest))) && (place.Y <= Add32(start.Y, Furthest)))
  }
}

module WholeShot {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Friction
  import Reports
  import Settling
  import Strike
  import Table
  import TableArea

  const MostTicks: int32 := 4096

  const TickTime: int32 := 15

  ghost predicate Still(ball: Ball) { ball.Motion.Velocity == Vec(0, 0) && ball.Motion.Roll == Vec(0, 0) && ball.Motion.Spin == 0 }

  ghost predicate AllStill(balls: Balls) { forall i :: 0 <= i < Table.Count ==> Still(balls[i]) }

  ghost predicate Legal(balls: Balls) { Table.AllSane(balls) && Table.AllApart(balls) }

  function Begin(balls: Balls, number: int32, tip: Vec, offset: Vec): (result: Balls)
    requires Legal(balls) && 0 <= number < Table.Count && Strike.IsLegal(tip, offset)
    ensures Legal(result)
    ensures forall i :: 0 <= i < Table.Count && i != number ==> result[i] == balls[i]
    ensures result[number].Place == balls[number].Place && result[number].Pocket == balls[number].Pocket && result[number].Motion == Strike.Struck(tip, offset)
  {
    var balls := balls[number := balls[number].(Motion := Strike.Struck(tip, offset), Slide := Rested())];
    balls
  }

  function Resting(place: Vec): (result: Ball)
    ensures TableArea.Lies(place) ==> Table.SaneBall(result)
    ensures Still(result) && Table.IsInPlay(result) && result.Place == place
  {
    Ball.Ball(place, Motion(Vec(0, 0), Vec(0, 0), 0, false), Rested(), (-1))
  }

  function Rested(): (result: Slide)
  {
    Slide(0, 1, Vec(0, 0), Vec(0, 0), Vec(0, 0), Vec(0, 0))
  }

  function Next(balls: Balls, boost: Boost, log: ContactLog, logged: int32, tick: int32): (result: (bool, Balls, Boost, ContactLog, int32))
    requires Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= tick < MostTicks
    ensures Legal(result.1) && 0 <= result.2.Factor <= 3 * Unit && 0 <= result.4 <= Table.LogSize
    ensures result.0 ==> tick + 1 < MostTicks
    ensures Table.Real(log, logged) ==> Table.Real(result.3, result.4)
    ensures !result.0 ==> AllStill(result.1)
  {
    var (balls, boost, log, logged) := Table.Tick(balls, boost, log, logged);
    if ((Add32(tick, 1) < MostTicks) && AnyGoing(balls)) then
      (true, balls, boost, log, logged)
    else
      var balls := Stop(balls);
      var balls := Settling.Settle(balls);
      (false, balls, boost, log, logged)
  }

  function Play_Loop1(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32, goesOn: bool): (result: (int32, Balls, Report))
    requires Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick <= MostTicks && Reports.Sound(report) && if goesOn then tick < MostTicks else AllStill(balls)
    ensures Legal(result.1) && AllStill(result.1) && tick <= result.0 <= MostTicks && (goesOn ==> tick < result.0) && Reports.Sound(result.2)
    decreases MostTicks - tick
  {
    reveal Table.Real();
    if goesOn then
      var logged := 0;
      var (goesOn, balls, boost, log, logged) := Next(balls, boost, log, logged, tick);
      var report := Reports.With(report, log, logged, struck);
      var tick := Add32(tick, 1);
      Play_Loop1(balls, boost, report, log, struck, tick, goesOn)
    else
      (tick, balls, report)
  }

  function Play(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32): (result: (int32, Balls, Report))
    requires Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < MostTicks && Reports.Sound(report)
    ensures Legal(result.1) && AllStill(result.1) && tick < result.0 <= MostTicks && Reports.Sound(result.2)
  {
    var goesOn := true;
    Play_Loop1(balls, boost, report, log, struck, tick, goesOn)
  }

  function AnyGoing_Loop1(balls: Balls, ball: int32): (result: bool)
    requires Table.AllSane(balls) && 0 <= ball <= Table.Count
    ensures !result ==> forall i :: ball <= i < Table.Count && Table.IsInPlay(balls[i]) ==> !Friction.IsGoing(balls[i].Motion)
    decreases Table.Count - ball
  {
    if (ball < 16) then
      if (Table.IsInPlay(balls[ball]) && Friction.IsGoing(balls[ball].Motion)) then
        true
      else
        var ball := Add32(ball, 1);
        AnyGoing_Loop1(balls, ball)
    else
      false
  }

  function AnyGoing(balls: Balls): (result: bool)
    requires Table.AllSane(balls)
    ensures !result ==> forall i :: 0 <= i < Table.Count && Table.IsInPlay(balls[i]) ==> !Friction.IsGoing(balls[i].Motion)
  {
    var ball := 0;
    AnyGoing_Loop1(balls, ball)
  }

  function Stop(balls: Balls): (result: Balls)
    requires Legal(balls)
    ensures Legal(result) && AllStill(result)
  {
    var balls := Stopped(balls, 0);
    balls
  }

  function Stopped_Loop1(balls: Balls, from: int32, ball: int32): (result: Balls)
    requires Table.AllSane(balls) && 0 <= ball <= Table.Count
    ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < ball then balls[i] else balls[i].(Motion := Table.AtRest(balls[i].Motion), Slide := Rested())
    decreases Table.Count - ball
  {
    if (ball < 16) then
      var balls := balls[ball := balls[ball].(Motion := Table.AtRest(balls[ball].Motion), Slide := Rested())];
      var ball := Add32(ball, 1);
      Stopped_Loop1(balls, from, ball)
    else
      balls
  }

  function Stopped(balls: Balls, from: int32): (result: Balls)
    requires Table.AllSane(balls) && 0 <= from <= Table.Count
    ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < from then balls[i] else balls[i].(Motion := Table.AtRest(balls[i].Motion), Slide := Rested())
    decreases Table.Count - from
  {
    var ball := from;
    Stopped_Loop1(balls, from, ball)
  }
}

module Aiming {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Friction
  import Table
  import TableArea
  import Vectors
  import WholeShot

  const NoBall: int32 := (-1)

  const Pace: int32 := 1310720

  const MostTicks: int32 := 64

  const Radius: int32 := 655360

  const FullPull: int32 := 7864320

  const FurthestSpin: int32 := 42

  const BreakStretch: int32 := 91750

  const RackLeft: int32 := 5

  const Neighbours: int32 := 2

  const NextTo: int32 := 1703936

  ghost predicate Ready(balls: Balls, number: int) { Table.AllSane(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && (forall i :: 0 <= i < Table.Count && i != number ==> WholeShot.Still(balls[i])) }

  function Ahead(balls: Balls, number: int32, tip: Vec): (result: Sight)
    requires WholeShot.Legal(balls) && 0 <= number < Table.Count && (forall i :: 0 <= i < Table.Count ==> WholeShot.Still(balls[i])) && Vectors.Bounded(tip)
    ensures result.Ball == NoBall || (0 <= result.Ball < Table.Count && result.Ball != number && Table.IsInPlay(balls[result.Ball]))
  {
    if !(Table.IsInPlay(balls[number])) then
      Sight(NoBall, balls[number].Place)
    else
      var balls := balls[number := balls[number].(Motion := Sent(tip))];
      Follow(balls, number, 0)
  }

  function Sent(tip: Vec): (result: Motion)
    requires Vectors.Bounded(tip)
    ensures Friction.Sound(result)
  {
    Motion(Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), Pace), Vec(0, 0), 0, true)
  }

  function {:isolate_assertions} Follow_Loop1(balls: Balls, number: int32, tick: int32): (result: Sight)
    requires Ready(balls, number) && 0 <= tick <= MostTicks
    ensures result.Ball == NoBall || (0 <= result.Ball < Table.Count && result.Ball != number && Table.IsInPlay(balls[result.Ball]))
    decreases MostTicks - tick
  {
    if (tick < MostTicks) then
      var first := Table.First(balls, 65536);
      var moved := Table.Gone(balls[number], first.Time);
      if ((first.Contact.Kind == ContactKind.Ball) && Table.IsInPlay(moved)) then
        Sight((if (first.Contact.Ball == number) then first.Contact.Other else first.Contact.Ball), moved.Place)
      else
        if (((first.Contact.Kind != ContactKind.None) || !(Table.IsInPlay(moved))) || !(TableArea.Lies(moved.Place))) then
          Sight(NoBall, moved.Place)
        else
          var balls := balls[number := moved];
          var tick := Add32(tick, 1);
          Follow_Loop1(balls, number, tick)
    else
      Sight(NoBall, balls[number].Place)
  }

  function Follow(balls: Balls, number: int32, tick: int32): (result: Sight)
    requires Ready(balls, number) && 0 <= tick <= MostTicks
    ensures result.Ball == NoBall || (0 <= result.Ball < Table.Count && result.Ball != number && Table.IsInPlay(balls[result.Ball]))
  {
    Follow_Loop1(balls, number, tick)
  }

  function IsFair(balls: Balls, number: int32, tip: Vec, offset: Vec, hint: int32): (result: bool)
    requires WholeShot.Legal(balls) && 0 <= number < Table.Count && (forall i :: 0 <= i < Table.Count ==> WholeShot.Still(balls[i]))
  {
    ((IsPulled(tip) && IsSpin(offset)) && (Ahead(balls, number, tip).Ball == hint))
  }

  function IsPulled(tip: Vec): (result: bool)
  {
    ((Vectors.Bounded(tip) && (Vectors.Length(tip) > Radius)) && (Vectors.Length(tip) <= 8519680))
  }

  function IsSpin(offset: Vec): (result: bool)
  {
    ((((((((offset.X >= (-393216)) && (offset.X <= 393216)) && (offset.Y >= (-393216))) && (offset.Y <= 393216)) && Vectors.Bounded(offset)) && (Mul32(((offset.X / 65536)), 65536) == offset.X)) && (Mul32(((offset.Y / 65536)), 65536) == offset.Y)) && (Add32(Mul32(((offset.X / 65536)), ((offset.X / 65536))), Mul32(((offset.Y / 65536)), ((offset.Y / 65536)))) <= FurthestSpin))
  }

  function IsBoosted(balls: Balls, racked: Balls, struck: int32, hint: int32): (result: bool)
    requires WholeShot.Legal(balls) && WholeShot.Legal(racked)
  {
    (((((Standing(balls, racked, struck) > RackLeft) && (hint > 0)) && (hint < 16)) && Stands(balls[hint], racked[hint])) && IsInRack(balls, racked, hint))
  }

  function Stands(ball: Ball, racked: Ball): (result: bool)
  {
    (Table.IsInPlay(ball) && (ball.Place == racked.Place))
  }

  function Standing_Loop1(balls: Balls, racked: Balls, struck: int32, count: int32, ball: int32): (result: int32)
    requires 0 <= count <= ball <= Table.Count
    ensures 0 <= result <= Table.Count
    decreases Table.Count - ball
  {
    if (ball < 16) then
      var count :=
        if ((ball != struck) && Stands(balls[ball], racked[ball])) then
          var count := Add32(count, 1);
          count
        else
          count;
      var ball := Add32(ball, 1);
      Standing_Loop1(balls, racked, struck, count, ball)
    else
      count
  }

  function Standing(balls: Balls, racked: Balls, struck: int32): (result: int32)
    ensures 0 <= result <= Table.Count
  {
    var count := 0;
    var ball := 0;
    Standing_Loop1(balls, racked, struck, count, ball)
  }

  function IsInRack_Loop1(balls: Balls, racked: Balls, number: int32, near: int32, ball: int32): (result: bool)
    requires WholeShot.Legal(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= near <= ball && 1 <= ball <= Table.Count
    decreases Table.Count - ball
  {
    if (ball < 16) then
      var near :=
        if (((ball != number) && Stands(balls[ball], racked[ball])) && (Vectors.Length(Vectors.Less(balls[ball].Place, balls[number].Place)) <= NextTo)) then
          var near := Add32(near, 1);
          near
        else
          near;
      var ball := Add32(ball, 1);
      IsInRack_Loop1(balls, racked, number, near, ball)
    else
      (near >= Neighbours)
  }

  function IsInRack(balls: Balls, racked: Balls, number: int32): (result: bool)
    requires WholeShot.Legal(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number])
  {
    var near := 0;
    var ball := 1;
    IsInRack_Loop1(balls, racked, number, near, ball)
  }

  function Stretched(tip: Vec): (result: Vec)
    requires IsPulled(tip)
    ensures Vectors.Bounded(result)
  {
    Vectors.Scale(tip, BreakStretch)
  }
}

module Placing {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Cushions
  import Fix
  import Table
  import TableArea
  import Vectors
  import WholeShot

  const Width: int32 := 1310720

  const Step: int32 := 327680

  const First: int32 := 3014656

  const End: int32 := 14221312

  const Across: int32 := 29818880

  const MostPlaces: int32 := 1024

  const BreakLine: int32 := 10092544

  ghost predicate Searched(place: Vec) { First <= place.X < 501 * Unit && First <= place.Y < End }

  ghost predicate HasRoom(balls: Balls, number: int32, place: Vec, steps: nat) requires Table.AllSane(balls) && Searched(place) decreases steps { steps > 0 && (IsFree(balls, number, place, Width + 1) || HasRoom(balls, number, NextPlace(place), steps - 1)) }

  ghost predicate Overlap(a: Vec, b: Vec) { (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) < Width * Width }

  ghost predicate Touching(ball: Ball, place: Vec) { Table.IsInPlay(ball) && Overlap(ball.Place, place) }

  lemma FarIsClear(a: Vec, b: Vec) requires Cushions.Placed(a) && Cushions.Placed(b) && Vectors.Length(Vectors.Less(b, a)) >= Width ensures !Overlap(a, b) { var x: int, y: int, length: int := b.X - a.X, b.Y - a.Y, Vectors.Length(Vectors.Less(b, a)); reveal Fix.Times64(); NormIsSmall(x, y); LengthIsUnder(x, y, length); SquareMono(Width, length); SameSquares(a.X, b.X); SameSquares(a.Y, b.Y); }

  lemma NormIsSmall(x: int, y: int) requires Within(x, 1024 * Unit) && Within(y, 1024 * Unit) ensures x * x / Unit + y * y / Unit < 0x400_0000_0000 { ProductWithin(x, x, 1024 * Unit, 1024 * Unit); ProductWithin(y, y, 1024 * Unit, 1024 * Unit); }

  lemma SameSquares(a: int, b: int) ensures (a - b) * (a - b) == (b - a) * (b - a) {}

  lemma ClearIsApart(a: Vec, b: Vec) requires Cushions.Placed(a) && Cushions.Placed(b) && !Overlap(a, b) ensures Table.Apart(a, b) && Table.Apart(b, a) { SameSquares(a.X, b.X); SameSquares(a.Y, b.Y); }

  lemma PutIsApart(before: Balls, after: Balls, number: int, place: Vec) requires Table.AllSane(before) && Table.AllApart(before) && 0 <= number < Table.Count && Cushions.Placed(place) && after[number].Place == place && (forall i :: 0 <= i < Table.Count && i != number ==> after[i] == before[i] && !Touching(before[i], place)) ensures Table.AllApart(after) { forall i, j | 0 <= i < j < Table.Count ensures Table.PairApart(after[i], after[j]) { assert Table.SaneBall(before[i]) && Table.SaneBall(before[j]); assert Table.PairApart(before[i], before[j]); if i == number && Table.IsInPlay(before[j]) { ClearIsApart(before[j].Place, place); } if j == number && Table.IsInPlay(before[i]) { ClearIsApart(before[i].Place, place); } } }

  lemma OnlyNear(ball: Ball, place: Vec, closest: int) requires Table.SaneBall(ball) && Cushions.Placed(place) && Width <= closest ensures Table.IsInPlay(ball) && Vectors.Length(Vectors.Less(place, ball.Place)) >= closest ==> !Overlap(ball.Place, place) { if Vectors.Length(Vectors.Less(place, ball.Place)) >= closest { FarIsClear(ball.Place, place); } }

  lemma SearchedLies(place: Vec) requires Searched(place) ensures TableArea.Lies(place) { CornerClear(place.X - 33 * Unit, place.Y - 33 * Unit); SameSquares(33 * Unit, place.X); SameSquares(33 * Unit, place.Y); SideClear(272, 20, place); SideClear(515, 33, place); SideClear(515, 265, place); SideClear(272, 278, place); SideClear(33, 265, place); }

  lemma CornerClear(x: int, y: int) requires x >= 13 * Unit && y >= 13 * Unit ensures x * x + y * y >= 14 * Unit * (14 * Unit) { SquareMono(13 * Unit, x); SquareMono(13 * Unit, y); }

  lemma SideClear(x: int, y: int, place: Vec) requires Cushions.Placed(place) && 0 <= x <= 515 && 0 <= y <= 278 && (Size(x * Unit - place.X) >= 14 * Unit || Size(y * Unit - place.Y) >= 14 * Unit) ensures (x * Unit - place.X) * (x * Unit - place.X) + (y * Unit - place.Y) * (y * Unit - place.Y) >= 14 * Unit * (14 * Unit) { var a, b := x * Unit - place.X, y * Unit - place.Y; assert a * a == Size(a) * Size(a) && b * b == Size(b) * Size(b); if Size(a) >= 14 * Unit { SquareMono(14 * Unit, Size(a)); } else { SquareMono(14 * Unit, Size(b)); } }

  function CueSpot(): (result: Vec)
    ensures Searched(result)
  {
    Vec(10092544, 9699328)
  }

  function NineSpot(): (result: Vec)
    ensures Searched(result)
  {
    Vec(28246016, 9764864)
  }

  function IsFree_Loop1(balls: Balls, number: int32, place: Vec, closest: int32, ball: int32): (result: bool)
    requires Table.AllSane(balls) && Cushions.Placed(place) && Width <= closest <= Width + 1 && 0 <= ball <= Table.Count
    ensures result ==> forall i :: ball <= i < Table.Count && i != number ==> !Touching(balls[i], place)
    ensures !result ==> exists i :: ball <= i < Table.Count && i != number && Near(balls[i], place, closest)
    decreases Table.Count - ball
  {
    if (ball < 16) then
      if ((ball != number) && Near(balls[ball], place, closest)) then
        false
      else
        var ball := Add32(ball, 1);
        IsFree_Loop1(balls, number, place, closest, ball)
    else
      true
  }

  function IsFree(balls: Balls, number: int32, place: Vec, closest: int32): (result: bool)
    requires Table.AllSane(balls) && Cushions.Placed(place) && Width <= closest <= Width + 1
    ensures result ==> forall i :: 0 <= i < Table.Count && i != number ==> !Touching(balls[i], place)
    ensures !result ==> exists i :: 0 <= i < Table.Count && i != number && Near(balls[i], place, closest)
  {
    var ball := 0;
    IsFree_Loop1(balls, number, place, closest, ball)
  }

  function Near(ball: Ball, place: Vec, closest: int32): (result: bool)
    requires Table.SaneBall(ball) && Cushions.Placed(place) && Width <= closest <= Width + 1
    ensures !result ==> !Touching(ball, place)
    ensures result ==> Within(ball.Place.X - place.X, 21 * Unit) && Within(ball.Place.Y - place.Y, 21 * Unit)
  {
    OnlyNear(ball, place, closest);
    (Table.IsInPlay(ball) && (Vectors.Length(Vectors.Less(place, ball.Place)) < closest))
  }

  function IsAllowed(balls: Balls, number: int32, place: Vec, behindLine: bool): (result: bool)
    requires Table.AllSane(balls)
    ensures result ==> TableArea.Lies(place) && IsFree(balls, number, place, Width) && (behindLine ==> place.X < BreakLine)
  {
    (((((TableArea.Inside(place, 0) && (place.X < 32964608)) && (place.Y < 16580608)) && ((!(behindLine) || (place.X < BreakLine)))) && TableArea.Lies(place)) && IsFree(balls, number, place, Width))
  }

  function Put(balls: Balls, number: int32, place: Vec): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= number < Table.Count && TableArea.Lies(place) && (forall i :: 0 <= i < Table.Count && i != number ==> !Touching(balls[i], place))
    ensures Table.AllSane(result) && Table.AllApart(result)
    ensures result[number] == WholeShot.Resting(place)
    ensures forall i :: 0 <= i < Table.Count && i != number ==> result[i] == balls[i]
  {
    PutIsApart(balls, balls[number := WholeShot.Resting(place)], number, place);
    var balls := balls[number := WholeShot.Resting(place)];
    balls
  }

  function Respot(balls: Balls, number: int32, spot: Vec): (result: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= number < Table.Count && Searched(spot) && HasRoom(balls, number, spot, MostPlaces)
    ensures Table.AllSane(result) && Table.AllApart(result)
    ensures result[number] == WholeShot.Resting(FreePlace(balls, number, spot))
    ensures forall i :: 0 <= i < Table.Count && i != number ==> result[i] == balls[i]
  {
    var place := FreePlace(balls, number, spot);
    var balls := Put(balls, number, place);
    balls
  }

  function FreePlace_Loop1(balls: Balls, number: int32, spot: Vec, place: Vec, tried: int32): (result: Vec)
    requires Table.AllSane(balls) && Searched(place) && 0 <= tried <= MostPlaces
    ensures Searched(result)
    ensures HasRoom(balls, number, place, MostPlaces - tried) ==> IsFree(balls, number, result, Width + 1)
    decreases MostPlaces - tried
  {
    if (tried < MostPlaces) then
      if IsFree(balls, number, place, 1310721) then
        place
      else
        var place := NextPlace(place);
        var tried := Add32(tried, 1);
        FreePlace_Loop1(balls, number, spot, place, tried)
    else
      place
  }

  function FreePlace(balls: Balls, number: int32, spot: Vec): (result: Vec)
    requires Table.AllSane(balls) && Searched(spot)
    ensures Searched(result) && TableArea.Lies(result)
    ensures HasRoom(balls, number, spot, MostPlaces) ==> IsFree(balls, number, result, Width + 1)
  {
    SearchedLies(FreePlace_Loop1(balls, number, spot, spot, 0));
    var place := spot;
    var tried := 0;
    FreePlace_Loop1(balls, number, spot, place, tried)
  }

  function NextPlace(place: Vec): (result: Vec)
    requires Searched(place)
    ensures Searched(result)
  {
    (if (Add32(place.Y, Step) < End) then place.(Y := Add32(place.Y, Step)) else Vec((if (Sub32(place.X, Step) >= First) then Sub32(place.X, Step) else Add32(Sub32(place.X, Step), Across)), First))
  }
}

module BetweenShots {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import BallSet
  import Placing
  import PoolRules
  import Reports
  import Table

  function IsUntouched_Loop1(balls: Balls, racked: Balls, struck: int32, ball: int32): (result: bool)
    requires 0 <= ball <= Table.Count
    ensures result <==> forall i :: ball <= i < Table.Count && i != struck ==> InRack(balls[i], racked[i])
    decreases Table.Count - ball
  {
    if (ball < 16) then
      if ((ball != struck) && !(InRack(balls[ball], racked[ball]))) then
        false
      else
        var ball := Add32(ball, 1);
        IsUntouched_Loop1(balls, racked, struck, ball)
    else
      true
  }

  function IsUntouched(balls: Balls, racked: Balls, struck: int32): (result: bool)
    ensures result <==> forall i :: 0 <= i < Table.Count && i != struck ==> InRack(balls[i], racked[i])
  {
    var ball := 0;
    IsUntouched_Loop1(balls, racked, struck, ball)
  }

  function InRack(ball: Ball, racked: Ball): (result: bool)
  {
    ((ball.Place == racked.Place) && (ball.Pocket == racked.Pocket))
  }

  function ForTheRules(report: Report, rackUntouched: bool): (result: Shot)
    requires Reports.Sound(report)
    ensures -1 <= result.FirstHit < 32
  {
    Shot(report.FirstHit, report.Cushion, report.Potted, report.EightPocket, rackUntouched)
  }

  function PutBack(balls: Balls, back: bv32): (result: Balls)
    requires Legal(balls) && Table.Count == 16
    requires BallSet.Has(back, PoolRules.NineBall) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces)
    requires BallSet.Has(back, PoolRules.CueBall) ==> Placing.HasRoom(NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces)
    ensures Legal(result) && (forall i :: 0 <= i < Table.Count && i != 0 && i != 9 ==> result[i] == balls[i])
    ensures !BallSet.Has(back, PoolRules.NineBall) ==> result[9] == balls[9]
    ensures !BallSet.Has(back, PoolRules.CueBall) ==> result[0] == balls[0]
  {
    var balls := NineBack(balls, back);
    var balls :=
      if BallSet.Has(back, 0) then
        var balls := Placing.Respot(balls, 0, Placing.CueSpot());
        balls
      else
        balls;
    balls
  }

  ghost predicate Legal(balls: Balls) { Table.AllSane(balls) && Table.AllApart(balls) }

  function NineBack(balls: Balls, back: bv32): (result: Balls)
    requires Legal(balls)
    requires BallSet.Has(back, PoolRules.NineBall) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces)
    ensures Legal(result) && (forall i :: 0 <= i < Table.Count && i != 9 ==> result[i] == balls[i])
    ensures !BallSet.Has(back, PoolRules.NineBall) ==> result == balls
  {
    var balls :=
      if BallSet.Has(back, 9) then
        var balls := Placing.Respot(balls, 9, Placing.NineSpot());
        balls
      else
        balls;
    balls
  }
}

module Controls {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Aiming
  import BallSet
  import BetweenShots
  import Cushions
  import Fix
  import Placing
  import PoolRules
  import Screens
  import Table
  import TableRules
  import Vectors
  import WholeShot

  const NoBall: int32 := (-1)

  const CueLength: int32 := 9830400

  const TipGap: int32 := 655360

  const Reach: int32 := 26

  const TapDistance: int32 := 524288

  const DecideDistance: int32 := 393216

  const SteadyDistance: int32 := 917504

  const LeastPull: int32 := 262144

  const KeyPull: int32 := 131072

  const BreakLine: int32 := 10092544

  const RepeatAfter: int64 := 220

  const FurthestOff: int32 := 4096

  ghost predicate Near(v: Vec) { Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) }

  ghost predicate NearBall(v: Vec) { Within(v.X, 0x1400_0000) && Within(v.Y, 0x1400_0000) }

  ghost predicate Ready(balls: Balls) { WholeShot.Legal(balls) && forall i :: 0 <= i < Table.Count ==> WholeShot.Still(balls[i]) }

  ghost function Square(v: Vec): int { v.X as int * v.X as int + v.Y as int * v.Y as int }

  ghost predicate IsCue(v: Vec) { (149 * Unit) * (149 * Unit) <= Square(v) <= (151 * Unit) * (151 * Unit) }

  ghost predicate IsMark(v: Vec) { Within(v.X, Reach) && Within(v.Y, Reach) && v.X as int * v.X as int + v.Y as int * v.Y as int <= Reach as int * Reach as int }

  ghost predicate SoundHold(hold: Hold) { Near(hold.From) && NearBall(hold.Last) }

  ghost predicate SoundAim(hold: Hold) { hold.Grip == Grip.None || ((hold.Grip == Grip.Point || hold.Grip == Grip.Turn) && SoundHold(hold) && IsCue(hold.Was)) }

  ghost predicate SoundPull(hold: Hold) { hold.Grip == Grip.None || ((hold.Grip == Grip.Pull || hold.Grip == Grip.Bar) && SoundHold(hold) && 0 <= hold.Pull <= Aiming.FullPull) }

  ghost predicate SoundMark(hold: Hold) { hold.Grip == Grip.None || (hold.Grip == Grip.Spin && SoundHold(hold) && IsMark(hold.Was)) }

  ghost predicate SoundBall(hold: Hold) { hold.Grip == Grip.None || (hold.Grip == Grip.Carry && SoundHold(hold) && Near(hold.Was)) }

  ghost predicate SoundTouch(hold: Hold) { hold.Grip == Grip.None || ((hold.Grip == Grip.OnCue || hold.Grip == Grip.Tap) && SoundHold(hold)) }

  ghost predicate Fit(state: ControlState) { NoBall <= state.Ball < Table.Count && Cushions.Placed(state.Place) && IsCue(state.Cue) && IsMark(state.Mark) && NoBall <= state.Carried < Table.Count && 0 <= state.Since }

  ghost predicate SoundHolds(state: ControlState) { SoundAim(state.OnAim) && SoundPull(state.OnPull) && SoundMark(state.OnMark) && SoundBall(state.OnBall) && SoundTouch(state.OnTouch) }

  ghost predicate OtherHands(a: Hold, b: Hold) { a.Grip == Grip.None || b.Grip == Grip.None || a.Hand != b.Hand }

  ghost predicate HandsApart(state: ControlState) { OtherHands(state.OnAim, state.OnPull) && OtherHands(state.OnAim, state.OnMark) && OtherHands(state.OnAim, state.OnBall) && OtherHands(state.OnAim, state.OnTouch) && OtherHands(state.OnPull, state.OnMark) && OtherHands(state.OnPull, state.OnBall) && OtherHands(state.OnPull, state.OnTouch) && OtherHands(state.OnMark, state.OnBall) && OtherHands(state.OnMark, state.OnTouch) && OtherHands(state.OnBall, state.OnTouch) }

  ghost predicate AtRest(state: ControlState) { state.Pull == 0 && !state.Pulled && state.OnAim.Grip == Grip.None && state.OnPull.Grip == Grip.None && state.Turning == 0 }

  ghost predicate Untouched(state: ControlState) { AtRest(state) && state.OnMark.Grip == Grip.None && state.OnBall.Grip == Grip.None && state.OnTouch.Grip == Grip.None }

  ghost predicate CueLies(state: ControlState) { state.Stage == ControlStage.Aiming && state.Ball != NoBall && state.Carried == NoBall }

  ghost predicate Sound(state: ControlState) { (state.Stage == ControlStage.Off <==> state.Shot == 0) && 0 <= state.Pull <= Aiming.FullPull && (state.Pulled || state.Pull == 0) && -1 <= state.Turning <= 1 && 0 <= state.Since && (state.OnPull.Grip != Grip.None ==> state.Pulled) }

  ghost predicate Carrying(state: ControlState) { (state.Stage == ControlStage.Aiming ==> (state.OnBall.Grip != Grip.None <==> state.Carried != NoBall)) && (state.Stage == ControlStage.Placed <==> state.Stage != ControlStage.Aiming && state.Carried != NoBall) && (state.Carried != NoBall ==> AtRest(state) && state.OnMark.Grip == Grip.None && state.OnTouch.Grip == Grip.None && Within(state.CarriedAt.X, 0x3000_0000) && Within(state.CarriedAt.Y, 0x3000_0000)) }

  ghost predicate Sane(state: ControlState) { Fit(state) && Sound(state) && SoundHolds(state) && HandsApart(state) && Carrying(state) && (state.Stage != ControlStage.Aiming ==> Untouched(state)) && (state.Ball == NoBall ==> AtRest(state) && state.OnTouch.Grip != Grip.OnCue) }

  function NoHold(): (result: Hold)
  {
    Hold(Grip.None, 0, false, Vec(0, 0), Vec(0, 0), Vec(0, 0), 0, false, NoBall, NoBall)
  }

  function NoView(): (result: CueView)
  {
    CueView(0, NoBall, Vec((-9830400), 0), 0, Vec(0, 0))
  }

  function Start(): (result: ControlState)
    ensures Sane(result)
  {
    ControlState(ControlStage.Off, 0, NoBall, Vec(0, 0), Vec((-9830400), 0), 0, false, Vec(0, 0), NoBall, Vec(0, 0), NoHold(), NoHold(), NoHold(), NoHold(), NoHold(), {}, {}, 0, false, 0, NoView())
  }

  function LineupOf(seen: TableState, viewer: int32, elapsed: int64, balls: Balls, racked: Balls): (result: Lineup)
    requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime
  {
    Lineup((if IsTheirs(seen, viewer, elapsed) then seen.Turn else 0), seen.Settings.Training, PoolRules.Movable(seen.Game), (!(seen.Settings.Training) && BetweenShots.IsUntouched(balls, racked, 0)), PoolRules.CallsPocket(seen.Game), TargetOf(seen.Game))
  }

  function IsTheirs(seen: TableState, viewer: int32, elapsed: int64): (result: bool)
    requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime
  {
    ((((viewer != 0) && (TableRules.SeatOf(seen, viewer) >= 0)) && PoolRules.MayMove(seen.Game, TableRules.SeatOf(seen, viewer), RulesPhase.Aiming)) && ((!(TableRules.HasClock(seen)) || (Screens.TimeShown(seen, elapsed) > 0))))
  }

  function TargetOf(game: RulesState): (result: int32)
  {
    (if (game.Kind == GameKind.NineBall) then FirstOn(game.OnTable, 1) else NoBall)
  }

  function FirstOn(balls: bv32, from: int32): (result: int32)
    requires 0 <= from <= Table.Count
    ensures result == NoBall || (from <= result < Table.Count && BallSet.Has(balls, result) && forall i :: from <= i < result ==> !BallSet.Has(balls, i))
    ensures result == NoBall ==> forall i :: from <= i < Table.Count ==> !BallSet.Has(balls, i)
    decreases Table.Count - from
  {
    (if (from == 16) then NoBall else (if BallSet.Has(balls, from) then from else FirstOn(balls, Add32(from, 1))))
  }

  function Next(state: ControlState, lineup: Lineup, balls: Balls, input: Input): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls)
    ensures Sane(result.0)
  {
    var now := Follow(state, lineup, balls);
    (if input.Kind == InputKind.Press then Press(now, lineup, balls, input) else if input.Kind == InputKind.Drag then (Drag(now, lineup, input.Hand, PlaceOf(input)), Nothing()) else if input.Kind == InputKind.Release then Release(now, lineup, balls, input.Hand) else if input.Kind == InputKind.TakeAway then (TakeAway(now, input.Hand), Nothing()) else if input.Kind == InputKind.KeyDown then KeyDown(now, balls, input) else if input.Kind == InputKind.KeyUp then (KeyUp(now, ControlKey_ToInt(input.Key)), Nothing()) else if input.Kind == InputKind.LoseKeys then (now.(Down := {}, Stale := {}, Turning := 0), Nothing()) else if input.Kind == InputKind.Tick then (Tick(now, input), Nothing()) else if input.Kind == InputKind.Answer then (Answered(now, lineup, balls), Nothing()) else Tell(now))
  }

  function Follow(state: ControlState, lineup: Lineup, balls: Balls): (result: ControlState)
    requires Sane(state) && Ready(balls)
    ensures Sane(result)
  {
    if (lineup.Shot == 0) then
      (if (state.Stage == ControlStage.Off) then state else PutAway(state))
    else
      if ((state.Stage == ControlStage.Off) || (lineup.Shot != state.Shot)) then
        Fresh(state, lineup, balls)
      else
        var ball := BallToStrike(state.Ball, lineup, balls);
        (if ((state.Stage == ControlStage.Struck) || (((ball == state.Ball) && (((ball == NoBall) || (balls[ball].Place == state.Place)))))) then state else Laid(state, lineup, balls, ball))
  }

  function PutAway(state: ControlState): (result: ControlState)
    requires Sane(state)
    ensures Sane(result)
  {
    LetGo(state).(Stage := ControlStage.Off, Shot := 0, Stale := state.Down)
  }

  function LetGo(state: ControlState): (result: ControlState)
    requires Fit(state)
    ensures Fit(result) && Untouched(result)
  {
    state.(Pull := 0, Pulled := false, Carried := NoBall, OnAim := NoHold(), OnPull := NoHold(), OnMark := NoHold(), OnBall := NoHold(), OnTouch := NoHold(), Turning := 0)
  }

  function Fresh(state: ControlState, lineup: Lineup, balls: Balls): (result: ControlState)
    requires Sane(state) && Ready(balls) && lineup.Shot != 0
    ensures Sane(result)
  {
    Laid(state.(Shot := lineup.Shot, Mark := Vec(0, 0), Stale := state.Down, Told := NoView()), lineup, balls, BallToStrike(state.Ball, lineup, balls))
  }

  function BallToStrike(last: int32, lineup: Lineup, balls: Balls): (result: int32)
    requires NoBall <= last < Table.Count
    ensures result == NoBall || (0 <= result < Table.Count && Table.IsInPlay(balls[result]))
  {
    (if ((lineup.AnyBall && (last != NoBall)) && Table.IsInPlay(balls[last])) then last else (if Table.IsInPlay(balls[0]) then 0 else NoBall))
  }

  function Laid(state: ControlState, lineup: Lineup, balls: Balls, ball: int32): (result: ControlState)
    requires Ready(balls) && state.Shot != 0 && (ball == NoBall || (0 <= ball < Table.Count && Table.IsInPlay(balls[ball])))
    requires Fit(state)
    ensures Sane(result) && Untouched(result) && result.Stage == ControlStage.Aiming && result.Carried == NoBall
  {
    (if (ball == NoBall) then LetGo(state).(Stage := ControlStage.Aiming, Ball := NoBall, Cue := Vec((-9830400), 0)) else LaidAt(state, ball, balls[ball].Place, FirstCue(lineup, balls, ball)))
  }

  function LaidAt(state: ControlState, ball: int32, place: Vec, cue: Vec): (result: ControlState)
    requires Fit(state) && state.Shot != 0 && 0 <= ball < Table.Count && Cushions.Placed(place) && IsCue(cue)
    ensures Sane(result) && Untouched(result) && result.Stage == ControlStage.Aiming && result.Carried == NoBall
  {
    LetGo(state).(Stage := ControlStage.Aiming, Ball := ball, Place := place, Cue := cue)
  }

  function FirstCue(lineup: Lineup, balls: Balls, ball: int32): (result: Vec)
    requires Ready(balls) && 0 <= ball < Table.Count && Table.IsInPlay(balls[ball])
    ensures IsCue(result)
  {
    var place := balls[ball].Place;
    var hasTarget := ((((lineup.Target >= 0) && (lineup.Target < 16)) && (lineup.Target != ball)) && Table.IsInPlay(balls[lineup.Target]));
    var way := Vectors.Less(place, (if hasTarget then balls[lineup.Target].Place else Vec(18022400, 9699328)));
    CueAlong(way.X, way.Y, Vec((-9830400), 0))
  }

  function Answered(state: ControlState, lineup: Lineup, balls: Balls): (result: ControlState)
    requires Sane(state) && Ready(balls) && (state.Stage != ControlStage.Off ==> lineup.Shot != 0)
    ensures Sane(result)
  {
    (if state.Stage == ControlStage.Placed then state.(Stage := ControlStage.Aiming, Carried := NoBall) else if state.Stage == ControlStage.Struck then Fresh(state, lineup, balls) else state)
  }

  function PlaceOf(input: Input): (result: Vec)
    ensures Near(result)
  {
    Vec(Mul32(Kept(input.X), 65536), Mul32(Kept(input.Y), 65536))
  }

  function Kept(pixels: int32): (result: int32)
    ensures Within(result, FurthestOff)
  {
    (if (pixels < (-4096)) then (-4096) else (if (pixels > FurthestOff) then FurthestOff else pixels))
  }

  function IsFree(hold: Hold): (result: bool)
  {
    (hold.Grip == Grip.None)
  }

  function Has(hold: Hold, hand: int32): (result: bool)
  {
    ((hold.Grip != Grip.None) && (hold.Hand == hand))
  }

  function AllFree(state: ControlState): (result: bool)
  {
    ((((IsFree(state.OnAim) && IsFree(state.OnPull)) && IsFree(state.OnMark)) && IsFree(state.OnBall)) && IsFree(state.OnTouch))
  }

  function IsBusy(state: ControlState, hand: int32): (result: bool)
  {
    ((((Has(state.OnAim, hand) || Has(state.OnPull, hand)) || Has(state.OnMark, hand)) || Has(state.OnBall, hand)) || Has(state.OnTouch, hand))
  }

  function Take(grip: Grip, input: Input, was: Vec, pull: int32, ball: int32, pocket: int32): (result: Hold)
    requires NearBall(was)
    ensures SoundHold(result) && result == Hold(grip, input.Hand, input.With == HandKind.Finger, PlaceOf(input), Vec(0, 0), was, pull, false, ball, pocket)
  {
    Hold(grip, input.Hand, (input.With == HandKind.Finger), PlaceOf(input), Vec(0, 0), was, pull, false, ball, pocket)
  }

  function Press(state: ControlState, lineup: Lineup, balls: Balls, input: Input): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls)
    ensures Sane(result.0)
  {
    if (((state.Stage != ControlStage.Aiming) || (state.Carried != NoBall)) || IsBusy(state, input.Hand)) then
      (state, Nothing())
    else
      (if input.On == Spot.SpinBall then (PressSpinBall(state, input), Nothing()) else if input.On == Spot.PowerBar then (PressPowerBar(state, input), Nothing()) else (if input.With == HandKind.Left then PressLeft(state, lineup, balls, input) else if input.With == HandKind.Right then (PressRight(state, balls, input), Nothing()) else (PressFinger(state, lineup, balls, input), Nothing())))
  }

  function PressSpinBall(state: ControlState, input: Input): (result: ControlState)
    requires Sane(state) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    ensures Sane(result)
  {
    if !(IsFree(state.OnMark)) then
      state
    else
      if ((input.With == HandKind.Finger) && input.Again) then
        state.(Mark := Vec(0, 0))
      else
        var held := state.(OnMark := Take(Grip.Spin, input, state.Mark, 0, NoBall, NoBall));
        (if (input.With == HandKind.Finger) then held else held.(Mark := Reached(Doubled(PlaceOf(input)))))
  }

  function PressPowerBar(state: ControlState, input: Input): (result: ControlState)
    requires Sane(state) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    ensures Sane(result)
  {
    CueWithin(state.Cue);
    (if (((input.With == HandKind.Finger) && (state.Ball != NoBall)) && IsFree(state.OnPull)) then state.(Pulled := true, OnPull := Take(Grip.Bar, input, state.Cue, state.Pull, NoBall, NoBall)) else state)
  }

  function PressLeft(state: ControlState, lineup: Lineup, balls: Balls, input: Input): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    ensures Sane(result.0)
  {
    CueWithin(state.Cue);
    if (input.On == Spot.Cue) then
      ((if ((state.Ball == NoBall) || !(IsFree(state.OnAim))) then state else BackUnlessHeld(state).(OnAim := Take(Grip.Point, input, state.Cue, 0, NoBall, input.Pocket))), Nothing())
    else
      var next := (if MayPutCueOn(state, lineup, balls, input.Ball) then Laid(state, lineup, balls, input.Ball) else state);
      if MayPickUp(next, lineup, input.Ball) then
        (PickUp(next, balls, input), Nothing())
      else
        (next, Call(next, lineup, input.Pocket))
  }

  function PressRight(state: ControlState, balls: Balls, input: Input): (result: ControlState)
    requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    ensures Sane(result)
  {
    CueWithin(state.Cue);
    if (state.Ball == NoBall) then
      state
    else
      if (input.On == Spot.Cue) then
        (if IsFree(state.OnPull) then state.(Pulled := true, OnPull := Take(Grip.Pull, input, state.Cue, state.Pull, NoBall, NoBall)) else state)
      else
        if (((!(IsBall(input.Ball)) || (input.Ball == state.Ball)) || !(Table.IsInPlay(balls[input.Ball]))) || !(IsFree(state.OnAim))) then
          state
        else
          var way := Vectors.Less(state.Place, balls[input.Ball].Place);
          BackUnlessHeld(state).(Cue := CueAlong(way.X, way.Y, state.Cue))
  }

  function PressFinger(state: ControlState, lineup: Lineup, balls: Balls, input: Input): (result: ControlState)
    requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    ensures Sane(result)
  {
    CueWithin(state.Cue);
    if (MayPickUp(state, lineup, input.Ball) && (((input.Ball == state.Ball) || !(Table.IsInPlay(balls[input.Ball]))))) then
      PickUp(state, balls, input)
    else
      if (((input.On == Spot.Cue) && (state.Ball != NoBall)) && IsFree(state.OnTouch)) then
        state.(OnTouch := Take(Grip.OnCue, input, state.Cue, 0, NoBall, input.Pocket))
      else
        if ((state.Ball != NoBall) && IsFree(state.OnAim)) then
          StartTurning(state, Take(Grip.Turn, input, state.Cue, 0, input.Ball, input.Pocket))
        else
          (if IsFree(state.OnTouch) then state.(OnTouch := Take(Grip.Tap, input, state.Cue, 0, input.Ball, input.Pocket)) else state)
  }

  function IsBall(ball: int32): (result: bool)
  {
    ((ball >= 0) && (ball < 16))
  }

  function MayPutCueOn(state: ControlState, lineup: Lineup, balls: Balls, ball: int32): (result: bool)
  {
    ((((IsBall(ball) && (ball != state.Ball)) && lineup.AnyBall) && Table.IsInPlay(balls[ball])) && AllFree(state))
  }

  function MayPickUp(state: ControlState, lineup: Lineup, ball: int32): (result: bool)
  {
    (((IsBall(ball) && BallSet.Has(lineup.Movable, ball)) && !(state.Pulled)) && AllFree(state))
  }

  function PickUp(state: ControlState, balls: Balls, input: Input): (result: ControlState)
    requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && IsBall(input.Ball) && !state.Pulled && AllFree(state)
    ensures Sane(result)
  {
    var place := (if Table.IsInPlay(balls[input.Ball]) then balls[input.Ball].Place else Vec(Mul32(Kept(input.BallX), 65536), Mul32(Kept(input.BallY), 65536)));
    state.(Carried := input.Ball, CarriedAt := place, Turning := 0, OnBall := Take(Grip.Carry, input, place, 0, NoBall, NoBall))
  }

  function Drag(state: ControlState, lineup: Lineup, hand: int32, at: Vec): (result: ControlState)
    requires Sane(state) && Near(at)
    ensures Sane(result)
  {
    if Has(state.OnAim, hand) then
      var hold := Dragged(state.OnAim, at);
      (if (hold.Grip == Grip.Point) then state.(OnAim := hold, Cue := CueAlong(Sub32(at.X, state.Place.X), Sub32(at.Y, state.Place.Y), state.Cue)) else TurnWith(state.(OnAim := hold), Vectors.Less(at, state.Place)))
    else
      if Has(state.OnPull, hand) then
        var hold := Dragged(state.OnPull, at);
        state.(OnPull := hold, Pull := (if (hold.Grip == Grip.Bar) then BarPull(hold, at) else PullTo(hold, at, state.Cue)))
      else
        if Has(state.OnMark, hand) then
          var hold := Dragged(state.OnMark, at);
          state.(OnMark := hold, Mark := Reached((if hold.Finger then HalfWay(hold, at) else Doubled(at))))
        else
          if Has(state.OnBall, hand) then
            var hold := Dragged(state.OnBall, at);
            state.(OnBall := hold, CarriedAt := Carry(hold, at, lineup.BehindLine))
          else
            (if Has(state.OnTouch, hand) then DragTouch(state, at) else state)
  }

  function Dragged(hold: Hold, at: Vec): (result: Hold)
    requires Near(at) && Near(hold.From)
    ensures result == hold.(Moved := result.Moved) && (hold.Moved ==> result.Moved)
  {
    hold.(Moved := (hold.Moved || ((if hold.Finger then (Vectors.Length(Vectors.Less(at, hold.From)) > TapDistance) else (at != hold.From)))))
  }

  function DragTouch(state: ControlState, at: Vec): (result: ControlState)
    requires Sane(state) && Near(at) && state.OnTouch.Grip != Grip.None
    ensures Sane(result)
  {
    var hold := Dragged(state.OnTouch, at);
    var way := Vectors.Less(at, hold.From);
    if ((hold.Grip != Grip.OnCue) || (Vectors.Length(way) < DecideDistance)) then
      state.(OnTouch := hold)
    else
      (if GoesAlong(way, state.Cue) then PullFrom(state, hold, at) else TurnFrom(state, hold, at))
  }

  opaque function GoesAlong(way: Vec, cue: Vec): (result: bool)
    requires IsCue(cue) && Within(way.X, 0x2000_0000) && Within(way.Y, 0x2000_0000)
  {
    CueWithin(cue);
    (Abs(Dot(way, cue)) >= Abs(Cross(way, cue)))
  }

  function PullFrom(state: ControlState, hold: Hold, at: Vec): (result: ControlState)
    requires Sane(state) && Near(at) && state.OnTouch.Grip == Grip.OnCue && hold == state.OnTouch.(Moved := hold.Moved)
    ensures Sane(result)
  {
    (if IsFree(state.OnPull) then state.(OnTouch := NoHold(), Pulled := true, OnPull := hold.(Grip := Grip.Pull, Pull := 0), Pull := PullTo(hold, at, state.Cue)) else state.(OnTouch := hold.(Grip := Grip.Tap)))
  }

  function TurnFrom(state: ControlState, hold: Hold, at: Vec): (result: ControlState)
    requires Sane(state) && Near(at) && state.OnTouch.Grip == Grip.OnCue && hold == state.OnTouch.(Moved := hold.Moved)
    ensures Sane(result)
  {
    CueWithin(state.Cue);
    (if IsFree(state.OnAim) then TurnWith(StartTurning(state.(OnTouch := NoHold()), hold.(Grip := Grip.Turn, Was := state.Cue)), Vectors.Less(at, state.Place)) else state.(OnTouch := hold.(Grip := Grip.Tap)))
  }

  function Release(state: ControlState, lineup: Lineup, balls: Balls, hand: int32): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls)
    ensures Sane(result.0)
  {
    if Has(state.OnAim, hand) then
      Tap(state.(OnAim := NoHold()), lineup, balls, state.OnAim)
    else
      if Has(state.OnPull, hand) then
        (if (state.OnPull.Finger && (state.Pull < LeastPull)) then (Back(state), Nothing()) else Strike(state, balls))
      else
        if Has(state.OnMark, hand) then
          (state.(OnMark := NoHold()), Nothing())
        else
          if Has(state.OnBall, hand) then
            PutDown(state, lineup, balls)
          else
            (if Has(state.OnTouch, hand) then Tap(state.(OnTouch := NoHold()), lineup, balls, state.OnTouch) else (state, Nothing()))
  }

  function Tap(state: ControlState, lineup: Lineup, balls: Balls, hold: Hold): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall
    ensures Sane(result.0)
  {
    if hold.Moved then
      (state, Nothing())
    else
      (if MayPutCueOn(state, lineup, balls, hold.Ball) then (Laid(state, lineup, balls, hold.Ball), Nothing()) else (state, Call(state, lineup, hold.Pocket)))
  }

  function PutDown(state: ControlState, lineup: Lineup, balls: Balls): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls) && state.OnBall.Grip != Grip.None
    ensures Sane(result.0)
  {
    if (((!(state.OnBall.Moved) || (state.CarriedAt == state.OnBall.Was)) || !(BallSet.Has(lineup.Movable, state.Carried))) || !(Placing.IsAllowed(balls, state.Carried, state.CarriedAt, lineup.BehindLine))) then
      (state.(Carried := NoBall, OnBall := NoHold()), Nothing())
    else
      (state.(Stage := ControlStage.Placed, OnBall := NoHold()), Nothing().(Kind := SentKind.PlaceBall, Shot := state.Shot, Ball := state.Carried, At := state.CarriedAt))
  }

  function TakeAway(state: ControlState, hand: int32): (result: ControlState)
    requires Sane(state)
    ensures Sane(result)
  {
    if Has(state.OnAim, hand) then
      state.(OnAim := NoHold(), Cue := state.OnAim.Was)
    else
      if Has(state.OnPull, hand) then
        Back(state)
      else
        if Has(state.OnMark, hand) then
          state.(OnMark := NoHold(), Mark := state.OnMark.Was)
        else
          if Has(state.OnBall, hand) then
            state.(OnBall := NoHold(), Carried := NoBall)
          else
            (if Has(state.OnTouch, hand) then state.(OnTouch := NoHold()) else state)
  }

  function KeyDown(state: ControlState, balls: Balls, input: Input): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls)
    ensures Sane(result.0)
  {
    var key := ControlKey_ToInt(input.Key);
    var repeats := (key in state.Down);
    var next := state.(Down := (state.Down + {key}));
    if ((((state.Stage != ControlStage.Aiming) || (state.Carried != NoBall)) || (state.Ball == NoBall)) || (key in state.Stale)) then
      (next, Nothing())
    else
      (if (input.Key == ControlKey.Left || input.Key == ControlKey.Right) then ((if repeats then next else (if state.Pulled then Back(next) else StartKey(next, input))), Nothing()) else if input.Key == ControlKey.Up then (PushOn(next), Nothing()) else if input.Key == ControlKey.Down then (PullOn(next), Nothing()) else if input.Key == ControlKey.Shoot then (if ((repeats || !(state.Pulled)) || (state.Pull == 0)) then (next, Nothing()) else Strike(next, balls)) else (Back(next), Nothing()))
  }

  function PullOn(state: ControlState): (result: ControlState)
    requires Sane(state) && CueLies(state)
    ensures Sane(result)
  {
    (if (Add32(state.Pull, 65536) < 7864320) then state.(Pulled := true, Pull := Fix.Least(Add32(state.Pull, KeyPull), 7864320)) else state)
  }

  function PushOn(state: ControlState): (result: ControlState)
    requires Sane(state) && CueLies(state)
    ensures Sane(result)
  {
    (if !(state.Pulled) then state else (if (state.Pull <= KeyPull) then Back(state) else state.(Pull := Sub32(state.Pull, KeyPull))))
  }

  function StartKey(state: ControlState, input: Input): (result: ControlState)
    requires Sane(state) && CueLies(state)
    ensures Sane(result)
  {
    var way := (if (input.Key == ControlKey.Left) then (-1) else 1);
    state.(Turning := way, Fast := input.Fast, Since := (if (input.Now > 0) then input.Now else 0), Cue := TurnedBy(state.Cue, way, Angle(input.Speed, 0, input.Fast)))
  }

  function KeyUp(state: ControlState, key: int32): (result: ControlState)
    requires Sane(state)
    ensures Sane(result)
  {
    state.(Down := (state.Down - {key}), Stale := (state.Stale - {key}), Turning := (if ((((key == 0) && (state.Turning < 0))) || (((key == 1) && (state.Turning > 0)))) then 0 else state.Turning))
  }

  function Tick(state: ControlState, input: Input): (result: ControlState)
    requires Sane(state)
    ensures Sane(result)
  {
    (if (((((state.Turning == 0) || state.Pulled) || (state.Carried != NoBall)) || (input.Now < state.Since)) || (Sub64(input.Now, state.Since) < RepeatAfter)) then state else state.(Cue := TurnedBy(state.Cue, state.Turning, Angle(input.Speed, Sub64(input.Now, state.Since), state.Fast))))
  }

  function Back(state: ControlState): (result: ControlState)
    requires Sane(state)
    ensures Sane(result)
  {
    state.(Pull := 0, Pulled := false, OnPull := NoHold(), Turning := 0)
  }

  function BackUnlessHeld(state: ControlState): (result: ControlState)
    requires Sane(state)
    ensures Sane(result)
  {
    (if (state.Pulled && IsFree(state.OnPull)) then Back(state) else state)
  }

  function StartTurning(state: ControlState, hold: Hold): (result: ControlState)
    requires Sane(state) && CueLies(state) && state.OnAim.Grip == Grip.None && hold.Grip == Grip.Turn && SoundHold(hold) && hold.Was == state.Cue && !IsBusy(state, hold.Hand)
    ensures Sane(result)
  {
    BackUnlessHeld(state).(OnAim := hold.(Last := Vectors.Less(hold.From, state.Place)))
  }

  function TurnWith(state: ControlState, way: Vec): (result: ControlState)
    requires Sane(state) && state.OnAim.Grip == Grip.Turn && NearBall(way)
    ensures Sane(result)
  {
    (if (Vectors.Length(way) < SteadyDistance) then state else state.(Cue := Swept(state.Cue, state.OnAim.Last, way), OnAim := state.OnAim.(Last := way)))
  }

  function Strike(state: ControlState, balls: Balls): (result: (ControlState, Sent))
    requires Sane(state) && Ready(balls) && CueLies(state)
    ensures Sane(result.0)
  {
    var tip := TipOf(state.Cue, state.Pull);
    if !(Aiming.IsPulled(tip)) then
      (Back(state), Nothing())
    else
      (LetGo(state).(Stage := ControlStage.Struck), Nothing().(Kind := SentKind.Strike, Shot := state.Shot, Ball := state.Ball, At := tip, Spin := SpinOf(state.Mark), Hint := Aiming.Ahead(balls, state.Ball, tip).Ball))
  }

  function Nothing(): (result: Sent)
  {
    Sent(SentKind.Nothing, 0, 0, Vec(0, 0), Vec(0, 0), NoBall, NoBall, NoView())
  }

  function Call(state: ControlState, lineup: Lineup, pocket: int32): (result: Sent)
  {
    (if ((lineup.Calls && (pocket >= 0)) && (pocket < 6)) then Nothing().(Kind := SentKind.CallPocket, Shot := state.Shot, Pocket := pocket) else Nothing())
  }

  function Tell(state: ControlState): (result: (ControlState, Sent))
    requires Sane(state)
    ensures Sane(result.0)
  {
    (if ((state.Stage != ControlStage.Aiming) || (ViewOf(state) == state.Told)) then (state, Nothing()) else (state.(Told := ViewOf(state)), Nothing().(Kind := SentKind.Show, Shot := state.Shot, View := ViewOf(state))))
  }

  function ViewOf(state: ControlState): (result: CueView)
  {
    CueView(state.Shot, state.Ball, state.Cue, state.Pull, state.Mark)
  }

  function FirstView(lineup: Lineup, balls: Balls, last: int32): (result: CueView)
    requires Ready(balls) && NoBall <= last < Table.Count
  {
    var ball := BallToStrike(last, lineup, balls);
    CueView(lineup.Shot, ball, (if (ball == NoBall) then Vec((-9830400), 0) else FirstCue(lineup, balls, ball)), 0, Vec(0, 0))
  }

  function Heard(now: CueView, told: CueView): (result: CueView)
  {
    (if (told.Shot == now.Shot) then told else now)
  }

  function CueAlong(x: int64, y: int64, otherwise: Vec): (result: Vec)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000) && IsCue(otherwise)
    ensures IsCue(result)
  {
    if ((x == 0) && (y == 0)) then
      otherwise
    else
      (if ((Abs(x) < 524288) && (Abs(y) < 524288)) then CueOf(Mul64(x, 1024), Mul64(y, 1024)) else CueOf(x, y))
  }

  function CueOf(x: int64, y: int64): (result: Vec)
    requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000) && (Size(x) >= 1024 || Size(y) >= 1024)
    ensures IsCue(result)
  {
    ProductWithin(x, x, 0x4000_0000, 0x4000_0000);
    ProductWithin(y, y, 0x4000_0000, 0x4000_0000);
    SquareMono(1024, if Size(x) >= 1024 then Size(x) else Size(y));
    var length := Fix.WholeRoot(Add64(Mul64(x, x), Mul64(y, y)));
    LongEnough(x, y, length);
    BroughtTo150(x, y, length);
    Vec(To32((Div64(Mul64(x, CueLength), length))), To32((Div64(Mul64(y, CueLength), length))))
  }

  lemma LongEnough(x: int, y: int, length: int) requires IsRoot(length, x * x + y * y) && (Size(x) >= 1024 || Size(y) >= 1024) ensures length >= 1024 { assert Size(x) * Size(x) == x * x && Size(y) * Size(y) == y * y; if length < 1024 { SquareMono(length + 1, 1024); if Size(x) >= 1024 { SquareMono(1024, Size(x)); } else { SquareMono(1024, Size(y)); } assert false; } }

  lemma CueWithin(v: Vec) requires IsCue(v) ensures Within(v.X, 151 * Unit) && Within(v.Y, 151 * Unit) { SideWithin(v.X, v.Y, 151 * Unit); SideWithin(v.Y, v.X, 151 * Unit); }

  function Abs(value: int64): (result: int64)
    requires value > -0x8000_0000_0000_0000
    ensures result == Size(value)
  {
    (if (value < 0) then Neg64(value) else value)
  }

  function Dot(vector: Vec, other: Vec): (result: int64)
    requires Within(vector.X, 0x4000_0000) && Within(vector.Y, 0x4000_0000) && Within(other.X, 0x4000_0000) && Within(other.Y, 0x4000_0000)
    ensures Within(result, 0x2000_0000_0000_0000) && result == vector.X * other.X + vector.Y * other.Y
  {
    ProductWithin(vector.X, other.X, 0x4000_0000, 0x4000_0000);
    ProductWithin(vector.Y, other.Y, 0x4000_0000, 0x4000_0000);
    Add64(Mul64((vector.X), other.X), Mul64((vector.Y), other.Y))
  }

  function Cross(vector: Vec, other: Vec): (result: int64)
    requires Within(vector.X, 0x4000_0000) && Within(vector.Y, 0x4000_0000) && Within(other.X, 0x4000_0000) && Within(other.Y, 0x4000_0000)
    ensures Within(result, 0x2000_0000_0000_0000) && result == vector.X * other.Y - vector.Y * other.X
  {
    ProductWithin(vector.X, other.Y, 0x4000_0000, 0x4000_0000);
    ProductWithin(vector.Y, other.X, 0x4000_0000, 0x4000_0000);
    Sub64(Mul64((vector.X), other.Y), Mul64((vector.Y), other.X))
  }

  lemma BothCues(first: Vec, second: Vec) requires IsCue(first) && IsCue(second) ensures Within(first.X, 151 * Unit) && Within(first.Y, 151 * Unit) && Within(second.X, 151 * Unit) && Within(second.Y, 151 * Unit) && Within(Dot(first, second), 2 * (151 * Unit) * (151 * Unit)) && Within(Cross(first, second), 2 * (151 * Unit) * (151 * Unit)) { CueWithin(first); CueWithin(second); ProductWithin(first.X, second.X, 151 * Unit, 151 * Unit); ProductWithin(first.Y, second.Y, 151 * Unit, 151 * Unit); ProductWithin(first.X, second.Y, 151 * Unit, 151 * Unit); ProductWithin(first.Y, second.X, 151 * Unit, 151 * Unit); }

  function Swept(cue: Vec, from: Vec, to: Vec): (result: Vec)
    requires IsCue(cue) && NearBall(from) && NearBall(to)
    ensures IsCue(result)
  {
    var first := CueAlong(from.X, from.Y, Vec(CueLength, 0));
    var second := CueAlong(to.X, to.Y, Vec(CueLength, 0));
    BothCues(first, second);
    Turned(cue, Vec(To32(((Dot(first, second) / 262144))), To32(((Cross(first, second) / 262144)))))
  }

  function Turned(cue: Vec, turn: Vec): (result: Vec)
    requires IsCue(cue) && Within(turn.X, 0x4800_0000) && Within(turn.Y, 0x4800_0000)
    ensures IsCue(result)
  {
    CueWithin(cue);
    ProductWithin(cue.X, turn.X, 151 * Unit, 0x4800_0000);
    ProductWithin(cue.Y, turn.Y, 151 * Unit, 0x4800_0000);
    ProductWithin(cue.X, turn.Y, 151 * Unit, 0x4800_0000);
    ProductWithin(cue.Y, turn.X, 151 * Unit, 0x4800_0000);
    CueAlong(((Sub64(Mul64((cue.X), turn.X), Mul64((cue.Y), turn.Y))) / 67108864), ((Add64(Mul64((cue.X), turn.Y), Mul64((cue.Y), turn.X))) / 67108864), cue)
  }

  function TurnedBy(cue: Vec, way: int32, angle: int64): (result: Vec)
    requires IsCue(cue) && (way == 1 || way == -1) && 0 <= angle <= MostAngle
    ensures IsCue(result)
  {
    Turned(cue, Vec(To32((Add64(Cosine(angle), 71582788))), To32((Mul64(way, Sine(angle))))))
  }

  const MostAngle: int64 := 751619276

  function Angle(speed: TurnSpeed, held: int64, fast: bool): (result: int64)
    requires 0 <= held
    ensures 0 <= result <= MostAngle
  {
    var tap := Fix.Most(1, Fix.Least(speed.Tap, 40));
    var most := Fix.Most(tap, Fix.Least(speed.Most, 140));
    var units := Units(tap, most, Faster(held, Fix.Most(0, Fix.Least(speed.Delay, 3000)), Fix.Most(100, Fix.Least(speed.Ramp, 5000))));
    ((Div64(Mul64(Mul64(units, ((if fast then 20 else 1))), 268435456), 1000)) / 1048576)
  }

  function Units(tap: int32, most: int32, part: int64): (result: int64)
    requires 1 <= tap <= most <= 140 && 0 <= part <= 0x10_0000
    ensures 0 <= result <= 140 * 0x10_0000
  {
    ProductWithin(most - tap, part, most - tap, 0x10_0000);
    SignOfProduct(most - tap, part);
    Add64(Mul64(tap, 1048576), Mul64((Sub32(most, tap)), part))
  }

  function Faster(held: int64, delay: int32, ramp: int32): (result: int64)
    requires 0 <= held && 0 <= delay <= 3000 && 100 <= ramp <= 5000
    ensures 0 <= result <= 0x10_0000
  {
    if (held <= delay) then
      0
    else
      if (Sub64(held, delay) >= ramp) then
        1048576
      else
        CutWithin((held - delay) * 0x10_0000, ramp, 0x10_0000);
        CutBounds((held - delay) * 0x10_0000, ramp);
        Div64(Mul64((Sub64(held, delay)), 1048576), ramp)
  }

  function Sine(angle: int64): (result: int64)
    requires 0 <= angle <= MostAngle
    ensures 0 <= result <= 0x3000_0000
  {
    ProductWithin(angle, angle, MostAngle, MostAngle);
    SignOfProduct(angle, angle);
    var square := (Mul64(angle, angle) / 1073741824);
    var series := Rest(square, 6, Rest(square, 20, Rest(square, 42, 1073741824)));
    ProductWithin(angle, series, MostAngle, 0x4000_0000);
    SignOfProduct(angle, series);
    (Mul64(angle, series) / 1073741824)
  }

  function Cosine(angle: int64): (result: int64)
    requires 0 <= angle <= MostAngle
    ensures 0 <= result <= 0x4000_0000
  {
    ProductWithin(angle, angle, MostAngle, MostAngle);
    SignOfProduct(angle, angle);
    var square := (Mul64(angle, angle) / 1073741824);
    Rest(square, 2, Rest(square, 12, Rest(square, 30, Rest(square, 56, 1073741824))))
  }

  function Rest(square: int64, part: int32, rest: int64): (result: int64)
    requires 0 <= square <= 0x2000_0000 && 2 <= part <= 56 && 0 <= rest <= 0x4000_0000
    ensures 0 <= result <= 0x4000_0000
  {
    SeriesStep(square, part, rest);
    Sub64(1073741824, Div64(((Mul64(square, rest) / 1073741824)), part))
  }

  function PullTo(hold: Hold, at: Vec, cue: Vec): (result: int32)
    requires IsCue(cue) && Near(at) && Near(hold.From)
    ensures 0 <= result <= Aiming.FullPull
  {
    CueWithin(cue);
    var along := Div64(Dot(Vectors.Less(at, hold.From), cue), CueLength);
    Clamped((if hold.Finger then Div64(Mul64(along, 5), 4) else along))
  }

  function BarPull(hold: Hold, at: Vec): (result: int32)
    requires Near(at) && Near(hold.From) && 0 <= hold.Pull <= Aiming.FullPull
    ensures 0 <= result <= Aiming.FullPull
  {
    Clamped(Add64(hold.Pull, Div64(Mul64((Sub64((at.Y), hold.From.Y)), 12), 11)))
  }

  function Clamped(pull: int64): (result: int32)
    ensures 0 <= result <= Aiming.FullPull
  {
    (if (pull <= 0) then 0 else (if (pull >= 7864320) then 7864320 else To32(pull)))
  }

  function Carry(hold: Hold, at: Vec, behindLine: bool): (result: Vec)
    requires Near(at) && Near(hold.From) && Near(hold.Was)
    ensures Within(result.X, 0x3000_0000) && Within(result.Y, 0x3000_0000)
  {
    var x := Add32(hold.Was.X, (Sub32(at.X, hold.From.X)));
    var y := Add32(hold.Was.Y, (Sub32(at.Y, hold.From.Y)));
    Vec((if behindLine then Fix.Least(x, 10092543) else x), y)
  }

  function Doubled(at: Vec): (result: Vec)
    requires Near(at)
    ensures NearMark(result)
  {
    Vec(Mul32(((at.X / 65536)), 2), Mul32(((at.Y / 65536)), 2))
  }

  function HalfWay(hold: Hold, at: Vec): (result: Vec)
    requires Near(at) && Near(hold.From) && IsMark(hold.Was)
    ensures NearMark(result)
  {
    Vec(Sub32(Add32(hold.Was.X, ((at.X / 65536))), ((hold.From.X / 65536))), Sub32(Add32(hold.Was.Y, ((at.Y / 65536))), ((hold.From.Y / 65536))))
  }

  ghost predicate NearMark(v: Vec) { Within(v.X, 0x4000) && Within(v.Y, 0x4000) }

  lemma InReach(mark: Vec, square: int) requires NearMark(mark) && square == mark.X * mark.X + mark.Y * mark.Y && square <= 0x2000_0000 ensures square > 676 ==> IsMark(Vec(AtEdge(mark.X, square, 13), AtEdge(mark.Y, square, 13))) ensures square <= 676 ==> IsMark(mark) { if square > 676 { WithinReach(AtEdge(mark.X, square, 13), AtEdge(mark.Y, square, 13), mark.X, mark.Y, square, 676); } else { SideWithin(mark.X, mark.Y, 26); SideWithin(mark.Y, mark.X, 26); } }

  function Reached(mark: Vec): (result: Vec)
    requires NearMark(mark)
    ensures IsMark(result)
  {
    ProductWithin(mark.X, mark.X, 0x4000, 0x4000);
    ProductWithin(mark.Y, mark.Y, 0x4000, 0x4000);
    var square := Add32(Mul32(mark.X, mark.X), Mul32(mark.Y, mark.Y));
    InReach(mark, square);
    (if (square <= 676) then mark else Vec(AtEdge(mark.X, square, 13), AtEdge(mark.Y, square, 13)))
  }

  function AtEdge(part: int32, square: int64, most: int32): (result: int32)
    requires Within(part, 0x4000) && Reach * Reach < square <= 0x2000_0000 && 0 <= most <= Reach / 2
    ensures Size(result) <= 2 * most && result * result * square <= Reach * Reach * part * part
    decreases most
  {
    ProductWithin(part, part, 0x4000, 0x4000);
    SquareMono(most, 13);
    ProductWithin(4 * most * most, square, 676, 0x2000_0000);
    assert Reach * Reach * part * part == Reach * Reach * (part * part) && part * part >= 0;
    assert 4 * most * most == 4 * (most * most) && (2 * most) * (2 * most) == 4 * most * most && (-2 * most) * (-2 * most) == 4 * most * most;
    (if (most == 0) then 0 else (if (Mul64(Mul64(Mul64(4, most), most), square) <= Mul64(Mul64(676, part), part)) then ((if (part < 0) then Mul32((-2), most) else Mul32(2, most))) else AtEdge(part, square, Sub32(most, 1))))
  }

  lemma AtLeastOne(cue: Vec, length: int) requires IsCue(cue) && IsRoot(length, cue.X * cue.X + cue.Y * cue.Y) ensures length >= 1 { if length < 1 { SquareMono(length + 1, 149 * Unit); } }

  function TipOf(cue: Vec, pull: int32): (result: Vec)
    requires IsCue(cue) && 0 <= pull <= Aiming.FullPull
    ensures Within(result.X, TipGap + pull) && Within(result.Y, TipGap + pull)
  {
    CueWithin(cue);
    AtLeastOne(cue, Fix.WholeRoot(Dot(cue, cue)));
    OutAlong(cue, Add32(TipGap, pull), Fix.WholeRoot(Dot(cue, cue)))
  }

  function OutAlong(cue: Vec, far: int32, length: int64): (result: Vec)
    requires 1 <= length && IsRoot(length, cue.X * cue.X + cue.Y * cue.Y) && 0 <= far <= 130 * Unit
    ensures Within(result.X, far) && Within(result.Y, far)
  {
    Vec(SideOf(cue.X, cue.Y, far, length), SideOf(cue.Y, cue.X, far, length))
  }

  function SideOf(side: int32, other: int32, far: int32, length: int64): (result: int32)
    requires 1 <= length && IsRoot(length, side * side + other * other) && 0 <= far <= 130 * Unit
    ensures Within(result, far)
  {
    ProductWithin(side, far, 0x8000_0000, 130 * Unit);
    AlongIt(side, other, length, far);
    To32((Div64(Mul64((side), far), length)))
  }

  lemma Quarter(part: int32) requires Within(part, Reach) ensures var step := Div32(part, 4); -6 <= step <= 6 && 16 * (step * step) <= part * part { var step := Div32(part, 4); if part < 0 { assert 0 <= -4 * step <= -part; SquareMono(-4 * step, -part); assert (-4 * step) * (-4 * step) == 16 * (step * step); assert (-part) * (-part) == part * part; } else { assert 0 <= 4 * step <= part; SquareMono(4 * step, part); assert (4 * step) * (4 * step) == 16 * (step * step); } }

  lemma WholeStep(step: int32) requires -6 <= step <= 6 ensures Mul32(step, 65536) == step * 65536 && step * 65536 / 65536 == step && Mul32(step, step) == step * step && 0 <= step * step <= 36 {}

  function SpinOf(mark: Vec): (result: Vec)
    requires IsMark(mark)
    ensures Aiming.IsSpin(result)
  {
    Quarter(mark.X);
    Quarter(mark.Y);
    WholeStep(Div32(mark.X, 4));
    WholeStep(Div32(mark.Y, 4));
    Vec(Mul32((Div32(mark.X, 4)), 65536), Mul32((Div32(mark.Y, 4)), 65536))
  }
}

module Racks {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Table
  import WholeShot

  function EightX(place: int): int32
    requires 0 <= place < 16
  {
    if place < 8 then
      if place < 4 then
        if place < 2 then
          if place < 1 then
            154
          else
            393
        else
          if place < 3 then
            412
          else
            412
      else
        if place < 6 then
          if place < 5 then
            431
          else
            431
        else
          if place < 7 then
            431
          else
            450
    else
      if place < 12 then
        if place < 10 then
          if place < 9 then
            450
          else
            450
        else
          if place < 11 then
            450
          else
            469
      else
        if place < 14 then
          if place < 13 then
            469
          else
            469
        else
          if place < 15 then
            469
          else
            469
  }

  function EightY(place: int): int32
    requires 0 <= place < 16
  {
    if place < 8 then
      if place < 4 then
        if place < 2 then
          if place < 1 then
            148
          else
            149
        else
          if place < 3 then
            160
          else
            138
      else
        if place < 6 then
          if place < 5 then
            126
          else
            172
        else
          if place < 7 then
            149
          else
            137
    else
      if place < 12 then
        if place < 10 then
          if place < 9 then
            161
          else
            115
        else
          if place < 11 then
            183
          else
            126
      else
        if place < 14 then
          if place < 13 then
            172
          else
            103
        else
          if place < 15 then
            195
          else
            149
  }

  function NineX(place: int): int32
    requires 0 <= place < 10
  {
    if place < 5 then
      if place < 2 then
        if place < 1 then
          154
        else
          393
      else
        if place < 3 then
          412
        else
          if place < 4 then
            412
          else
            431
    else
      if place < 7 then
        if place < 6 then
          469
        else
          431
      else
        if place < 8 then
          450
        else
          if place < 9 then
            450
          else
            431
  }

  function NineY(place: int): int32
    requires 0 <= place < 10
  {
    if place < 5 then
      if place < 2 then
        if place < 1 then
          148
        else
          149
      else
        if place < 3 then
          160
        else
          if place < 4 then
            138
          else
            126
    else
      if place < 7 then
        if place < 6 then
          149
        else
          172
      else
        if place < 8 then
          137
        else
          if place < 9 then
            161
          else
            149
  }

  const OffSpot: int32 := 6554

  function EightBall_Loop1(balls: Balls, from: int32, ball: int32): (result: Balls)
    requires 0 <= ball <= Table.Count
    ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < ball then balls[i] else WholeShot.Resting(EightSpot(i))
    decreases Table.Count - ball
  {
    if (ball < 16) then
      var balls := balls[ball := WholeShot.Resting(EightSpot(ball))];
      var ball := Add32(ball, 1);
      EightBall_Loop1(balls, from, ball)
    else
      balls
  }

  ghost predicate IsOrder(spots: Numbers) { spots[0] == 0 && spots[1] == 1 && spots[9] == 9 && (forall i :: 0 <= i < 10 ==> 0 <= spots[i] <= 9) && (forall i, j :: 0 <= i < j < 10 ==> spots[i] != spots[j]) }

  ghost predicate AreDraws(draws: Numbers) { forall i :: 2 <= i < 9 ==> 0 <= draws[i] < 9 - i }

  ghost predicate AreOffSpot(off: Numbers) { off[0] == 0 && forall i :: 0 <= i < 10 ==> 0 <= off[i] < OffSpot }

  function EightBall(balls: Balls, from: int32): (result: Balls)
    requires 0 <= from <= Table.Count
    ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < from then balls[i] else WholeShot.Resting(EightSpot(i))
  {
    var ball := from;
    EightBall_Loop1(balls, from, ball)
  }

  function EightSpot(ball: int32): (result: Vec)
    requires 0 <= ball < Table.Count
  {
    Vec(Mul32(EightX(ball), 65536), Mul32(EightY(ball), 65536))
  }

  function NineBall_Loop1(balls: Balls, spots: Numbers, right: Numbers, down: Numbers, from: int32, ball: int32): (result: Balls)
    requires 0 <= ball <= Table.Count && IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
    ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < ball then balls[i] else NineBallAt(i, spots, right, down)
    decreases Table.Count - ball
  {
    if (ball < 16) then
      var balls := balls[ball := NineBallAt(ball, spots, right, down)];
      var ball := Add32(ball, 1);
      NineBall_Loop1(balls, spots, right, down, from, ball)
    else
      balls
  }

  function NineBall(balls: Balls, spots: Numbers, right: Numbers, down: Numbers, from: int32): (result: Balls)
    requires 0 <= from <= Table.Count && IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
    ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < from then balls[i] else NineBallAt(i, spots, right, down)
  {
    var ball := from;
    NineBall_Loop1(balls, spots, right, down, from, ball)
  }

  function NineBallAt(ball: int32, spots: Numbers, right: Numbers, down: Numbers): (result: Ball)
    requires 0 <= ball < Table.Count && IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
  {
    (if (ball >= 10) then WholeShot.Resting(Vec(0, 0)).(Pocket := 6) else WholeShot.Resting(Vec(Add32((Mul32(NineX(spots[ball]), 65536)), right[ball]), Add32((Mul32(NineY(spots[ball]), 65536)), down[ball]))))
  }

  function InOrder_Loop1(spots: Numbers, ball: int32): (result: Numbers)
    requires 0 <= ball <= 10 && forall i :: 0 <= i < ball ==> spots[i] == i
    ensures forall i :: 0 <= i < 10 ==> result[i] == i
    decreases 10 - ball
  {
    if (ball < 10) then
      var spots := spots[ball := ball];
      var ball := Add32(ball, 1);
      InOrder_Loop1(spots, ball)
    else
      spots
  }

  function InOrder(): (result: Numbers)
    ensures IsOrder(result) && forall i :: 0 <= i < 10 ==> result[i] == i
  {
    var spots := seq(10, _ => 0);
    var ball := 0;
    InOrder_Loop1(spots, ball)
  }

  function Shuffled(spots: Numbers, draws: Numbers, from: int32): (result: Numbers)
    requires IsOrder(spots) && AreDraws(draws) && 2 <= from <= 9
    ensures IsOrder(result)
    decreases 9 - from
  {
    if (from == 9) then
      spots
    else
      Shuffled(Swapped(spots, from, Add32(from, draws[from])), draws, Add32(from, 1))
  }

  function Swapped(spots: Numbers, one: int32, other: int32): (result: Numbers)
    requires IsOrder(spots) && 2 <= one <= other <= 8
    ensures IsOrder(result) && result[one] == spots[other] && result[other] == spots[one] && forall i :: 0 <= i < 10 && i != one && i != other ==> result[i] == spots[i]
  {
    var first := spots[one];
    var spots := spots[one := spots[other]];
    var spots := spots[other := first];
    spots
  }
}

module TablePlay {
  import opened CSharp
  import opened Arithmetic
  import opened KernelTypes
  import Aiming
  import BallSet
  import BetweenShots
  import Placing
  import PoolRules
  import Racks
  import Reports
  import RoomRules
  import Strike
  import Table
  import TableArea
  import TableRules
  import WholeShot

  ghost predicate AreDraws(draws: Draws) { Racks.AreDraws(draws.Order) && Racks.AreOffSpot(draws.Right) && Racks.AreOffSpot(draws.Down) && 1 <= draws.Power <= Unit }

  ghost predicate IsDeal(deal: Deal) { Racks.IsOrder(deal.Spots) && Racks.AreOffSpot(deal.Right) && Racks.AreOffSpot(deal.Down) && 1 <= deal.Power <= Unit }

  ghost predicate IsStroke(stroke: Stroke) { 0 <= stroke.Boost.Factor <= 3 * Unit && Reports.Sound(stroke.Report) && 0 <= stroke.Struck < Table.Count && 0 <= stroke.Tick < WholeShot.MostTicks }

  ghost predicate Fine(game: RulesState, balls: TableBalls) { WholeShot.Legal(balls.Balls) && WholeShot.Legal(balls.Racked) && IsDeal(balls.Deal) && IsStroke(balls.Stroke) && (game.Phase == RulesPhase.Aiming || game.Phase == RulesPhase.ChoosingGroup ==> WholeShot.AllStill(balls.Balls)) }

  ghost predicate {:opaque} Shown() { RacksAreLegal() && AlwaysRoom() && StrikesAreLegal() }

  ghost predicate RacksAreLegal() { forall kind: GameKind, deal: Deal :: IsDeal(deal) ==> WholeShot.Legal(Rack(kind, deal)) && WholeShot.AllStill(Rack(kind, deal)) }

  ghost predicate AlwaysRoom() { (forall balls: Balls :: WholeShot.Legal(balls) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces)) && (forall balls: Balls, back: bv32 :: WholeShot.Legal(balls) ==> Placing.HasRoom(BetweenShots.NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces)) }

  ghost predicate StrikesAreLegal() { (forall aim: Aim, boosted: bool :: Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) ==> Strike.IsLegal(Pulled(aim.Tip, boosted), aim.Offset)) && (forall aim: Aim, boosted: bool, varies: bool, power: int32 :: Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) && 1 <= power <= Unit ==> Strike.IsLegal(TipOf(aim, boosted, varies, power), aim.Offset)) }

  lemma ALegalStrike(aim: Aim, boosted: bool, varies: bool, power: int32) requires Shown() && Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) && 1 <= power <= Unit ensures Strike.IsLegal(Pulled(aim.Tip, boosted), aim.Offset) && Strike.IsLegal(TipOf(aim, boosted, varies, power), aim.Offset) { reveal Shown(); hide Strike.IsLegal, TipOf, Pulled, Aiming.IsPulled, Aiming.IsSpin; }

  lemma ALegalReturn(balls: Balls, back: bv32) requires Shown() && WholeShot.Legal(balls) ensures BallSet.Has(back, PoolRules.NineBall) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces) ensures BallSet.Has(back, PoolRules.CueBall) ==> Placing.HasRoom(BetweenShots.NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces) ensures WholeShot.AllStill(balls) ==> WholeShot.AllStill(BetweenShots.PutBack(balls, back)) { reveal Shown(); hide Placing.HasRoom, Placing.FreePlace, Table.AllSane, Table.AllApart; }

  ghost predicate Waits(game: RulesState) { game.Phase == RulesPhase.Aiming || game.Phase == RulesPhase.ChoosingGroup }

  lemma TimeOnly(table: TableState, now: int64) requires TableRules.Sane(table) && table.Now <= now <= TableRules.LastTime && table.Now < TableRules.Due(table) ensures var after := TableRules.Advance(table, now); (Waits(after.Game) ==> Waits(table.Game)) && (after.Game.Phase == RulesPhase.Moving ==> after.Game == table.Game) { OneByOne(table, now); }

  lemma OnlyPassed(table: TableState, now: int64) requires TableRules.Sane(table) && table.Now <= now <= TableRules.LastTime ensures TableRules.Pass(table, now).Game == table.Game {}

  lemma ThenElapsed(table: TableState) requires TableRules.Sane(table) && TableRules.Due(table) == table.Now ensures var after := TableRules.Elapse(table); (Waits(after.Game) ==> Waits(table.Game)) && (after.Game.Phase == RulesPhase.Moving ==> after.Game == table.Game) { if table.Game.Phase == RulesPhase.Confirming || TableRules.GivenUp(table) <= table.Now { Ended(table, PoolRules.Cancel(table.Game)); } hide TableRules.End, TableRules.Sane, TableRules.Due, TableRules.GivenUp; }

  lemma OneByOne(table: TableState, now: int64) requires TableRules.Sane(table) && table.Now <= now <= TableRules.LastTime && table.Now < TableRules.Due(table) ensures var after := TableRules.Advance_Loop1(table, now); (Waits(after.Game) ==> Waits(table.Game)) && (after.Game.Phase == RulesPhase.Moving ==> after.Game == table.Game) decreases if TableRules.Due(table) <= now then now - table.Since + 1 else 0 { hide TableRules.Pass, TableRules.Elapse, TableRules.Due; if TableRules.Due(table) <= now { var passed := TableRules.Pass(table, TableRules.Due(table)); OnlyPassed(table, TableRules.Due(table)); ThenElapsed(passed); OneByOne(TableRules.Elapse(passed), now); } else { OnlyPassed(table, now); } }

  lemma InARoom(room: RoomState, number: int32, now: int64) requires RoomRules.Sane(room, now) && number in room.Tables && room.Results < RoomRules.LastResult ensures var ready := RoomRules.Advance(room, number, now); number in ready.Tables ==> ready.Tables[number] == TableRules.Advance(room.Tables[number], now) && ready.Tables[number].Now == now {}

  lemma AtOnce(room: RoomState, number: int32, now: int64) requires RoomRules.Sane(room, now) && number in room.Tables && room.Results < RoomRules.LastResult && room.Tables[number].Now == now && !TableRules.IsClosed(room.Tables[number]) ensures RoomRules.Advance(room, number, now) == room { var t := room.Tables[number]; assert TableRules.Advance(t, now) == TableRules.Pass(t, now) == t; assert room.Tables[number := t] == room.Tables; }

  ghost predicate SameOrOver(table: TableState, after: TableState) { after.Settings == table.Settings && after.GameNumber == table.GameNumber && (after.Game == table.Game || after.Game.Phase == RulesPhase.Over) }

  ghost predicate Asks(table: TableState, command: TableCommand, facts: TableFacts) { TableRules.Sane(table) && table.Now < TableRules.Due(table) && command.Player != TableRules.Nobody && TableRules.WhyNot(table, command, facts) == Refusal.None }

  lemma Gone(table: TableState, player: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) ensures TableRules.TakeOff(table, player).Game == table.Game && SameOrOver(table, TableRules.TakeOff(table, player)) {}

  lemma Ended(table: TableState, game: RulesState) requires TableRules.Sane(table) && game.Phase == RulesPhase.Over ensures TableRules.End(table, game).Game == game && SameOrOver(table, TableRules.End(table, game)) { var ended := table.(Game := game, Last0 := table.Seat0.Owner, Last1 := table.Seat1.Owner, Seat0 := TableRules.Idle(table.Seat0.Sitter), Seat1 := TableRules.Idle(table.Seat1.Sitter)); if table.Seat0.ToLeave { Gone(ended, table.Seat0.Owner); } var first := if table.Seat0.ToLeave then TableRules.TakeOff(ended, table.Seat0.Owner) else ended; if table.Seat1.ToLeave { Gone(first, table.Seat1.Owner); } hide TableRules.TakeOff; }

  lemma StandingUp(table: TableState, seat: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) && seat in {0, 1} ensures SameOrOver(table, TableRules.Stand(table, seat)) { Ended(table, PoolRules.Cancel(table.Game)); hide TableRules.End, TableRules.Sane, TableRules.Due; }

  lemma GoingOff(table: TableState, player: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) && player != TableRules.Nobody ensures SameOrOver(table, TableRules.Leave(table, player)) { if TableRules.SeatOf(table, player) >= 0 { StandingUp(table, TableRules.SeatOf(table, player)); Gone(TableRules.Stand(table, TableRules.SeatOf(table, player)), player); } else { Gone(table, player); } hide TableRules.Stand, TableRules.TakeOff, TableRules.Sane, TableRules.Due; }

  lemma Booting(table: TableState, player: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) ensures SameOrOver(table, TableRules.Boot(table, player)) { var barred := table.(Invited := table.Invited - {player}, Barred := table.Barred + {player}, Told := if player in table.There then table.Told + {player} else table.Told, Unaware := if player !in table.There && player in table.Invited then table.Unaware + {player} else table.Unaware); Ended(barred, PoolRules.Cancel(table.Game)); var off := if table.Game.Phase == RulesPhase.Confirming && (table.Seat0.Owner == player || table.Seat1.Owner == player) then TableRules.End(barred, PoolRules.Cancel(table.Game)) else barred; Gone(TableRules.WithoutInvitation(off, player), player); hide TableRules.End, TableRules.TakeOff; }

  lemma Coming(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Come, TableCommandKind.Accept, TableCommandKind.Decline, TableCommandKind.Sit} ensures SameOrOver(table, TableRules.Do(table, command, facts)) {}

  lemma NoInvitationNeeded(table: TableState, player: int32) ensures SameOrOver(table, TableRules.WithoutInvitation(table, player)) {}

  lemma GettingUp(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind == TableCommandKind.Stand ensures SameOrOver(table, TableRules.Do(table, command, facts)) { hide *; reveal Asks, TableRules.Do, TableRules.WhyNot, TableRules.WhyNotPlay; var seat := TableRules.SeatOf(table, command.Player); assert seat in {0, 1} by { reveal TableRules.SeatOf; } StandingUp(table, seat); }

  lemma WalkingOut(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Leave, TableCommandKind.LeaveRoom} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { hide *; reveal Asks, TableRules.Do, TableRules.WhyNot; if command.Player in table.There { GoingOff(table, command.Player); } NoInvitationNeeded(table, command.Player); NoInvitationNeeded(TableRules.Leave(table, command.Player), command.Player); reveal SameOrOver; }

  lemma Going(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Leave, TableCommandKind.LeaveRoom, TableCommandKind.Stand} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { if command.Kind == TableCommandKind.Stand { GettingUp(table, command, facts); } else { WalkingOut(table, command, facts); } hide *; }

  lemma Hosting(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.SetPrivacy, TableCommandKind.Invite, TableCommandKind.Boot} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { if command.Kind == TableCommandKind.Boot { Booting(table, command.Other); } hide TableRules.Boot, TableRules.Sane, TableRules.Due; }

  lemma {:isolate_assertions} OverAtOnce(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Resign, TableCommandKind.Agree, TableCommandKind.CancelAlone, TableCommandKind.Forfeit} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { var seat := TableRules.SeatOf(table, command.Player); Ended(table, PoolRules.Cancel(table.Game)); Ended(table, PoolRules.Resign(table.Game, seat)); Ended(table, PoolRules.Resign(table.Game, PoolRules.OtherSeat(seat))); hide TableRules.End, TableRules.Sane, TableRules.Due; }

  lemma {:isolate_assertions} Asking(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.AskToCancel, TableCommandKind.Refuse} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { hide TableRules.End, TableRules.Sane, TableRules.Due, TableRules.After, TableRules.WithoutRequest; }

  lemma Ending(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Resign, TableCommandKind.AskToCancel, TableCommandKind.Agree, TableCommandKind.Refuse, TableCommandKind.CancelAlone, TableCommandKind.Forfeit} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { if command.Kind == TableCommandKind.AskToCancel || command.Kind == TableCommandKind.Refuse { Asking(table, command, facts); } else { OverAtOnce(table, command, facts); } hide *; }

  lemma Moving(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Strike, TableCommandKind.PlaceBall} ensures table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && facts.Fits && (command.Kind == TableCommandKind.Strike ==> TableRules.Do(table, command, facts).Game.Phase == RulesPhase.Moving) {}

  lemma Choosing(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.CallPocket, TableCommandKind.ChooseGroup} ensures Waits(table.Game) {}

  lemma Starting(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Start, TableCommandKind.Confirm} ensures !TableRules.IsConfirmed(table) {}

  lemma ItsPhase(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) ensures var after := TableRules.Do(table, command, facts); (Waits(after.Game) ==> Waits(table.Game) || !TableRules.IsConfirmed(table) || command.Kind == TableCommandKind.Rerack) && (command.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving) && (command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall ==> table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && facts.Fits) { hide TableRules.Do, TableRules.WhyNot, TableRules.Sane, TableRules.Due; match command.Kind { case Come | Accept | Decline | Sit => Coming(table, command, facts); case Leave | LeaveRoom | Stand => Going(table, command, facts); case SetPrivacy | Invite | Boot => Hosting(table, command, facts); case Resign | AskToCancel | Agree | Refuse | CancelAlone | Forfeit => Ending(table, command, facts); case Strike | PlaceBall => Moving(table, command, facts); case CallPocket | ChooseGroup => Choosing(table, command, facts); case Start | Confirm => Starting(table, command, facts); case Rerack => } }

  lemma AcceptedPhase(table: TableState, command: TableCommand, facts: TableFacts) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) && command.Player != TableRules.Nobody ensures TableRules.WhyNot(table, command, facts) == Refusal.None ==> var after := TableRules.Do(table, command, facts); (Waits(after.Game) ==> Waits(table.Game) || !TableRules.IsConfirmed(table) || command.Kind == TableCommandKind.Rerack) && (command.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving) && (command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall ==> table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && facts.Fits) { if TableRules.WhyNot(table, command, facts) == Refusal.None { ItsPhase(table, command, facts); } }

  lemma ItsTable(ready: RoomState, number: int32, command: TableCommand, facts: TableFacts, now: int64) requires RoomRules.Sane(ready, now) && number in ready.Tables && ready.Results < RoomRules.LastResult - 1 && command.Player != TableRules.Nobody && ready.Tables[number].Now == now && !TableRules.IsClosed(ready.Tables[number]) ensures var done := RoomRules.Do(ready, number, command, facts, now); var table := ready.Tables[number]; done.1 == TableRules.WhyNot(table, command, facts) && (number in done.0.Tables ==> done.0.Tables[number] == if done.1 == Refusal.None then TableRules.Do(table, command, facts) else TableRules.Refuse(table, command, done.1)) { AtOnce(ready, number, now); hide TableRules.Do, TableRules.WhyNot, TableRules.Advance; }

  function Opened(settings: TableSettings): (result: TableBalls)
    requires Shown()
    ensures Fine(TableRules.NoGame(settings), result)
  {
    reveal Shown();
    Racked(settings.Kind, Deal(Racks.InOrder(), seq(10, _ => 0), seq(10, _ => 0), 1), Nothing())
  }

  function Racked(kind: GameKind, deal: Deal, stroke: Stroke): (result: TableBalls)
    requires Shown() && IsDeal(deal) && IsStroke(stroke)
    ensures result.Balls == Rack(kind, deal) && result.Racked == result.Balls && result.Deal == deal && result.Stroke == stroke
    ensures forall game: RulesState :: Fine(game, result)
  {
    reveal Shown();
    TableBalls(Rack(kind, deal), Rack(kind, deal), deal, stroke)
  }

  function Rack(kind: GameKind, deal: Deal): (result: Balls)
    requires IsDeal(deal)
  {
    var balls := seq(16, _ => Ball.Ball(Vec.Vec(0, 0), Motion.Motion(Vec.Vec(0, 0), Vec.Vec(0, 0), 0, false), Slide.Slide(0, 0, Vec.Vec(0, 0), Vec.Vec(0, 0), Vec.Vec(0, 0), Vec.Vec(0, 0)), 0));
    var balls :=
      if (kind == GameKind.NineBall) then
        var balls := Racks.NineBall(balls, deal.Spots, deal.Right, deal.Down, 0);
        balls
      else
        var balls := Racks.EightBall(balls, 0);
        balls;
    balls
  }

  function Nothing(): (result: Stroke)
    ensures IsStroke(result)
  {
    Stroke(Boost(false, false, 65536), Reports.Nothing(), 0, 0)
  }

  function Dealt(training: bool, draws: Draws): (result: Deal)
    requires AreDraws(draws)
    ensures IsDeal(result)
  {
    Deal(Racks.Shuffled(Racks.InOrder(), draws.Order, 2), (if training then seq(10, _ => 0) else draws.Right), (if training then seq(10, _ => 0) else draws.Down), draws.Power)
  }

  function Facts(table: TableState, balls: TableBalls, command: TableCommand, aim: Aim, facts: TableFacts): (result: TableFacts)
    requires Fine(table.Game, balls)
  {
    facts.(Fits := ((((table.Game.Phase == RulesPhase.Aiming) && (command.Choice >= 0)) && (command.Choice < 16)) && Fits(table, balls, command, aim)), IsBreak := BetweenShots.IsUntouched(balls.Balls, balls.Racked, command.Choice))
  }

  function Fits(table: TableState, balls: TableBalls, command: TableCommand, aim: Aim): (result: bool)
    requires Fine(table.Game, balls) && table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count
  {
    (if command.Kind == TableCommandKind.Strike then Aiming.IsFair(balls.Balls, command.Choice, aim.Tip, aim.Offset, aim.Hint) else if command.Kind == TableCommandKind.PlaceBall then Placing.IsAllowed(balls.Balls, command.Choice, aim.Place, (!(table.Settings.Training) && BetweenShots.IsUntouched(balls.Balls, balls.Racked, 0))) else false)
  }

  function {:isolate_assertions} After(before: TableState, after: TableState, balls: TableBalls, command: TableCommand, aim: Aim, draws: Draws): (result: TableBalls)
    requires Shown() && Fine(before.Game, balls) && AreDraws(draws)
    requires command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall ==> before.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && Fits(before, balls, command, aim)
    requires after.Game.Phase == RulesPhase.Aiming || after.Game.Phase == RulesPhase.ChoosingGroup ==> before.Game.Phase == RulesPhase.Aiming || before.Game.Phase == RulesPhase.ChoosingGroup || !TableRules.IsConfirmed(before) || command.Kind == TableCommandKind.Rerack
    requires command.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving
    ensures Fine(after.Game, result)
  {
    if (command.Kind == TableCommandKind.Strike) then
      Struck(balls, command.Choice, aim)
    else
      if (command.Kind == TableCommandKind.PlaceBall) then
        Put(balls, command.Choice, aim.Place)
      else
        var deal := (if ((after.GameNumber != before.GameNumber) && !(after.SameStart)) then Dealt(after.Settings.Training, draws) else (if (command.Kind == TableCommandKind.Rerack) then balls.Deal.(Power := draws.Power) else balls.Deal));
        (if (TableRules.IsConfirmed(after) && ((!(TableRules.IsConfirmed(before)) || (command.Kind == TableCommandKind.Rerack)))) then Racked(after.Settings.Kind, deal, balls.Stroke) else balls.(Deal := deal))
  }

  function Put(balls: TableBalls, number: int32, place: Vec): (result: TableBalls)
    requires WholeShot.Legal(balls.Balls) && 0 <= number < Table.Count && TableArea.Lies(place) && (forall i :: 0 <= i < Table.Count && i != number ==> !Placing.Touching(balls.Balls[i], place))
    ensures result == balls.(Balls := Placing.Put(balls.Balls, number, place))
  {
    var after := balls.Balls;
    var after := Placing.Put(after, number, place);
    balls.(Balls := after)
  }

  function Struck(balls: TableBalls, number: int32, aim: Aim): (result: TableBalls)
    requires Shown() && WholeShot.Legal(balls.Balls) && WholeShot.Legal(balls.Racked) && WholeShot.AllStill(balls.Balls) && IsDeal(balls.Deal) && 0 <= number < Table.Count
    requires Aiming.IsFair(balls.Balls, number, aim.Tip, aim.Offset, aim.Hint)
    ensures WholeShot.Legal(result.Balls) && IsStroke(result.Stroke) && result.Racked == balls.Racked && result.Deal == balls.Deal
  {
    var boosted := Aiming.IsBoosted(balls.Balls, balls.Racked, number, aim.Hint);
    var varies := (boosted || BetweenShots.IsUntouched(balls.Balls, balls.Racked, number));
    var after := balls.Balls;
    ALegalStrike(aim, boosted, varies, balls.Deal.Power);
    var after := WholeShot.Begin(after, number, TipOf(aim, boosted, varies, balls.Deal.Power), aim.Offset);
    balls.(Balls := after, Stroke := Stroke(Boost(boosted, boosted, 65536), Reports.Nothing(), number, 0))
  }

  function TipOf(aim: Aim, boosted: bool, varies: bool, power: int32): (result: Vec)
    requires Aiming.IsPulled(aim.Tip) && 1 <= power <= Unit && Strike.IsLegal(Pulled(aim.Tip, boosted), aim.Offset)
  {
    (if varies then Strike.Varied(Pulled(aim.Tip, boosted), aim.Offset, boosted, power) else Pulled(aim.Tip, boosted))
  }

  function Pulled(tip: Vec, boosted: bool): (result: Vec)
    requires Aiming.IsPulled(tip)
  {
    (if boosted then Aiming.Stretched(tip) else tip)
  }

  function Roll(balls: TableBalls, log: ContactLog, logged: int32): (result: (bool, TableBalls, ContactLog, int32))
    requires WholeShot.Legal(balls.Balls) && WholeShot.Legal(balls.Racked) && IsDeal(balls.Deal) && IsStroke(balls.Stroke)
    ensures WholeShot.Legal(result.1.Balls) && IsStroke(result.1.Stroke) && result.1.Racked == balls.Racked && result.1.Deal == balls.Deal && (!result.0 ==> WholeShot.AllStill(result.1.Balls))
    ensures 0 <= result.3 <= Table.LogSize && Table.Real(result.2, result.3)
  {
    reveal Table.Real();
    var after := balls.Balls;
    var stroke := balls.Stroke;
    var boost := stroke.Boost;
    var logged := 0;
    var (goesOn, after, boost, log, logged) := WholeShot.Next(after, boost, log, logged, stroke.Tick);
    var balls := balls.(Balls := after, Stroke := Stroke(boost, Reports.With(stroke.Report, log, logged, stroke.Struck), stroke.Struck, (if goesOn then Add32(stroke.Tick, 1) else 0)));
    (goesOn, balls, log, logged)
  }

  function ShotOf(balls: TableBalls): (result: Shot)
    requires IsStroke(balls.Stroke)
    ensures -1 <= result.FirstHit < 32
  {
    BetweenShots.ForTheRules(balls.Stroke.Report, BetweenShots.IsUntouched(balls.Balls, balls.Racked, 0))
  }

  function Judged(balls: TableBalls, back: bv32): (result: TableBalls)
    requires Shown() && WholeShot.Legal(balls.Balls) && WholeShot.AllStill(balls.Balls)
    ensures result == balls.(Balls := result.Balls) && WholeShot.Legal(result.Balls) && WholeShot.AllStill(result.Balls)
  {
    ALegalReturn(balls.Balls, back);
    var after := balls.Balls;
    var after := BetweenShots.PutBack(after, back);
    balls.(Balls := after)
  }

  function {:isolate_assertions} Do(room: RoomState, balls: TableBalls, number: int32, command: TableCommand, aim: Aim, outside: TableFacts, draws: Draws, now: int64): (result: (RoomState, TableBalls, Refusal))
    requires Shown() && RoomRules.Sane(room, now) && command.Player != TableRules.Nobody && room.Results < RoomRules.LastResult - 2 && AreDraws(draws)
    requires number in room.Tables ==> Fine(room.Tables[number].Game, balls)
    ensures RoomRules.Sane(result.0, now) && room.Results <= result.0.Results <= room.Results + 2
    ensures number in result.0.Tables ==> Fine(result.0.Tables[number].Game, result.1)
  {
    if !((number in room.Tables)) then
      (room, balls, Refusal.Closed)
    else
      var ready := RoomRules.Advance(room, number, now);
      if !((number in ready.Tables)) then
        (ready, balls, Refusal.Closed)
      else
        var before := ready.Tables[number];
        InARoom(room, number, now);
        TimeOnly(room.Tables[number], now);
        ItsTable(ready, number, command, Facts(before, balls, command, aim, outside), now);
        AcceptedPhase(before, command, Facts(before, balls, command, aim, outside));
        var done := RoomRules.Do(ready, number, command, Facts(before, balls, command, aim, outside), now);
        (if ((done.1 == Refusal.None) && (number in done.0.Tables)) then (done.0, After(before, done.0.Tables[number], balls, command, aim, draws), Refusal.None) else (done.0, balls, done.1))
  }

  function {:isolate_assertions} Tick(room: RoomState, balls: TableBalls, number: int32, log: ContactLog, logged: int32, now: int64): (result: (bool, RoomState, TableBalls, ContactLog, int32))
    requires Shown() && RoomRules.Sane(room, now) && room.Results < RoomRules.LastResult - 2
    requires number in room.Tables ==> Fine(room.Tables[number].Game, balls) && (room.Tables[number].Game.Phase == RulesPhase.Moving ==> 0 <= room.Tables[number].Game.Fouls0 < PoolRules.LosingFoul && 0 <= room.Tables[number].Game.Fouls1 < PoolRules.LosingFoul)
    ensures RoomRules.Sane(result.1, now) && room.Results <= result.1.Results <= room.Results + 2
    ensures number in result.1.Tables ==> Fine(result.1.Tables[number].Game, result.2)
    ensures 0 <= result.4 <= Table.LogSize && Table.Real(result.3, result.4)
  {
    reveal Table.Real();
    var logged := 0;
    if !((number in room.Tables)) then
      (false, room, balls, log, logged)
    else
      InARoom(room, number, now);
      TimeOnly(room.Tables[number], now);
      var room := RoomRules.Advance(room, number, now);
      if (!((number in room.Tables)) || (room.Tables[number].Game.Phase != RulesPhase.Moving)) then
        (false, room, balls, log, logged)
      else
        var (goesOn, balls, log, logged) := Roll(balls, log, logged);
        if goesOn then
          (true, room, balls, log, logged)
        else
          var over := RoomRules.ShotOver(room, number, ShotOf(balls), now);
          var room := over.0;
          var balls := Judged(balls, over.1);
          (false, room, balls, log, logged)
  }

  function Seen(table: TableState, balls: TableBalls): (result: TableBalls)
  {
    (if TableRules.IsConfirmed(table) then balls else balls.(Deal := Deal(seq(10, _ => 0), seq(10, _ => 0), seq(10, _ => 0), 0)))
  }
}
