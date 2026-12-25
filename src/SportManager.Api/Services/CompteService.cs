using Dapper;
using Microsoft.AspNetCore.Identity;
using MySqlConnector;
using SportManager.Api.Donnees;
using SportManager.Core.Contrats;
using SportManager.Core.Jeu;

namespace SportManager.Api.Services;

public class CompteService(BaseDeDonnees bdd, JetonService jetons)
{
    private class Utilisateur
    {
        public int IdUtilisateur { get; set; }
        public string Pseudo { get; set; } = "";
        public string MotDePasse { get; set; } = "";
        public bool EstAdmin { get; set; }
    }

    private static readonly PasswordHasher<string> Hacheur = new();

    /// <summary>Crée le compte, son équipe et un effectif de départ. Le tout premier compte est admin.</summary>
    public async Task<SessionDto> Inscrire(InscriptionRequete r)
    {
        var pseudo    = ErreurMetier.Texte(r.Pseudo, "Pseudo", 3, 30);
        var nomEquipe = ErreurMetier.Texte(r.NomEquipe, "Nom d'équipe", 2, 50);
        if (r.MotDePasse is not { Length: >= 8 and <= 100 })
            throw ErreurMetier.Invalide("Mot de passe : entre 8 et 100 caractères.");

        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync(BaseDeDonnees.Isolation);

        bool admin = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM utilisateurs;", transaction: tx) == 0;
        int idUtilisateur;
        try
        {
            idUtilisateur = await conn.ExecuteScalarAsync<int>(@"
                INSERT INTO utilisateurs (pseudo, mot_de_passe, est_admin) VALUES (@pseudo, @hash, @admin);
                SELECT LAST_INSERT_ID();",
                new { pseudo, hash = Hacheur.HashPassword(pseudo, r.MotDePasse), admin }, tx);
        }
        catch (MySqlException e) when (e.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw ErreurMetier.Conflit("Ce pseudo est déjà pris.");
        }

        int idEquipe = await conn.ExecuteScalarAsync<int>(@"
            INSERT INTO equipes (nom, id_utilisateur) VALUES (@nomEquipe, @idUtilisateur);
            SELECT LAST_INSERT_ID();", new { nomEquipe, idUtilisateur }, tx);

        var effectif = new GenerateurEffectif(Random.Shared).Generer();
        await conn.ExecuteAsync(@"
            INSERT INTO joueurs (id_equipe, nom, poste, defense, attaque, vitesse, endurance, titulaire)
            VALUES (@idEquipe, @Nom, @Poste, @Defense, @Attaque, @Vitesse, @Endurance, @Titulaire);",
            effectif.Select(j => new
            {
                idEquipe, j.Nom, j.Poste, j.Defense, j.Attaque, j.Vitesse, j.Endurance, j.Titulaire,
            }), tx);

        await tx.CommitAsync();
        return jetons.Creer(idUtilisateur, pseudo, admin);
    }

    public async Task<SessionDto> Connecter(ConnexionRequete r)
    {
        await using var conn = await bdd.Ouvrir();
        var u = await conn.QueryFirstOrDefaultAsync<Utilisateur>(
            "SELECT * FROM utilisateurs WHERE pseudo = @pseudo;", new { pseudo = r.Pseudo?.Trim() ?? "" });

        if (u == null || Hacheur.VerifyHashedPassword(u.Pseudo, u.MotDePasse, r.MotDePasse ?? "")
                == PasswordVerificationResult.Failed)
            throw ErreurMetier.NonConnecte("Pseudo ou mot de passe incorrect.");

        return jetons.Creer(u.IdUtilisateur, u.Pseudo, u.EstAdmin);
    }
}
