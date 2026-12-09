using Rock;
using Rock.Attribute;
using Rock.Data;
using Rock.Model;
using Rock.Security;
using Rock.Web.Cache;
using Rock.Web.UI;

using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;

using apollosproject.ApollosPlugin.Cluster;

namespace RockWeb.Plugins.apollosproject.ApollosPlugin
{
    [DisplayName( "Apollos Cluster Settings" )]
    [Category( "apollosproject > Admin" )]
    [Description( "Configure Apollos Cluster credentials and options." )]

    // Admins may pick the Defined Type (optional)
    [DefinedTypeField(
        "Config Defined Type",
        Description = "Defined Type that contains the Apollos config Defined Values.",
        IsRequired = false,
        Order = 0,
        Key = "ConfigDefinedType"
    )]

    // If not set above, we fall back to this exact name
    [TextField(
        "Config DefinedType Name",
        Description = "If 'Config Defined Type' is not set, resolve by this Defined Type name.",
        IsRequired = false,
        DefaultValue = "Apollos Plugin",
        Order = 1,
        Key = "ConfigDefinedTypeName"
    )]

    // Default selection by the DefinedValue's *Value* (exact, e.g., 'Production' or 'Development')
    [TextField(
        "Default Config Value Name",
        Description = "Optional: the Defined Value to select by default (e.g., 'Production' or 'Development').",
        IsRequired = false,
        DefaultValue = "Development",
        Order = 2,
        Key = "DefaultConfigValueName"
    )]
    public partial class ApollosAudit : RockBlock
    {
        #region Helpers

        private int? GetDefinedTypeIdByExactName( string typeName )
        {
            if ( string.IsNullOrWhiteSpace( typeName ) )
            {
                return null;
            }

            // Prefer cache
            var dt = DefinedTypeCache.All()
                .FirstOrDefault( d => d.Name == typeName );
            if ( dt != null )
            {
                return dt.Id;
            }

            // DB fallback
            using ( var rc = new RockContext() )
            {
                var svc = new DefinedTypeService( rc );
                return svc.Queryable()
                          .Where( d => d.Name == typeName )
                          .Select( d => ( int? ) d.Id )
                          .FirstOrDefault();
            }
        }

        private int? GetDefinedValueIdByExactValue( int definedTypeId, string value )
        {
            if ( definedTypeId <= 0 || string.IsNullOrWhiteSpace( value ) )
            {
                return null;
            }

            using ( var rc = new RockContext() )
            {
                var dvSvc = new DefinedValueService( rc );

                // Exact match on Value; rely on your data being 'Development' or 'Production'
                return dvSvc.Queryable()
                    .Where( v => v.DefinedTypeId == definedTypeId && v.Value == value )
                    .Select( v => ( int? ) v.Id )
                    .FirstOrDefault();
            }
        }

        /// <summary>
        /// True when the Defined Value belongs to the Defined Type this block is configured for.
        /// </summary>
        private bool IsConfiguredDefinedType( int definedTypeId )
        {
            var configuredId = dvpConfig.DefinedTypeId;
            return configuredId.HasValue && configuredId.Value == definedTypeId;
        }

        private void ShowMessage( Rock.Web.UI.Controls.NotificationBoxType type, string text )
        {
            nb.Visible = true;
            nb.NotificationBoxType = type;
            nb.Text = text;
        }

        private void SetApiKeyPlaceholder( bool hasSavedKey )
        {
            tbApiKey.Attributes["placeholder"] = hasSavedKey ? "A key is saved" : "No key saved";
        }

        #endregion

        protected override void OnInit( EventArgs e )
        {
            base.OnInit( e );

            // 1) Prefer explicit type from block attribute (GUID)
            var dtGuid = GetAttributeValue( "ConfigDefinedType" ).AsGuidOrNull();
            if ( dtGuid.HasValue )
            {
                var dt = DefinedTypeCache.Get( dtGuid.Value );
                if ( dt != null )
                {
                    dvpConfig.DefinedTypeId = dt.Id;
                    return;
                }
            }

            // 2) Fallback to exact name "Apollos Plugin" (or whatever the attribute says)
            var fallbackTypeName = GetAttributeValue( "ConfigDefinedTypeName" ) ?? "Apollos Plugin";
            var dtId = GetDefinedTypeIdByExactName( fallbackTypeName );
            if ( dtId.HasValue )
            {
                dvpConfig.DefinedTypeId = dtId.Value;
            }
            else
            {
                nb.Visible = true;
                nb.NotificationBoxType = Rock.Web.UI.Controls.NotificationBoxType.Danger;
                nb.Text = $"Defined Type '{fallbackTypeName}' was not found.";
            }
        }

        protected override void OnLoad( EventArgs e )
        {
            base.OnLoad( e );

            // Viewers can see the settings; only people with Edit on this block can change them.
            var canEdit = IsUserAuthorized( Authorization.EDIT );
            btnSave.Visible = canEdit;
            tbBaseUrl.Enabled = canEdit;
            tbChurchSlug.Enabled = canEdit;
            tbApiKey.Enabled = canEdit;

            if ( !IsPostBack )
            {
                // Default to "Production" unless admin sets differently
                var defaultValueName = GetAttributeValue( "DefaultConfigValueName" ); // e.g., "Production" or "Development"

                var boundDtId = dvpConfig.DefinedTypeId;
                if ( boundDtId.HasValue && !string.IsNullOrWhiteSpace( defaultValueName ) )
                {
                    var defaultId = GetDefinedValueIdByExactValue( boundDtId.Value, defaultValueName );
                    if ( defaultId.HasValue )
                    {
                        // When bound by DefinedTypeId, SetValue expects the DV Id as a string
                        dvpConfig.SetValue( defaultId.Value.ToString() );
                    }
                }

                LoadForm();
            }
        }

