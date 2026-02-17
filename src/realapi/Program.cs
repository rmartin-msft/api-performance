
namespace realapi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services.AddAuthorization();

        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();

        builder.Services.AddRequestTimeouts(options =>
        {
            options.DefaultPolicy = new Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutPolicy
            {
                Timeout = TimeSpan.FromMinutes(6),
                TimeoutStatusCode = StatusCodes.Status408RequestTimeout
            };   
        });

        var app = builder.Build();
        app.UseRequestTimeouts();

        app.Logger.LogInformation($"**** Startup timeout is 6 minutes");

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseHttpsRedirection();

        app.UseAuthorization();


        app.MapGet("/realapi", async (HttpContext httpContext) =>
        {   
            Guid job = Guid.NewGuid();

            int waitDelay = Int32.Parse(app.Configuration["waitDelay"] ?? "0");
            var start = DateTime.UtcNow;         
            app.Logger.LogInformation($"starting /realapi call at {start} - waitDelay is set to {waitDelay}");            
            
            int totalWait = waitDelay;
            int delay = 30000;

            while (totalWait > 0)
            {                
                if (totalWait >= 30000)
                {
                    totalWait -= 30000;                                    
                }
                else
                {
                    delay = totalWait;
                    totalWait = 0;
                }

                await Task.Delay(delay);

                app.Logger.LogInformation($"Job {job} still waiting {delay}ms {totalWait}ms left");
            }
            

            var stop = DateTime.UtcNow;

            app.Logger.LogInformation($"Job {job}  completed sending reply back");

            var response = new { Message = "", Start = start, End = stop };

            // Serialize to JSON string
            string jsonString = System.Text.Json.JsonSerializer.Serialize(response);            

            return jsonString;
        })
        .WithName("realapi");

        app.Run();
    }
}
