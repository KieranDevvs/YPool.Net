using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Original;
using Frozen = YPool.Original.Pool;
using Places = YPool.Original.Numerics.Fixed;

namespace YPool.Common.Tests.Original;

/// <summary>
/// The scoring, side by side with the original's (its frozen copy): thousands of made-up games, in which any shot can happen. After every
/// move the two agree on everything, except where the scoring was changed on purpose (docs/divergences.md rows 83 to 86).
/// </summary>
public class RulesTests
{
    private const int Games = 4_000;
    private const int MostMoves = 400;

    /// <summary>What the original would make another game of. Each is one mistake that was put right.</summary>
    private enum Change
    {
        None,

        /// <summary>Potting a solid, a stripe and the cue ball on an open table: the shooter chose a group and shot again.</summary>
        FoulBeforeChoosing,

        /// <summary>Hitting the 8 first while a ball of one's own is left, and potting the last of them: it wasn't a foul.</summary>
        LastBallAfterTheEight,

        /// <summary>Only the 8 is left on an open table: hitting it was a foul, and no pocket could be called.</summary>
        OnlyTheEightLeft,

        /// <summary>Who resigns a practice game has lost to nobody.</summary>
        PracticeHasNoWinner,
    }

    [Theory]
    [InlineData(GameKind.EightBall, false, new[] { Change.FoulBeforeChoosing, Change.LastBallAfterTheEight, Change.OnlyTheEightLeft })]
    [InlineData(GameKind.NineBall, false, new Change[0])]
    [InlineData(GameKind.EightBall, true, new[] { Change.PracticeHasNoWinner })]
    [InlineData(GameKind.NineBall, true, new[] { Change.PracticeHasNoWinner })]
    private void TheScoringIsTheOriginalsButForTheChanges(GameKind kind, bool training, Change[] changes)
    {
        var random = new Random(1);
        var seen = new Dictionary<Change, int>();

        for (var game = 0; game < Games; game++)
        {
            var change = new Pair(kind, training, random).Play();
            seen[change] = seen.GetValueOrDefault(change) + 1;
        }

        Assert.Equal(changes, seen.Keys.Where(change => change != Change.None).Order());
    }

    /// <summary>One game, played by both.</summary>
    private sealed class Pair
    {
        private readonly Random _random;
        private readonly OriginalGame _original;
        private RulesState _rules;

        public Pair(GameKind kind, bool training, Random random)
        {
            _random = random;
            _rules = PoolRules.Confirm(PoolRules.Start(kind, training, random.Next(2)));
            _original = new OriginalGame(kind, training, _rules.Turn);
        }

        /// <summary>Plays until the game ends, or until the two part over a change, which it gives.</summary>
        public Change Play()
        {
            Assert.Equal("", Difference());

            for (var move = 0; move < MostMoves && _rules.Phase != RulesPhase.Over; move++)
            {
                var before = _rules;
                var change = Move();

                if (Difference() is { Length: > 0 } difference)
                {
                    Assert.True(change != Change.None, $"{difference}, after {before}");

                    return change;
                }
            }

            return Change.None;
        }

        /// <summary>The next move, made at both. Gives the change that lets the original differ after it.</summary>
        private Change Move()
        {
            if (_rules.Phase == RulesPhase.ChoosingGroup && _random.Next(10) > 0)
            {
                var group = _random.Next(2) == 0 ? BallGroup.Solids : BallGroup.Stripes;
                var foul = _rules.FoulBeforeChoice;
                _original.Choose(_rules.Turn, group);
                _rules = PoolRules.ChooseGroup(_rules, _rules.Turn, group);

                return foul ? Change.FoulBeforeChoosing : Change.None;
            }

            switch (_random.Next(200))
            {
                case 0:
                    var seat = _rules.Training ? 0 : _random.Next(2);
                    _original.Resign(seat);
                    _rules = PoolRules.Resign(_rules, seat);

                    return _rules.Training ? Change.PracticeHasNoWinner : Change.None;

                case < 6 when !_rules.Training:
                    _original.TimeOut();
                    _rules = PoolRules.TimeOut(_rules);

                    return Change.None;

                case < 3:
                    _original.Rerack();
                    _rules = PoolRules.Rerack(_rules);

                    return Change.None;

                default:
                    return _rules.Phase == RulesPhase.Aiming ? Shoot() : Change.None;
            }
        }

