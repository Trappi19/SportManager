namespace SportManager.Core.Jeu;

public record ButSimule(int IdJoueur, int MiTemps);

/// <summary>Progression = points ajoutés (ou retirés) à chacune des 4 stats du joueur.</summary>
public record ResultatEquipe(int Score, List<ButSimule> Buts, List<int> NouveauxBlesses, Dictionary<int, int> Progression);

public record ResultatMatch(ResultatEquipe Equipe1, ResultatEquipe Equipe2);

/// <summary>
/// Simulation d'un match, reprise de l'ancienne MatchWindow. Aucun accès à la base :
/// c'est l'API qui l'exécute et enregistre le résultat, jamais le mobile ni le web.
/// </summary>
public class Simulateur(Random rnd)
{
    public ResultatMatch Jouer(IReadOnlyList<JoueurEnJeu> equipe1, IReadOnlyList<JoueurEnJeu> equipe2)
    {
        int niveau1 = Regles.NiveauEquipe(equipe1);
        int niveau2 = Regles.NiveauEquipe(equipe2);

        var buts1 = Buts(equipe1, niveau1, niveau2);
        var buts2 = Buts(equipe2, niveau2, niveau1);

        return new ResultatMatch(
            Resultat(equipe1, buts1, buts1.Count - buts2.Count),
            Resultat(equipe2, buts2, buts2.Count - buts1.Count));
    }

    private List<ButSimule> Buts(IReadOnlyList<JoueurEnJeu> equipe, int niveau, int niveauAdverse)
    {
        var poursuiveurs = equipe.Where(j => j.Poste == Postes.Poursuiveur).ToList();
        var buts = new List<ButSimule>();
        if (poursuiveurs.Count == 0) return buts;

        for (int miTemps = 1; miTemps <= 2; miTemps++)
            for (int i = NombreDeButs(niveau, niveauAdverse); i > 0; i--)
                buts.Add(new ButSimule(poursuiveurs[rnd.Next(poursuiveurs.Count)].Id, miTemps));
        return buts;
    }

    /// <summary>Base aléatoire (0-5) × part de force × 2 + bruit (-1..+1), entre 0 et 10.</summary>
    private int NombreDeButs(int niveau, int niveauAdverse)
    {
        double total = niveau + niveauAdverse;
        double ratio = total > 0 ? niveau / total : 0.5;
        return Math.Clamp((int)Math.Round(rnd.Next(0, 6) * ratio * 2 + rnd.Next(-1, 2)), 0, 10);
    }

    private ResultatEquipe Resultat(IReadOnlyList<JoueurEnJeu> equipe, List<ButSimule> buts, int ecart)
    {
        var blesses = equipe
            .Where(_ => rnd.Next(100) < Regles.ChanceBlessurePourcent)
            .Select(j => j.Id).ToList();
        var progression = equipe
            .ToDictionary(j => j.Id, j => Evaluer(ecart, buts.Count(b => b.IdJoueur == j.Id)));
        return new ResultatEquipe(buts.Count, buts, blesses, progression);
    }

    /// <summary>
    /// Remplace l'évaluation manuelle (Excellent / Bon / Insuffisant), qui permettrait de tricher en multi.
    /// Triplé : +1. Victoire : 1 chance sur 3 de +1. Défaite de 5 buts ou plus : 1 chance sur 3 de -1.
    /// </summary>
    private int Evaluer(int ecart, int butsDuJoueur)
    {
        if (butsDuJoueur >= 3) return 1;
        if (ecart > 0)   return rnd.Next(3) == 0 ? 1 : 0;
        if (ecart <= -5) return rnd.Next(3) == 0 ? -1 : 0;
        return 0;
    }
}
