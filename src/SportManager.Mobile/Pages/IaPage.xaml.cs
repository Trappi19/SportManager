using SportManager.Core.Contrats;
using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

public partial class IaPage : PageJeu
{
    private readonly ApiClient api;

    public IaPage(ApiClient api)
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

    private async Task Charger()
    {
        var equipe = await api.MonEquipe();
        MonNiveau.Text = $"{equipe.Nom} : niveau {equipe.Niveau}";
        BindableLayout.SetItemsSource(Equipes, await api.EquipesIa());
    }

    private async void Jouer_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        var match = await api.JouerContreIa(Element<EquipeResumeDto>(sender).Id);
        await AppShell.AfficherMatch(match.Match.Id);
    });
}
