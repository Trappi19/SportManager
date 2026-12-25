namespace SportManager.Core.Contrats;

// Objets échangés en JSON entre l'API et ses clients (mobile et web).
// Toute modification ici change le contrat : prévenir l'autre moitié de l'équipe.

// ── Comptes ─────────────────────────────────────────────────────────

public record InscriptionRequete(string Pseudo, string MotDePasse, string NomEquipe);

public record ConnexionRequete(string Pseudo, string MotDePasse);

/// <summary>Jeton à renvoyer dans l'en-tête « Authorization: Bearer ... ».</summary>
public record SessionDto(string Jeton, DateTime ExpireLe, int IdUtilisateur, string Pseudo, bool EstAdmin);

// ── Équipe ──────────────────────────────────────────────────────────

public record BlessureDto(string Type, int Penalite, int MatchsRestants);

public record JoueurDto(
    int Id, string Nom, string Poste,
    int Defense, int Attaque, int Vitesse, int Endurance, int ScoreGeneral,
    int ButsMarques, bool Titulaire, BlessureDto? Blessure);

/// <summary>Niveau = score effectif des 7 titulaires (0-100), blessures comprises.</summary>
public record EquipeDto(int Id, string Nom, int Niveau, List<JoueurDto> Joueurs);

/// <summary>Aperçu d'une équipe : ce qu'on montre d'un adversaire avant un match.</summary>
public record EquipeResumeDto(int Id, string Nom, string? Manager, int Niveau);

public record RenommerRequete(string Nom);

/// <summary>Les 7 titulaires : 3 Poursuiveurs, 2 Batteurs, 1 Gardien, 1 Attrapeur.</summary>
public record CompositionRequete(List<int> Titulaires);

// ── Matchs ──────────────────────────────────────────────────────────

public record MatchResumeDto(
    int Id, string Mode, DateTime Date,
    int IdEquipe1, string NomEquipe1, int Score1,
    int IdEquipe2, string NomEquipe2, int Score2);

public record ButDto(int IdJoueur, string NomJoueur, int IdEquipe, int MiTemps);

public record BlessureMatchDto(int IdJoueur, string NomJoueur, int IdEquipe, string Type, int Penalite);

public record MatchDetailDto(MatchResumeDto Match, List<ButDto> Buts, List<BlessureMatchDto> Blessures);

// ── Salons ──────────────────────────────────────────────────────────

public record CreerSalonRequete(string Nom);

public record PretRequete(bool Pret);

/// <summary>
/// Statut : OUVERT (attend un adversaire), COMPLET (2 équipes), TERMINE (match joué), ANNULE.
/// Invite est null tant que personne n'a rejoint. IdMatch est rempli une fois le match joué.
/// </summary>
public record SalonDto(
    int Id, string Nom, string Statut,
    EquipeResumeDto Hote, bool HotePret,
    EquipeResumeDto? Invite, bool InvitePret,
    int? IdMatch);

/// <summary>Noms des événements SignalR envoyés par le serveur sur /hubs/salons.</summary>
public static class EvenementsSalon
{
    /// <summary>La liste des salons a changé. Sans donnée : recharger GET /api/salons.</summary>
    public const string ListeModifiee = "ListeModifiee";
    /// <summary>Mon salon a changé. Donnée : SalonDto.</summary>
    public const string SalonModifie = "SalonModifie";
    /// <summary>Le match de mon salon est joué. Donnée : MatchDetailDto.</summary>
    public const string MatchTermine = "MatchTermine";
}
