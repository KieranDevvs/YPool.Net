using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace YPool.Original.Pool;

/// <summary>
/// Walks a game's state for <see cref="PoolSnapshot"/>, capturing or restoring each value through the
/// <see cref="PoolSnapshot.StateIO"/>. The per-type walks (<see cref="ISnapshotState.WalkSnapshot"/>) are generated
/// for each <see cref="SnapshotStateAttribute"/> type and call back here for each member.
/// </summary>
internal sealed class SnapshotWalker(PoolGame game, PoolSnapshot.StateIO io)
{
    private const int Null = 0;
    private const int Owned = 1;
    private const int BallReference = 2;
    private const int PocketReference = 3;
    private const int ObstacleReference = 4;

    /// <summary>The same object as an earlier one in the walk (followed by its number).</summary>
    private const int Alias = 5;

    /// <summary>An owned value object of kind (this - OwnedOfKind), not the member's declared kind.</summary>
    private const int OwnedOfKind = 10;

    // Owned objects in walk order, so an object reached twice is restored as one object.
    private readonly Dictionary<object, int> _seen = new(ReferenceEqualityComparer.Instance);
    private readonly List<object> _restored = [];

    public bool Restoring => io.Restoring;

    public void Run()
    {
        Walk(game, "game");
        Walk(game.Rules, "rules");
        Walk(game.Engine, "engine");
        var balls = game.Balls;
        var count = io.Value("balls", balls.Length);

        if (count != balls.Length)
        {
            throw new InvalidDataException($"The snapshot has {count} balls, this game {balls.Length} (different game type?).");
        }

        for (var i = 0; i < balls.Length; i++)
        {
            Walk(balls[i], $"ball[{i.ToString(CultureInfo.InvariantCulture)}]");
        }

        Walk(game.Context, "context");
    }

    /// <summary>The path of member <paramref name="name"/> of the object at <paramref name="path"/>.</summary>
    public string Enter(string path, string name, string? formerName)
    {
        var fieldPath = $"{path}.{name}";
        io.EnterField(path, fieldPath, name, formerName);

        return fieldPath;
    }

    /// <summary>Capturing: records <paramref name="current"/> and returns it. Restoring: returns the stored value.</summary>
    public long Value(string path, long current) => io.Value(path, current);

    /// <summary>
    /// One object reference: null, a ball, a pocket, an obstacle, or an owned value object. The declared kind is the
    /// member's declared value-object kind, or -1.
    /// </summary>
    public object? Reference(string path, object? current, int declaredKind)
    {
        var kind = current switch
        {
            null => Null,
            PoolBall => BallReference,
            Pocket => PocketReference,
            Obstacle => ObstacleReference,
            _ when !io.Restoring && _seen.ContainsKey(current) => Alias,
            ISnapshotState { SnapshotKind: >= 0 } value when value.SnapshotKind == declaredKind => Owned,
            ISnapshotState { SnapshotKind: >= 0 } value => OwnedOfKind + value.SnapshotKind,
            _ => throw new NotSupportedException($"PoolSnapshot cannot capture {path}: it holds an object that isn't state."),
        };
        kind = (int)io.Value(path, kind);

        switch (kind)
        {
            case Null:
                return null;
            case BallReference:
                return BallAt(io.Value($"{path}#ball", current is PoolBall ball && !io.Restoring ? IndexOf(ball, path) : -1));
            case PocketReference:
                return PocketAt(io.Value($"{path}#pocket", current is Pocket pocket && !io.Restoring ? pocket.Index : -1));
            case ObstacleReference:
                return ObstacleAt(io.Value($"{path}#obstacle", current is Obstacle obstacle && !io.Restoring ? ObstacleIndex(obstacle, path) : -1));
            case Alias:
                var id = io.Value($"{path}#same", io.Restoring ? -1 : _seen[current!]);

                if (!io.Restoring)
                {
                    return current;
                }

                return id >= 0 && id < _restored.Count ? _restored[(int)id]
                    : throw new InvalidDataException($"{path}: unknown shared object {id}.");
            default:
                var valueKind = kind == Owned ? declaredKind
                    : kind >= OwnedOfKind && kind - OwnedOfKind < SnapshotValueFactory.Count ? kind - OwnedOfKind
                    : throw new InvalidDataException($"{path}: unknown reference kind {kind}.");

                if (!io.Restoring)
                {
                    _seen[current!] = _seen.Count;
                    ((ISnapshotState)current!).WalkSnapshot(this, path);

                    return current;
                }

                // Always a fresh object: the target's own may be shared with other state (even static tables,
                // such as the 9-ball rack positions), which must not be overwritten. Every member is then set.
                var target = SnapshotValueFactory.Create(valueKind)
                    ?? throw new InvalidDataException($"{path}: a ball, pocket or obstacle must be a reference.");
                _restored.Add(target);
                target.WalkSnapshot(this, path);

                return target;
        }
    }