        protected void btnLoad_Click( object sender, EventArgs e ) => LoadForm();

        private void LoadForm()
        {
            nb.Visible = false;

            // Use SelectedValueAsId() to get the selected DefinedValue Id
            int? dvId = dvpConfig.SelectedValueAsId();
            if ( !dvId.HasValue )
            {
                ShowMessage( Rock.Web.UI.Controls.NotificationBoxType.Warning, "Select a configuration to load." );
                ClearInputs();
                return;
            }

            var dv = DefinedValueCache.Get( dvId.Value );
            if ( dv == null || !IsConfiguredDefinedType( dv.DefinedTypeId ) )
            {
                ShowMessage( Rock.Web.UI.Controls.NotificationBoxType.Danger, "Selected configuration not found." );
                ClearInputs();
                return;
            }

            // Read attribute values
            var baseUrl = dv.GetAttributeValue( "BaseUrl" );
            tbBaseUrl.Text = string.IsNullOrWhiteSpace( baseUrl ) ? ClusterBaseUrl.Default : baseUrl;
            tbChurchSlug.Text = dv.GetAttributeValue( "ChurchSlug" ) ?? string.Empty;

            // The saved key is never sent to the browser.
            tbApiKey.Text = string.Empty;
            SetApiKeyPlaceholder( dv.GetAttributeValue( "ApiKey" ).IsNotNullOrWhiteSpace() );
        }

        protected void btnSave_Click( object sender, EventArgs e )
        {
            nb.Visible = false;

            // Take the typed key and clear the box so it is not rendered back into the page.
            var newApiKey = ( tbApiKey.Text ?? string.Empty ).Trim();
            tbApiKey.Text = string.Empty;

            if ( !IsUserAuthorized( Authorization.EDIT ) )
            {
                ShowMessage( Rock.Web.UI.Controls.NotificationBoxType.Danger, "You are not authorized to edit these settings." );
                return;
            }

            // Use SelectedValueAsId() when reading the selection
            int? dvId = dvpConfig.SelectedValueAsId();
            if ( !dvId.HasValue )
            {
                ShowMessage( Rock.Web.UI.Controls.NotificationBoxType.Warning, "Select a configuration to save." );
                return;
            }

            // A blank Base URL means the default cluster URL.
            var baseUrl = tbBaseUrl.Text.Trim();
            if ( baseUrl.IsNotNullOrWhiteSpace() && !ClusterBaseUrl.IsAllowed( baseUrl ) )
            {
                ShowMessage(
                    Rock.Web.UI.Controls.NotificationBoxType.Warning,
                    $"Base URL must be an https address on apollos.app, for example {ClusterBaseUrl.Default}." );
                return;
            }

            bool hasSavedKey;
            using ( var rockContext = new RockContext() )
            {
                var dv = new DefinedValueService( rockContext ).Get( dvId.Value );
                if ( dv == null || !IsConfiguredDefinedType( dv.DefinedTypeId ) )
                {
                    ShowMessage( Rock.Web.UI.Controls.NotificationBoxType.Danger, "Selected configuration not found." );
                    return;
                }

                dv.LoadAttributes( rockContext );

                dv.SetAttributeValue( "BaseUrl", baseUrl );
                dv.SetAttributeValue( "ChurchSlug", tbChurchSlug.Text.Trim() );

                // A blank box keeps the saved key. Either way the key is written encrypted,
                // so a key that was saved as plain text gets encrypted on this save. The
                // format follows the attribute's field type so Rock's own editor can still
                // read and save an Encrypted Text value.
                var apiKey = newApiKey.IsNotNullOrWhiteSpace()
                    ? newApiKey
                    : ClusterApiKey.Decrypt( dv.GetAttributeValue( "ApiKey" ) );

                hasSavedKey = apiKey.IsNotNullOrWhiteSpace();
                if ( hasSavedKey )
                {
                    AttributeCache apiKeyAttribute;
                    dv.Attributes.TryGetValue( "ApiKey", out apiKeyAttribute );
                    var isEncryptedTextField = apiKeyAttribute?.FieldType?.Field is Rock.Field.Types.EncryptedTextFieldType;
                    dv.SetAttributeValue( "ApiKey", ClusterApiKey.Encrypt( apiKey, isEncryptedTextField ) );
                }

                dv.SaveAttributeValues( rockContext );
            }

            SetApiKeyPlaceholder( hasSavedKey );
            ShowMessage( Rock.Web.UI.Controls.NotificationBoxType.Success, "Settings saved." );
        }

        private void ClearInputs()
        {
            tbBaseUrl.Text = string.Empty;
            tbChurchSlug.Text = string.Empty;
            tbApiKey.Text = string.Empty;
            tbApiKey.Attributes.Remove( "placeholder" );
        }
    }
}
