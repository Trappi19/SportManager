using System.Text.Json;
using SportManager.Core.Contrats;

namespace SportManager.Mobile.Services;

/// <summary>Le compte connecté. Le jeton est gardé dans le stockage sécurisé du téléphone.</summary>
public class Session(ApiClient api, TempsReel tempsReel)
{
    private const string CleSession = "session", CleAdresse = "adresse-api";
    private int? idEquipe;

    public SessionDto? Actuelle { get; private set; }

    /// <summary>Relit l'adresse et la session enregistrées. Vrai si on est encore connecté.</summary>
    public async Task<bool> Reprendre()
    {
        // Dans l'émulateur Android, 10.0.2.2 désigne le PC
        bool emulateur = DeviceInfo.Platform == DevicePlatform.Android && DeviceInfo.DeviceType == DeviceType.Virtual;
        api.Adresse = Preferences.Get(CleAdresse, emulateur ? "http://10.0.2.2:5000" : "http://localhost:5000");

        SessionDto? session = null;
        try
        {
            if (await SecureStorage.GetAsync(CleSession) is { } json) session = JsonSerializer.Deserialize<SessionDto>(json);
        }
        catch (Exception) { SecureStorage.RemoveAll(); }   // stockage illisible (appli restaurée sur un autre téléphone)

        if (session == null || session.ExpireLe <= DateTime.UtcNow) return false;
        await Activer(session);
        return true;
    }

    public void ChangerAdresse(string adresse)
    {
        api.Adresse = adresse;
        Preferences.Set(CleAdresse, adresse);
    }

    public async Task Ouvrir(SessionDto session)
    {
        await SecureStorage.SetAsync(CleSession, JsonSerializer.Serialize(session));
        await Activer(session);
    }

    public async Task Fermer()
    {
        SecureStorage.Remove(CleSession);
        Actuelle = null;
        api.Jeton = null;
        idEquipe = null;
        await tempsReel.Arreter();
    }

    /// <summary>L'id de mon équipe, pour savoir de quel côté je suis dans un match ou un salon.</summary>
    public async Task<int> IdEquipe() => idEquipe ??= (await api.MonEquipe()).Id;

    private async Task Activer(SessionDto session)
    {
        Actuelle = session;
        api.Jeton = session.Jeton;
        idEquipe = null;
        await tempsReel.Demarrer();
    }
}
