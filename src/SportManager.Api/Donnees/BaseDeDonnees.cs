using System.Data;
using Dapper;
using MySqlConnector;

namespace SportManager.Api.Donnees;

/// <summary>Ouvre les connexions à MariaDB et crée la base au premier lancement.</summary>
public class BaseDeDonnees
{
    /// <summary>
    /// Isolation des transactions du jeu : après avoir attendu un verrou, on lit les données à jour.
    /// Avec le réglage par défaut, MariaDB 12 échouerait dès que deux joueurs agissent en même temps.
    /// </summary>
    public const IsolationLevel Isolation = IsolationLevel.ReadCommitted;

    private readonly MySqlConnectionStringBuilder _connexion;

    public BaseDeDonnees(IConfiguration config)
    {
        var chaine = config.GetConnectionString("SportManager");
        if (string.IsNullOrWhiteSpace(chaine))
            throw new InvalidOperationException(
                "Connexion à la base non configurée : copie appsettings.Local.exemple.json " +
                "en appsettings.Local.json et mets-y ton mot de passe MariaDB.");

        // Toutes les dates sont stockées et renvoyées en UTC
        _connexion = new MySqlConnectionStringBuilder(chaine) { DateTimeKind = MySqlDateTimeKind.Utc };
        DefaultTypeMap.MatchNamesWithUnderscores = true;   // id_equipe → IdEquipe
    }

    public async Task<MySqlConnection> Ouvrir()
    {
        var conn = new MySqlConnection(_connexion.ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>Crée la base, ses tables et les équipes de l'IA si elles n'existent pas.</summary>
    public async Task Initialiser()
    {
        var sansBase = new MySqlConnectionStringBuilder(_connexion.ConnectionString) { Database = "" };
        await using (var serveur = new MySqlConnection(sansBase.ConnectionString))
            await serveur.ExecuteAsync(
                $"CREATE DATABASE IF NOT EXISTS `{_connexion.Database.Replace("`", "``")}` CHARACTER SET utf8mb4;");

        await using var conn = await Ouvrir();
        await conn.ExecuteAsync(await LireScript("schema.sql"));

        if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM blessures;") > 0) return;
        await using var tx = await conn.BeginTransactionAsync();
        await conn.ExecuteAsync(await LireScript("donnees-initiales.sql"), transaction: tx);
        await tx.CommitAsync();
    }

    private static async Task<string> LireScript(string nom)
    {
        var assembly = typeof(BaseDeDonnees).Assembly;
        await using var flux = assembly.GetManifestResourceStream($"SportManager.Api.Donnees.{nom}")
            ?? throw new InvalidOperationException($"Script SQL introuvable : {nom}");
        return await new StreamReader(flux).ReadToEndAsync();
    }
}
