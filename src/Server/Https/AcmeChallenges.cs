using System.Collections.Concurrent;

namespace YPool.Server.Https;

/// <summary>What the server answers at <c>/.well-known/acme-challenge/</c>, to show that it is the one at its name or address.</summary>
public sealed class AcmeChallenges
{
    public const string Path = "/.well-known/acme-challenge";

    private readonly ConcurrentDictionary<string, string> _answers = new();

    public void Add(string token, string answer) => _answers[token] = answer;

    public void Remove(string token) => _answers.TryRemove(token, out _);

    public string? Answer(string token) => _answers.TryGetValue(token, out var answer) ? answer : null;
}
