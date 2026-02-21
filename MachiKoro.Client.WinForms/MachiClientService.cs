using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;
using MachiKoro.Common;

namespace MachiKoro.Client.WinForms;

public sealed class MachiClientService
{
    private Socket? _sock;
    private readonly List<byte> _buffer = new();

    public bool IsConnected => _sock != null;
    public string Username { get; private set; } = "anon";
    public string RoomId { get; private set; } = "";

    public event Action<string>? OnLog;
    public event Action<RoomOk>? OnRoomOk;
    public event Action<RollRes>? OnRollRes;
    public event Action<GameStateDto>? OnState;
    public event Action<string>? OnError;
    public event Action? OnDisconnected;

    public async Task ConnectAsync(string ip, int port, string username)
    {
        if (_sock != null) return;

        Username = string.IsNullOrWhiteSpace(username) ? "anon" : username.Trim();

        _sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await _sock.ConnectAsync(new IPEndPoint(IPAddress.Parse(ip), port));

        Log("Connected to " + ip + ":" + port + " as " + Username);

        _ = Task.Run(ReceiveLoopAsync);

        await SendAsync(new CbpFrame
        {
            Type = "HELLO",
            From = Username,
            BodyJson = JsonSerializer.Serialize(new HelloReq { username = Username })
        });
    }

    public async Task DisconnectAsync()
    {
        var s = _sock;
        _sock = null;

        try { s?.Shutdown(SocketShutdown.Both); } catch { }
        try { s?.Close(); } catch { }

        OnDisconnected?.Invoke();
        await Task.CompletedTask;
    }

    public Task CreateRoomAsync(int maxPlayers) =>
        SendAsync(new CbpFrame
        {
            Type = "ROOM_CREATE",
            From = Username,
            BodyJson = JsonSerializer.Serialize(new RoomCreateReq { maxPlayers = maxPlayers })
        });

    public Task JoinRoomAsync(string roomId) =>
        SendAsync(new CbpFrame
        {
            Type = "ROOM_JOIN",
            From = Username,
            BodyJson = JsonSerializer.Serialize(new RoomJoinReq { roomId = roomId })
        });

    public Task ReadyAsync(bool ready = true) =>
        SendAsync(new CbpFrame
        {
            Type = "READY",
            From = Username,
            RoomId = RoomId,
            BodyJson = JsonSerializer.Serialize(new ReadyReq { ready = ready })
        });

    public Task RollAsync() =>
        SendAsync(new CbpFrame
        {
            Type = "ROLL",
            From = Username,
            RoomId = RoomId,
            BodyJson = JsonSerializer.Serialize(new RollReq { diceCount = 1 })
        });

    public Task BuyAsync(string card) =>
        SendAsync(new CbpFrame
        {
            Type = "BUY",
            From = Username,
            RoomId = RoomId,
            BodyJson = JsonSerializer.Serialize(new BuyReq { card = card })
        });

    private async Task SendAsync(CbpFrame f)
    {
        var s = _sock;
        if (s == null) { Error("Not connected"); return; }

        if (string.IsNullOrWhiteSpace(f.From)) f.From = Username;
        if (string.IsNullOrWhiteSpace(f.RoomId)) f.RoomId = RoomId;

        var bytes = CbpCodec.Encode(f);
        await s.SendAsync(bytes, SocketFlags.None);
    }

    private async Task ReceiveLoopAsync()
    {
        var recv = new byte[8192];

        try
        {
            while (true)
            {
                var s = _sock;
                if (s == null) break;

                int n = await s.ReceiveAsync(recv, SocketFlags.None);
                if (n <= 0) break;

                for (int i = 0; i < n; i++)
                    _buffer.Add(recv[i]);

                while (CbpCodec.TryExtractFrame(_buffer, out var f))
                    DispatchFrame(f);
            }
        }
        catch (Exception ex)
        {
            Error("ReceiveLoop error: " + ex.Message);
        }
        finally
        {
            await DisconnectAsync();
        }
    }

    private void DispatchFrame(CbpFrame f)
    {
        try
        {
            switch (f.Type)
            {
                case "ROOM_OK":
                {
                    var ok = JsonSerializer.Deserialize<RoomOk>(f.BodyJson);
                    if (ok != null)
                    {
                        RoomId = ok.roomId;
                        OnRoomOk?.Invoke(ok);
                        Log("Room OK: " + RoomId);
                    }
                    break;
                }

                case "ROLL_RES":
                {
                    var rr = JsonSerializer.Deserialize<RollRes>(f.BodyJson);
                    if (rr != null) OnRollRes?.Invoke(rr);
                    break;
                }

                case "STATE":
                {
                    var st = JsonSerializer.Deserialize<GameStateDto>(f.BodyJson);
                    if (st != null)
                    {
                        RoomId = st.roomId;
                        OnState?.Invoke(st);
                    }
                    break;
                }

                case "ERROR":
                    OnError?.Invoke(f.BodyJson);
                    break;

                default:
                    Log("[" + f.Type + "] " + f.BodyJson);
                    break;
            }
        }
        catch (Exception ex)
        {
            Error("Parse error: " + ex.Message);
        }
    }

    private void Log(string msg) => OnLog?.Invoke(msg);
    private void Error(string msg) => OnError?.Invoke(msg);
}
