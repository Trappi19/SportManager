# SportManager multijoueur : récap pour l'équipe

SportManager est un jeu de gestion d'équipe de Quidditch. L'ancienne version tournait sur un seul PC (WPF).
La nouvelle se joue **à plusieurs, sur mobile et sur le web**, avec une base de données commune.

## 1. Qui fait quoi

| Partie | Qui | Dossier | État |
|---|---|---|---|
| API et base de données | Sevan | `src/SportManager.Api` | Fait et testé |
| Règles du jeu et contrats | Sevan | `src/SportManager.Core` | Fait et testé |
| Application mobile (MAUI) | Sevan | `src/SportManager.Mobile` | Fait et testé (Android) |
| **Site web** | **Toi** | `src/SportManager.Web` | **À faire** |

**Le site web, c'est uniquement de l'interface** : des écrans qui appellent l'API. Tu n'as pas à toucher à la base,
ni à programmer les matchs, les comptes ou les blessures : l'API s'en charge.

```
Application mobile (MAUI) ──┐
                            ├── HTTP + SignalR ──► API ASP.NET Core ──► MariaDB
Site web ───────────────────┘                      (PC de Sevan)
```

- **HTTP** : le client demande, l'API répond (« donne-moi mon équipe », « rejoins ce salon »).
- **SignalR** : l'API prévient toute seule les clients (« un adversaire a rejoint ton salon »).

## 2. Le jeu

- **Un compte = un manager = une équipe.** Un joueur n'appartient qu'à une seule équipe.
- À l'inscription, l'API crée l'équipe avec **11 joueurs aux stats aléatoires mais équilibrées** : 7 titulaires et 4 remplaçants.
- **Composition** : 3 Poursuiveurs, 2 Batteurs, 1 Gardien, 1 Attrapeur.
- **Niveau d'une équipe** (0 à 100) : moyenne des 7 titulaires, pondérée selon leur poste, blessures comprises.
- **Match** : simulé par l'API en deux mi-temps. Plus le niveau est haut, plus on marque, avec une part de hasard. Il peut y avoir égalité.
- **Blessures** : 10 % de risque par titulaire et par match. Le malus dure 3 matchs, d'où l'intérêt des remplaçants.
- **Progression** : +1 dans chaque stat pour un joueur qui marque 3 buts ou plus ; sinon 1 chance sur 3 de +1 après une victoire, et de -1 après une défaite de 5 buts ou plus.
- Les équipes de l'IA ne se blessent pas et ne progressent pas.

Tout est calculé sur le serveur : **aucun client ne doit calculer un résultat**, sinon on pourrait tricher.

## 3. Lancer l'API

Il faut le SDK .NET 10 ou plus récent (avec le runtime ASP.NET Core 10) et MariaDB.

1. Récupérer la branche `multijoueur`.
2. Dans `src/SportManager.Api`, copier `appsettings.Local.exemple.json` en `appsettings.Local.json` et y mettre son mot de passe MariaDB. Ce fichier est ignoré par git.
3. Depuis la racine du dépôt :

```powershell
dotnet run --project src/SportManager.Api
```

Dans Visual Studio : clic droit sur `SportManager.Api` → « Définir comme projet de démarrage », puis F5.

La base `sportmanager_multi` se crée toute seule au premier lancement. **Le premier compte inscrit devient administrateur.**

**Documentation interactive : <http://localhost:5000/scalar>.** On y voit toutes les routes et on peut les essayer.

| Où tourne le client | Adresse de l'API |
|---|---|
| Sur le même PC | `http://localhost:5000` |
| Émulateur Android | `http://10.0.2.2:5000` |
| Autre appareil du même réseau | `http://<IP du PC>:5000` (`ipconfig` pour la trouver) |

Pour développer le web, le plus simple est de **lancer l'API sur ton propre PC**, avec ta propre base. Pas besoin que celui de Sevan soit allumé.
Pour jouer ensemble, tout le monde se connecte à celui de Sevan (même réseau, pare-feu Windows à autoriser au premier lancement).

## 4. L'API

Les échanges sont en JSON. Mets l'adresse de l'API dans un réglage, pas en dur dans chaque page.

### Se connecter

`POST /api/auth/connexion` et `POST /api/auth/inscription` renvoient un **jeton** valable 7 jours :

