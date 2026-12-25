using Dapper;
using MySqlConnector;
using SportManager.Api.Donnees;
using SportManager.Core.Contrats;
using SportManager.Core.Jeu;

namespace SportManager.Api.Services;

public class MatchService(BaseDeDonnees bdd)
{
    public const string ModeIa = "IA";
    public const string ModeJoueur = "JOUEUR";

    private class MatchLigne
    {
        public int IdMatch { get; set; }
        public string Mode { get; set; } = "";
        public DateTime DateMatch { get; set; }
        public int IdEquipe1 { get; set; }
        public string Nom1 { get; set; } = "";
        public int Score1 { get; set; }
        public int IdEquipe2 { get; set; }
        public string Nom2 { get; set; } = "";
        public int Score2 { get; set; }

        public MatchResumeDto VersDto() => new(IdMatch, Mode, DateMatch, IdEquipe1, Nom1, Score1, IdEquipe2, Nom2, Score2);
    }

    private class ButLigne
    {
        public int IdJoueur { get; set; }
        public string Nom { get; set; } = "";
        public int IdEquipe { get; set; }
        public int MiTemps { get; set; }
    }

    private class BlessureLigne
    {
        public int IdJoueur { get; set; }
        public string Nom { get; set; } = "";
        public int IdEquipe { get; set; }
        public string Type { get; set; } = "";
        public int Penalite { get; set; }
    }

    private const string SelectMatch = @"
        SELECT m.*, e1.nom AS nom1, e2.nom AS nom2
        FROM matchs m
        JOIN equipes e1 ON e1.id_equipe = m.id_equipe1
        JOIN equipes e2 ON e2.id_equipe = m.id_equipe2 ";

    public async Task<MatchDetailDto> JouerContreIa(int idUtilisateur, int idEquipeIa)
    {
        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);
        int idEquipe = await EquipeService.IdEquipe(conn, idUtilisateur, tx);

