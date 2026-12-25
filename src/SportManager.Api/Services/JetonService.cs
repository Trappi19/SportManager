using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SportManager.Core.Contrats;

namespace SportManager.Api.Services;

/// <summary>Crée les jetons de connexion (JWT) et donne les règles pour les vérifier.</summary>
public class JetonService
{
    public const string RoleAdmin = "admin";
    private const string Emetteur = "SportManager";
    private static readonly TimeSpan Duree = TimeSpan.FromDays(7);

    private readonly SymmetricSecurityKey _cle;

    public JetonService(IHostEnvironment env)
    {
        // La clé est propre à chaque PC : générée au premier lancement, ignorée par git
        var fichier = Path.Combine(env.ContentRootPath, "cle-jwt.local.txt");
        if (!File.Exists(fichier))
            File.WriteAllText(fichier, Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));
        _cle = new SymmetricSecurityKey(Convert.FromBase64String(File.ReadAllText(fichier)));
    }

    public TokenValidationParameters Validation => new()
    {
        ValidIssuer = Emetteur,
        ValidAudience = Emetteur,
        IssuerSigningKey = _cle,
    };

    public SessionDto Creer(int idUtilisateur, string pseudo, bool estAdmin)
    {
        var expire = DateTime.UtcNow.Add(Duree);
        var identite = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, idUtilisateur.ToString())]);
        if (estAdmin) identite.AddClaim(new Claim(ClaimTypes.Role, RoleAdmin));

        var jeton = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emetteur,
            Audience = Emetteur,
            Subject = identite,
            Expires = expire,
            SigningCredentials = new SigningCredentials(_cle, SecurityAlgorithms.HmacSha256),
        });
        return new SessionDto(jeton, expire, idUtilisateur, pseudo, estAdmin);
    }
}
