using Rock.Security;

namespace apollosproject.ApollosPlugin.Cluster
{
    /// <summary>
    /// Reads the stored Apollos cluster API key.
    /// </summary>
    public static class ClusterApiKey
    {
        /// <summary>
        /// Decrypts a stored API key. Keys saved before encryption was added
        /// are still plain text, so a value that does not decrypt is returned as is.
        /// </summary>
        public static string Decrypt( string storedValue )
        {
            if ( string.IsNullOrWhiteSpace( storedValue ) )
            {
                return storedValue;
            }

            var decrypted = Encryption.DecryptString( storedValue );
            return string.IsNullOrEmpty( decrypted ) ? storedValue : decrypted;
        }
    }
}
