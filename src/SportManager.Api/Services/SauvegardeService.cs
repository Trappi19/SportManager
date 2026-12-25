using System.Text.Json;
using Dapper;
using MySqlConnector;
using SportManager.Api.Donnees;

namespace SportManager.Api.Services;

/// <summary>Toute la base en JSON : nom de table → lignes → colonnes.</summary>
public record Sauvegarde(int Version, DateTime Date, Dictionary<string, List<Dictionary<string, object?>>> Tables);

public class SauvegardeService(BaseDeDonnees bdd)
{
    private const int Version = 1;

    // Dans l'ordre des clés étrangères : une table vient après celles dont elle dépend
    private static readonly string[] Tables =
        ["utilisateurs", "blessures", "equipes", "joueurs", "matchs", "buts_match", "blessures_match", "salons"];

    public async Task<Sauvegarde> Exporter()
    {
        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync();   // photo cohérente de toutes les tables
        var tables = new Dictionary<string, List<Dictionary<string, object?>>>();
        foreach (var table in Tables)
            tables[table] = (await conn.QueryAsync($"SELECT * FROM {table};", transaction: tx))
                .Cast<IDictionary<string, object?>>()
                .Select(ligne => ligne.ToDictionary(c => c.Key,
                    c => c.Value is DateTime d ? d.ToString("yyyy-MM-dd HH:mm:ss") : c.Value))
                .ToList();
        return new Sauvegarde(Version, DateTime.UtcNow, tables);
    }

    /// <summary>Remplace TOUT le contenu de la base. En cas d'erreur, rien n'est modifié.</summary>
    public async Task Restaurer(Sauvegarde? s)
    {
        if (s?.Version != Version || s.Tables == null || Tables.Any(t => s.Tables.GetValueOrDefault(t) == null))
            throw ErreurMetier.Invalide("Ce fichier n'est pas une sauvegarde SportManager valide.");
        if (s.Tables["utilisateurs"].Count == 0 || s.Tables["blessures"].Count == 0)
            throw ErreurMetier.Invalide("Cette sauvegarde est vide.");

        await using var conn = await bdd.Ouvrir();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            foreach (var table in Tables.Reverse())
                await conn.ExecuteAsync($"DELETE FROM {table};", transaction: tx);

            foreach (var table in Tables)
            {
                // Les colonnes viennent du schéma, jamais du fichier : pas d'injection SQL possible
                var colonnes = (await conn.QueryAsync<string>(@"
                    SELECT column_name FROM information_schema.columns
                    WHERE table_schema = DATABASE() AND table_name = @table;", new { table }, tx)).ToList();
                var sql = $"INSERT INTO {table} ({string.Join(", ", colonnes)}) VALUES ({string.Join(", ", colonnes.Select(c => "@" + c))});";

                foreach (var ligne in s.Tables[table])
                {
                    var valeurs = new DynamicParameters();
                    foreach (var c in colonnes) valeurs.Add(c, Valeur(ligne.GetValueOrDefault(c)));
                    await conn.ExecuteAsync(sql, valeurs, tx);
                }
            }
            await tx.CommitAsync();
        }
        catch (MySqlException)
        {
            throw ErreurMetier.Invalide("Sauvegarde incohérente : rien n'a été modifié.");
        }
    }

    private static object? Valeur(object? valeur) => valeur is not JsonElement json ? valeur : json.ValueKind switch
    {
        JsonValueKind.Null   => null,
        JsonValueKind.True   => true,
        JsonValueKind.False  => false,
        JsonValueKind.Number when json.TryGetInt64(out var n) => n,
        JsonValueKind.String => json.GetString(),
        _ => throw ErreurMetier.Invalide("Sauvegarde illisible."),
    };
}
