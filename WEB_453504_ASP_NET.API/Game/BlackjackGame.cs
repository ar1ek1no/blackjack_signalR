using WEB_453504_ASP_NET.Domain.Models;

namespace WEB_453504_ASP_NET.API.Game;

/// <summary>
/// Вся бизнес-логика блэкджека: колода, раздача, ходы, дилер, подсчёт очков и фишек.
/// Класс ничего не знает про SignalR и HTTP — только правила игры.
/// </summary>
public sealed class BlackjackGame
{
    public const int MaxPlayers = 4;
    private const int StartChips = 100;
    private const int BetSize = 10;

    private readonly object _sync = new();
    private readonly List<Player> _players = new();
    private readonly List<CardDto> _dealer = new();
    private readonly List<CardDto> _deck = new();
    private GamePhase _phase = GamePhase.Waiting;
    private int _current = -1;
    private int _round;

    public BlackjackGame(string id)
    {
        Id = id;
    }

    public string Id { get; }
    public string GroupName => $"game-{Id.ToUpperInvariant()}";

    public bool IsEmpty
    {
        get { lock (_sync) { return _players.Count == 0; } }
    }

    public bool HasPlayer(string connectionId)
    {
        lock (_sync) { return _players.Any(p => p.ConnectionId == connectionId); }
    }

    /// <summary>Посадить игрока за стол. Возвращает состояние стола или ошибку.</summary>
    public JoinResult Join(string connectionId, string? name)
    {
        lock (_sync)
        {
            var existing = _players.FirstOrDefault(p => p.ConnectionId == connectionId);
            if (existing is not null)
                return Ok(connectionId);

            if (_phase == GamePhase.PlayerTurn)
                return Fail("Раунд уже идёт. Дождитесь его окончания и попробуйте снова.");

            if (_players.Count >= MaxPlayers)
                return Fail($"За столом уже максимум игроков ({MaxPlayers}).");

            name = (name ?? string.Empty).Trim();
            if (name.Length == 0)
                return Fail("Введите имя.");
            if (name.Length > 20)
                name = name[..20];

            _players.Add(new Player
            {
                ConnectionId = connectionId,
                Name = name,
                Chips = StartChips
            });

            return Ok(connectionId);
        }
    }

    /// <summary>Убрать игрока (вышел или отключился).</summary>
    public bool Remove(string connectionId)
    {
        lock (_sync)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId);
            if (player is null)
                return false;

            int removedIndex = _players.IndexOf(player);
            bool wasCurrent = _phase == GamePhase.PlayerTurn
                              && _current >= 0
                              && _current < _players.Count
                              && _players[_current] == player;

            _players.RemoveAt(removedIndex);

            if (_players.Count == 0)
            {
                _phase = GamePhase.Waiting;
                _dealer.Clear();
                _current = -1;
                return true;
            }

            if (wasCurrent)
            {
                _current = -1;
                AdvanceTurn();
            }
            else if (_phase == GamePhase.PlayerTurn)
            {
                // если удалённый был раньше текущего, индексы сдвинулись
                if (removedIndex < _current)
                    _current--;

                if (_current < 0 || _current >= _players.Count)
                {
                    _current = -1;
                    AdvanceTurn();
                }
            }