    public PoolBall[]? BallArray(string path, PoolBall[]? current)
    {
        var length = io.Value(path, current is null ? -1 : current.Length);

        if (length < 0)
        {
            return null;
        }

        var target = current is not null && current.Length == length ? current : new PoolBall[length];

        for (var i = 0; i < length; i++)
        {
            var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
            var index = io.Value(itemPath, current is not null && i < current.Length && current[i] is not null ? IndexOf(current[i], itemPath) : -1);

            if (io.Restoring)
            {
                var ball = BallAt(index);

                if (!ReferenceEquals(target[i], ball))
                {
                    target[i] = ball!;
                }
            }
        }

        return target;
    }

    public void BallList(string path, List<PoolBall> list)
    {
        var count = io.Value(path, list.Count);
        var indexes = new long[count];

        for (var i = 0; i < count; i++)
        {
            var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
            indexes[i] = io.Value(itemPath, io.Restoring ? 0 : IndexOf(list[i], itemPath));
        }

        if (io.Restoring)
        {
            list.Clear();

            foreach (var index in indexes)
            {
                list.Add(BallAt(index)!);
            }
        }
    }

    public T[]? ScalarArray<T>(string path, T[]? current, Func<T, long> toLong, Func<long, T> fromLong)
    {
        var length = io.Value(path, current is null ? -1 : current.Length);

        if (length < 0)
        {
            return null;
        }

        var target = current is not null && current.Length == length ? current : new T[length];

        for (var i = 0; i < length; i++)
        {
            var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
            var value = io.Value(itemPath, io.Restoring ? 0 : toLong(current![i]));

            if (io.Restoring)
            {
                target[i] = fromLong(value);
            }
        }

        return target;
    }

    public T?[]? ObjectArray<T>(string path, T?[]? current, int declaredKind)
        where T : class
    {
        var length = io.Value(path, current is null ? -1 : current.Length);

        if (length < 0)
        {
            return null;
        }

        var target = current is not null && current.Length == length ? current : new T?[length];

        for (var i = 0; i < length; i++)
        {
            var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
            var item = Reference(itemPath, target[i], declaredKind);

            if (io.Restoring)
            {
                target[i] = (T?)item;
            }
        }

        return target;
    }

    private void Walk(object owner, string path) => ((ISnapshotState)owner).WalkSnapshot(this, path);

    private int IndexOf(PoolBall ball, string path)
    {
        var balls = game.Balls;

        for (var i = 0; i < balls.Length; i++)
        {
            if (ReferenceEquals(balls[i], ball))
            {
                return i;
            }
        }

        throw new NotSupportedException($"PoolSnapshot: {path} refers to a ball that isn't one of the game's.");
    }

    private PoolBall? BallAt(long index) => index < 0 ? null : game.Balls[index];

    private int ObstacleIndex(Obstacle obstacle, string path)
    {
        var index = Array.IndexOf(game.Context.Geometry.Obstacles, obstacle);

        return index >= 0 ? index : throw new NotSupportedException($"PoolSnapshot: {path} refers to an unknown obstacle.");
    }

    private Obstacle? ObstacleAt(long index) => index < 0 ? null : game.Context.Geometry.Obstacles[index];

    private Pocket? PocketAt(long index) => index < 0 ? null : game.Context.Geometry.Pockets[index];
}
