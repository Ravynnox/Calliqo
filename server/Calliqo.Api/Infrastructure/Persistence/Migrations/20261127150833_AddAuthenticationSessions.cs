using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Calliqo.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthenticationSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.CreateTable(
                name: "authentication_sessions",
                schema: "identity",
                columns: table => new
                {
                    session_key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    protected_ticket = table.Column<byte[]>(type: "bytea", nullable: false),
                    issuer = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authentication_sessions", x => x.session_key_hash);
                    table.CheckConstraint("ck_authentication_sessions_expiry", "expires_at_utc > created_at_utc");
                });

            migrationBuilder.CreateIndex(
                name: "IX_authentication_sessions_expires_at_utc",
                schema: "identity",
                table: "authentication_sessions",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_authentication_sessions_issuer_subject",
                schema: "identity",
                table: "authentication_sessions",
                columns: new[] { "issuer", "subject" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "authentication_sessions",
                schema: "identity");
        }
    }
}