        private Change Shoot()
        {
            if (_random.Next(2) == 0)
            {
                var pocket = _random.Next(PoolRules.PocketCount);
                _original.Call(_rules.Turn, pocket);
                _rules = PoolRules.CallPocket(_rules, _rules.Turn, pocket);
            }

            if (_rules.Training && _random.Next(3) == 0)
            {
                var ball = _random.Next(_original.Count);
                _original.Place(ball);
                _rules = PoolRules.Place(_rules, 0, ball);
            }

            var struck = _rules.Training ? Any(_rules.OnTable) : PoolRules.CueBall;

            if (struck < 0)
            {
                return Change.None;
            }

            var isBreak = _original.IsUntouched(struck);
            _rules = PoolRules.Strike(_rules, _rules.Turn, struck, isBreak);
            Assert.Equal(RulesPhase.Moving, _rules.Phase);
            var shot = AnyShot(struck, isBreak);
            var before = _rules;
            _original.Shoot(struck, shot);
            var judged = PoolRules.Judge(_rules, shot);
            _rules = judged.State;

            return ChangeOf(before, shot);
        }

        /// <summary>
        /// Any shot at all: any ball hit first, or none, and any balls potted if one was hit. Often all of a group at once, so that games reach
        /// what seldom happens.
        /// </summary>
        private Shot AnyShot(int struck, bool isBreak)
        {
            var others = BallSet.Without(_rules.OnTable, BallSet.Only(struck));
            var first = _random.Next(8) == 0 ? -1 : _random.Next(6) == 0 && BallSet.Has(others, PoolRules.EightBall) ? PoolRules.EightBall : Any(_random.Next(2) == 0 ? BallSet.Both(others, PoolRules.RightBalls(_rules)) : others);
            var potted = _random.Next(8) == 0 ? BallSet.Only(struck) : BallSet.None;

            if (first >= 0)
            {
                for (var count = _random.Next(4); count > 0; count--)
                {
                    potted = BallSet.Either(potted, BallSet.Only(_random.Next(PoolBalls)));
                }

                potted = _random.Next(12) switch
                {
                    0 => BallSet.Either(potted, PoolRules.SolidsSet),
                    1 => BallSet.Either(potted, PoolRules.StripesSet),
                    _ => potted,
                };
                potted = _random.Next(3) == 0 ? potted : BallSet.Without(potted, PoolRules.EightBallSet);
            }

            return new Shot(first, _random.Next(2) == 0, BallSet.Both(potted, _rules.OnTable), _random.Next(PoolRules.PocketCount), isBreak && first < 0);
        }

        private const int PoolBalls = 16;

        private int Any(uint balls)
        {
            var numbers = Enumerable.Range(0, PoolBalls).Where(ball => BallSet.Has(balls, ball)).ToArray();

            return numbers.Length == 0 ? -1 : numbers[_random.Next(numbers.Length)];
        }

        private static Change ChangeOf(RulesState before, Shot shot)
        {
            if (before.Training || before.Kind == GameKind.NineBall)
            {
                return Change.None;
            }

            var left = BallSet.Without(before.OnTable, shot.Potted);

            if (before.Group0 == BallGroup.None)
            {
                return BallSet.Meet(left, PoolRules.ColouredSet) ? Change.None : Change.OnlyTheEightLeft;
            }

            var own = PoolRules.BallsOf(PoolRules.GroupOf(before, before.Turn));

            return shot.FirstHit == PoolRules.EightBall && BallSet.Meet(before.OnTable, own) && !BallSet.Meet(left, own)
                ? Change.LastBallAfterTheEight
                : Change.None;
        }

        /// <summary>What the two disagree on, or nothing.</summary>
        private string Difference()
        {
            var (ours, theirs) = (Seen(), _original.Seen());

            return ours == theirs ? "" : $"now {ours}, the original {theirs}";
        }

        private string Seen()
        {
            var isOver = _rules.Phase == RulesPhase.Over;

            return isOver
                ? $"won by {_rules.Winner}"
                : $"{_rules.Phase} turn {_rules.Turn} group {(int)_rules.Group0} pocket {_rules.CalledPocket} fouls {_rules.Fouls0} {_rules.Fouls1} balls {_rules.OnTable:x}"
                    + $"{(_rules.Phase == RulesPhase.Aiming ? $" in hand {_rules.BallInHand}" : "")}";
        }
    }

    /// <summary>The original's game, told how each shot went.</summary>
    private sealed class OriginalGame : Frozen.NullPoolHandler
    {
        private readonly Frozen.PoolGame _game;
        private int _winner = -1;

