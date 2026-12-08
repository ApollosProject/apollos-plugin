using Rock.Security;

namespace apollosproject.ApollosPlugin.Cluster
{
    /// <summary>
    /// Stores and reads the Apollos cluster API key.
    /// </summary>
    public static class ClusterApiKey
    {
        /// <summary>
        /// Marks a key encrypted by this plugin. Rock's Encrypted Text field cannot
        /// decrypt a prefixed value, so Rock's own attribute editors never put the
        /// decrypted key into a page.
        /// </summary>
        private const string Prefix = "apollos-cluster-key:v1:";

        /// <summary>
        /// Encrypts an API key for storage.
        /// </summary>
        public static string Encrypt( string apiKey )
        {
            if ( string.IsNullOrWhiteSpace( apiKey ) )
            {
                return apiKey;
            }

            return Prefix + Encryption.EncryptString( apiKey );
        }

        /// <summary>
        /// Decrypts a stored API key. Also reads keys saved through Rock's Encrypted
        /// Text field and keys saved as plain text by older versions.
        /// </summary>
        public static string Decrypt( string storedValue )
        {
            if ( string.IsNullOrWhiteSpace( storedValue ) )
            {
                return storedValue;
            }

            if ( storedValue.StartsWith( Prefix, System.StringComparison.Ordinal ) )
            {
                return Encryption.DecryptString( storedValue.Substring( Prefix.Length ) ) ?? string.Empty;
            }

            var decrypted = Encryption.DecryptString( storedValue );
            return string.IsNullOrEmpty( decrypted ) ? storedValue : decrypted;
        }
    }
}
