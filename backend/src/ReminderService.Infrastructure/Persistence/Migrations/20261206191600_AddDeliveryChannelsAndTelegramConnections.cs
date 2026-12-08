using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReminderService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliveryChannelsAndTelegramConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "delivery_channels",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    settings = table.Column<string>(type: "jsonb", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    telegram_chat_id = table.Column<long>(type: "bigint", nullable: true, computedColumnSql: "CASE WHEN type = 'Telegram' THEN (settings ->> 'chatId')::bigint END", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_delivery_channels", x => x.id);
                    table.CheckConstraint("ck_delivery_channels_telegram_settings", "type <> 'Telegram' OR COALESCE(\n    jsonb_typeof(settings) = 'object'\n    AND jsonb_typeof(settings -> 'chatId') = 'string'\n    AND telegram_chat_id < 0, false)");
                    table.ForeignKey(
                        name: "FK_delivery_channels_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "telegram_chat_connection_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    chat_id = table.Column<long>(type: "bigint", nullable: true),
                    chat_title = table.Column<string>(type: "text", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    channel_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_telegram_chat_connection_requests", x => x.id);
                    table.CheckConstraint("ck_telegram_connection_chat", "(chat_id IS NULL) = (chat_title IS NULL) AND (chat_id IS NULL OR chat_id < 0)");
                    table.CheckConstraint("ck_telegram_connection_completion", "(completed_at IS NULL) = (channel_id IS NULL) AND (completed_at IS NULL OR chat_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_telegram_chat_connection_requests_delivery_channels_channel~",
                        column: x => x.channel_id,
                        principalTable: "delivery_channels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_telegram_chat_connection_requests_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_telegram_chat_connection_requests_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_delivery_channels_team_telegram_chat",
                table: "delivery_channels",
                columns: new[] { "team_id", "telegram_chat_id" },
                unique: true,
                filter: "type = 'Telegram' AND deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_telegram_chat_connection_requests_channel_id",
                table: "telegram_chat_connection_requests",
                column: "channel_id");

            migrationBuilder.CreateIndex(
                name: "IX_telegram_chat_connection_requests_created_by_user_id",
                table: "telegram_chat_connection_requests",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_telegram_chat_connection_requests_team_id",
                table: "telegram_chat_connection_requests",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ux_telegram_connection_token_hash",
                table: "telegram_chat_connection_requests",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "telegram_chat_connection_requests");

            migrationBuilder.DropTable(
                name: "delivery_channels");
        }
    }
}
