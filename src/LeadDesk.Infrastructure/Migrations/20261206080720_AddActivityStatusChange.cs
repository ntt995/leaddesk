using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeadDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityStatusChange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lead.Version maps to PostgreSQL's xmin system column, which every row already has.
            // EF scaffolds an AddColumn for it; that is removed by hand. Existing rows are untouched.
            migrationBuilder.AddColumn<string>(
                name: "from_status",
                table: "activities",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "to_status",
                table: "activities",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "from_status",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "to_status",
                table: "activities");
        }
    }
}
