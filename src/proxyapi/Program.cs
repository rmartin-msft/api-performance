
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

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
            client.Timeout = TimeSpan.FromMinutes(10);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(10)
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
            app.Logger.LogInformation("Adding keep-alive timeout=600");

            client.DefaultRequestHeaders.Connection.Add("keep-alive");
            client.DefaultRequestHeaders.Add("keep-alive", "timeout=600");

            var callRealApi = client.GetAsync("/realapi");

            httpContext.Response.Headers["Content-Type"] = "text/plain; charset=utf-8";

            app.Logger.LogInformation("Configured to send chunked response");
            
            string working = " ";

            while (!callRealApi.IsCompleted)
            {
                var waitDelay = Task.Delay(TimeSpan.FromSeconds(30));
                var serverResponseTask = await Task.WhenAny(callRealApi, waitDelay);

                if (serverResponseTask == waitDelay)
                {
                    app.Logger.LogInformation("Sending chunked response");
                    await httpContext.Response.WriteAsync(working);
                    await httpContext.Response.Body.FlushAsync();
                }
            }

            var stop = DateTime.UtcNow;                                    

            string body = await callRealApi.Result.Content.ReadAsStringAsync();

            var proxyResponse = new
            {
                ProxyStart = start,
                ProxyStop = stop,
                realApiCode = callRealApi.Result.StatusCode,
                RealApiResponse = body
            };
            
            // Serialize to JSON string
            string reply = System.Text.Json.JsonSerializer.Serialize(proxyResponse);                       

            // string reply = $"Thanks for calling proxyapi at {start} - reply from realapi at {stop} {callRealApi.Result.StatusCode} {body}";      

            app.Logger.LogInformation($"reply from realapi {reply}");

            await httpContext.Response.WriteAsync(reply);
            
            await httpContext.Response.CompleteAsync();                                   
        });        

        app.Run();
    }
}
