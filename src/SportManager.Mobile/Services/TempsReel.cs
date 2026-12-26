using System.Net;
using Microsoft.AspNetCore.SignalR.Client;
using SportManager.Core.Contrats;

namespace SportManager.Mobile.Services;

/// <summary>
/// Connexion SignalR, ouverte tant qu'on est connecté à son compte. Elle écoute seulement :
/// toutes les actions passent par ApiClient. Les événements arrivent hors du fil de l'interface.
/// </summary>
public class TempsReel(ApiClient api)
{
    private static readonly TimeSpan Attente = TimeSpan.FromSeconds(5);
    private HubConnection? hub;
    private CancellationTokenSource? arret;

    public event Action? ListeModifiee;
    public event Action<SalonDto>? SalonModifie;
    public event Action<MatchDetailDto>? MatchTermine;
    /// <summary>Connexion établie ou rétablie : des événements ont pu être manqués, il faut recharger.</summary>
    public event Action? Connecte;

    public async Task Demarrer()
    {
        await Arreter();
        var connexion = new HubConnectionBuilder()
            .WithUrl($"{api.Adresse}/hubs/salons", o => o.AccessTokenProvider = () => Task.FromResult(api.Jeton))
            .WithAutomaticReconnect(new ReessayerToujours())
            .Build();
        connexion.On(EvenementsSalon.ListeModifiee, () => ListeModifiee?.Invoke());
        connexion.On<SalonDto>(EvenementsSalon.SalonModifie, s => SalonModifie?.Invoke(s));
        connexion.On<MatchDetailDto>(EvenementsSalon.MatchTermine, m => MatchTermine?.Invoke(m));
        connexion.Reconnected += _ => { Connecte?.Invoke(); return Task.CompletedTask; };

        hub = connexion;
        arret = new CancellationTokenSource();
        _ = PremiereConnexion(connexion, arret.Token);
    }

    public async Task Arreter()
    {
        arret?.Cancel();
        var ancien = hub;
        hub = null;
        if (ancien != null) await ancien.DisposeAsync();
    }

    // WithAutomaticReconnect ne couvre pas la première connexion (serveur pas encore lancé, par exemple)
    private async Task PremiereConnexion(HubConnection connexion, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await connexion.StartAsync(stop);
                Connecte?.Invoke();
                return;
            }
            catch (Exception e)
            {
                if (JetonRefuse(e) || stop.IsCancellationRequested) return;
                await Task.Delay(Attente, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private static bool JetonRefuse(Exception? e) => e is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized };

    private class ReessayerToujours : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext contexte)
            => JetonRefuse(contexte.RetryReason) ? null
             : contexte.PreviousRetryCount == 0 ? TimeSpan.Zero : Attente;
    }
}
