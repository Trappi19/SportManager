using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;
using MySqlConnector;
using Scalar.AspNetCore;
using SportManager.Api.Donnees;
using SportManager.Api.Endpoints;
using SportManager.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Réglages propres à chaque PC (mot de passe MariaDB). Les variables d'environnement restent prioritaires.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true).AddEnvironmentVariables();

builder.Services.AddSingleton<BaseDeDonnees>();
builder.Services.AddSingleton<JetonService>();
builder.Services.AddSingleton<CompteService>();
builder.Services.AddSingleton<EquipeService>();
builder.Services.AddSingleton<MatchService>();
builder.Services.AddSingleton<SalonService>();
builder.Services.AddSingleton<SauvegardeService>();
builder.Services.AddSignalR();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JetonService>((options, jetons) =>
    {
        options.TokenValidationParameters = jetons.Validation;
        // Un WebSocket ne peut pas envoyer d'en-tête : SignalR passe le jeton dans l'URL
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = contexte =>
            {
                if (contexte.Request.Path.StartsWithSegments("/hubs"))
                    contexte.Token = contexte.Request.Query["access_token"];
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

// Le site web tourne sur une autre adresse pendant le développement.
// Tout autoriser est sans danger ici : l'accès dépend du jeton, pas de cookies.
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "SportManager";
    doc.Components ??= new OpenApiComponents();
    doc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    doc.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
    };
    doc.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", doc)] = [] }];
    return Task.CompletedTask;
}));

var app = builder.Build();
await app.Services.GetRequiredService<BaseDeDonnees>().Initialiser();

app.UseCors();
app.Use(async (contexte, suite) =>
{
    try { await suite(contexte); }
    catch (ErreurMetier e)
    {
        contexte.Response.StatusCode = e.CodeHttp;
        await contexte.Response.WriteAsJsonAsync(new { message = e.Message });
    }
    catch (BadHttpRequestException e)
    {
        contexte.Response.StatusCode = e.StatusCode;
        await contexte.Response.WriteAsJsonAsync(new { message = "Données illisibles ou incomplètes." });
    }
    catch (MySqlException e) when (e.ErrorCode is MySqlErrorCode.LockDeadlock or MySqlErrorCode.LockWaitTimeout)
    {
        contexte.Response.StatusCode = 409;   // la transaction a été annulée, rien n'est enregistré
        await contexte.Response.WriteAsJsonAsync(new { message = "Trop d'actions en même temps, réessaie." });
    }
});
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference();   // documentation interactive : /scalar
app.MapRoutes();
app.MapHub<SalonHub>("/hubs/salons");

app.Run();
