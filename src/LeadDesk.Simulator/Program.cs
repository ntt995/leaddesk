using LeadDesk.Simulator;

// Plays the clinic booking platform locally: posts fake leads to LeadDesk's intake API with Client Credentials.
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<SimulatorOptions>()
    .Bind(builder.Configuration.GetSection(SimulatorOptions.SectionName))
    .Validate(
        options => options.IsValid(),
        "Simulator needs absolute ApiBaseUrl and Authority URLs, a ClientId, a ClientSecret and a positive Interval.")
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(15) });
builder.Services.AddSingleton(_ => new SampleLeads(Random.Shared));
builder.Services.AddSingleton<TokenClient>();
builder.Services.AddSingleton<LeadDelivery>();
builder.Services.AddHostedService<SimulatorWorker>();

await builder.Build().RunAsync();
