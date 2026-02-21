using System.Net;
using System.Net.Sockets;

namespace MachiKoro.Server;

public sealed class ServerHost
{
    private readonly Socket _listener;
    private readonly RoomManager _rooms = new();

    public ServerHost(int port)
    {
        _listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        _listener.Bind(new IPEndPoint(IPAddress.Any, port));
        _listener.Listen(100);
    }

    public async Task RunAsync()
    {
        Console.WriteLine("MachiKoro Server started.");
        while (true)
        {
            var client = await _listener.AcceptAsync();
            var session = new ClientSession(client, _rooms);
            _ = Task.Run(() => session.RunAsync());
        }
    }
}
