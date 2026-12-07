using Rock;
using Rock.Plugin;

namespace apollosproject.ApollosPlugin.Migrations
{
    /// <summary>
    /// Removes the unused Apollos App User Configuration block that migration 2 added.
    /// The block's files are no longer shipped, and install/deletefile.lst removes them from existing installs.
    /// </summary>
    [MigrationNumber( 3, "1.0.13" )]
    class RemoveApollosApiUserBlock : Migration
    {
        public override void Up()
        {
            // Remove Block: Apollos, from Page: Apollos Dashboard, Site: Rock RMS
            RockMigrationHelper.DeleteBlock( "C281CE8A-CCC9-41DF-AC70-71D1F95EF2E5" );
            // Apollos App User Configuration
            RockMigrationHelper.DeleteBlockType( "9B433484-D4A0-4DDD-9B91-3BD229F38A74" );
        }

        public override void Down()
        {
            // Restores the records migration 2 created. The block's .ascx files are not shipped anymore,
            // so they must be put back in Plugins/apollosproject/ApollosPlugin for the block to render.
            RockMigrationHelper.UpdateBlockType( "Apollos App User Configuration", "A block to help setup the Apollos API user", "~/Plugins/apollosproject/ApollosPlugin/ApollosUser.ascx", "Apollos App", "9B433484-D4A0-4DDD-9B91-3BD229F38A74" );
            RockMigrationHelper.AddBlock( true, "1E0A8C5E-5592-44DC-8B11-8940875C7FCC".AsGuid(), null, "C2D29296-6A87-47A9-A753-EE4E9159C4C4".AsGuid(), "9B433484-D4A0-4DDD-9B91-3BD229F38A74".AsGuid(), "Apollos", "SectionC", @"", @"", 0, "C281CE8A-CCC9-41DF-AC70-71D1F95EF2E5" );
        }
    }
}
