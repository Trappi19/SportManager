namespace SportManager.Core.Jeu;

public record JoueurGenere(
    string Nom, string Poste, int Defense, int Attaque, int Vitesse, int Endurance, bool Titulaire);

/// <summary>
/// Effectif de départ d'un nouveau manager : 7 titulaires et un remplaçant par poste.
/// Les stats sont tirées par le serveur pour que tout le monde parte à égalité.
/// </summary>
public class GenerateurEffectif(Random rnd)
{
    private static readonly string[] Prenoms =
    [
        "Alix", "Basile", "Camille", "Diane", "Elio", "Flora", "Gaspard", "Hana", "Isaac", "Jade",
        "Kenza", "Louis", "Maëlle", "Noé", "Oriane", "Pablo", "Romane", "Sacha", "Tess", "Victor",
    ];

    private static readonly string[] Noms =
    [
        "Balai", "Brume", "Corbeau", "Dragon", "Éclair", "Faucon", "Givre", "Griffon", "Hibou", "Lune",
        "Orage", "Phénix", "Renard", "Sorbier", "Tempête", "Vif",
    ];

    public List<JoueurGenere> Generer()
    {
        var joueurs = new List<JoueurGenere>();
        var nomsPris = new HashSet<string>();

        foreach (var (poste, titulaires) in Postes.Titulaires)
            for (int i = 0; i <= titulaires; i++)      // le dernier est le remplaçant
            {
                string nom;
                do nom = $"{Prenoms[rnd.Next(Prenoms.Length)]} {Noms[rnd.Next(Noms.Length)]}";
                while (!nomsPris.Add(nom));

                joueurs.Add(new JoueurGenere(nom, poste,
                    Defense:   Stat(poste is Postes.Gardien or Postes.Batteur),
                    Attaque:   Stat(poste is Postes.Poursuiveur),
                    Vitesse:   Stat(poste is Postes.Attrapeur or Postes.Poursuiveur),
                    Endurance: Stat(poste is Postes.Batteur or Postes.Gardien or Postes.Attrapeur),
                    Titulaire: i < titulaires));
            }
        return joueurs;
    }

    private int Stat(bool statCle) => statCle ? rnd.Next(52, 66) : rnd.Next(30, 51);
}
