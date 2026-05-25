using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Options;
using Uni.BizGateway.Models;

namespace Uni.BizGateway.Services
{
    public class RouteMatcherService
    {
        private readonly List<(RoutePattern Pattern, RoutePatternMatcher Matcher, InboundRoute Route)> _inboundRoutes = new();
        private readonly List<(RoutePattern Pattern, RoutePatternMatcher Matcher, OutboundRoute Route)> _outboundRoutes = new();

        public RouteMatcherService(IOptions<GatewayOptions> options)
        {
            var config = options.Value;

            foreach (var route in config.InboundRoutes.Values)
            {
                var pattern = RoutePatternFactory.Parse(route.Path);
                _inboundRoutes.Add((pattern, new RoutePatternMatcher(pattern, new RouteValueDictionary()), route));
            }

            foreach (var route in config.OutboundRoutes.Values)
            {
                var pattern = RoutePatternFactory.Parse(route.Path);
                _outboundRoutes.Add((pattern, new RoutePatternMatcher(pattern, new RouteValueDictionary()), route));
            }
        }

        public bool TryMatchInboundRoute(PathString path, string method, out InboundRoute route, out RouteValueDictionary values)
        {
            route = default!;
            values = new RouteValueDictionary();

            foreach (var entry in _inboundRoutes)
            {
                if (!string.Equals(entry.Route.Method, method, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var routeValues = new RouteValueDictionary();
                if (entry.Matcher.TryMatch(path.Value ?? string.Empty, routeValues))
                {
                    route = entry.Route;
                    values = routeValues;
                    return true;
                }
            }

            return false;
        }

        public bool TryMatchOutboundRoute(PathString path, string method, out OutboundRoute route, out RouteValueDictionary values)
        {
            route = default!;
            values = new RouteValueDictionary();

            foreach (var entry in _outboundRoutes)
            {
                if (!string.Equals(entry.Route.Method, method, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var routeValues = new RouteValueDictionary();
                if (entry.Matcher.TryMatch(path.Value ?? string.Empty, routeValues))
                {
                    route = entry.Route;
                    values = routeValues;
                    return true;
                }
            }

            return false;
        }
    }
}
