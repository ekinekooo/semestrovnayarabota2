using System.Text.Json;
using MachiKoro.Common;

namespace MachiKoro.Server;

public sealed class GameRoom
{
    public string Id { get; }
    public int MaxPlayers { get; }

    private readonly RoomManager _mgr;
    private readonly object _lock = new();

    private bool _started = false;
    private readonly List<ClientSession> _players = new();
    private readonly Dictionary<string, PlayerState> _state = new();

    private int _turnIndex = 0;
    private int _lastRoll = 0;
    private readonly Random _rng = new();

    private readonly Dictionary<string, int> _prices = new()
    {
        ["Wheat Field"] = 1,
        ["Ranch"] = 1,
        ["Bakery"] = 1,
        ["Cafe"] = 2,
        ["Forest"] = 3,
        ["Convenience Store"] = 2
    };

    public GameRoom(string id, int maxPlayers, RoomManager mgr)
    {
        Id = id;
        MaxPlayers = Math.Clamp(maxPlayers, 2, 4);
        _mgr = mgr;
    }

    public async Task JoinAsync(ClientSession s)
    {
        lock (_lock)
        {
            if (_started) throw new InvalidOperationException("Game already started");
            if (_players.Count >= MaxPlayers) throw new InvalidOperationException("Room full");

            if (_players.Contains(s)) return;

            _players.Add(s);
            _state[s.Username] = PlayerState.NewPlayer(s.Username);
        }

        await BroadcastStateAsync(s.Username + " joined room " + Id);
    }

    public async Task LeaveAsync(ClientSession s)
    {
        bool becameEmpty = false;
        string? info = null;

        lock (_lock)
        {
            _players.Remove(s);
            _state.Remove(s.Username);
            s.RoomId = "";

            if (_players.Count == 0)
            {
                becameEmpty = true;
                _started = false;
                _turnIndex = 0;
            }
            else
            {
                if (_turnIndex >= _players.Count) _turnIndex = 0;

                // Eğer oyun sırasında biri çıktıysa ve tek kişi kaldıysa kazanan ilan et
                if (_started && _players.Count == 1)
                {
                    var winner = _players[0].Username;
                    _started = false;
                    info = "Game Over! Winner: " + winner + " (other player left)";
                }
                else
                {
                    info = s.Username + " left.";
                }
            }
        }

        if (becameEmpty)
            _mgr.RemoveRoom(Id);
        else if (info != null)
            await BroadcastStateAsync(info);
    }

    public void SetReady(ClientSession s, bool ready)
    {
        lock (_lock)
        {
            if (_state.TryGetValue(s.Username, out var ps))
                ps.Ready = ready;
        }
    }

    public bool CanStart()
    {
        lock (_lock)
        {
            if (_started) return false;
            if (_players.Count < 2) return false;
            return _state.Values.All(p => p.Ready);
        }
    }

    public async Task StartAsync()
    {
        lock (_lock)
        {
            if (_started) return;
            _started = true;
            _turnIndex = 0;
            _lastRoll = 0;
        }
        await BroadcastStateAsync("Game started!");
    }

    private string CurrentPlayerName()
    {
        lock (_lock)
        {
            if (_players.Count == 0) return "";
            return _players[_turnIndex].Username;
        }
    }

