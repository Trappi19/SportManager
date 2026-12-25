using System.Security.Claims;
using System.Text.Json;
using SportManager.Api.Services;
using SportManager.Core.Contrats;

namespace SportManager.Api.Endpoints;

/// <summary>Toutes les routes de l'API. La logique est dans Services/.</summary>
public static class Routes
{
    private static int Id(this ClaimsPrincipal u) => int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static void MapRoutes(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Comptes");
        auth.MapPost("/inscription", (InscriptionRequete r, CompteService s) => s.Inscrire(r))
            .WithSummary("Crée un compte avec son équipe et 11 joueurs. Le premier compte est admin.");
        auth.MapPost("/connexion", (ConnexionRequete r, CompteService s) => s.Connecter(r))
            .WithSummary("Renvoie un jeton valable 7 jours.");

        var equipe = app.MapGroup("/api/equipe").WithTags("Mon équipe").RequireAuthorization();
        equipe.MapGet("/", (ClaimsPrincipal u, EquipeService s) => s.MonEquipe(u.Id()))
            .WithSummary("Mon équipe, son niveau et ses joueurs.");
        equipe.MapPut("/", async (RenommerRequete r, ClaimsPrincipal u, EquipeService s) =>
        {
            await s.RenommerEquipe(u.Id(), r.Nom);
            return await s.MonEquipe(u.Id());
        }).WithSummary("Renomme mon équipe.");
        equipe.MapPut("/composition", async (CompositionRequete r, ClaimsPrincipal u, EquipeService s, SalonService salons) =>
        {
            await s.ChangerComposition(u.Id(), r.Titulaires);
            await salons.EquipeModifiee(u.Id());
            return await s.MonEquipe(u.Id());
        }).WithSummary("Choisit les 7 titulaires. Dans un salon, les deux managers repassent en « pas prêt ».");
        equipe.MapPut("/joueurs/{id:int}", async (int id, RenommerRequete r, ClaimsPrincipal u, EquipeService s) =>
        {
            await s.RenommerJoueur(u.Id(), id, r.Nom);
            return await s.MonEquipe(u.Id());
        }).WithSummary("Renomme un de mes joueurs.");

        var ia = app.MapGroup("/api/ia").WithTags("Contre l'IA").RequireAuthorization();
        ia.MapGet("/", (EquipeService s) => s.EquipesIa())
            .WithSummary("Équipes de l'IA, de la plus faible à la plus forte.");
        ia.MapPost("/{idEquipe:int}/match", (int idEquipe, ClaimsPrincipal u, MatchService s) => s.JouerContreIa(u.Id(), idEquipe))
            .WithSummary("Joue tout de suite un match contre cette équipe.");

        var matchs = app.MapGroup("/api/matchs").WithTags("Matchs").RequireAuthorization();
        matchs.MapGet("/", (ClaimsPrincipal u, MatchService s) => s.Historique(u.Id()))
            .WithSummary("Mes 100 derniers matchs, du plus récent au plus ancien.");
        matchs.MapGet("/{id:int}", (int id, ClaimsPrincipal u, MatchService s) => s.DetailPour(u.Id(), id))
            .WithSummary("Buts et blessures d'un de mes matchs.");

        var salonsApi = app.MapGroup("/api/salons").WithTags("Contre un joueur").RequireAuthorization();
        salonsApi.MapGet("/", (ClaimsPrincipal u, SalonService s) => s.Ouverts(u.Id()))
            .WithSummary("Salons à rejoindre, avec le niveau de l'équipe hôte.");
        salonsApi.MapGet("/courant", async (ClaimsPrincipal u, SalonService s) =>
                await s.Courant(u.Id()) is { } salon ? Results.Ok(salon) : Results.NoContent())
            .Produces<SalonDto>().Produces(204)
            .WithSummary("Le salon où je suis, ou 204 si je ne suis dans aucun.");
        salonsApi.MapPost("/", (CreerSalonRequete r, ClaimsPrincipal u, SalonService s) => s.Creer(u.Id(), r.Nom))
            .WithSummary("Crée un salon et attend un adversaire.");
        salonsApi.MapPost("/{id:int}/rejoindre", (int id, ClaimsPrincipal u, SalonService s) => s.Rejoindre(u.Id(), id))
            .WithSummary("Rejoint un salon ouvert.");
        salonsApi.MapPost("/{id:int}/quitter", async (int id, ClaimsPrincipal u, SalonService s) =>
        {
            await s.Quitter(u.Id(), id);
            return Results.NoContent();
        }).Produces(204).WithSummary("Quitte le salon. Si c'est l'hôte, le salon est annulé.");
        salonsApi.MapPost("/{id:int}/pret", (int id, PretRequete r, ClaimsPrincipal u, SalonService s) => s.ChangerPret(u.Id(), id, r.Pret))
            .WithSummary("Se déclare prêt (ou non). Quand les deux le sont, le match est joué.");

        var admin = app.MapGroup("/api/admin").WithTags("Sauvegarde (admin)")
            .RequireAuthorization(p => p.RequireRole(JetonService.RoleAdmin));
        admin.MapGet("/sauvegarde", async (SauvegardeService s) => Results.File(
                JsonSerializer.SerializeToUtf8Bytes(await s.Exporter(), JsonSerializerOptions.Web),
                "application/json", $"sportmanager-{DateTime.Now:yyyy-MM-dd-HHmm}.json"))
            .WithSummary("Télécharge toute la base en JSON.");
        admin.MapPost("/restauration", async (Sauvegarde sauvegarde, SauvegardeService s) =>
        {
            await s.Restaurer(sauvegarde);
            return Results.NoContent();
        }).Produces(204).WithSummary("Remplace TOUTE la base par une sauvegarde.");
    }
}
