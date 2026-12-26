using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SportManager.Core.Contrats;

namespace SportManager.Mobile.Services;

/// <summary>Erreur à montrer au joueur. NonConnecte : il faut repasser par la page de connexion.</summary>
public class ApiException(string message, bool nonConnecte = false) : Exception(message)
{
    public bool NonConnecte { get; } = nonConnecte;
}

/// <summary>Toutes les routes de l'API, une méthode par route. Aucune règle du jeu ici : le serveur décide.</summary>
public class ApiClient
{
    private static readonly TimeSpan DelaiNormal = TimeSpan.FromSeconds(10), DelaiSauvegarde = TimeSpan.FromMinutes(2);

    // Le délai est géré par appel, dans Envoyer
    private readonly HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Par exemple http://192.168.1.20:5000, sans / à la fin.</summary>
    public string Adresse { get; set; } = "http://localhost:5000";
    public string? Jeton { get; set; }

    // ── Comptes ─────────────────────────────────────────────────────
    public Task<SessionDto> Inscrire(InscriptionRequete r) => Appeler<SessionDto>(HttpMethod.Post, "auth/inscription", r);
    public Task<SessionDto> Connecter(ConnexionRequete r) => Appeler<SessionDto>(HttpMethod.Post, "auth/connexion", r);

    // ── Mon équipe ──────────────────────────────────────────────────
    public Task<EquipeDto> MonEquipe() => Appeler<EquipeDto>(HttpMethod.Get, "equipe");
    public Task<EquipeDto> RenommerEquipe(string nom) => Appeler<EquipeDto>(HttpMethod.Put, "equipe", new RenommerRequete(nom));
    public Task<EquipeDto> RenommerJoueur(int id, string nom) => Appeler<EquipeDto>(HttpMethod.Put, $"equipe/joueurs/{id}", new RenommerRequete(nom));
    public Task<EquipeDto> ChangerComposition(List<int> titulaires) => Appeler<EquipeDto>(HttpMethod.Put, "equipe/composition", new CompositionRequete(titulaires));

    // ── Contre l'IA et historique ───────────────────────────────────
    public Task<List<EquipeResumeDto>> EquipesIa() => Appeler<List<EquipeResumeDto>>(HttpMethod.Get, "ia");
    public Task<MatchDetailDto> JouerContreIa(int idEquipe) => Appeler<MatchDetailDto>(HttpMethod.Post, $"ia/{idEquipe}/match");
    public Task<List<MatchResumeDto>> Historique() => Appeler<List<MatchResumeDto>>(HttpMethod.Get, "matchs");
    public Task<MatchDetailDto> Match(int id) => Appeler<MatchDetailDto>(HttpMethod.Get, $"matchs/{id}");

    // ── Salons ──────────────────────────────────────────────────────
    public Task<List<SalonDto>> Salons() => Appeler<List<SalonDto>>(HttpMethod.Get, "salons");
    public Task<SalonDto> CreerSalon(string nom) => Appeler<SalonDto>(HttpMethod.Post, "salons", new CreerSalonRequete(nom));
    public Task<SalonDto> RejoindreSalon(int id) => Appeler<SalonDto>(HttpMethod.Post, $"salons/{id}/rejoindre");
    public Task<SalonDto> ChangerPret(int id, bool pret) => Appeler<SalonDto>(HttpMethod.Post, $"salons/{id}/pret", new PretRequete(pret));
    public async Task QuitterSalon(int id) => (await Envoyer(HttpMethod.Post, $"salons/{id}/quitter")).Dispose();

    /// <summary>Le salon où je suis, ou null (le serveur répond alors 204, sans contenu).</summary>
    public async Task<SalonDto?> SalonCourant()
    {
        using var reponse = await Envoyer(HttpMethod.Get, "salons/courant");
        return reponse.StatusCode == HttpStatusCode.NoContent ? null : await Lire<SalonDto>(reponse);
    }

    // ── Administration ──────────────────────────────────────────────
    public async Task<byte[]> Sauvegarde()
    {
        using var reponse = await Envoyer(HttpMethod.Get, "admin/sauvegarde", delai: DelaiSauvegarde);
        return await reponse.Content.ReadAsByteArrayAsync();
    }

    public async Task Restaurer(byte[] sauvegarde)
    {
        var contenu = new ByteArrayContent(sauvegarde);
        contenu.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        (await Envoyer(HttpMethod.Post, "admin/restauration", contenu, DelaiSauvegarde)).Dispose();
    }

    // ── Outils ──────────────────────────────────────────────────────

    /// <summary>Complète ce que tape le joueur : « 192.168.1.20 » devient « http://192.168.1.20:5000 ». Null si invalide.</summary>
    public static string? NormaliserAdresse(string? saisie)
    {
        saisie = saisie?.Trim().TrimEnd('/') ?? "";
        bool protocole = saisie.Contains("://");
        if (saisie == "" || !Uri.TryCreate(protocole ? saisie : "http://" + saisie, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.Host == "")
            return null;
        // Sans protocole ni port, on vise le port de l'API en local
        int port = !protocole && !saisie.EndsWith($":{uri.Port}") ? 5000 : uri.Port;
        return new UriBuilder(uri.Scheme, uri.Host, port).Uri.GetLeftPart(UriPartial.Authority);
    }

    private async Task<T> Appeler<T>(HttpMethod methode, string route, object? corps = null)
    {
        using var reponse = await Envoyer(methode, route, corps == null ? null : JsonContent.Create(corps, corps.GetType()));
        return await Lire<T>(reponse);
    }

    private async Task<HttpResponseMessage> Envoyer(
        HttpMethod methode, string route, HttpContent? contenu = null, TimeSpan? delai = null)
    {
        using var requete = new HttpRequestMessage(methode, $"{Adresse}/api/{route}") { Content = contenu };
        if (Jeton != null) requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Jeton);

        HttpResponseMessage reponse;
        try
        {
            using var limite = new CancellationTokenSource(delai ?? DelaiNormal);
            reponse = await http.SendAsync(requete, limite.Token);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException)
        {
            throw new ApiException($"Le serveur ne répond pas ({Adresse}). Vérifie qu'il est lancé et que l'adresse est bonne.");
        }

        if (reponse.IsSuccessStatusCode) return reponse;
        using (reponse) throw await Erreur(reponse);
    }

    private static async Task<T> Lire<T>(HttpResponseMessage reponse)
    {
        try { return await reponse.Content.ReadFromJsonAsync<T>() ?? throw new JsonException(); }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            throw new ApiException("Réponse illisible : cette adresse n'est peut-être pas celle de SportManager.");
        }
    }

    private record MessageErreur(string? Message);

    private static async Task<ApiException> Erreur(HttpResponseMessage reponse)
    {
        string? message = null;
        try { message = (await reponse.Content.ReadFromJsonAsync<MessageErreur>())?.Message; }
        catch (Exception e) when (e is JsonException or NotSupportedException) { }   // réponse vide ou pas en JSON

        return new ApiException(message ?? reponse.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Ta session a expiré, reconnecte-toi.",
            HttpStatusCode.Forbidden    => "Réservé à l'administrateur.",
            _ => $"Le serveur a répondu une erreur ({(int)reponse.StatusCode}).",
        }, reponse.StatusCode == HttpStatusCode.Unauthorized);
    }
}
