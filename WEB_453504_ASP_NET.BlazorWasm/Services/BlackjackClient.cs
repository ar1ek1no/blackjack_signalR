using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using WEB_453504_ASP_NET.Domain.Models;

namespace WEB_453504_ASP_NET.BlazorWasm.Services;

/// <summary>
/// Вся клиентская логика игры: подключение к Hub, вход за стол, отправка ходов
/// и хранение последнего состояния. Страница и компоненты только показывают данные.
/// </summary>
public class BlackjackClient : IAsyncDisposable
{
    private readonly string _baseUrl;
    private HubConnection? _hub;

    public BlackjackClient(IConfiguration configuration)
    {
        _baseUrl = (configuration["Api:ApiUri"] ?? "https://localhost:7002/").TrimEnd('/');
    }

    public GameStateDto? State { get; private set; }
    public string? PlayerId { get; private set; }
    public string? GameId { get; private set; }
    public string? Error { get; private set; }
    public bool IsConnected => _hub?.State == HubConnectionState.Connected;

    /// <summary>Событие «что-то изменилось»: страница перерисовывается.</summary>
    public event Action? Changed;

    public async Task<JoinResult> JoinAsync(string gameId, string name)
    {
        GameId = gameId.Trim().ToUpperInvariant();

        if (_hub is null)
        {
            _hub = new HubConnectionBuilder()
                .WithUrl($"{_baseUrl}/hubs/blackjack")
                .AddJsonProtocol(options =>
                    options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase)
                .WithAutomaticReconnect()
                .Build();

            _hub.On<GameStateDto>("StateUpdated", state =>
            {
                State = state;
                Notify();
            });

            _hub.On<string>("ErrorMessage", message =>
            {
                Error = message;
                Notify();
            });

            _hub.Reconnecting += _ =>
            {
                Error = "Соединение потеряно, переподключаемся…";
                Notify();
                return Task.CompletedTask;
            };

            _hub.Reconnected += _ =>
            {
                Error = null;
                Notify();
                return Task.CompletedTask;
            };
        }

        try
        {
            if (_hub.State == HubConnectionState.Disconnected)
                await _hub.StartAsync();

            var result = await _hub.InvokeAsync<JoinResult>("Join", GameId, name);
            if (result.Ok)
            {
                PlayerId = result.PlayerId;
                State = result.State;
                Error = null;
            }
            else
            {
                Error = result.Error;
            }

            Notify();
            return result;
        }
        catch (Exception ex)
        {
            Error = $"Не удалось подключиться к серверу игры: {ex.Message}";
            Notify();
            return new JoinResult { Ok = false, Error = Error };
        }
    }

    public Task StartRoundAsync() => CallAsync("Start");

    public Task HitAsync() => CallAsync("Hit");

    public Task StandAsync() => CallAsync("Stand");

    public async Task LeaveAsync()
    {
        if (_hub is null || _hub.State != HubConnectionState.Connected || GameId is null)
            return;

        try
        {
            await _hub.SendAsync("Leave", GameId);
        }
        catch
        {
            // соединение могло уже закрыться — для демонстрации это не важно
        }

        await _hub.DisposeAsync();
        _hub = null;
        State = null;
        PlayerId = null;
    }

    private async Task CallAsync(string method)
    {
        if (_hub is null || _hub.State != HubConnectionState.Connected || GameId is null)
        {
            Error = "Нет соединения с сервером игры.";
            Notify();
            return;
        }

        try
        {
            Error = null;
            await _hub.SendAsync(method, GameId);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Notify();
        }
    }

    private void Notify() => Changed?.Invoke();

    public async ValueTask DisposeAsync()
    {
        if (_hub is not null)
            await _hub.DisposeAsync();
    }
}
