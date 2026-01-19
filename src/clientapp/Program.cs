using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace clientapp;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("Hello, World!");

        HttpClient client = new HttpClient();

        string proxyUrl = Environment.GetEnvironmentVariable("PROXY_API_FQDN") ?? "localhost:7014";
        int clientTimeoutSeconds = Int32.Parse(Environment.GetEnvironmentVariable("CLIENT_TIMEOUT") ?? "240");

        client.BaseAddress = new Uri($"https://{proxyUrl}");
        client.Timeout = new TimeSpan(0,0,clientTimeoutSeconds);
            
        client.DefaultRequestHeaders.Connection.Add("Keep-Alive");
        client.DefaultRequestHeaders.Add("Keep-Alive", "timeout=600");
        

        Console.WriteLine($"Client timeout is ({client.Timeout.TotalSeconds})secs");

        var res = await client.GetAsync("proxyapi", HttpCompletionOption.ResponseHeadersRead);

        res.EnsureSuccessStatusCode();

        using (var stream = await res.Content.ReadAsStreamAsync())
        using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8))
        {
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                // Process each chunk/line as it arrives
                Console.WriteLine($"{line}");
            }
        }

        //Console.WriteLine(res);

    }
}
