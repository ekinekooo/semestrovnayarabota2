using MachiKoro.Server;

class Program
{
    static async Task Main(string[] args)
    {
        int port = 5050;
        if (args.Length >= 1 && int.TryParse(args[0], out var p)) port = p;

        var host = new ServerHost(port);
        await host.RunAsync();
    }
}
