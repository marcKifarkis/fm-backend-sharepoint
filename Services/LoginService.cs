using System.Security.Claims;
using DmsSharePointApi.Data;
using DmsSharePointApi.DTOs;
using DmsSharePointApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace DmsSharePointApi.Services
{
    public class LoginService
    {
        private readonly ApplicationDbContext _db;
        private readonly IConfiguration _configuration;
        private readonly ILogger<LoginService> _logger;

        public LoginService(ApplicationDbContext db, IConfiguration configuration, ILogger<LoginService> logger)
        {
            _db = db;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<LoginResponse> LoginWithMicrosoftAsync(string idToken)
        {
            var principal = await ValidateMicrosoftIdTokenAsync(idToken);
            var oid = ReadClaim(principal, "oid", "http://schemas.microsoft.com/identity/claims/objectidentifier");
            var email = ReadClaim(principal, "preferred_username", ClaimTypes.Email, "email", "upn");
            var name = ReadClaim(principal, "name", ClaimTypes.Name);

            _logger.LogInformation("Validated Microsoft token claims. Oid: {Oid}, Email: {Email}, Name: {Name}", oid, email, name);

            if (string.IsNullOrWhiteSpace(oid))
                throw new InvalidOperationException("Microsoft token does not contain an object id.");

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Oid == oid)
                ?? (!string.IsNullOrWhiteSpace(email)
                    ? await _db.Users.FirstOrDefaultAsync(u => u.Email == email)
                    : null);

            if (user == null)
            {
                user = new User
                {
                    Oid = oid,
                    Email = email,
                    Name = name,
                    Role = "User"
                };
                _db.Users.Add(user);
                _logger.LogInformation("Creating new DMS user from Microsoft login. Email: {Email}, Oid: {Oid}", email, oid);
            }
            else
            {
                _logger.LogInformation("Updating existing DMS user {UserId} from Microsoft login. Current role: {Role}", user.Id, user.Role);
                user.Oid = oid;
                user.Email = email ?? user.Email;
                user.Name = name ?? user.Name;
                if (string.IsNullOrWhiteSpace(user.Role))
                    user.Role = "User";
            }

            await _db.SaveChangesAsync();
            return Map(user);
        }

        private async Task<ClaimsPrincipal> ValidateMicrosoftIdTokenAsync(string idToken)
        {
            var tenantId = _configuration["AzureAd:TenantId"];
            var clientId = _configuration["AzureAd:ClientId"];
            var instance = _configuration["AzureAd:Instance"] ?? "https://login.microsoftonline.com/";

            if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId))
                throw new InvalidOperationException("AzureAd TenantId and ClientId are required.");

            var metadataAddress = $"{instance.TrimEnd('/')}/{tenantId}/v2.0/.well-known/openid-configuration";
            var configurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                metadataAddress,
                new OpenIdConnectConfigurationRetriever());
            var openIdConfig = await configurationManager.GetConfigurationAsync(CancellationToken.None);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuers = new[]
                {
                    $"{instance.TrimEnd('/')}/{tenantId}/v2.0",
                    $"https://sts.windows.net/{tenantId}/"
                },
                ValidateAudience = true,
                ValidAudience = clientId,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = openIdConfig.SigningKeys,
                ClockSkew = TimeSpan.FromMinutes(2)
            };

            var handler = new JsonWebTokenHandler();
            var result = await handler.ValidateTokenAsync(idToken, validationParameters);
            if (!result.IsValid)
                throw new SecurityTokenException(result.Exception?.Message ?? "Invalid Microsoft token.");

            return new ClaimsPrincipal(result.ClaimsIdentity);
        }

        private static string? ReadClaim(ClaimsPrincipal principal, params string[] names)
        {
            foreach (var name in names)
            {
                var value = principal.FindFirst(name)?.Value;
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }

            return null;
        }

        private static LoginResponse Map(User user)
        {
            return new LoginResponse
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                Oid = user.Oid,
                Role = user.Role
            };
        }
    }
}
