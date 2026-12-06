using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LeagueOfKnowledge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    puuid = table.Column<string>(type: "character varying(78)", maxLength: 78, nullable: false),
                    riot_id = table.Column<string>(type: "character varying(22)", maxLength: 22, nullable: false),
                    platform = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    registered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_synced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "champion_class_overrides",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    champion_id = table.Column<int>(type: "integer", nullable: false),
                    role = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    @class = table.Column<string>(name: "class", type: "character varying(16)", maxLength: 16, nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_champion_class_overrides", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "champions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    tags = table.Column<string[]>(type: "text[]", nullable: false),
                    image_url = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_champions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "matches",
                columns: table => new
                {
                    match_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    queue = table.Column<int>(type: "integer", nullable: false),
                    patch_major = table.Column<int>(type: "integer", nullable: false),
                    patch_minor = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_seconds = table.Column<int>(type: "integer", nullable: false),
                    is_remake = table.Column<bool>(type: "boolean", nullable: false),
                    has_timeline = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_matches", x => x.match_id);
                });

            migrationBuilder.CreateTable(
                name: "rank_snapshots",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    queue = table.Column<int>(type: "integer", nullable: false),
                    tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    division = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    league_points = table.Column<int>(type: "integer", nullable: false),
                    wins = table.Column<int>(type: "integer", nullable: false),
                    losses = table.Column<int>(type: "integer", nullable: false),
                    taken_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rank_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "fk_rank_snapshots_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sync_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    discovered = table.Column<int>(type: "integer", nullable: false),
                    downloaded = table.Column<int>(type: "integer", nullable: false),
                    failed = table.Column<int>(type: "integer", nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_jobs", x => x.id);
                    table.ForeignKey(
                        name: "fk_sync_jobs_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "participants",
                columns: table => new
                {
                    match_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    participant_id = table.Column<int>(type: "integer", nullable: false),
                    puuid_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    team = table.Column<int>(type: "integer", nullable: false),
                    role = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    champion_id = table.Column<int>(type: "integer", nullable: false),
                    win = table.Column<bool>(type: "boolean", nullable: false),
                    kills = table.Column<int>(type: "integer", nullable: false),
                    deaths = table.Column<int>(type: "integer", nullable: false),
                    assists = table.Column<int>(type: "integer", nullable: false),
                    gold_earned = table.Column<int>(type: "integer", nullable: false),
                    total_minions_killed = table.Column<int>(type: "integer", nullable: false),
                    neutral_minions_killed = table.Column<int>(type: "integer", nullable: false),
                    vision_score = table.Column<int>(type: "integer", nullable: false),
                    damage_to_champions = table.Column<int>(type: "integer", nullable: false),
                    damage_to_objectives = table.Column<int>(type: "integer", nullable: false),
                    damage_to_buildings = table.Column<int>(type: "integer", nullable: false),
                    wards_killed = table.Column<int>(type: "integer", nullable: false),
                    time_ccing_others = table.Column<int>(type: "integer", nullable: false),
                    dragon_kills = table.Column<int>(type: "integer", nullable: false),
                    baron_kills = table.Column<int>(type: "integer", nullable: false),
                    kill_participation = table.Column<double>(type: "double precision", nullable: true),
                    team_damage_percentage = table.Column<double>(type: "double precision", nullable: true),
                    solo_kills = table.Column<int>(type: "integer", nullable: true),
                    turret_plates_taken = table.Column<int>(type: "integer", nullable: true),
                    control_wards_placed = table.Column<int>(type: "integer", nullable: true),
                    gold_at_10 = table.Column<int>(type: "integer", nullable: true),
                    gold_at_15 = table.Column<int>(type: "integer", nullable: true),
                    cs_at_10 = table.Column<int>(type: "integer", nullable: true),
                    cs_at_15 = table.Column<int>(type: "integer", nullable: true),
                    xp_at_10 = table.Column<int>(type: "integer", nullable: true),
                    xp_at_15 = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participants", x => new { x.match_id, x.participant_id });
                    table.ForeignKey(
                        name: "fk_participants_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "match_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "raw_match_payloads",
                columns: table => new
                {
                    match_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    match_json = table.Column<string>(type: "jsonb", nullable: false),
                    timeline_json = table.Column<string>(type: "jsonb", nullable: true),
                    downloaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_raw_match_payloads", x => x.match_id);
                    table.ForeignKey(
                        name: "fk_raw_match_payloads_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "match_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "champion_class_overrides",
                columns: new[] { "id", "champion_id", "class", "reason", "role" },
                values: new object[,]
                {
                    { -6, 80, "Support", "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.", "Support" },
                    { -5, 63, "Support", "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.", "Support" },
                    { -4, 143, "Support", "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.", "Support" },
                    { -3, 147, "Support", "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.", "Support" },
                    { -2, 25, "Support", "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.", "Support" },
                    { -1, 99, "Support", "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.", "Support" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_accounts_puuid",
                table: "accounts",
                column: "puuid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_champion_class_overrides_champion_id_role",
                table: "champion_class_overrides",
                columns: new[] { "champion_id", "role" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_matches_queue",
                table: "matches",
                column: "queue");

            migrationBuilder.CreateIndex(
                name: "ix_matches_started_at",
                table: "matches",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "ix_participants_match_id",
                table: "participants",
                column: "match_id");

            migrationBuilder.CreateIndex(
                name: "ix_participants_puuid_hash",
                table: "participants",
                column: "puuid_hash");

            migrationBuilder.CreateIndex(
                name: "ix_rank_snapshots_account_id_queue_taken_at",
                table: "rank_snapshots",
                columns: new[] { "account_id", "queue", "taken_at" });

            migrationBuilder.CreateIndex(
                name: "ix_sync_jobs_status",
                table: "sync_jobs",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_sync_jobs_account_id_active",
                table: "sync_jobs",
                column: "account_id",
                unique: true,
                filter: "status IN ('Pending', 'Running')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "champion_class_overrides");

            migrationBuilder.DropTable(
                name: "champions");

            migrationBuilder.DropTable(
                name: "participants");

            migrationBuilder.DropTable(
                name: "rank_snapshots");

            migrationBuilder.DropTable(
                name: "raw_match_payloads");

            migrationBuilder.DropTable(
                name: "sync_jobs");

            migrationBuilder.DropTable(
                name: "matches");

            migrationBuilder.DropTable(
                name: "accounts");
        }
    }
}