```json
{ "jeton": "eyJ...", "expireLe": "2027-01-01T04:02:36Z", "idUtilisateur": 1, "pseudo": "sam", "estAdmin": true }
```

Garde-le, et ajoute cet en-tête à **toutes** les autres requêtes :

```
Authorization: Bearer eyJ...
```

### Routes

| Route | Corps envoyé | Réponse |
|---|---|---|
| **Comptes** | | |
| `POST /api/auth/inscription` | `{ pseudo, motDePasse, nomEquipe }` | Session |
| `POST /api/auth/connexion` | `{ pseudo, motDePasse }` | Session |
| **Mon équipe** | | |
| `GET /api/equipe` | | Équipe |
| `PUT /api/equipe` | `{ nom }` | Équipe |
| `PUT /api/equipe/composition` | `{ titulaires: [7 id de joueurs] }` | Équipe |
| `PUT /api/equipe/joueurs/{id}` | `{ nom }` | Équipe |
| **Contre l'IA** | | |
| `GET /api/ia` | | Liste d'aperçus d'équipe |
| `POST /api/ia/{idEquipe}/match` | | Détail du match |
| **Contre un joueur** | | |
| `GET /api/salons` | | Salons ouverts (sans le mien) |
| `GET /api/salons/courant` | | Mon salon, ou **204** si aucun |
| `POST /api/salons` | `{ nom }` | Salon |
| `POST /api/salons/{id}/rejoindre` | | Salon |
| `POST /api/salons/{id}/pret` | `{ pret: true ou false }` | Salon |
| `POST /api/salons/{id}/quitter` | | 204 |
| **Historique** | | |
| `GET /api/matchs` | | Mes 100 derniers matchs |
| `GET /api/matchs/{id}` | | Détail du match |
| **Administrateur** | | |
| `GET /api/admin/sauvegarde` | | Fichier JSON de toute la base |
| `POST /api/admin/restauration` | Ce même fichier JSON | 204 |

Tous les formats sont définis dans [`Contrats.cs`](../src/SportManager.Core/Contrats/Contrats.cs).

### Exemples de réponses

Un joueur, dans `GET /api/equipe` (`{ id, nom, niveau, joueurs: [...] }`) :

```json
{
  "id": 29, "nom": "Basile Lune", "poste": "Poursuiveur",
  "defense": 47, "attaque": 64, "vitesse": 59, "endurance": 38, "scoreGeneral": 52,
  "butsMarques": 0, "titulaire": true,
  "blessure": { "type": "entorse", "penalite": -5, "matchsRestants": 3 }
}
```

`blessure` vaut `null` si le joueur va bien.

Un salon :

```json
{
  "id": 1, "nom": "Finale", "statut": "OUVERT",
  "hote": { "id": 5, "nom": "Les Griffons", "manager": "sam", "niveau": 52 }, "hotePret": false,
  "invite": null, "invitePret": false,
  "idMatch": null
}
```

Le détail d'un match :

```json
{
  "match": {
    "id": 1, "mode": "IA", "date": "2026-12-25T04:02:36Z",
    "idEquipe1": 5, "nomEquipe1": "Les Griffons", "score1": 9,
    "idEquipe2": 4, "nomEquipe2": "Les boug", "score2": 1
  },
  "buts": [ { "idJoueur": 31, "nomJoueur": "Victor Balai", "idEquipe": 5, "miTemps": 1 } ],
  "blessures": [ { "idJoueur": 33, "nomJoueur": "Hana Sorbier", "idEquipe": 5, "type": "entorse", "penalite": -5 } ]
}
```

`mode` vaut `IA` ou `JOUEUR`. Les dates sont en **UTC** : à convertir en heure locale pour l'affichage.

### Erreurs

Les erreurs du jeu renvoient un message en français, à afficher tel quel :

```json
{ "message": "Tu es déjà dans un salon." }
```

| Code | Sens |
|---|---|
| 400 | Saisie invalide |
| 401 | Pas connecté, jeton expiré ou mauvais mot de passe → page de connexion |
| 403 | Réservé à l'administrateur |
| 404 | N'existe pas, ou ne t'appartient pas |
| 409 | Impossible en ce moment (salon déjà pris, pseudo déjà utilisé...) |

Prévois un message par défaut : la réponse peut être vide, par exemple pour un 401 sans jeton ou un 403.

## 5. Les salons, étape par étape

