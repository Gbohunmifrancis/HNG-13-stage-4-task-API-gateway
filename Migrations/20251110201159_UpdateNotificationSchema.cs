using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NotificationGateway.Migrations
{
    /// <inheritdoc />
    public partial class UpdateNotificationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sent_at",
                table: "notification_records");

            migrationBuilder.RenameColumn(
                name: "template_key",
                table: "notification_records",
                newName: "template_code");

            migrationBuilder.RenameColumn(
                name: "idempotency_key",
                table: "notification_records",
                newName: "request_id");

            migrationBuilder.RenameColumn(
                name: "channel",
                table: "notification_records",
                newName: "notification_type");

            migrationBuilder.RenameIndex(
                name: "IX_notification_records_idempotency_key",
                table: "notification_records",
                newName: "IX_notification_records_request_id");

            migrationBuilder.AddColumn<string>(
                name: "metadata",
                table: "notification_records",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "priority",
                table: "notification_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_notification_records_notification_type",
                table: "notification_records",
                column: "notification_type");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notification_records_notification_type",
                table: "notification_records");

            migrationBuilder.DropColumn(
                name: "metadata",
                table: "notification_records");

            migrationBuilder.DropColumn(
                name: "priority",
                table: "notification_records");

            migrationBuilder.RenameColumn(
                name: "template_code",
                table: "notification_records",
                newName: "template_key");

            migrationBuilder.RenameColumn(
                name: "request_id",
                table: "notification_records",
                newName: "idempotency_key");

            migrationBuilder.RenameColumn(
                name: "notification_type",
                table: "notification_records",
                newName: "channel");

            migrationBuilder.RenameIndex(
                name: "IX_notification_records_request_id",
                table: "notification_records",
                newName: "IX_notification_records_idempotency_key");

            migrationBuilder.AddColumn<DateTime>(
                name: "sent_at",
                table: "notification_records",
                type: "timestamp with time zone",
                nullable: true);
        }
    }
}
