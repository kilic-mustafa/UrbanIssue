using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UrbanIssue.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class FeedbackSharing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "FeedbackShared",
                table: "Incidents",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FeedbackShared",
                table: "Incidents");
        }
    }
}
