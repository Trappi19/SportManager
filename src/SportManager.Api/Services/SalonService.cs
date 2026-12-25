using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MySqlConnector;
using SportManager.Api.Donnees;
using SportManager.Core.Contrats;

namespace SportManager.Api.Services;

/// <summary>Canal temps réel. Le serveur y envoie les EvenementsSalon ; toutes les actions passent par l'API REST.</summary>
[Authorize]
public class SalonHub : Hub;

public class SalonService(BaseDeDonnees bdd, EquipeService equipes, MatchService matchs, IHubContext<SalonHub> hub)
{
    private const string Ouvert = "OUVERT", Complet = "COMPLET", Termine = "TERMINE", Annule = "ANNULE";
    private const int MinutesAvantAbandon = 30;

    private class SalonLigne
    {
        public int IdSalon { get; set; }
        public string Nom { get; set; } = "";
        public string Statut { get; set; } = "";
        public int IdHote { get; set; }
        public int? IdInvite { get; set; }
        public bool HotePret { get; set; }
        public bool InvitePret { get; set; }
        public int? IdMatch { get; set; }

        public string[] Participants => new[] { IdHote, IdInvite }.OfType<int>().Select(id => id.ToString()).ToArray();
    }

    /// <summary>Salons ouverts des autres managers, avec le niveau de l'équipe hôte.</summary>
    public async Task<List<SalonDto>> Ouverts(int idUtilisateur)
    {
        await using var conn = await bdd.Ouvrir();
        await FermerAbandonnes(conn);
        var salons = (await conn.QueryAsync<SalonLigne>(
            "SELECT * FROM salons WHERE statut = @Ouvert AND id_hote <> @idUtilisateur ORDER BY id_salon DESC;",
            new { Ouvert, idUtilisateur })).ToList();
        return await VersDtos(conn, salons);
    }

    /// <summary>Le salon où je suis en ce moment, ou null.</summary>
    public async Task<SalonDto?> Courant(int idUtilisateur)
    {
        await using var conn = await bdd.Ouvrir();
        await FermerAbandonnes(conn);
        var salon = await Actif(conn, idUtilisateur);
        return salon == null ? null : await VersDto(conn, salon);
    }

