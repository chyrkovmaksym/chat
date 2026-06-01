using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParallelChatServer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupCreator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatorUserId",
                table: "ChatGroups",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "ChatGroups" g
                SET "CreatorUserId" = sub."UserId"
                FROM (
                    SELECT DISTINCT ON (gm."GroupId") gm."GroupId", gm."UserId"
                    FROM "GroupMembers" gm
                    ORDER BY gm."GroupId", gm."JoinedAt"
                ) AS sub
                WHERE g."Id" = sub."GroupId";
                """);

            migrationBuilder.Sql("""DELETE FROM "ChatGroups" WHERE "CreatorUserId" IS NULL;""");

            migrationBuilder.AlterColumn<Guid>(
                name: "CreatorUserId",
                table: "ChatGroups",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatGroups_CreatorUserId",
                table: "ChatGroups",
                column: "CreatorUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ChatGroups_Users_CreatorUserId",
                table: "ChatGroups",
                column: "CreatorUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChatGroups_Users_CreatorUserId",
                table: "ChatGroups");

            migrationBuilder.DropIndex(
                name: "IX_ChatGroups_CreatorUserId",
                table: "ChatGroups");

            migrationBuilder.DropColumn(
                name: "CreatorUserId",
                table: "ChatGroups");
        }
    }
}
