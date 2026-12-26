using SportManager.Mobile.Services;

namespace SportManager.Mobile.Pages;

public partial class ComptePage : PageJeu
{
    private readonly ApiClient api;
    private readonly Session session;

    public ComptePage(ApiClient api, Session session)
    {
        InitializeComponent();
        (this.api, this.session) = (api, session);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Pseudo.Text = session.Actuelle?.Pseudo;
        Serveur.Text = $"Serveur : {api.Adresse}";
        Administration.IsVisible = session.Actuelle?.EstAdmin == true;
    }

    private async void Exporter_Clicked(object? sender, EventArgs e) => await Executer(async () =>
    {
        var donnees = await api.Sauvegarde();
        var nom = $"sportmanager-{DateTime.Now:yyyy-MM-dd-HHmm}.json";

        if (DeviceInfo.Platform == DevicePlatform.WinUI)
        {
            var chemin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), nom);
            await File.WriteAllBytesAsync(chemin, donnees);
            await DisplayAlertAsync("Sauvegarde enregistrée", chemin, "OK");
        }
        else
        {
            // Android demande où l'envoyer (Drive, fichiers...). On ne garde pas les anciennes copies dans l'appli.
            foreach (var ancien in Directory.GetFiles(FileSystem.CacheDirectory, "sportmanager-*.json")) File.Delete(ancien);
            var chemin = Path.Combine(FileSystem.CacheDirectory, nom);
            await File.WriteAllBytesAsync(chemin, donnees);
            await Share.RequestAsync(new ShareFileRequest("Sauvegarde SportManager", new ShareFile(chemin, "application/json")));
        }
    });

    private async void Restaurer_Clicked(object? sender, EventArgs e)
    {
        var fichier = await FilePicker.PickAsync(new PickOptions { PickerTitle = "Choisis une sauvegarde SportManager" });
        if (fichier == null || !await DisplayAlertAsync("Tout remplacer ?",
                $"« {fichier.FileName} » va remplacer toute la base : comptes, équipes et matchs de tout le monde. C'est irréversible.",
                "Tout remplacer", "Annuler"))
            return;

        await Executer(async () =>
        {
            using var memoire = new MemoryStream();
            await using (var flux = await fichier.OpenReadAsync()) await flux.CopyToAsync(memoire);
            await api.Restaurer(memoire.ToArray());
            await DisplayAlertAsync("Base restaurée", "Reconnecte-toi : les comptes ont pu changer.", "OK");
            await AppShell.Deconnecter();
        });
    }

    private async void Deconnexion_Clicked(object? sender, EventArgs e) => await AppShell.Deconnecter();
}