        public OriginalGame(GameKind kind, bool training, int turn)
        {
            _game = new Frozen.PoolGame(new Frozen.PoolContext(() => 0.0));
            var game = kind == GameKind.NineBall ? training ? "9training" : "9ball" : training ? "training" : "8ball";
            _game.Initialize(PoolSim.Properties(game), this, 2);
            _game.Setup();
            _game.Engine.LogMessages = false;
            _game.Running = true;
            _game.Turn = turn;
            _game.Phase = Frozen.GamePhase.Aiming;
        }

        public int Count => _game.Balls.Length;

        public override string GetSeatName(int seat) => $"seat{seat}";

        public override void OnGameOver(IWireSerializable result)
        {
            var seats = (YPool.Original.Games.ByteArrayData)result;
            _winner = seats.ByteAt(0) == (int)YPool.Original.Games.SeatResult.Won ? 0 : 1;
        }

        /// <summary>Every ball but this one is where it was racked.</summary>
        public bool IsUntouched(int struck) => _game.Balls.All(ball => ball.Index == struck || (ball.IsAtInitialPosition && !ball.InSlot));

        /// <summary>The shooter takes a group. (The original was told what that makes seat 0's.)</summary>
        public void Choose(int turn, BallGroup group) =>
            Assert.True(_game.SelectGroup(turn, (Frozen.BallGroup)(int)(turn == 0 ? group : PoolRules.OtherGroup(group))));

        public void Resign(int seat) => Assert.True(_game.DoResign(seat));

        public void TimeOut() => _game.DoNotifyTimeElapsed(null);

        public void Rerack() => Assert.True(_game.ActionReset(_game.Turn));

        public void Call(int turn, int pocket) => _game.DoSetSlot(turn, pocket);

        /// <summary>Puts a ball where nothing else ever is.</summary>
        public void Place(int ball) => Assert.True(_game.DoUpdatePlacedBall(_game.Turn, ball, Pixels(60 + 25 * ball), Pixels(230)));

        public void Shoot(int struck, Shot shot)
        {
            var ball = _game.Balls[struck];
            var tip = new Frozen.YIPoint(ball.X - Pixels(50), ball.Y);
            Assert.True(_game.DoStrike(_game.Turn, struck, tip, new Frozen.YIPoint(), new Frozen.YIPoint(), -1));

            var result = new Frozen.ShotResult { TurnCollided = shot.FirstHit >= 0, SideCollided = shot.Cushion, FirstCollidedBall = shot.FirstHit };
            var moved = shot.FirstHit >= 0 ? new[] { struck, shot.FirstHit } : [struck];
            var rail = 470 - 20 * _game.Balls.Count(other => other.InSlot);

            foreach (var index in Enumerable.Range(0, Count))
            {
                if (BallSet.Has(shot.Potted, index))
                {
                    result.TurnPocketed.Add(index);
                    Lie(result, index, Pixels(rail), Pixels(317), index == PoolRules.EightBall ? shot.EightPocket : 0);
                    rail -= 20;
                }
                else if (moved.Contains(index))
                {
                    Lie(result, index, Pixels(60 + 25 * index), Pixels(60), -1);
                }
            }

            Assert.True(_game.DoNotifyTStat(result));
        }

        private static void Lie(Frozen.ShotResult result, int ball, Places x, Places y, int pocket)
        {
            result.TurnInArea.Add(ball);
            result.TurnInArea.Add(x.Raw);
            result.TurnInArea.Add(y.Raw);
            result.TurnInArea.Add(pocket);
        }

        private static Places Pixels(int value) => Places.FromInt(value);

        public string Seen()
        {
            if (!_game.Running)
            {
                return $"won by {_winner}";
            }

            var phase = _game.Phase == Frozen.GamePhase.ChoosingGroup ? RulesPhase.ChoosingGroup : RulesPhase.Aiming;
            var fouls = _game.Rules is Frozen.NineBallSetup nineBall ? $"{nineBall.Fouls0} {nineBall.Fouls1}" : "0 0";
            var onTable = _game.Balls.Where(ball => !ball.InSlot).Aggregate(BallSet.None, (balls, ball) => BallSet.Either(balls, BallSet.Only(ball.Index)));

            return $"{phase} turn {_game.Turn} group {(int)_game.Group0} pocket {_game.SelectedSlotIndex} fouls {fouls} balls {onTable:x}"
                + $"{(phase == RulesPhase.Aiming ? $" in hand {_game.GetInitialAimState()}" : "")}";
        }
    }
}
