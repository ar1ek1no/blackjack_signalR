using Microsoft.AspNetCore.SignalR;
using WEB_453504_ASP_NET.API.Game;
using WEB_453504_ASP_NET.Domain.Models;

namespace WEB_453504_ASP_NET.API.Hubs;

/// <summary>Строго типизированный клиент: сервер может вызывать только эти методы.</summary>
public interface IBlackjackClient
{
    /// <summary>Новое состояние стола.</summary>
    Task StateUpdated(GameStateDto state);

    /// <summary>Сообщение об ошибке конкретному игроку.</summary>
    Task ErrorMessage(string message);
}

/// <summary>
/// Hub блэкджека. Клиенты одной игры объединяются в группу game-КОД,
/// поэтому несколько игр могут идти одновременно и не мешать друг другу.
/// </summary>
public sealed class BlackjackHub(GameManager games) : Hub<IBlackjackClient>
{
    public async Task<JoinResult> Join(string gameId, string? name)
    {
        var id = GameManager.Normalize(gameId);
        if (id.Length < 3)
            return new JoinResult { Ok = false, Error = "Некорректный код стола." };

        var game = games.GetOrCreate(id);
        var result = game.Join(Context.ConnectionId, name);
        if (!result.Ok)
            return result;

        await Groups.AddToGroupAsync(Context.ConnectionId, game.GroupName);
        await Broadcast(game);

        result.State = game.Snapshot();
        return result;
    }

    public Task Start(string gameId) => Run(gameId, game => game.Start(Context.ConnectionId));

    public Task Hit(string gameId) => Run(gameId, game => game.Hit(Context.ConnectionId));

    public Task Stand(string gameId) => Run(gameId, game => game.Stand(Context.ConnectionId));

    public async Task Leave(string gameId)
    {
        var game = games.Find(gameId);
        if (game is null)
            return;

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, game.GroupName);

        if (!game.Remove(Context.ConnectionId))
            return;

        if (game.IsEmpty)
            games.RemoveIfEmpty(game);
        else
            await Broadcast(game);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // SignalR сам убирает соединение из групп; нам нужно убрать игрока из состояния стола
        foreach (var game in games.All.ToList())
        {
            if (!game.HasPlayer(Context.ConnectionId))
                continue;

            game.Remove(Context.ConnectionId);

            if (game.IsEmpty)
                games.RemoveIfEmpty(game);
            else
                await Broadcast(game);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private async Task Run(string gameId, Func<BlackjackGame, string?> action)
    {
        var game = games.Find(gameId);
        if (game is null)
        {
            await Clients.Caller.ErrorMessage("Стол не найден. Проверьте код.");
            return;
        }

        var error = action(game);
        if (error is not null)
        {
            await Clients.Caller.ErrorMessage(error);
            return;
        }

        await Broadcast(game);
    }

    private Task Broadcast(BlackjackGame game)
        => Clients.Group(game.GroupName).StateUpdated(game.Snapshot());
}