    public async Task<SalonDto> Creer(int idUtilisateur, string? nom)
    {
        nom = ErreurMetier.Texte(nom, "Nom du salon", 2, 50);
        await using var conn = await bdd.Ouvrir();
        await FermerAbandonnes(conn);
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        await VerifierLibre(conn, tx, idUtilisateur);

        int id = await conn.ExecuteScalarAsync<int>(@"
            INSERT INTO salons (nom, id_hote, date_activite) VALUES (@nom, @idUtilisateur, UTC_TIMESTAMP());
            SELECT LAST_INSERT_ID();", new { nom, idUtilisateur }, tx);
        var salon = await Lire(conn, tx, id);
        await tx.CommitAsync();

        await PrevenirListe();
        return await VersDto(conn, salon);
    }

    public async Task<SalonDto> Rejoindre(int idUtilisateur, int idSalon)
    {
        await using var conn = await bdd.Ouvrir();
        await FermerAbandonnes(conn);
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        await VerifierLibre(conn, tx, idUtilisateur);

        var salon = await Lire(conn, tx, idSalon);   // verrouille : un seul adversaire peut entrer
        if (salon.Statut != Ouvert) throw ErreurMetier.Conflit("Ce salon n'est plus disponible.");

        salon.Statut = Complet;
        salon.IdInvite = idUtilisateur;
        await Enregistrer(conn, tx, salon);
        await tx.CommitAsync();

        await PrevenirListe();
        return await PrevenirSalon(conn, salon);
    }

    /// <summary>L'hôte qui part ferme le salon ; l'invité qui part libère sa place.</summary>
    public async Task Quitter(int idUtilisateur, int idSalon)
    {
        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        var salon = await LireParticipant(conn, tx, idSalon, idUtilisateur);
        if (salon.Statut is not (Ouvert or Complet)) throw ErreurMetier.Conflit("Ce salon est déjà fermé.");

        var aPrevenir = salon.Participants;
        salon.HotePret = salon.InvitePret = false;
        if (salon.IdHote == idUtilisateur) salon.Statut = Annule;
        else { salon.Statut = Ouvert; salon.IdInvite = null; }
        await Enregistrer(conn, tx, salon);
        await tx.CommitAsync();

        await PrevenirListe();
        await PrevenirSalon(conn, salon, aPrevenir);
    }

    /// <summary>Quand les deux managers sont prêts, le match est joué dans la foulée.</summary>
    public async Task<SalonDto> ChangerPret(int idUtilisateur, int idSalon, bool pret)
    {
        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        var salon = await LireParticipant(conn, tx, idSalon, idUtilisateur);
        if (salon.Statut != Complet)
            throw ErreurMetier.Conflit(salon.Statut == Ouvert ? "Attends qu'un adversaire rejoigne le salon." : "Ce salon est fermé.");

        if (salon.IdHote == idUtilisateur) salon.HotePret = pret;
        else salon.InvitePret = pret;

        MatchDetailDto? detail = null;
        if (salon.HotePret && salon.InvitePret)
        {
            int hote   = await EquipeService.IdEquipe(conn, salon.IdHote, tx);
            int invite = await EquipeService.IdEquipe(conn, salon.IdInvite!.Value, tx);
            salon.IdMatch = await matchs.Jouer(conn, tx, MatchService.ModeJoueur, hote, invite);
            salon.Statut = Termine;
            detail = await MatchService.Detail(conn, salon.IdMatch.Value, tx);
        }
        await Enregistrer(conn, tx, salon);
        await tx.CommitAsync();

        var dto = await PrevenirSalon(conn, salon);
        if (detail != null) await hub.Clients.Users(salon.Participants).SendAsync(EvenementsSalon.MatchTermine, detail);
        return dto;
    }

    /// <summary>
    /// À appeler quand un manager change son équipe : l'aperçu est mis à jour et les deux
    /// doivent se redire prêts, pour que personne n'affronte une autre équipe que celle affichée.
    /// </summary>
    public async Task EquipeModifiee(int idUtilisateur)
    {
        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        var actif = await Actif(conn, idUtilisateur, tx);
        if (actif == null) return;

        var salon = await Lire(conn, tx, actif.IdSalon);
        if (salon.Statut is not (Ouvert or Complet)) return;
        salon.HotePret = salon.InvitePret = false;
        await Enregistrer(conn, tx, salon);
        await tx.CommitAsync();

        if (salon.Statut == Ouvert) await PrevenirListe();
        await PrevenirSalon(conn, salon);
    }

    // ── Accès à la base ─────────────────────────────────────────────

    private static Task<SalonLigne?> Actif(MySqlConnection conn, int idUtilisateur, MySqlTransaction? tx = null)
        => conn.QueryFirstOrDefaultAsync<SalonLigne>(
            "SELECT * FROM salons WHERE statut IN (@Ouvert, @Complet) AND @idUtilisateur IN (id_hote, id_invite);",
            new { Ouvert, Complet, idUtilisateur }, tx);

    /// <summary>Un manager ne peut être que dans un salon à la fois. Le verrou bloque les doubles clics.</summary>
    private static async Task VerifierLibre(MySqlConnection conn, MySqlTransaction tx, int idUtilisateur)
    {
        if (await conn.ExecuteScalarAsync<int?>(
                "SELECT id_utilisateur FROM utilisateurs WHERE id_utilisateur = @idUtilisateur FOR UPDATE;",
                new { idUtilisateur }, tx) == null)
            throw ErreurMetier.NonConnecte("Ce compte n'existe plus, reconnecte-toi.");
        if (await Actif(conn, idUtilisateur, tx) != null)
            throw ErreurMetier.Conflit("Tu es déjà dans un salon.");
    }

    private static async Task<SalonLigne> Lire(MySqlConnection conn, MySqlTransaction tx, int idSalon)
        => await conn.QueryFirstOrDefaultAsync<SalonLigne>(
               "SELECT * FROM salons WHERE id_salon = @idSalon FOR UPDATE;", new { idSalon }, tx)
           ?? throw ErreurMetier.Introuvable("Salon introuvable.");

    private static async Task<SalonLigne> LireParticipant(MySqlConnection conn, MySqlTransaction tx, int idSalon, int idUtilisateur)
    {
        var salon = await Lire(conn, tx, idSalon);
        return salon.IdHote == idUtilisateur || salon.IdInvite == idUtilisateur ? salon
            : throw ErreurMetier.Introuvable("Tu n'es pas dans ce salon.");
    }

    private static Task Enregistrer(MySqlConnection conn, MySqlTransaction tx, SalonLigne salon)
        => conn.ExecuteAsync(@"
            UPDATE salons SET statut = @Statut, id_invite = @IdInvite, hote_pret = @HotePret, invite_pret = @InvitePret,
                              id_match = @IdMatch, date_activite = UTC_TIMESTAMP()
            WHERE id_salon = @IdSalon;", salon, tx);

    private static Task FermerAbandonnes(MySqlConnection conn)
        => conn.ExecuteAsync(@"
            UPDATE salons SET statut = @Annule
            WHERE statut IN (@Ouvert, @Complet) AND date_activite < UTC_TIMESTAMP() - INTERVAL @MinutesAvantAbandon MINUTE;",
            new { Annule, Ouvert, Complet, MinutesAvantAbandon });

    // ── Conversion et notifications ─────────────────────────────────

    private async Task<List<SalonDto>> VersDtos(MySqlConnection conn, List<SalonLigne> salons)
    {
        var ids = salons.SelectMany(s => new[] { s.IdHote, s.IdInvite }).OfType<int>().Distinct().ToList();
        var resumes = await equipes.ResumesParManager(conn, ids);
        return salons.Select(s => new SalonDto(
            s.IdSalon, s.Nom, s.Statut, resumes[s.IdHote], s.HotePret,
            s.IdInvite is { } invite ? resumes[invite] : null, s.InvitePret, s.IdMatch)).ToList();
    }

    private async Task<SalonDto> VersDto(MySqlConnection conn, SalonLigne salon) => (await VersDtos(conn, [salon]))[0];

    private Task PrevenirListe() => hub.Clients.All.SendAsync(EvenementsSalon.ListeModifiee);

    private async Task<SalonDto> PrevenirSalon(MySqlConnection conn, SalonLigne salon, string[]? destinataires = null)
    {
        var dto = await VersDto(conn, salon);
        await hub.Clients.Users(destinataires ?? salon.Participants).SendAsync(EvenementsSalon.SalonModifie, dto);
        return dto;
    }
}
