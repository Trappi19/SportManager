using SportManager.Core.Contrats;
using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

public record LigneResultat(string Titre, string Detail);

/// <summary>Un match vu depuis mon équipe. Sert au résultat et à l'historique.</summary>
public record MatchVue(MatchResumeDto Match, int MonEquipe)
{
    private int Ecart => Match.IdEquipe1 == MonEquipe ? Match.Score1 - Match.Score2 : Match.Score2 - Match.Score1;

    public string Issue => Ecart > 0 ? "Victoire" : Ecart < 0 ? "Défaite" : "Égalité";
    public string Score => $"{Match.Score1} - {Match.Score2}";
    public string Equipes => $"{Match.NomEquipe1} - {Match.NomEquipe2}";
    public string ModeEtDate => $"{(Match.Mode == "IA" ? "Contre l'IA" : "Contre un joueur")} · {Match.Date.ToLocalTime():dd/MM/yyyy HH:mm}";
    public Color Couleur => Ecart > 0 ? Colors.LightGreen : Ecart < 0 ? Colors.Salmon : Colors.LightGray;
}

public record ResultatVue(MatchDetailDto Detail, int MonEquipe) : MatchVue(Detail.Match, MonEquipe)
{
    public List<LigneResultat> Buteurs { get; } = Detail.Buts
        .GroupBy(b => (b.IdJoueur, b.IdEquipe))
        .OrderByDescending(g => g.Count())
        .Select(g => new LigneResultat(
            $"{g.First().NomJoueur} : {g.Count()} but{(g.Count() > 1 ? "s" : "")}",
            $"{NomEquipe(Detail, g.Key.IdEquipe)} · 1re mi-temps : {g.Count(b => b.MiTemps == 1)}, 2e : {g.Count(b => b.MiTemps == 2)}"))
        .ToList();

    public List<LigneResultat> Blesses { get; } = Detail.Blessures
        .Select(b => new LigneResultat($"{b.NomJoueur} : {b.Type} ({b.Penalite})", NomEquipe(Detail, b.IdEquipe)))
        .ToList();

    private static string NomEquipe(MatchDetailDto d, int id) => id == d.Match.IdEquipe1 ? d.Match.NomEquipe1 : d.Match.NomEquipe2;
}

[QueryProperty(nameof(IdMatch), "id")]
public partial class ResultatPage : PageJeu
{
    private readonly ApiClient api;
    private readonly Session session;

    public ResultatPage(ApiClient api, Session session)
    {
        InitializeComponent();
        (this.api, this.session) = (api, session);
    }

    public string IdMatch { get; set; } = "";

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Executer(async () =>
        {
            Contenu.BindingContext = new ResultatVue(await api.Match(int.Parse(IdMatch)), await session.IdEquipe());
            Contenu.IsVisible = true;
        });
    }
}
