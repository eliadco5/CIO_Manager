using CioManager.Service.Extensions;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting CIO Manager Service...");
    
    var builder = Host.CreateDefaultBuilder(args)
        .UseWindowsService(options =>
        {
            options.ServiceName = "CIO Manager Service";
        })
        .UseCioManagerSerilog()
        .ConfigureServices((context, services) =>
        {
            services.AddCioManagerServices(context.Configuration);
            services.AddCioManagerHealthChecks();
        });

    var host = builder.Build();
    await host.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}
