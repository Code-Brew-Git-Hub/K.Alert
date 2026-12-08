using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReminderService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRemindersOccurrencesAndDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reminders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    start_local_date = table.Column<DateOnly>(type: "date", nullable: false),
                    local_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "text", nullable: false),
                    repeat_unit = table.Column<string>(type: "text", nullable: false),
                    repeat_interval = table.Column<int>(type: "integer", nullable: true),
                    end_local_date = table.Column<DateOnly>(type: "date", nullable: true),
                    next_occurrence_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reminders", x => x.id);
                    table.CheckConstraint("ck_reminders_end_date", "end_local_date IS NULL OR end_local_date >= start_local_date");
                    table.CheckConstraint("ck_reminders_repeat", "(repeat_unit = 'None' AND repeat_interval IS NULL) OR (repeat_unit IN ('Day', 'Week', 'Month', 'Year') AND repeat_interval IS NOT NULL AND repeat_interval >= 1)");
                    table.CheckConstraint("ck_reminders_status", "(status = 'Active' AND next_occurrence_at IS NOT NULL) OR (status IN ('Paused', 'Completed', 'Deleted') AND next_occurrence_at IS NULL)");
                    table.CheckConstraint("ck_reminders_version", "version >= 1");
                    table.ForeignKey(
                        name: "FK_reminders_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reminders_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reminder_occurrences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reminder_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    title_snapshot = table.Column<string>(type: "text", nullable: false),
                    text_snapshot = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reminder_occurrences", x => x.id);
                    table.ForeignKey(
                        name: "FK_reminder_occurrences_reminders_reminder_id",
                        column: x => x.reminder_id,
                        principalTable: "reminders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "deliveries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurrence_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel_type_snapshot = table.Column<string>(type: "text", nullable: false),
                    destination_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    claim_token = table.Column<Guid>(type: "uuid", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    external_message_id = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deliveries", x => x.id);
                    table.CheckConstraint("ck_deliveries_attempt_count", "attempt_count >= 0");
                    table.CheckConstraint("ck_deliveries_state", "(status IN ('Pending', 'RetryScheduled') AND next_attempt_at IS NOT NULL) OR (status = 'Processing' AND lease_until IS NOT NULL AND claim_token IS NOT NULL) OR (status = 'Sent' AND sent_at IS NOT NULL) OR status IN ('Blocked', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_deliveries_delivery_channels_channel_id",
                        column: x => x.channel_id,
                        principalTable: "delivery_channels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_deliveries_reminder_occurrences_occurrence_id",
                        column: x => x.occurrence_id,
                        principalTable: "reminder_occurrences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_deliveries_channel_id",
                table: "deliveries",
                column: "channel_id");

            migrationBuilder.CreateIndex(
                name: "ux_deliveries_occurrence_channel",
                table: "deliveries",
                columns: new[] { "occurrence_id", "channel_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_reminder_occurrences_reminder_schedule",
                table: "reminder_occurrences",
                columns: new[] { "reminder_id", "scheduled_at" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reminders_created_by_user_id",
                table: "reminders",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_reminders_due",
                table: "reminders",
                columns: new[] { "next_occurrence_at", "id" },
                filter: "status = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_reminders_team_id",
                table: "reminders",
                column: "team_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deliveries");

            migrationBuilder.DropTable(
                name: "reminder_occurrences");

            migrationBuilder.DropTable(
                name: "reminders");
        }
    }
}