            return true;
        }
    }

    /// <summary>Начать новый раунд. Возвращает текст ошибки или null.</summary>
    public string? Start(string connectionId)
    {
        lock (_sync)
        {
            if (!_players.Any(p => p.ConnectionId == connectionId))
                return "Вы не за этим столом.";
            if (_phase == GamePhase.PlayerTurn)
                return "Раунд уже идёт.";
            if (_players.Count < 2)
                return "Для игры нужно минимум два игрока.";

            StartRound();
            return null;
        }
    }

    /// <summary>Взять карту. Возвращает текст ошибки или null.</summary>
    public string? Hit(string connectionId)
    {
        lock (_sync)
        {
            var error = CheckTurn(connectionId);
            if (error is not null)
                return error;

            var player = _players[_current];
            player.Cards.Add(Draw());
            var value = HandValue(player.Cards);

            if (value > 21)
            {
                player.Status = PlayerStatus.Bust;
                AdvanceTurn();
            }
            else if (value == 21)
            {
                player.Status = PlayerStatus.Stood;
                AdvanceTurn();
            }

            return null;
        }
    }

    /// <summary>Закончить ход. Возвращает текст ошибки или null.</summary>
    public string? Stand(string connectionId)
    {
        lock (_sync)
        {
            var error = CheckTurn(connectionId);
            if (error is not null)
                return error;

            _players[_current].Status = PlayerStatus.Stood;
            AdvanceTurn();
            return null;
        }
    }

    /// <summary>Снимок состояния для отправки клиентам.</summary>
    public GameStateDto Snapshot()
    {
        lock (_sync)
        {
            bool reveal = _phase == GamePhase.RoundOver;

            var players = _players.Select((p, index) => new PlayerDto
            {
                Id = p.ConnectionId,
                Name = p.Name,
                Cards = p.Cards.Select(Clone).ToList(),
                Value = HandValue(p.Cards),
                Chips = p.Chips,
                Bet = p.Bet,
                Status = p.Status,
                Result = p.Result,
                IsCurrent = _phase == GamePhase.PlayerTurn && index == _current,
                IsHost = index == 0
            }).ToList();

            var dealerCards = _dealer.Select(c => new CardDto
            {
                Rank = c.Rank,
                Suit = c.Suit,
                Hidden = c.Hidden && !reveal
            }).ToList();

            return new GameStateDto
            {
                GameId = Id,
                Phase = _phase,
                Round = _round,
                Players = players,
                DealerCards = dealerCards,
                DealerValue = HandValue(_dealer),
                CurrentPlayerId = _phase == GamePhase.PlayerTurn && _current >= 0 ? _players[_current].ConnectionId : null,
                CurrentPlayerName = _phase == GamePhase.PlayerTurn && _current >= 0 ? _players[_current].Name : null
            };
        }
    }

    private void StartRound()
    {
        _round++;
        _phase = GamePhase.Waiting;
        _current = -1;
        _dealer.Clear();
        BuildDeck();

        foreach (var player in _players)
        {
            player.Cards.Clear();
            player.Result = RoundResult.None;
            player.Status = PlayerStatus.Playing;
            if (player.Chips < BetSize)
                player.Chips = StartChips;
            player.Bet = BetSize;
            player.Chips -= player.Bet;
        }

        // по две карты каждому, дилеру — вторая карта закрытая
        for (int round = 0; round < 2; round++)
        {
            foreach (var player in _players)
                player.Cards.Add(Draw());

            var dealerCard = Draw();
            if (round == 1)
                dealerCard.Hidden = true;
            _dealer.Add(dealerCard);
        }

        foreach (var player in _players)
        {
            if (HandValue(player.Cards) == 21)
                player.Status = PlayerStatus.Blackjack;
        }

        // у дилера блэкджек — раунд сразу заканчивается
        if (HandValue(_dealer) == 21)
        {
            DealerPlay();
            return;
        }

        _phase = GamePhase.PlayerTurn;
        AdvanceTurn();
    }

    private void AdvanceTurn()
    {
        _current = _players.FindIndex(p => p.Status == PlayerStatus.Playing);
        if (_current < 0)
            DealerPlay();
        else
            _phase = GamePhase.PlayerTurn;
    }

    private void DealerPlay()
    {
        foreach (var card in _dealer)
            card.Hidden = false;

        while (HandValue(_dealer) < 17)
            _dealer.Add(Draw());

        Settle();
        _phase = GamePhase.RoundOver;
        _current = -1;
    }

    private void Settle()
    {
        var dealerValue = HandValue(_dealer);

        foreach (var player in _players)
        {
            var value = HandValue(player.Cards);
            bool playerBlackjack = player.Cards.Count == 2 && value == 21;
            bool dealerBlackjack = _dealer.Count == 2 && dealerValue == 21;

            if (value > 21)
            {
                player.Status = PlayerStatus.Bust;
                player.Result = RoundResult.Lose;
            }
            else if (dealerBlackjack && !playerBlackjack)
            {
                player.Result = RoundResult.Lose;
            }
            else if (playerBlackjack && !dealerBlackjack)
            {
                player.Status = PlayerStatus.Blackjack;
                player.Result = RoundResult.Blackjack;
                player.Chips += (int)(player.Bet * 2.5m);
            }
            else if (dealerValue > 21 || value > dealerValue)
            {
                player.Result = RoundResult.Win;
                player.Chips += player.Bet * 2;
            }
            else if (value == dealerValue)
            {
                player.Result = RoundResult.Push;
                player.Chips += player.Bet;
            }
            else
            {
                player.Result = RoundResult.Lose;
            }
        }
    }

    private string? CheckTurn(string connectionId)
    {
        if (_phase != GamePhase.PlayerTurn || _current < 0 || _current >= _players.Count)
            return "Сейчас не время хода.";
        if (_players[_current].ConnectionId != connectionId)
            return "Сейчас ходит другой игрок.";
        return null;
    }

    private void BuildDeck()
    {
        _deck.Clear();
        string[] suits = { "♠", "♥", "♦", "♣" };
        string[] ranks = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };

        foreach (var suit in suits)
        {
            foreach (var rank in ranks)
            {
                _deck.Add(new CardDto { Rank = rank, Suit = suit });
            }
        }

        for (int i = _deck.Count - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);
            (_deck[i], _deck[j]) = (_deck[j], _deck[i]);
        }
    }

    private CardDto Draw()
    {
        if (_deck.Count == 0)
            BuildDeck();

        var card = _deck[^1];
        _deck.RemoveAt(_deck.Count - 1);
        return card;
    }

    /// <summary>Стоимость руки: туз 11, пока не перебор, иначе 1.</summary>
    private static int HandValue(IEnumerable<CardDto> cards)
    {
        int total = 0;
        int aces = 0;

        foreach (var card in cards)
        {
            if (card.Hidden)
                continue;

            switch (card.Rank)
            {
                case "A":
                    total += 11;
                    aces++;
                    break;
                case "J":
                case "Q":
                case "K":
                    total += 10;
                    break;
                default:
                    total += int.Parse(card.Rank);
                    break;
            }
        }

        while (total > 21 && aces > 0)
        {
            total -= 10;
            aces--;
        }

        return total;
    }

    private static CardDto Clone(CardDto card) => new()
    {
        Rank = card.Rank,
        Suit = card.Suit,
        Hidden = card.Hidden
    };

    private JoinResult Ok(string connectionId) => new()
    {
        Ok = true,
        PlayerId = connectionId,
        State = Snapshot()
    };

    private static JoinResult Fail(string error) => new()
    {
        Ok = false,
        Error = error
    };

    private sealed class Player
    {
        public string ConnectionId { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public List<CardDto> Cards { get; } = new();
        public int Chips { get; set; }
        public int Bet { get; set; }
        public PlayerStatus Status { get; set; } = PlayerStatus.Waiting;
        public RoundResult Result { get; set; } = RoundResult.None;
    }
}
