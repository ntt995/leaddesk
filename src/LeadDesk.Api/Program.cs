using System.Text.Json.Serialization;
using LeadDesk.Api.Endpoints;
using LeadDesk.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("LeadDesk")
    ?? throw new InvalidOperationException("Connection string 'LeadDesk' is not configured.");
var databaseOptions = builder.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>()
    ?? new DatabaseOptions();

builder.Services.AddInfrastructure(connectionString, databaseOptions);
builder.Services.AddProblemDetails();
// A request the server cannot read (malformed JSON, unknown enum name, body too large) keeps its own
// 4xx status. In Development, Minimal APIs throw on these instead of writing the 400 themselves.
builder.Services.AddExceptionHandler(options => options.StatusCodeSelector = exception =>
    exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError);
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapLeadEndpoints();

await app.Services.InitializeDatabaseAsync();

app.Run();
