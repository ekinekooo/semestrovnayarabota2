using System.Net.Sockets;
using System.Text.Json;
using MachiKoro.Common;

namespace MachiKoro.Server;

public sealed class ClientSession
{
    private readonly Socket _socket;
    private readonly RoomManager _rooms;
    private readonly List<byte> _buffer = new();

    private bool _leftOrClosed = false;

    public string Username { get; private set; } = "anon";
    public string RoomId { get; set; } = "";

    public ClientSession(Socket socket, RoomManager rooms)
    {
        _socket = socket;
        _rooms = rooms;
    }

    public async Task RunAsync()
    {
        var recv = new byte[8192];

        try
        {
            while (true)
            {
                int n = await _socket.ReceiveAsync(recv, SocketFlags.None);
                if (n <= 0) break;

                for (int i = 0; i < n; i++)
                    _buffer.Add(recv[i]);

                while (CbpCodec.TryExtractFrame(_buffer, out var f))
                    await HandleAsync(f);
            }
        }
        catch
        {
        }
        finally
        {
            await CleanupAsync();
        }
    }

    public async Task SendAsync(CbpFrame f)
    {
        var bytes = CbpCodec.Encode(f);
        await _socket.SendAsync(bytes, SocketFlags.None);
    }

    public Task SendErrorAsync(string msg)
    {
        var dto = new ErrorDto { err = msg };
        return SendAsync(new CbpFrame
        {
            Type = "ERROR",
            From = "server",
            RoomId = RoomId,
            BodyJson = JsonSerializer.Serialize(dto)
        });
    }

    private async Task CleanupAsync()
    {
        if (_leftOrClosed) return;
        _leftOrClosed = true;

        try
        {
            await _rooms.LeaveAsync(this);
        }
        catch
        {
        }

        try { _socket.Shutdown(SocketShutdown.Both); } catch { }
        try { _socket.Close(); } catch { }
    }

    private async Task HandleAsync(CbpFrame f)
    {
        switch (f.Type)
        {
            case "HELLO":
            {
                var req = JsonSerializer.Deserialize<HelloReq>(f.BodyJson) ?? new HelloReq();
                Username = string.IsNullOrWhiteSpace(req.username) ? "anon" : req.username.Trim();

                await SendAsync(new CbpFrame
                {
                    Type = "OK",
                    From = "server",
                    BodyJson = "{\"msg\":\"HELLO_OK\"}"
                });
                break;
            }

            case "ROOM_CREATE":
            {
                var req = JsonSerializer.Deserialize<RoomCreateReq>(f.BodyJson) ?? new RoomCreateReq();
                var room = _rooms.CreateRoom(req.maxPlayers);

                RoomId = room.Id;
                await room.JoinAsync(this);

                await SendAsync(new CbpFrame
                {
                    Type = "ROOM_OK",
                    From = "server",
                    RoomId = room.Id,
                    BodyJson = JsonSerializer.Serialize(new RoomOk { roomId = room.Id })
                });

                await room.BroadcastStateAsync("Room created, host joined.");
                break;
            }

            case "ROOM_JOIN":
            {
                var req = JsonSerializer.Deserialize<RoomJoinReq>(f.BodyJson) ?? new RoomJoinReq();
                var room = _rooms.GetRoom(req.roomId);

                if (room == null)
                {
                    await SendErrorAsync("Room not found");
                    break;
                }

                RoomId = room.Id;
                await room.JoinAsync(this);

                await SendAsync(new CbpFrame
                {
                    Type = "ROOM_OK",
                    From = "server",
                    RoomId = room.Id,
                    BodyJson = JsonSerializer.Serialize(new RoomOk { roomId = room.Id })
                });

                await room.BroadcastStateAsync(Username + " joined.");
                break;
            }

            case "READY":
            {
                var req = JsonSerializer.Deserialize<ReadyReq>(f.BodyJson) ?? new ReadyReq();
                var room = _rooms.GetRoom(RoomId);

                if (room == null)
                {
                    await SendErrorAsync("Not in room");
                    break;
                }

                room.SetReady(this, req.ready);
                await room.BroadcastStateAsync(Username + " ready=" + req.ready);

                if (room.CanStart())
                    await room.StartAsync();

                break;
            }

            case "ROLL":
            {
                var room = _rooms.GetRoom(RoomId);
                if (room == null)
                {
                    await SendErrorAsync("Not in room");
                    break;
                }

                await room.RollAsync(this);
                break;
            }

            case "BUY":
            {
                var req = JsonSerializer.Deserialize<BuyReq>(f.BodyJson) ?? new BuyReq();
                var room = _rooms.GetRoom(RoomId);

                if (room == null)
                {
                    await SendErrorAsync("Not in room");
                    break;
                }

                try
                {
                    await room.BuyAsync(this, req.card);
                }
                catch (Exception ex)
                {
                    await SendErrorAsync(ex.Message);
                }

                break;
            }

            case "LEAVE":
            {
                await SendAsync(new CbpFrame
                {
                    Type = "LEAVE_OK",
                    From = "server",
                    RoomId = RoomId,
                    BodyJson = "{}"
                });

                await CleanupAsync();
                break;
            }

            default:
                await SendErrorAsync("Unknown type: " + f.Type);
                break;
        }
    }

    private sealed class ErrorDto
    {
        public string err { get; set; } = "";
    }
}