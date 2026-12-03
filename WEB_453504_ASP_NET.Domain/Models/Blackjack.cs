namespace WEB_453504_ASP_NET.Domain.Models;

/// <summary>Фаза игры: ждём игроков, идёт ход игроков, раунд закончен.</summary>
public enum GamePhase
{
    Waiting = 0,
    PlayerTurn = 1,
    RoundOver = 2
}

/// <summary>Состояние игрока за столом.</summary>
public enum PlayerStatus
{
    Waiting = 0,
    Playing = 1,
    Stood = 2,
    Bust = 3,
    Blackjack = 4
}

/// <summary>Итог раунда для игрока.</summary>
public enum RoundResult
{
    None = 0,
    Win = 1,
    Lose = 2,
    Push = 3,
    Blackjack = 4
}

/// <summary>Карта, как её видит клиент. Скрытая карта дилера — Hidden = true.</summary>
public class CardDto
{
    public string Rank { get; set; } = string.Empty;
    public string Suit { get; set; } = string.Empty;
    public bool Hidden { get; set; }
}

/// <summary>Игрок за столом.</summary>
public class PlayerDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<CardDto> Cards { get; set; } = new();
    public int Value { get; set; }
    public int Chips { get; set; }
    public int Bet { get; set; }
    public PlayerStatus Status { get; set; }
    public RoundResult Result { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsHost { get; set; }
}

/// <summary>Полное состояние стола, которое сервер рассылает всем игрокам группы.</summary>
public class GameStateDto
{
    public string GameId { get; set; } = string.Empty;
    public GamePhase Phase { get; set; }
    public int Round { get; set; }
    public List<PlayerDto> Players { get; set; } = new();
    public List<CardDto> DealerCards { get; set; } = new();
    public int DealerValue { get; set; }
    public string? CurrentPlayerId { get; set; }
    public string? CurrentPlayerName { get; set; }
}

/// <summary>Ответ на попытку сесть за стол.</summary>
public class JoinResult
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public string? PlayerId { get; set; }
    public GameStateDto? State { get; set; }
}
