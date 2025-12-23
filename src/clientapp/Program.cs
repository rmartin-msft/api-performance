using System.Diagnostics.CodeAnalysis;

namespace clientapp;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("Hello, World!");

        HttpClient client = new HttpClient();

        string proxyUrl = Environment.GetEnvironmentVariable("PROXY_API_FQDN") ?? "localhost:7014";

        client.BaseAddress = new Uri($"https://{proxyUrl}");
        client.Timeout = new TimeSpan(0,4,0);

        var res = await client.GetStringAsync("proxyapi");

        Console.WriteLine(res);

    }
}
