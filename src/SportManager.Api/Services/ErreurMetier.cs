namespace SportManager.Api.Services;

/// <summary>Erreur attendue, renvoyée au client sous la forme { "message": "..." } avec le code HTTP donné.</summary>
public class ErreurMetier(int codeHttp, string message) : Exception(message)
{
    public int CodeHttp { get; } = codeHttp;

    public static ErreurMetier Invalide(string message)    => new(400, message);
    public static ErreurMetier NonConnecte(string message) => new(401, message);
    public static ErreurMetier Introuvable(string message) => new(404, message);
    public static ErreurMetier Conflit(string message)     => new(409, message);

    /// <summary>Nettoie un texte saisi et vérifie sa longueur.</summary>
    public static string Texte(string? valeur, string champ, int min, int max)
    {
        var texte = valeur?.Trim() ?? "";
        return texte.Length >= min && texte.Length <= max ? texte
            : throw Invalide($"{champ} : entre {min} et {max} caractères.");
    }
}
