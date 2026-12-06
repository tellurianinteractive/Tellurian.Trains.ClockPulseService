using Microsoft.Extensions.Options;
using Tellurian.Trains.ClockPulseApp.Service;
using Tellurian.Trains.ClockPulseApp.Service.Settings;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureLogging(logging => logging.AddSimpleConsole(options =>
    {
        options.IncludeScopes = false;
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss";
    }))
    .ConfigureServices((context, services) =>
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IValidateOptions<PulseGeneratorSettings>, PulseGeneratorSettingsValidator>();
        services.AddOptions<PulseGeneratorSettings>()
            .Bind(context.Configuration.GetSection(nameof(PulseGeneratorSettings)))
            .ValidateOnStart();
        services.AddHostedService(provider => new Worker(
            args,
            provider.GetRequiredService<IOptions<PulseGeneratorSettings>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILoggerFactory>().CreateLogger(Worker.ServiceName)));
    })
    .Build();

await host.RunAsync();
