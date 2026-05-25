using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Net.Http.Headers;
using System.Text;
using Uni.BizGateway.Models;

namespace Uni.BizGateway.Services
{
    public interface IProxyRequestHandler
    {
        Task ForwardRequestAsync(HttpContext context, string targetAddress, RouteValueDictionary routeValues, string? authProfile = null);
    }

    public class ProxyRequestHandler : IProxyRequestHandler
    {
        private readonly IHttpClientFactory _clientFactory;
        private readonly GatewayOptions _options;

        public ProxyRequestHandler(IHttpClientFactory clientFactory, IOptions<GatewayOptions> options)
        {
            _clientFactory = clientFactory;
            _options = options.Value;
        }

        public async Task ForwardRequestAsync(HttpContext context, string targetAddress, RouteValueDictionary routeValues, string? authProfile = null)
        {
            var requestMessage = new HttpRequestMessage(new HttpMethod(context.Request.Method), BuildTargetUri(targetAddress, routeValues, context.Request.QueryString));
            CopyRequestHeaders(context, requestMessage);
            CopyRequestBody(context, requestMessage);

            if (!string.IsNullOrWhiteSpace(authProfile) && _options.AuthProfiles.TryGetValue(authProfile, out var profile))
            {
                ApplyOutgoingAuth(requestMessage, profile);
            }

            var client = _clientFactory.CreateClient("gateway");
            using var response = await client.SendAsync(requestMessage, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);

            context.Response.StatusCode = (int)response.StatusCode;
            CopyResponseHeaders(context, response);
            await response.Content.CopyToAsync(context.Response.Body);
        }

        private static Uri BuildTargetUri(string targetAddress, RouteValueDictionary routeValues, QueryString queryString)
        {
            var baseUri = new Uri(targetAddress, UriKind.Absolute);
            var catchAll = routeValues.TryGetValue("catch-all", out var value) ? value?.ToString() ?? string.Empty : string.Empty;
            var pathSegment = catchAll.TrimStart('/');
            var uriBuilder = new UriBuilder(baseUri)
            {
                Path = string.IsNullOrEmpty(pathSegment)
                    ? baseUri.AbsolutePath
                    : PathJoin(baseUri.AbsolutePath, pathSegment),
                Query = queryString.HasValue ? queryString.Value.TrimStart('?') : string.Empty
            };

            return uriBuilder.Uri;
        }

        private static string PathJoin(string basePath, string relativePath)
        {
            basePath = basePath.TrimEnd('/');
            relativePath = relativePath.TrimStart('/');
            return string.IsNullOrEmpty(relativePath) ? basePath : $"{basePath}/{relativePath}";
        }

        private static void CopyRequestHeaders(HttpContext context, HttpRequestMessage requestMessage)
        {
            foreach (var header in context.Request.Headers)
            {
                if (!requestMessage.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
                {
                    requestMessage.Content ??= new StreamContent(Stream.Null);
                    requestMessage.Content.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
                }
            }
        }

        private static void CopyRequestBody(HttpContext context, HttpRequestMessage requestMessage)
        {
            if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method))
            {
                return;
            }

            if (context.Request.ContentLength > 0)
            {
                var streamContent = new StreamContent(context.Request.Body);
                if (!string.IsNullOrWhiteSpace(context.Request.ContentType))
                {
                    streamContent.Headers.ContentType = MediaTypeHeaderValue.Parse(context.Request.ContentType);
                }
                requestMessage.Content = streamContent;
            }
        }

        private static void ApplyOutgoingAuth(HttpRequestMessage requestMessage, AuthProfile profile)
        {
            switch (profile.Type?.ToLowerInvariant())
            {
                case "apikey":
                    if (!string.IsNullOrWhiteSpace(profile.Header) && !string.IsNullOrWhiteSpace(profile.Value))
                    {
                        requestMessage.Headers.TryAddWithoutValidation(profile.Header, profile.Value);
                    }
                    break;
                case "basic":
                    if (!string.IsNullOrWhiteSpace(profile.Username) && !string.IsNullOrWhiteSpace(profile.Password))
                    {
                        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{profile.Username}:{profile.Password}"));
                        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
                    }
                    break;
                case "bearer":
                    if (!string.IsNullOrWhiteSpace(profile.Value))
                    {
                        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", profile.Value);
                    }
                    break;
            }
        }

        private static void CopyResponseHeaders(HttpContext context, HttpResponseMessage response)
        {
            foreach (var header in response.Headers)
            {
                context.Response.Headers[header.Key] = header.Value.ToArray();
            }

            foreach (var header in response.Content.Headers)
            {
                context.Response.Headers[header.Key] = header.Value.ToArray();
            }

            context.Response.Headers.Remove("transfer-encoding");
        }
    }
}
