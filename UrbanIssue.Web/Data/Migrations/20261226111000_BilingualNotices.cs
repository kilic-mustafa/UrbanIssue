using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UrbanIssue.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class BilingualNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BodyEn",
                table: "Announcements",
                type: "character varying(1200)",
                maxLength: 1200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                table: "Announcements",
                type: "character varying(48)",
                maxLength: 48,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleEn",
                table: "Announcements",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_DemoKey",
                table: "Announcements",
                column: "DemoKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Announcements_DemoKey",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "BodyEn",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "TitleEn",
                table: "Announcements");
        }
    }
}
