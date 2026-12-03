using System.Collections.Concurrent;

namespace WEB_453504_ASP_NET.API.Game;

/// <summary>
/// Хранилище всех столов. Позволяет вести несколько игр одновременно:
/// у каждого стола свой код и своя группа SignalR.
/// </summary>
public sealed class GameManager
{
    private readonly ConcurrentDictionary<string, BlackjackGame> _games =
        new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<BlackjackGame> All => _games.Values;

    public BlackjackGame GetOrCreate(string gameId)
    {
        var id = Normalize(gameId);
        return _games.GetOrAdd(id, key => new BlackjackGame(key));
    }

    public BlackjackGame? Find(string gameId)
    {
        var id = Normalize(gameId);
        return _games.TryGetValue(id, out var game) ? game : null;
    }

    public void RemoveIfEmpty(BlackjackGame game)
    {
        if (game.IsEmpty)
            _games.TryRemove(game.Id, out _);
    }

    /// <summary>Оставить в коде стола только буквы и цифры.</summary>
    public static string Normalize(string? gameId)
        => new string((gameId ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}