    public async Task RollAsync(ClientSession s)
    {
        var cur = CurrentPlayerName();
        if (!string.Equals(s.Username?.Trim(), cur?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await s.SendErrorAsync("Not your turn");
            return;
        }

        int d1 = _rng.Next(1, 7);
        int sum = d1;

        lock (_lock) _lastRoll = sum;

        ApplyIncome(sum, s.Username);

       
        string stateInfo;
        lock (_lock)
        {
            var (eliminated, winner) = EliminateBankruptPlayersLocked();

            if (!string.IsNullOrWhiteSpace(winner))
            {
                stateInfo = "Game Over! Winner: " + winner;
                if (eliminated.Count > 0)
                    stateInfo += " | Eliminated: " + string.Join(", ", eliminated);
            }
            else
            {
                stateInfo = "Rolled " + sum + ". Now buy one card.";
                if (eliminated.Count > 0)
                    stateInfo += " Eliminated: " + string.Join(", ", eliminated) + ".";
            }
        }

        await BroadcastAsync(new CbpFrame
        {
            Type = "ROLL_RES",
            From = "server",
            RoomId = Id,
            BodyJson = JsonSerializer.Serialize(new RollRes { d1 = d1, d2 = 0, sum = sum })
        });

        await BroadcastStateAsync(stateInfo);
    }

    public async Task BuyAsync(ClientSession s, string card)
    {
        card = (card ?? "").Trim();
        if (string.IsNullOrWhiteSpace(card) || !_prices.ContainsKey(card))
        {
            await s.SendErrorAsync("Unknown card");
            return;
        }

        var cur = CurrentPlayerName();
        if (!string.Equals(s.Username?.Trim(), cur?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await s.SendErrorAsync("Not your turn");
            return;
        }

        int price = _prices[card];
        string info;

        lock (_lock)
        {
            if (!_state.TryGetValue(s.Username, out var ps))
                throw new InvalidOperationException("Player state not found");

            if (ps.Coins < price)
            {
                info = "__NOT_ENOUGH_COINS__";
            }
            else
            {
                ps.Coins -= price;
                if (!ps.Cards.ContainsKey(card)) ps.Cards[card] = 0;
                ps.Cards[card] += 1;

                if (_players.Count > 0)
                    _turnIndex = (_turnIndex + 1) % _players.Count;

                _lastRoll = 0;

                // Satın alma sonrası iflas/elenme + winner kontrolü
                var (eliminated, winner) = EliminateBankruptPlayersLocked();

                if (!string.IsNullOrWhiteSpace(winner))
                {
                    info = "Game Over! Winner: " + winner;
                    if (eliminated.Count > 0)
                        info += " | Eliminated: " + string.Join(", ", eliminated);
                }
                else
                {
                    info = s.Username + " bought " + card + ".";

                    if (eliminated.Count > 0)
                        info += " Eliminated: " + string.Join(", ", eliminated) + ".";

                    if (_players.Count > 0)
                        info += " Next turn: " + _players[_turnIndex].Username;
                }
            }
        }

        if (info == "__NOT_ENOUGH_COINS__")
        {
            await s.SendErrorAsync("Not enough coins");
            return;
        }

        await BroadcastStateAsync(info);
    }

    private void ApplyIncome(int sum, string active)
    {
        lock (_lock)
        {
            if (!_state.ContainsKey(active)) return;

            if (sum == 3)
            {
                foreach (var p in _state.Values)
                {
                    if (p.Name == active) continue;
                    int cafes = p.Cards.TryGetValue("Cafe", out var c) ? c : 0;
                    if (cafes <= 0) continue;

                    int need = cafes;
                    var act = _state[active];
                    int pay = Math.Min(need, act.Coins);
                    act.Coins -= pay;
                    p.Coins += pay;
                }
            }

            if (sum == 1)
                foreach (var p in _state.Values)
                    p.Coins += (p.Cards.TryGetValue("Wheat Field", out var w) ? w : 0);

            if (sum == 2)
                foreach (var p in _state.Values)
                    p.Coins += (p.Cards.TryGetValue("Ranch", out var r) ? r : 0);

            if (sum == 5)
                foreach (var p in _state.Values)
                    p.Coins += (p.Cards.TryGetValue("Forest", out var f) ? f : 0);

            if (sum == 2 || sum == 3)
            {
                if (_state.TryGetValue(active, out var act))
                    act.Coins += (act.Cards.TryGetValue("Bakery", out var b) ? b : 0);
            }

            if (sum == 4)
            {
                if (_state.TryGetValue(active, out var act))
                    act.Coins += (act.Cards.TryGetValue("Convenience Store", out var cs) ? cs : 0) * 3;
            }
        }
    }

    
    private (List<string> eliminated, string? winner) EliminateBankruptPlayersLocked()
    {
        var eliminated = new List<string>();

        for (int i = _players.Count - 1; i >= 0; i--)
        {
            var session = _players[i];

            if (!_state.TryGetValue(session.Username, out var ps))
                continue;

            if (ps.Coins > 0)
                continue; // 0 ve altı elenecek

            eliminated.Add(session.Username);

            _players.RemoveAt(i);
            _state.Remove(session.Username);
            session.RoomId = "";

            if (i < _turnIndex) _turnIndex--;
        }

        if (_players.Count == 0)
        {
            _turnIndex = 0;
            _started = false;
            return (eliminated, null);
        }

        if (_turnIndex >= _players.Count)
            _turnIndex = 0;

        string? winner = (_started && _players.Count == 1) ? _players[0].Username : null;
        if (winner != null)
            _started = false;

        return (eliminated, winner);
    }

    public async Task BroadcastStateAsync(string info)
    {
        var dto = BuildState(info);
        await BroadcastAsync(new CbpFrame
        {
            Type = "STATE",
            From = "server",
            RoomId = Id,
            BodyJson = JsonSerializer.Serialize(dto)
        });
    }

    private GameStateDto BuildState(string info)
    {
        lock (_lock)
        {
            return new GameStateDto
            {
                roomId = Id,
                started = _started,
                currentPlayer = _players.Count == 0 ? "" : _players[_turnIndex].Username,
                lastRollSum = _lastRoll,
                info = info,
                market = _prices.Keys.ToDictionary(k => k, _ => -1),
                players = _state.Values.Select(p => p.ToDto()).ToList()
            };
        }
    }

    private Task BroadcastAsync(CbpFrame f)
    {
        List<ClientSession> targets;
        lock (_lock) targets = _players.ToList();
        return Task.WhenAll(targets.Select(s => s.SendAsync(f)));
    }

    private sealed class PlayerState
    {
        public string Name { get; }
        public int Coins { get; set; }
        public Dictionary<string, int> Cards { get; } = new();
        public Dictionary<string, bool> Landmarks { get; } = new();
        public bool Ready { get; set; }

        private PlayerState(string name) { Name = name; }

        public static PlayerState NewPlayer(string name)
        {
            var ps = new PlayerState(name) { Coins = 3, Ready = false };
            ps.Cards["Wheat Field"] = 1;
            ps.Cards["Bakery"] = 1;
            ps.Landmarks["Train Station"] = false;
            ps.Landmarks["Shopping Mall"] = false;
            return ps;
        }

        public PlayerDto ToDto() => new PlayerDto
        {
            name = Name,
            coins = Coins,
            cards = new Dictionary<string, int>(Cards),
            landmarks = new Dictionary<string, bool>(Landmarks),
            ready = Ready
        };
    }
}