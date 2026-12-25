using Dapper;
using MySqlConnector;
using SportManager.Api.Donnees;
using SportManager.Core.Contrats;
using SportManager.Core.Jeu;

namespace SportManager.Api.Services;

/// <summary>Une ligne de la table joueurs, avec sa blessure éventuelle.</summary>
public class JoueurLigne
{
    public int IdJoueur { get; set; }
    public int IdEquipe { get; set; }
    public string Nom { get; set; } = "";
    public string Poste { get; set; } = "";
    public int Defense { get; set; }
    public int Attaque { get; set; }
    public int Vitesse { get; set; }
    public int Endurance { get; set; }
    public int ButsMarques { get; set; }
    public bool Titulaire { get; set; }
    public int MatchsRestants { get; set; }
    public string? TypeBlessure { get; set; }
    public int? Penalite { get; set; }

    public JoueurEnJeu EnJeu() => new(IdJoueur, Poste, Defense, Attaque, Vitesse, Endurance, Penalite ?? 0);

    public JoueurDto VersDto() => new(
        IdJoueur, Nom, Poste, Defense, Attaque, Vitesse, Endurance,
        Regles.ScoreGeneral(Defense, Attaque, Vitesse, Endurance), ButsMarques, Titulaire,
        TypeBlessure == null ? null : new BlessureDto(TypeBlessure, Penalite ?? 0, MatchsRestants));
}

public class EquipeService(BaseDeDonnees bdd)
{
    private class EquipeLigne
    {
        public int IdEquipe { get; set; }
        public string Nom { get; set; } = "";
        public int? IdUtilisateur { get; set; }
        public string? Pseudo { get; set; }
    }

    public async Task<EquipeDto> MonEquipe(int idUtilisateur)
    {
        await using var conn = await bdd.Ouvrir();
        int idEquipe = await IdEquipe(conn, idUtilisateur);
        var nom = await conn.ExecuteScalarAsync<string>("SELECT nom FROM equipes WHERE id_equipe = @idEquipe;", new { idEquipe });
        var joueurs = await Joueurs(conn, [idEquipe]);
        return new EquipeDto(idEquipe, nom!, Niveau(joueurs), joueurs.Select(j => j.VersDto()).ToList());
    }

    public async Task RenommerEquipe(int idUtilisateur, string? nom)
    {
        nom = ErreurMetier.Texte(nom, "Nom d'équipe", 2, 50);
        await using var conn = await bdd.Ouvrir();
        await IdEquipe(conn, idUtilisateur);
        await conn.ExecuteAsync("UPDATE equipes SET nom = @nom WHERE id_utilisateur = @idUtilisateur;", new { nom, idUtilisateur });
    }

    public async Task RenommerJoueur(int idUtilisateur, int idJoueur, string? nom)
    {
        nom = ErreurMetier.Texte(nom, "Nom du joueur", 2, 50);
        await using var conn = await bdd.Ouvrir();
        int idEquipe = await IdEquipe(conn, idUtilisateur);
        if ((await Joueurs(conn, [idEquipe])).All(j => j.IdJoueur != idJoueur))
            throw ErreurMetier.Introuvable("Ce joueur n'est pas dans ton équipe.");
        await conn.ExecuteAsync("UPDATE joueurs SET nom = @nom WHERE id_joueur = @idJoueur;", new { nom, idJoueur });
    }

    public async Task ChangerComposition(int idUtilisateur, List<int>? titulaires)
    {
        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        int idEquipe = await IdEquipe(conn, idUtilisateur, tx);
        // Même verrou que MatchService.Jouer : la composition ne change pas au milieu d'un match
        await conn.ExecuteAsync("SELECT id_equipe FROM equipes WHERE id_equipe = @idEquipe FOR UPDATE;", new { idEquipe }, tx);

        var effectif = await Joueurs(conn, [idEquipe], tx);
        var choisis = effectif.Where(j => titulaires?.Contains(j.IdJoueur) == true).ToList();
        if (choisis.Count != titulaires?.Count)
            throw ErreurMetier.Invalide("La composition contient un doublon ou un joueur qui n'est pas dans ton équipe.");
        if (Regles.VerifierComposition(choisis.Select(j => j.Poste)) is { } erreur)
            throw ErreurMetier.Invalide(erreur);

        await conn.ExecuteAsync("UPDATE joueurs SET titulaire = @titulaire WHERE id_joueur = @id;",
            effectif.Select(j => new { id = j.IdJoueur, titulaire = titulaires.Contains(j.IdJoueur) }), tx);
        await tx.CommitAsync();
    }

    public async Task<List<EquipeResumeDto>> EquipesIa()
    {
        await using var conn = await bdd.Ouvrir();
        return (await Resumes(conn, "e.id_utilisateur IS NULL", new { })).Values.OrderBy(e => e.Niveau).ToList();
    }

    /// <summary>Aperçu des équipes de plusieurs managers, indexé par id utilisateur.</summary>
    public async Task<Dictionary<int, EquipeResumeDto>> ResumesParManager(
        MySqlConnection conn, IReadOnlyCollection<int> ids, MySqlTransaction? tx = null)
        => ids.Count == 0 ? [] : await Resumes(conn, "e.id_utilisateur IN @ids", new { ids }, tx);

    // Clé : id utilisateur, ou id équipe pour l'IA. « condition » est toujours écrite dans ce fichier.
    private static async Task<Dictionary<int, EquipeResumeDto>> Resumes(
        MySqlConnection conn, string condition, object parametres, MySqlTransaction? tx = null)
    {
        var equipes = (await conn.QueryAsync<EquipeLigne>($@"
            SELECT e.id_equipe, e.nom, e.id_utilisateur, u.pseudo
            FROM equipes e LEFT JOIN utilisateurs u ON u.id_utilisateur = e.id_utilisateur
            WHERE {condition};", parametres, tx)).ToList();
        var joueurs = (await Joueurs(conn, equipes.Select(e => e.IdEquipe).ToList(), tx)).ToLookup(j => j.IdEquipe);
        return equipes.ToDictionary(
            e => e.IdUtilisateur ?? e.IdEquipe,
            e => new EquipeResumeDto(e.IdEquipe, e.Nom, e.Pseudo, Niveau(joueurs[e.IdEquipe])));
    }

    public static async Task<int> IdEquipe(MySqlConnection conn, int idUtilisateur, MySqlTransaction? tx = null)
        => await conn.ExecuteScalarAsync<int?>(
               "SELECT id_equipe FROM equipes WHERE id_utilisateur = @idUtilisateur;", new { idUtilisateur }, tx)
           ?? throw ErreurMetier.NonConnecte("Ce compte n'existe plus, reconnecte-toi.");

    public static async Task<List<JoueurLigne>> Joueurs(
        MySqlConnection conn, IReadOnlyCollection<int> idsEquipes, MySqlTransaction? tx = null)
        => idsEquipes.Count == 0 ? [] : (await conn.QueryAsync<JoueurLigne>(@"
            SELECT j.*, b.type AS type_blessure, b.penalite
            FROM joueurs j LEFT JOIN blessures b ON b.id_blessure = j.id_blessure
            WHERE j.id_equipe IN @idsEquipes
            ORDER BY j.titulaire DESC, j.id_joueur;", new { idsEquipes }, tx)).ToList();

    private static int Niveau(IEnumerable<JoueurLigne> joueurs)
        => Regles.NiveauEquipe(joueurs.Where(j => j.Titulaire).Select(j => j.EnJeu()).ToList());
}