        if (await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM equipes WHERE id_equipe = @idEquipeIa AND id_utilisateur IS NULL;",
                new { idEquipeIa }, tx) == 0)
            throw ErreurMetier.Introuvable("Cette équipe de l'IA n'existe pas.");

        int idMatch = await Jouer(conn, tx, ModeIa, idEquipe, idEquipeIa);
        var detail = await Detail(conn, idMatch, tx);
        await tx.CommitAsync();
        return detail;
    }

    public async Task<List<MatchResumeDto>> Historique(int idUtilisateur)
    {
        await using var conn = await bdd.Ouvrir();
        int id = await EquipeService.IdEquipe(conn, idUtilisateur);
        var lignes = await conn.QueryAsync<MatchLigne>(
            SelectMatch + "WHERE @id IN (m.id_equipe1, m.id_equipe2) ORDER BY m.id_match DESC LIMIT 100;", new { id });
        return lignes.Select(m => m.VersDto()).ToList();
    }

    public async Task<MatchDetailDto> DetailPour(int idUtilisateur, int idMatch)
    {
        await using var conn = await bdd.Ouvrir();
        int idEquipe = await EquipeService.IdEquipe(conn, idUtilisateur);
        var detail = await Detail(conn, idMatch);
        return idEquipe == detail.Match.IdEquipe1 || idEquipe == detail.Match.IdEquipe2 ? detail
            : throw ErreurMetier.Introuvable("Match introuvable.");
    }

    /// <summary>
    /// Simule le match et enregistre tout dans la transaction de l'appelant : soit tout est écrit, soit rien.
    /// Les équipes de l'IA ne se blessent pas et ne progressent pas, leur niveau reste stable.
    /// </summary>
    public async Task<int> Jouer(MySqlConnection conn, MySqlTransaction tx, string mode, int idEquipe1, int idEquipe2)
    {
        // Verrouille les équipes : deux matchs simultanés d'une même équipe se jouent l'un après l'autre
        var ids = new[] { idEquipe1, idEquipe2 };
        var humaines = (await conn.QueryAsync<(int Id, int? Manager)>(
                "SELECT id_equipe, id_utilisateur FROM equipes WHERE id_equipe IN @ids ORDER BY id_equipe FOR UPDATE;",
                new { ids }, tx))
            .Where(e => e.Manager != null).Select(e => e.Id).ToHashSet();

        var joueurs = await EquipeService.Joueurs(conn, ids, tx);
        var titulaires = joueurs.Where(j => j.Titulaire).ToLookup(j => j.IdEquipe, j => j.EnJeu());
        var resultat = new Simulateur(Random.Shared).Jouer(titulaires[idEquipe1].ToList(), titulaires[idEquipe2].ToList());

        int idMatch = await conn.ExecuteScalarAsync<int>(@"
            INSERT INTO matchs (mode, id_equipe1, id_equipe2, score1, score2, date_match)
            VALUES (@mode, @idEquipe1, @idEquipe2, @score1, @score2, UTC_TIMESTAMP());
            SELECT LAST_INSERT_ID();",
            new { mode, idEquipe1, idEquipe2, score1 = resultat.Equipe1.Score, score2 = resultat.Equipe2.Score }, tx);

        await conn.ExecuteAsync("INSERT INTO buts_match (id_match, id_joueur, mi_temps) VALUES (@idMatch, @IdJoueur, @MiTemps);",
            resultat.Equipe1.Buts.Concat(resultat.Equipe2.Buts).Select(b => new { idMatch, b.IdJoueur, b.MiTemps }), tx);

        if (humaines.Contains(idEquipe1)) await AppliquerConsequences(conn, tx, idMatch, joueurs.Where(j => j.IdEquipe == idEquipe1), resultat.Equipe1);
        if (humaines.Contains(idEquipe2)) await AppliquerConsequences(conn, tx, idMatch, joueurs.Where(j => j.IdEquipe == idEquipe2), resultat.Equipe2);
        return idMatch;
    }

    private static async Task AppliquerConsequences(
        MySqlConnection conn, MySqlTransaction tx, int idMatch, IEnumerable<JoueurLigne> effectif, ResultatEquipe r)
    {
        // Chaque match rapproche tous les blessés de l'équipe de la guérison, remplaçants compris.
        // Toujours cibler id_joueur : passer par id_blessure verrouillerait les blessés des autres équipes (deadlock).
        await conn.ExecuteAsync(@"
            UPDATE joueurs SET matchs_restants = @restants, id_blessure = IF(@restants = 0, NULL, id_blessure)
            WHERE id_joueur = @id;",
            effectif.Where(j => j.TypeBlessure != null)
                .Select(j => new { id = j.IdJoueur, restants = Math.Max(0, j.MatchsRestants - 1) }), tx);

        await conn.ExecuteAsync("UPDATE joueurs SET buts_marques = buts_marques + @nb WHERE id_joueur = @id;",
            r.Buts.GroupBy(b => b.IdJoueur).Select(g => new { id = g.Key, nb = g.Count() }), tx);

        await conn.ExecuteAsync(@"
            UPDATE joueurs SET defense   = LEAST(100, GREATEST(0, defense   + @delta)),
                               attaque   = LEAST(100, GREATEST(0, attaque   + @delta)),
                               vitesse   = LEAST(100, GREATEST(0, vitesse   + @delta)),
                               endurance = LEAST(100, GREATEST(0, endurance + @delta))
            WHERE id_joueur = @id;",
            r.Progression.Where(p => p.Value != 0).Select(p => new { id = p.Key, delta = p.Value }), tx);

        if (r.NouveauxBlesses.Count == 0) return;
        var types = (await conn.QueryAsync<int>("SELECT id_blessure FROM blessures;", transaction: tx)).ToList();
        await conn.ExecuteAsync(@"
            UPDATE joueurs SET id_blessure = @idBlessure, matchs_restants = @duree WHERE id_joueur = @idJoueur;
            INSERT INTO blessures_match (id_match, id_joueur, id_blessure) VALUES (@idMatch, @idJoueur, @idBlessure);",
            r.NouveauxBlesses.Select(idJoueur => new
            {
                idMatch, idJoueur, idBlessure = types[Random.Shared.Next(types.Count)], duree = Regles.MatchsParBlessure,
            }), tx);
    }

    public static async Task<MatchDetailDto> Detail(MySqlConnection conn, int idMatch, MySqlTransaction? tx = null)
    {
        var match = await conn.QueryFirstOrDefaultAsync<MatchLigne>(SelectMatch + "WHERE m.id_match = @idMatch;", new { idMatch }, tx)
            ?? throw ErreurMetier.Introuvable("Match introuvable.");
        var buts = await conn.QueryAsync<ButLigne>(@"
            SELECT j.id_joueur, j.nom, j.id_equipe, b.mi_temps
            FROM buts_match b JOIN joueurs j ON j.id_joueur = b.id_joueur
            WHERE b.id_match = @idMatch ORDER BY b.mi_temps, b.id;", new { idMatch }, tx);
        var blessures = await conn.QueryAsync<BlessureLigne>(@"
            SELECT j.id_joueur, j.nom, j.id_equipe, t.type, t.penalite
            FROM blessures_match b
            JOIN joueurs   j ON j.id_joueur   = b.id_joueur
            JOIN blessures t ON t.id_blessure = b.id_blessure
            WHERE b.id_match = @idMatch ORDER BY b.id;", new { idMatch }, tx);

        return new MatchDetailDto(match.VersDto(),
            buts.Select(b => new ButDto(b.IdJoueur, b.Nom, b.IdEquipe, b.MiTemps)).ToList(),
            blessures.Select(b => new BlessureMatchDto(b.IdJoueur, b.Nom, b.IdEquipe, b.Type, b.Penalite)).ToList());
    }
}
