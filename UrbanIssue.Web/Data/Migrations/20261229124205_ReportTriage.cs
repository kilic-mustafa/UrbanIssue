using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UrbanIssue.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReportTriage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Priority",
                table: "Incidents",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "PriorityByStaff",
                table: "Incidents",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SuggestedInstitutionId",
                table: "Incidents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "Incidents",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Priority",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "PriorityByStaff",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "SuggestedInstitutionId",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "Incidents");
        }
    }
}
