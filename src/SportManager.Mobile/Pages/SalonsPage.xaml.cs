using SportManager.Core.Contrats;
using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

/// <summary>Le salon où je suis, prêt à être affiché.</summary>
public record SalonVue(SalonDto Salon, bool JeSuisHote)
{
    public bool Complet => Salon.Invite != null;
    public bool EnAttente => !Complet;
    public int NiveauInvite => Salon.Invite?.Niveau ?? 0;
    public string NomInvite => Salon.Invite?.Nom ?? "";
    public string ManagerInvite => Salon.Invite?.Manager ?? "";
    public bool JeSuisPret => JeSuisHote ? Salon.HotePret : Salon.InvitePret;
    public string EtatHote => Etat(Salon.HotePret);
    public string EtatInvite => Etat(Salon.InvitePret);
    public string TextePret => JeSuisPret ? "Annuler, je ne suis plus prêt" : "Je suis prêt !";

    private static string Etat(bool pret) => pret ? "✅ Prêt" : "⏳ Pas prêt";
}

public partial class SalonsPage : PageJeu
{
    private readonly ApiClient api;
    private readonly Session session;
    private SalonVue? monSalon;
    private bool chargementEnCours, aRecharger;

    public SalonsPage(ApiClient api, Session session, TempsReel tempsReel)
    {
        InitializeComponent();
        (this.api, this.session) = (api, session);

        // À chaque événement on redemande l'état au serveur : pas de risque d'afficher un état dépassé
        tempsReel.ListeModifiee += () => Dispatcher.Dispatch(RechargerSiVisible);
        tempsReel.Connecte      += () => Dispatcher.Dispatch(RechargerSiVisible);
        tempsReel.SalonModifie  += salon => Dispatcher.Dispatch(() =>
        {
            if (salon.Statut == "ANNULE" && monSalon is { JeSuisHote: false }) Informer("L'hôte a fermé le salon.");
            RechargerSiVisible();
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Executer(Charger);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Informer(null);
    }

    private async void Actualiser(object? sender, EventArgs e) => await Rafraichir(sender, Charger);

    private async void RechargerSiVisible()
    {
        if (!Visible) return;   // OnAppearing rechargera
        try { await Charger(); }
        catch (ApiException) { }   // le joueur n'a rien demandé : pas de message. Connecte rechargera au retour du serveur
    }

    // Plusieurs événements peuvent arriver pendant un chargement : on n'en relance qu'un seul, après
    private async Task Charger()
    {
        if (chargementEnCours) { aRecharger = true; return; }
        chargementEnCours = true;
        try
        {
            do
            {
                aRecharger = false;
                if (await api.SalonCourant() is { } salon) await AfficherSalon(salon);
                else await AfficherListe();
            } while (aRecharger);
        }
        finally { chargementEnCours = false; }
    }

    private async Task AfficherSalon(SalonDto salon)
    {
        monSalon = new SalonVue(salon, salon.Hote.Id == await session.IdEquipe());
        VueSalon.BindingContext = monSalon;
        Informer(null);
        (VueSalon.IsVisible, VueListe.IsVisible) = (true, false);
    }

    private async Task AfficherListe()
    {
        var equipe = await api.MonEquipe();
        var salons = await api.Salons();
        monSalon = null;
        MonNiveau.Text = $"{equipe.Nom} : niveau {equipe.Niveau}";
        BindableLayout.SetItemsSource(Salons, salons);
        (VueSalon.IsVisible, VueListe.IsVisible) = (false, true);
    }

    private void Informer(string? message)
    {
        Info.Text = message;
        Info.IsVisible = message != null;
    }

    private async void Creer_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        await api.CreerSalon(NomSalon.Text ?? "");
        NomSalon.Text = "";
        await Charger();
    });

    private async void Rejoindre_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        try { await api.RejoindreSalon(Element<SalonDto>(sender).Id); }
        finally { await Charger(); }   // même si quelqu'un a été plus rapide : la liste a changé
    });

    private async void Pret_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        if (monSalon == null) return;
        var salon = await api.ChangerPret(monSalon.Salon.Id, !monSalon.JeSuisPret);
        if (salon.IdMatch is { } idMatch) await AppShell.AfficherMatchDeSalon(idMatch);
        else await Charger();
    });

    private async void Quitter_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        if (monSalon == null) return;
        await api.QuitterSalon(monSalon.Salon.Id);
        await Charger();
    });
}
