namespace SportManager.Core.Jeu;

public static class Postes
{
    public const string Poursuiveur = "Poursuiveur";
    public const string Batteur     = "Batteur";
    public const string Gardien     = "Gardien";
    public const string Attrapeur   = "Attrapeur";

    /// <summary>Nombre de titulaires attendus par poste (7 au total).</summary>
    public static readonly IReadOnlyDictionary<string, int> Titulaires = new Dictionary<string, int>
    {
        [Poursuiveur] = 3, [Batteur] = 2, [Gardien] = 1, [Attrapeur] = 1,
    };
}

/// <summary>Ce dont la simulation a besoin pour un joueur. Penalite est négative, ou 0 sans blessure.</summary>
public record JoueurEnJeu(
    int Id, string Poste, int Defense, int Attaque, int Vitesse, int Endurance, int Penalite = 0);

public static class Regles
{
    public const int MatchsParBlessure = 3;
    public const int ChanceBlessurePourcent = 10;

    public static int ScoreGeneral(int defense, int attaque, int vitesse, int endurance)
        => (defense + attaque + vitesse + endurance) / 4;

    /// <summary>Score d'un joueur pondéré selon son poste, malus de blessure compris (0-100).</summary>
    public static double ScoreEffectif(JoueurEnJeu j)
    {
        double score = j.Poste switch
        {
            Postes.Gardien     => j.Defense   * 0.50 + j.Endurance * 0.30 + j.Vitesse * 0.10 + j.Attaque   * 0.10,
            Postes.Poursuiveur => j.Attaque   * 0.40 + j.Vitesse   * 0.30 + j.Defense * 0.20 + j.Endurance * 0.10,
            Postes.Batteur     => j.Endurance * 0.40 + j.Defense   * 0.30 + j.Attaque * 0.20 + j.Vitesse   * 0.10,
            Postes.Attrapeur   => j.Vitesse   * 0.50 + j.Endurance * 0.30 + j.Attaque * 0.10 + j.Defense   * 0.10,
            _ => (j.Defense + j.Attaque + j.Vitesse + j.Endurance) / 4.0,
        };
        return Math.Clamp(score + j.Penalite, 0, 100);
    }

    public static int NiveauEquipe(IReadOnlyCollection<JoueurEnJeu> titulaires)
        => titulaires.Count == 0 ? 0 : (int)Math.Round(titulaires.Average(ScoreEffectif));

    /// <summary>Retourne null si la composition est valide, sinon le message d'erreur à afficher.</summary>
    public static string? VerifierComposition(IEnumerable<string> postesDesTitulaires)
    {
        var compte = postesDesTitulaires.GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count());
        bool valide = compte.Values.Sum() == Postes.Titulaires.Values.Sum()
            && Postes.Titulaires.All(p => compte.GetValueOrDefault(p.Key) == p.Value);
        return valide ? null
            : "Il faut exactement 3 Poursuiveurs, 2 Batteurs, 1 Gardien et 1 Attrapeur.";
    }
}
