using SportManager.Core.Contrats;
using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

public partial class ConnexionPage : PageJeu
{
    private readonly ApiClient api;
    private readonly Session session;
    private bool inscription, dejaOuverte;

    public ConnexionPage(ApiClient api, Session session)
    {
        InitializeComponent();
        (this.api, this.session) = (api, session);
        AfficherMode();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        MotDePasse.Text = "";
        if (dejaOuverte) return;

        // Au lancement de l'application : on reprend la session enregistrée
        dejaOuverte = true;
        bool connecte = await session.Reprendre();
        Adresse.Text = api.Adresse;
        if (connecte) await Shell.Current.GoToAsync(AppShell.RouteEquipe);
    }

    private void AfficherMode()
    {
        SousTitre.Text = inscription ? "Crée ton compte et ton équipe" : "Connecte-toi pour gérer ton équipe";
        Valider.Text = inscription ? "Créer mon équipe" : "Se connecter";
        Basculer.Text = inscription ? "J'ai déjà un compte" : "Créer un compte";
        NomEquipe.IsVisible = inscription;
    }

    private void Basculer_Clicked(object? sender, EventArgs e)
    {
        inscription = !inscription;
        AfficherMode();
    }

    private async void Valider_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        session.ChangerAdresse(ApiClient.NormaliserAdresse(Adresse.Text)
            ?? throw new ApiException("L'adresse du serveur n'est pas valide. Exemple : 192.168.1.20"));
        Adresse.Text = api.Adresse;

        string pseudo = Pseudo.Text ?? "", motDePasse = MotDePasse.Text ?? "";
        try
        {
            await session.Ouvrir(inscription
                ? await api.Inscrire(new InscriptionRequete(pseudo, motDePasse, NomEquipe.Text ?? ""))
                : await api.Connecter(new ConnexionRequete(pseudo, motDePasse)));
        }
        catch (ApiException erreur) when (erreur.NonConnecte)
        {
            throw new ApiException(erreur.Message);   // mauvais mot de passe : on est déjà sur la bonne page
        }
        await Shell.Current.GoToAsync(AppShell.RouteEquipe);
    });
}
