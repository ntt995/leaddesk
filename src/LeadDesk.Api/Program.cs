using System.Text.Json.Serialization;
using LeadDesk.Api.Auth;
using LeadDesk.Api.Endpoints;
using LeadDesk.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;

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
// Liveness for Docker Compose: answers once the app is serving, which is after migrations and seeding.
builder.Services.AddHealthChecks();

// The API is a resource server: it validates Keycloak access tokens (signature from the realm's
// JWKS via OIDC discovery, issuer, audience, expiry) and never sees a password.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Auth:Authority"];
        options.Audience = builder.Configuration["Auth:Audience"];
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        // Keep OIDC claim names (sub, name, email) instead of the legacy SOAP claim URIs.
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "name";
        options.TokenValidationParameters.RoleClaimType = Permissions.RoleClaimType;
        options.Events = new JwtBearerEvents
        {
            // Every LeadDesk user is keyed by sub; a token without it is not a sign-in.
            OnTokenValidated = context =>
            {
                if (string.IsNullOrWhiteSpace(context.Principal?.FindFirst("sub")?.Value))
                {
                    context.Fail("The access token has no 'sub' claim.");
                }

                return Task.CompletedTask;
            },
        };
    });
// One policy per permission; the role-to-permission map lives only in Permissions.
var authorization = builder.Services.AddAuthorizationBuilder();
foreach (var permission in Permissions.All)
{
    authorization.AddPolicy(permission, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context => Permissions.Of(context.User).Contains(permission)));
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapLeadEndpoints();
app.MapMeEndpoints();

await app.Services.InitializeDatabaseAsync();

app.Run();
