using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeadDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityAuthor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DESTRUCTIVE, local demo data only (decided 2026-12-06): activities logged before sign-in
            // existed have no author, so they are deleted and every lead goes back to "no activity yet".
            migrationBuilder.Sql("DELETE FROM activities; UPDATE leads SET last_activity_at = NULL;");

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "activities",
                type: "uuid",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_activities_created_by_user_id",
                table: "activities",
                column: "created_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_activities_users_created_by_user_id",
                table: "activities",
                column: "created_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The activities Up deleted are not restored.
            migrationBuilder.DropForeignKey(
                name: "fk_activities_users_created_by_user_id",
                table: "activities");

            migrationBuilder.DropIndex(
                name: "ix_activities_created_by_user_id",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "activities");
        }
    }
}