```
OUVERT ──(un adversaire rejoint)──► COMPLET ──(les deux sont prêts)──► TERMINE
   │  ◄──────(l'invité part)──────────  │
   └──────────(l'hôte part)─────────────┴──► ANNULE
```

1. Alice crée un salon. Il apparaît dans la liste de tout le monde, **avec le niveau de son équipe**.
2. Bob voit ce niveau, et rejoint. Alice voit alors l'équipe et le niveau de Bob.
3. Chacun clique sur « Prêt ». Au deuxième, l'API joue le match et envoie le résultat aux deux.

À savoir :
- On ne peut être que dans **un salon à la fois**. Au chargement de la page, appelle `GET /api/salons/courant` pour y revenir.
- Changer sa composition remet les deux managers en « pas prêt ».
- L'invité qui part reçoit lui aussi `SalonModifie`, avec un salon où il n'est plus. Le plus sûr, c'est ce que fait le mobile :
  à chaque événement, redemander `GET /api/salons/courant`, puis la liste s'il n'y en a pas.
- Le dernier à cliquer sur « Prêt » apprend le résultat deux fois : dans la réponse (`idMatch`) et par `MatchTermine`. Ne l'afficher qu'une fois.
- Un salon sans aucune action pendant 30 minutes se ferme. Aucun événement n'est envoyé dans ce cas.

### Temps réel (SignalR)

Adresse : `/hubs/salons`. Le client **écoute seulement** ; toutes les actions passent par les routes HTTP.

| Événement | Donnée reçue | Que faire |
|---|---|---|
| `ListeModifiee` | rien | Recharger `GET /api/salons` |
| `SalonModifie` | Salon | Mettre à jour l'écran du salon ; si `ANNULE`, revenir à la liste |
| `MatchTermine` | Détail du match | Afficher le résultat |

En C# (paquet `Microsoft.AspNetCore.SignalR.Client`) :

```csharp
var hub = new HubConnectionBuilder()
    .WithUrl($"{adresseApi}/hubs/salons", o => o.AccessTokenProvider = () => Task.FromResult<string?>(jeton))
    .WithAutomaticReconnect()
    .Build();

hub.On(EvenementsSalon.ListeModifiee, () => RechargerSalons());
hub.On<SalonDto>(EvenementsSalon.SalonModifie, salon => AfficherSalon(salon));
hub.On<MatchDetailDto>(EvenementsSalon.MatchTermine, match => AfficherResultat(match));
await hub.StartAsync();
```

En JavaScript (paquet `@microsoft/signalr`) :

```js
const hub = new signalR.HubConnectionBuilder()
  .withUrl(`${adresseApi}/hubs/salons`, { accessTokenFactory: () => jeton })
  .withAutomaticReconnect()
  .build();

hub.on("ListeModifiee", () => rechargerSalons());
hub.on("SalonModifie", salon => afficherSalon(salon));
hub.on("MatchTermine", match => afficherResultat(match));
await hub.start();
```

Après une coupure, des événements ont pu être manqués : à la reconnexion, recharge le salon courant et la liste.

## 6. Le site web

**Conseil : Blazor WebAssembly**, pour rester en C# et réutiliser directement les classes de `SportManager.Core`
(`EquipeDto`, `SalonDto`...) au lieu de les réécrire. L'API accepte aussi n'importe quel autre client (React, Vue, JS simple).

Pour démarrer en Blazor, depuis la racine du dépôt :

```powershell
dotnet new blazorwasm -n SportManager.Web -o src/SportManager.Web -f net10.0
```

```powershell
dotnet add src/SportManager.Web reference src/SportManager.Core
```

```powershell
dotnet sln SportManager.slnx add src/SportManager.Web
```

L'API accepte déjà les appels venant d'une autre adresse (CORS), rien à configurer.

### Écrans à faire (les mêmes que sur mobile)

| Écran | Contenu | Routes |
|---|---|---|
| Connexion / inscription | Pseudo, mot de passe, nom d'équipe | `auth/*` |
| Mon équipe | Niveau, joueurs, stats, blessures, choix des titulaires, renommage | `equipe/*` |
| Contre l'IA | Équipes de l'IA avec leur niveau, bouton « Jouer » | `ia/*` |
| Contre un joueur | Liste des salons avec niveau, création, page du salon avec bouton « Prêt » | `salons/*` + SignalR |
| Résultat | Score, buteurs par mi-temps, blessés | `matchs/{id}` |
| Historique | Mes matchs, clic pour le détail | `matchs` |
| Administration | Télécharger / restaurer une sauvegarde. Visible si `estAdmin` | `admin/*` |

