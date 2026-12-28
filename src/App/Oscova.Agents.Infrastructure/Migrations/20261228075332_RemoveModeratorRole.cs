using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Oscova.Agents.Infrastructure.Migrations
{
    /// <summary>Turns every account that holds the Moderator role into a regular user and removes the role.</summary>
    public partial class RemoveModeratorRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Deleting the role also deletes its assignments through the foreign key.
            migrationBuilder.Sql("""
                INSERT OR IGNORE INTO "AspNetUserRoles" ("UserId", "RoleId")
                SELECT ur."UserId", member."Id"
                FROM "AspNetUserRoles" ur
                JOIN "AspNetRoles" moderator ON moderator."Id" = ur."RoleId" AND moderator."NormalizedName" = 'MODERATOR'
                JOIN "AspNetRoles" member ON member."NormalizedName" = 'USER';

                DELETE FROM "AspNetRoles" WHERE "NormalizedName" = 'MODERATOR';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Earlier releases add the role again at startup, and which accounts held it is not recorded.
        }
    }
}
