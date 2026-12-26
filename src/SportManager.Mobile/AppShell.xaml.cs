using SportManager.Mobile.Pages;
using SportManager.Mobile.Services;

namespace SportManager.Mobile;

/// <summary>La navigation : page de connexion, puis les cinq onglets du jeu.</summary>
public partial class AppShell : Shell
{
    public const string RouteEquipe = "//equipe";

    private readonly Session session;
    private int dernierMatchDeSalon;

    public AppShell(Session session, TempsReel tempsReel)
    {
        InitializeComponent();
        this.session = session;
        Routing.RegisterRoute("resultat", typeof(ResultatPage));

        // Le match d'un salon peut se jouer pendant que je suis sur un autre onglet
        tempsReel.MatchTermine += detail => Dispatcher.Dispatch(async () => await AfficherMatchDeSalon(detail.Match.Id));
    }

    private static AppShell Courant => (AppShell)Current;

    public static Task AfficherMatch(int idMatch) => Current.GoToAsync($"resultat?id={idMatch}");

    /// <summary>Le dernier à se dire prêt apprend le résultat deux fois (réponse et temps réel) : on ne l'affiche qu'une fois.</summary>
    public static async Task AfficherMatchDeSalon(int idMatch)
    {
        if (Courant.session.Actuelle == null || Courant.dernierMatchDeSalon == idMatch) return;
        Courant.dernierMatchDeSalon = idMatch;
        await AfficherMatch(idMatch);
    }

    public static async Task Deconnecter()
    {
        await Courant.session.Fermer();
        Courant.dernierMatchDeSalon = 0;
        // Le prochain compte ne doit pas retomber sur les résultats du précédent
        foreach (var onglet in Current.Items.SelectMany(i => i.Items).Where(o => o.Stack.Count > 1).ToList())
            await onglet.Navigation.PopToRootAsync(false);
        await Current.GoToAsync("//connexion");
    }
}