Ordre conseillé : connexion → mon équipe → contre l'IA → historique → salons → administration.

## 7. L'application mobile

Application .NET MAUI en XAML, pour Android et Windows (iOS demande un Mac), avec les mêmes écrans et les mêmes routes que le web.
Le code peut servir de modèle pour le site :

| Dossier ou fichier | Contenu |
|---|---|
| `Services/ApiClient.cs` | Une méthode par route de l'API, et la gestion des erreurs. Sans code MAUI : **réutilisable tel quel en Blazor** |
| `Services/TempsReel.cs` | La connexion SignalR, qui se rétablit toute seule |
| `Services/Session.cs` | Le compte connecté et l'adresse du serveur, gardés sur le téléphone |
| `Pages/` | Un écran par fichier. `PageJeu.cs` est leur base commune (chargement et erreurs) |
| `AppShell.xaml` | Les onglets et la navigation |
| `Resources/Styles/Theme.xaml` | Les couleurs violet et or, reprises de la version WPF |

Le mobile a sa propre solution, `SportManager.Mobile.slnx`. **Pour faire le web, ouvre `SportManager.slnx`** : tu n'as pas besoin d'installer MAUI.

### La compiler

Une seule fois, dans un terminal administrateur (il faut aussi le SDK Android, installé avec Android Studio) :

```powershell
dotnet workload install maui-android maui-windows
```

Version Windows, pratique pour tester vite :

```powershell
dotnet run --project src/SportManager.Mobile -f net11.0-windows10.0.19041.0
```

Fichier APK à installer sur un téléphone :

```powershell
dotnet publish src/SportManager.Mobile -f net11.0-android -c Release -p:AndroidPackageFormat=apk
```

Il est créé dans `src/SportManager.Mobile/bin/Release/net11.0-android/publish/` : prendre celui qui finit par `-Signed.apk`.

### Jouer depuis un téléphone

1. Le téléphone et le PC sont sur le même réseau Wi-Fi, et l'API est lancée.
2. Sur le PC, `ipconfig` donne l'adresse IPv4, par exemple `192.168.1.20`.
3. Dans l'application, taper cette adresse dans « Adresse du serveur ». Le port 5000 est ajouté tout seul.

Si le serveur ne répond pas : vérifier que le pare-feu Windows autorise l'API sur les réseaux privés. Certains Wi-Fi d'école
empêchent les appareils de se parler ; un partage de connexion règle le problème.

## 8. Sauvegarde et restauration

- **Exporter** : un fichier JSON avec toute la base. Il contient les mots de passe hachés, donc ne pas le partager ni le mettre sur git.
- **Restaurer** : **remplace tout** le contenu actuel. Si le fichier est invalide, rien n'est modifié. Il faut ensuite se reconnecter, car les comptes ont pu changer.

## 9. La base `sportmanager_multi`

| Table | Contenu |
|---|---|
| `utilisateurs` | Comptes, mot de passe haché, administrateur ou non |
| `equipes` | Une par manager. Sans manager = équipe de l'IA |
| `joueurs` | Stats, poste, titulaire, blessure en cours |
| `blessures` | Les 16 types de blessure et leur malus |
| `matchs`, `buts_match`, `blessures_match` | Résultats et détails |
| `salons` | Salons et leur statut |

Les quatre équipes de l'ancienne version (Karkois, Nouilles, Tourtes, Les boug) sont devenues les adversaires de l'IA.
L'ancienne base `sportmanager` n'est pas modifiée.

## 10. Travailler à deux

- **Chacun reste dans son dossier** : `src/SportManager.Web` pour le web, `src/SportManager.Mobile` et `src/SportManager.Api` pour Sevan.
- **`Contrats.cs` est partagé** : on se prévient avant de le modifier, car ça peut casser l'autre client.
- Une branche chacun (par exemple `web` et `mobile`), créée à partir de `multijoueur`, puis fusionnée quand un écran fonctionne.
- Il manque une route ou une information ? Demande-la à Sevan plutôt que de la calculer côté web.

**Limites connues, acceptables pour un projet d'école** : HTTP sans chiffrement (réseau local uniquement), pas de « mot de passe oublié »,
et pas de limite au nombre d'essais de connexion.
