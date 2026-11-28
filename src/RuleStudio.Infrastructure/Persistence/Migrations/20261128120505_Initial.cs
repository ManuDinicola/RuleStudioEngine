using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RuleStudio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "rules");

            migrationBuilder.CreateTable(
                name: "audit_event",
                schema: "rules",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor = table.Column<string>(type: "text", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    entity_type = table.Column<string>(type: "text", nullable: false),
                    entity_id = table.Column<string>(type: "text", nullable: false),
                    entity_version = table.Column<int>(type: "integer", nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("audit_event_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "condition",
                schema: "rules",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    context_schema = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    archived_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("condition_pkey", x => x.id);
                    table.CheckConstraint("condition_id_check", "id ~ '^[a-z0-9]+([.-][a-z0-9]+)*$'");
                });

            migrationBuilder.CreateTable(
                name: "rule_set",
                schema: "rules",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    context_schema = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    archived_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("rule_set_pkey", x => x.id);
                    table.CheckConstraint("rule_set_id_check", "id ~ '^[a-z0-9]+([.-][a-z0-9]+)*$'");
                });

            migrationBuilder.CreateTable(
                name: "condition_version",
                schema: "rules",
                columns: table => new
                {
                    condition_id = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    definition = table.Column<string>(type: "jsonb", nullable: false),
                    comment = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("condition_version_pkey", x => new { x.condition_id, x.version });
                    table.CheckConstraint("condition_version_version_check", "version > 0");
                    table.ForeignKey(
                        name: "condition_version_condition_id_fkey",
                        column: x => x.condition_id,
                        principalSchema: "rules",
                        principalTable: "condition",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "rule_set_draft",
                schema: "rules",
                columns: table => new
                {
                    rule_set_id = table.Column<string>(type: "text", nullable: false),
                    graph = table.Column<string>(type: "jsonb", nullable: false),
                    based_on_version = table.Column<int>(type: "integer", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "text", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("rule_set_draft_pkey", x => x.rule_set_id);
                    table.ForeignKey(
                        name: "rule_set_draft_rule_set_id_fkey",
                        column: x => x.rule_set_id,
                        principalSchema: "rules",
                        principalTable: "rule_set",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "rule_set_version",
                schema: "rules",
                columns: table => new
                {
                    rule_set_id = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    context_schema = table.Column<string>(type: "text", nullable: false),
                    evaluation_mode = table.Column<string>(type: "text", nullable: false),
                    expression = table.Column<string>(type: "jsonb", nullable: false),
                    graph = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    comment = table.Column<string>(type: "text", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_by = table.Column<string>(type: "text", nullable: false),
                    retired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    retired_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("rule_set_version_pkey", x => new { x.rule_set_id, x.version });
                    table.CheckConstraint("rule_set_version_evaluation_mode_check", "evaluation_mode in ('ShortCircuit', 'Full')");
                    table.CheckConstraint("rule_set_version_status_check", "status in ('Published', 'Retired')");
                    table.CheckConstraint("rule_set_version_version_check", "version > 0");
                    table.ForeignKey(
                        name: "rule_set_version_rule_set_id_fkey",
                        column: x => x.rule_set_id,
                        principalSchema: "rules",
                        principalTable: "rule_set",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "test_case",
                schema: "rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rule_set_id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    context = table.Column<string>(type: "jsonb", nullable: false),
                    expected_decision = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("test_case_pkey", x => x.id);
                    table.ForeignKey(
                        name: "test_case_rule_set_id_fkey",
                        column: x => x.rule_set_id,
                        principalSchema: "rules",
                        principalTable: "rule_set",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "audit_event_entity_idx",
                schema: "rules",
                table: "audit_event",
                columns: new[] { "entity_type", "entity_id", "occurred_at" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "test_case_rule_set_id_name_key",
                schema: "rules",
                table: "test_case",
                columns: new[] { "rule_set_id", "name" },
                unique: true);

            // The spec declares a unique constraint; EF can only model it as a unique index (see TestCaseConfiguration).
            migrationBuilder.Sql(
                """
                alter table rules.test_case
                    add constraint test_case_rule_set_id_name_key unique using index test_case_rule_set_id_name_key;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_event",
                schema: "rules");

            migrationBuilder.DropTable(
                name: "condition_version",
                schema: "rules");

            migrationBuilder.DropTable(
                name: "rule_set_draft",
                schema: "rules");

            migrationBuilder.DropTable(
                name: "rule_set_version",
                schema: "rules");

            migrationBuilder.DropTable(
                name: "test_case",
                schema: "rules");

            migrationBuilder.DropTable(
                name: "condition",
                schema: "rules");

            migrationBuilder.DropTable(
                name: "rule_set",
                schema: "rules");
        }
    }
}
