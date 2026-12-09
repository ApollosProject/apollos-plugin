using System;

namespace apollosproject.ApollosPlugin.Cluster
{
    /// <summary>
    /// Rules for the Apollos cluster Base URL that the API key is sent to.
    /// </summary>
    public static class ClusterBaseUrl
    {
        /// <summary>
        /// The Base URL used when the setting is blank.
        /// </summary>
        public const string Default = "https://cluster.apollos.app";

        private const string AllowedDomain = "apollos.app";

        /// <summary>
        /// Returns true when the URL is an absolute https URL whose host is
        /// apollos.app or a subdomain of it.
        /// </summary>
        public static bool IsAllowed( string baseUrl )
        {
            if ( string.IsNullOrWhiteSpace( baseUrl ) ||
                 !Uri.TryCreate( baseUrl.Trim(), UriKind.Absolute, out var uri ) )
            {
                return false;
            }

            if ( uri.Scheme != Uri.UriSchemeHttps ||
                 !string.IsNullOrEmpty( uri.UserInfo ) ||
                 !string.IsNullOrEmpty( uri.Query ) ||
                 !string.IsNullOrEmpty( uri.Fragment ) )
            {
                return false;
            }

            var host = uri.Host;
            return host.Equals( AllowedDomain, StringComparison.OrdinalIgnoreCase ) ||
                   host.EndsWith( "." + AllowedDomain, StringComparison.OrdinalIgnoreCase );
        }
    }
}
