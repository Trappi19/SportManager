using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

public partial class HistoriquePage : PageJeu
{
    private readonly ApiClient api;
    private readonly Session session;

    public HistoriquePage(ApiClient api, Session session)
    {
        InitializeComponent();
        (this.api, this.session) = (api, session);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Executer(Charger);
    }

    private async void Actualiser(object? sender, EventArgs e) => await Rafraichir(sender, Charger);

    private async Task Charger()
    {
        int monEquipe = await session.IdEquipe();
        Matchs.ItemsSource = (await api.Historique()).Select(m => new MatchVue(m, monEquipe)).ToList();
        Vide.Text = "Aucun match joué pour l'instant.";
    }

    private async void Match_Tapped(object? sender, TappedEventArgs e)
        => await Executer(() => AppShell.AfficherMatch(Element<MatchVue>(sender).Match.Id));
}
