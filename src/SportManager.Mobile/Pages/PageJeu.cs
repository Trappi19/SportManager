using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

/// <summary>Base de tous les écrans : indicateur de chargement, et erreurs de l'API affichées au même endroit.</summary>
public abstract class PageJeu : ContentPage
{
    public static readonly BindableProperty OccupeProperty =
        BindableProperty.Create(nameof(Occupe), typeof(bool), typeof(PageJeu), false);

    protected PageJeu() => ControlTemplate = (ControlTemplate)Application.Current!.Resources["PageAvecChargement"];

    /// <summary>Une action est en cours : l'indicateur s'affiche et les autres appuis sont ignorés.</summary>
    public bool Occupe
    {
        get => (bool)GetValue(OccupeProperty);
        set => SetValue(OccupeProperty, value);
    }

    protected bool Visible { get; private set; }

    protected override void OnAppearing() { base.OnAppearing(); Visible = true; }
    protected override void OnDisappearing() { base.OnDisappearing(); Visible = false; }

    protected async Task Executer(Func<Task> action)
    {
        if (Occupe) return;
        Occupe = true;
        ApiException? erreur = null;
        try { await action(); }
        catch (ApiException e) { erreur = e; }
        finally { Occupe = false; }

        if (erreur == null) return;
        await DisplayAlertAsync("Impossible", erreur.Message, "OK");
        if (erreur.NonConnecte) await AppShell.Deconnecter();
    }

    /// <summary>Pour « tirer pour actualiser ».</summary>
    protected async Task Rafraichir(object? sender, Func<Task> action)
    {
        await Executer(action);
        if (sender is RefreshView vue) vue.IsRefreshing = false;
    }

    /// <summary>L'élément affiché par la ligne de liste où se trouve le bouton appuyé.</summary>
    protected static T Element<T>(object? sender) => (T)((BindableObject)sender!).BindingContext;
}
