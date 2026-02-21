using MachiKoro.Client;

class Program
{
    static async Task Main()
    {
        var app = new ClientApp();
        await app.RunAsync();
    }
}
