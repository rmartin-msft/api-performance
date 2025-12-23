
using System.ComponentModel;
using System.Diagnostics;

namespace proxyapi;

public class Program
{
    static string realApiUrl = String.Empty;
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services.AddAuthorization();

        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();
        builder.Services.AddHttpClient("realApiClient", client =>
        {
            client.Timeout = TimeSpan.FromMinutes(4);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        });

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseHttpsRedirection();

        app.UseAuthorization();

        string realApiPrefix = app.Configuration["realApiPrefix"] ?? "https://";
        string realapi = app.Configuration["realapi"] ?? "localhost:5265";
        bool useInternal = Boolean.Parse(app.Configuration["useInternal"] ?? "false");

        if (useInternal)
        {
            int firstPeriod = realapi.IndexOf('.');

            realApiUrl = realApiPrefix + realapi.Substring(0,firstPeriod) + ".internal" + realapi.Substring(firstPeriod);      

            app.Configuration["RealApiUrl"] = realApiUrl;

            Console.WriteLine(app.Configuration["RealApiUrl"]);            
        }                        

        

        app.MapGet("/proxyapi", async (HttpContext httpContext, IHttpClientFactory httpClientFactory) =>        
        {            
            var start = DateTime.UtcNow;         
            string realapi = app.Configuration["RealApiUrl"] ?? "http://localhost:5265";
            app.Logger.LogInformation($"starting /proxyapi call at {start}");
            app.Logger.LogInformation($"realapi at {realapi}");            

            var client = httpClientFactory.CreateClient("realApiClient");
            client.BaseAddress = new Uri(realapi);
            
            app.Logger.LogInformation($"Timeout for proxyapi client call is {client.Timeout.TotalSeconds} seconds");            

            var res = await client.GetAsync("/realapi");
            var stop = DateTime.UtcNow;

            string body = await res.Content.ReadAsStringAsync();

            string reply = $"Thanks for calling proxyapi at {start} - reply from realapi at {stop} {res} {body}";      

            app.Logger.LogInformation($"reply from realapi {reply}");
            
            return reply;
        });        

        app.Run();
    }
}
