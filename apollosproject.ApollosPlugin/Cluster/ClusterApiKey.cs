using Rock.Security;

namespace apollosproject.ApollosPlugin.Cluster
{
    /// <summary>
    /// Stores and reads the Apollos cluster API key.
    /// </summary>
    public static class ClusterApiKey
    {
        /// <summary>
        /// Marks a key encrypted by this plugin on a plain Text attribute, so the
        /// stored value is never mistaken for a plain-text key.
        /// </summary>
        private const string Prefix = "apollos-cluster-key:v1:";

        /// <summary>
        /// Encrypts an API key for storage. An Encrypted Text attribute gets the value
        /// in Rock's own format, so saving the Defined Value in Rock keeps the key.
        /// A plain Text attribute gets the prefixed value, which Rock shows as is.
        /// </summary>
        public static string Encrypt( string apiKey, bool isEncryptedTextField )
        {
            if ( string.IsNullOrWhiteSpace( apiKey ) )
            {
                return apiKey;
            }

            var encrypted = Encryption.EncryptString( apiKey );
            return isEncryptedTextField ? encrypted : Prefix + encrypted;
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
