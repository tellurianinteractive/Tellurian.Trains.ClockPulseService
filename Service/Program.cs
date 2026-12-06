using Tellurian.Trains.ClockPulseApp.Service;

IHost host = Host.CreateDefaultBuilder(args)
    .ConfigureLogging(logging => logging.AddSimpleConsole(options =>
    {
        options.IncludeScopes = false;
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss";
    }))
    .ConfigureServices((context, services) =>
    {
        var configuration = context.Configuration;
        services.AddHostedService<Worker>(provider => new Worker(args, configuration, context.HostingEnvironment, provider.GetRequiredService<ILoggerFactory>().CreateLogger(Worker.ServiceName)));
        services.Configure<PulseGeneratorSettings>(
            configuration.GetSection(nameof(PulseGeneratorSettings)));

    })
    .Build();

await host.RunAsync();
