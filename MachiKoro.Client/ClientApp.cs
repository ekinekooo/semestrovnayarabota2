using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using MachiKoro.Common;

namespace MachiKoro.Client;

public sealed class ClientApp
{
    private Socket _sock = null!;
    private readonly List<byte> _buffer = new();
    private string _username = "anon";
    private string _roomId = "";

    public async Task RunAsync()
    {
        Console.WriteLine("=== MachiKoro Console Client ===");

        Console.Write("Server IP (default 127.0.0.1): ");
        var ip = (Console.ReadLine() ?? "").Trim();
        if (string.IsNullOrWhiteSpace(ip)) ip = "127.0.0.1";

        Console.Write("Port (default 5050): ");
        var portStr = (Console.ReadLine() ?? "").Trim();
        int port = string.IsNullOrWhiteSpace(portStr) ? 5050 : int.Parse(portStr);

        Console.Write("Username: ");
        _username = (Console.ReadLine() ?? "").Trim();
        if (string.IsNullOrWhiteSpace(_username)) _username = "anon";

        _sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await _sock.ConnectAsync(new IPEndPoint(IPAddress.Parse(ip), port));
        _ = Task.Run(ReceiveLoopAsync);

        await SendAsync(new CbpFrame
        {
            Type = "HELLO",
            From = _username,
            BodyJson = JsonSerializer.Serialize(new HelloReq { username = _username })
        });

        await MenuLoopAsync();
    }

    private async Task MenuLoopAsync()
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine($"=== user={_username} room={(string.IsNullOrWhiteSpace(_roomId) ? "-" : _roomId)} ===");
            Console.WriteLine("1) Create room");
            Console.WriteLine("2) Join room");
            Console.WriteLine("3) Ready");
            Console.WriteLine("4) Roll");
            Console.WriteLine("5) Buy card");
            Console.WriteLine("6) Leave");
            Console.WriteLine("0) Exit");

            Console.Write("Select: ");
            var c = (Console.ReadLine() ?? "").Trim();

            if (c == "0") break;

            if (c == "1")
            {
                Console.Write("Max players (2-4, default 4): ");
                var maxStr = (Console.ReadLine() ?? "").Trim();
                int max = string.IsNullOrWhiteSpace(maxStr) ? 4 : int.Parse(maxStr);

                await SendAsync(new CbpFrame
                {
                    Type = "ROOM_CREATE",
                    From = _username,
                    BodyJson = JsonSerializer.Serialize(new RoomCreateReq { maxPlayers = max })
                });
            }
            else if (c == "2")
            {
                Console.Write("Room id: ");
                var id = (Console.ReadLine() ?? "").Trim();

                await SendAsync(new CbpFrame
                {
                    Type = "ROOM_JOIN",
                    From = _username,
                    BodyJson = JsonSerializer.Serialize(new RoomJoinReq { roomId = id })
                });
            }
            else if (c == "3")
            {
                await SendAsync(new CbpFrame
                {
                    Type = "READY",
                    From = _username,
                    RoomId = _roomId,
                    BodyJson = JsonSerializer.Serialize(new ReadyReq { ready = true })
                });
            }
            else if (c == "4")
            {
                await SendAsync(new CbpFrame
                {
                    Type = "ROLL",
                    From = _username,
                    RoomId = _roomId,
                    BodyJson = JsonSerializer.Serialize(new RollReq { diceCount = 1 })
                });
            }
            else if (c == "5")
            {
                Console.Write("Card (Wheat Field/Ranch/Bakery/Cafe/Forest/Convenience Store): ");
                var card = Console.ReadLine() ?? "";

                await SendAsync(new CbpFrame
                {
                    Type = "BUY",
                    From = _username,
                    RoomId = _roomId,
                    BodyJson = JsonSerializer.Serialize(new BuyReq { card = card })
                });
            }
            else if (c == "6")
            {
                await SendAsync(new CbpFrame { Type = "LEAVE", From = _username, RoomId = _roomId, BodyJson = "{}" });
                _roomId = "";
            }
        }

        try { _sock.Shutdown(SocketShutdown.Both); } catch { }
        try { _sock.Close(); } catch { }
    }

    private async Task SendAsync(CbpFrame f)
    {
        if (string.IsNullOrWhiteSpace(f.From)) f.From = _username;
        if (string.IsNullOrWhiteSpace(f.RoomId)) f.RoomId = _roomId;

        var bytes = CbpCodec.Encode(f);
        await _sock.SendAsync(bytes, SocketFlags.None);
    }

    private async Task ReceiveLoopAsync()
    {
        var recv = new byte[8192];

        try
        {
            while (true)
            {
                int n = await _sock.ReceiveAsync(recv, SocketFlags.None);
                if (n <= 0) break;

                for (int i = 0; i < n; i++) _buffer.Add(recv[i]);

                while (CbpCodec.TryExtractFrame(_buffer, out var f))
                    RenderIncoming(f);
            }
        }
        catch { }
    }

    private void RenderIncoming(CbpFrame f)
    {
        if (f.Type == "ROOM_OK")
        {
            var ok = JsonSerializer.Deserialize<RoomOk>(f.BodyJson);
            if (ok != null) _roomId = ok.roomId;
            Console.WriteLine($"[ROOM_OK] roomId={_roomId}");
            return;
        }

        if (f.Type == "ROLL_RES")
        {
            var rr = JsonSerializer.Deserialize<RollRes>(f.BodyJson);
            Console.WriteLine($"[ROLL] sum={rr?.sum}");
            return;
        }

        if (f.Type == "STATE")
        {
            var st = JsonSerializer.Deserialize<GameStateDto>(f.BodyJson);
            if (st == null) return;

            _roomId = st.roomId;

            Console.WriteLine($"--- STATE room={st.roomId} started={st.started} ---");
            Console.WriteLine($"Turn: {st.currentPlayer} | lastRoll={st.lastRollSum}");
            Console.WriteLine($"Info: {st.info}");
            foreach (var p in st.players)
            {
                Console.Write($"- {p.name} coins={p.coins} ready={p.ready} cards: ");
                foreach (var kv in p.cards) Console.Write($"{kv.Key}x{kv.Value} ");
                Console.WriteLine();
            }
            Console.WriteLine("-------------------------------------");
            return;
        }

        if (f.Type == "ERROR")
        {
            Console.WriteLine("[ERROR] " + f.BodyJson);
            return;
        }

        Console.WriteLine("[" + f.Type + "] " + f.BodyJson);
    }
}
