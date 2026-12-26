using SportManager.Core.Contrats;
using SportManager.Core.Jeu;
using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

/// <summary>Un joueur, prêt à être affiché.</summary>
public record JoueurVue(JoueurDto Joueur)
{
    public string Nom => Joueur.Nom;
    public int Score => Joueur.ScoreGeneral;
    public string PosteEtButs => Joueur.ButsMarques switch
    {
        0 => Joueur.Poste,
        1 => $"{Joueur.Poste} · 1 but",
        _ => $"{Joueur.Poste} · {Joueur.ButsMarques} buts",
    };
    public string Stats => $"Déf {Joueur.Defense} · Att {Joueur.Attaque} · Vit {Joueur.Vitesse} · End {Joueur.Endurance}";
    public bool EstBlesse => Joueur.Blessure != null;
    public string Blessure => Joueur.Blessure is { } b
        ? $"Blessé : {b.Type} ({b.Penalite}), encore {b.MatchsRestants} match{(b.MatchsRestants > 1 ? "s" : "")}" : "";
}

public partial class EquipePage : PageJeu
{
    private readonly ApiClient api;
    private EquipeDto? equipe;

    public EquipePage(ApiClient api)
    {
        InitializeComponent();
        this.api = api;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Executer(Charger);
    }

    private async void Actualiser(object? sender, EventArgs e) => await Rafraichir(sender, Charger);

    private async Task Charger() => Afficher(await api.MonEquipe());

    private void Afficher(EquipeDto nouvelle)
    {
        equipe = nouvelle;
        NomEquipe.Text = equipe.Nom;
        Niveau.Text = equipe.Niveau.ToString();

        var ordre = Postes.Titulaires.Keys.ToList();
        var vues = equipe.Joueurs.OrderBy(j => ordre.IndexOf(j.Poste)).Select(j => new JoueurVue(j)).ToList();
        BindableLayout.SetItemsSource(Titulaires, vues.Where(v => v.Joueur.Titulaire).ToList());
        BindableLayout.SetItemsSource(Remplacants, vues.Where(v => !v.Joueur.Titulaire).ToList());
    }

    private async void RenommerEquipe_Clicked(object? sender, EventArgs e)
    {
        if (await DisplayPromptAsync("Renommer l'équipe", "Nouveau nom :", "OK", "Annuler", maxLength: 50, initialValue: equipe?.Nom) is { } nom)
            await Executer(async () => Afficher(await api.RenommerEquipe(nom)));
    }

    // On échange toujours deux joueurs du même poste : la composition reste valide à chaque étape
    private async void Joueur_Tapped(object? sender, TappedEventArgs e)
    {
        const string renommer = "Renommer";
        var joueur = Element<JoueurVue>(sender).Joueur;
        if (equipe == null || Occupe) return;

        var echanges = equipe.Joueurs
            .Where(j => j.Poste == joueur.Poste && j.Titulaire != joueur.Titulaire)
            .GroupBy(j => $"{(joueur.Titulaire ? "Remplacer par" : "Prendre la place de")} {j.Nom} ({j.ScoreGeneral}{(j.Blessure != null ? ", blessé" : "")})")
            .ToDictionary(g => g.Key, g => g.First().Id);

        var choix = await DisplayActionSheetAsync(joueur.Nom, "Annuler", null, [.. echanges.Keys, renommer]);
        if (choix == renommer)
        {
            if (await DisplayPromptAsync("Renommer le joueur", "Nouveau nom :", "OK", "Annuler", maxLength: 50, initialValue: joueur.Nom) is { } nom)
                await Executer(async () => Afficher(await api.RenommerJoueur(joueur.Id, nom)));
        }
        else if (choix != null && echanges.TryGetValue(choix, out int autre))
        {
            var (sortant, entrant) = joueur.Titulaire ? (joueur.Id, autre) : (autre, joueur.Id);
            var titulaires = equipe.Joueurs.Where(j => j.Titulaire && j.Id != sortant).Select(j => j.Id).Append(entrant).ToList();
            await Executer(async () => Afficher(await api.ChangerComposition(titulaires)));
        }
    }
}
