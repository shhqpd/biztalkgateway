using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Text;
using Uni.BizGateway.Models;

namespace Uni.BizGateway.Services
{
    public interface IAuthValidationService
    {
        Task<bool> ValidateAsync(string authorizationHeader, AuthProfile profile);
    }

    public class AuthValidationService : IAuthValidationService
    {
        private readonly ConcurrentDictionary<string, IConfigurationManager<OpenIdConnectConfiguration>> _configurationManagers = new();

        public async Task<bool> ValidateAsync(string authorizationHeader, AuthProfile profile)
        {
            if (profile.Type.Equals("Basic", StringComparison.OrdinalIgnoreCase))
            {
                return ValidateBasic(authorizationHeader, profile);
            }

            if (profile.Type.Equals("Bearer", StringComparison.OrdinalIgnoreCase))
            {
                return await ValidateBearerAsync(authorizationHeader, profile);
            }

            return false;
        }

        private static bool ValidateBasic(string authorizationHeader, AuthProfile profile)
        {
            if (string.IsNullOrWhiteSpace(authorizationHeader) || !AuthenticationHeaderValue.TryParse(authorizationHeader, out var header) || !header.Scheme.Equals("Basic", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(header.Parameter ?? string.Empty));
            var parts = credentials.Split(':', 2);
            return parts.Length == 2 && parts[0] == profile.Username && parts[1] == profile.Password;
        }

        private async Task<bool> ValidateBearerAsync(string authorizationHeader, AuthProfile profile)
        {
            if (string.IsNullOrWhiteSpace(authorizationHeader) || !AuthenticationHeaderValue.TryParse(authorizationHeader, out var header) || !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(header.Parameter))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(profile.Authority) || string.IsNullOrWhiteSpace(profile.Audience))
            {
                return false;
            }

            try
            {
                var configManager = _configurationManagers.GetOrAdd(profile.Authority.TrimEnd('/'), authority =>
                    new ConfigurationManager<OpenIdConnectConfiguration>($"{authority}/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever()));

                var openIdConfig = await configManager.GetConfigurationAsync(CancellationToken.None);
                var validationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKeys = openIdConfig.SigningKeys,
                    ValidAudience = profile.Audience,
                    ValidateAudience = true,
                    ValidIssuer = openIdConfig.Issuer,
                    ValidateIssuer = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(2)
                };

                var handler = new JwtSecurityTokenHandler();
                handler.ValidateToken(header.Parameter, validationParameters, out _);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
