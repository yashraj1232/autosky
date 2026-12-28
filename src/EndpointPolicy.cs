using System;

namespace FreefallWin
{
    internal static class EndpointPolicy
    {
        public static Uri ValidateBaseUrl(string endpoint)
        {
            Uri uri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new InvalidOperationException(
                    "Enter an HTTP or HTTPS base URL without a username, password, query, or fragment.");
            }

            if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback)
            {
                throw new InvalidOperationException(
                    "Remote provider URLs must use HTTPS. Plain HTTP is allowed only for a loopback endpoint such as localhost or 127.0.0.1.");
            }

            return uri;
        }

        public static bool IsLoopback(string endpoint)
        {
            Uri uri;
            return Uri.TryCreate(endpoint, UriKind.Absolute, out uri) && uri.IsLoopback;
        }

        public static string Describe(string endpoint)
        {
            Uri uri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri))
            {
                return "provider not configured";
            }

            return uri.IsLoopback
                ? "local endpoint (" + uri.Host + ")"
                : uri.Host;
        }
    }
}
