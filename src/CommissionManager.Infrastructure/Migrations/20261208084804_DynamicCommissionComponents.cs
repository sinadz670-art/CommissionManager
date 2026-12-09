using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommissionManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DynamicCommissionComponents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Dynamic",
                table: "CommissionMethodVersions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
            migrationBuilder.AddColumn<long>(
                name: "Product",
                table: "CommissionResults",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "ComponentPayables",
                columns: table => new
                {
                    PerformanceId = table.Column<long>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<string>(type: "TEXT", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false),
                    Supervisor = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComponentPayables", x => new { x.PerformanceId, x.ComponentId });
                    table.ForeignKey(
                        name: "FK_ComponentPayables_SellerPerformances_PerformanceId",
                        column: x => x.PerformanceId,
                        principalTable: "SellerPerformances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MethodComponents",
                columns: table => new
                {
                    VersionId = table.Column<long>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<string>(type: "TEXT", nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MethodComponents", x => new { x.VersionId, x.ComponentId });
                    table.ForeignKey(
                        name: "FK_MethodComponents_CommissionMethodVersions_VersionId",
                        column: x => x.VersionId,
                        principalTable: "CommissionMethodVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PeriodComponentNames",
                columns: table => new
                {
                    PeriodId = table.Column<long>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<string>(type: "TEXT", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodComponentNames", x => new { x.PeriodId, x.ComponentId });
                    table.ForeignKey(
                        name: "FK_PeriodComponentNames_SalesPeriods_PeriodId",
                        column: x => x.PeriodId,
                        principalTable: "SalesPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SellerComponentDefaults",
                columns: table => new
                {
                    SellerId = table.Column<long>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<string>(type: "TEXT", nullable: false),
                    Target = table.Column<long>(type: "INTEGER", nullable: true),
                    Rate = table.Column<long>(type: "INTEGER", nullable: true),
                    Reward = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerComponentDefaults", x => new { x.SellerId, x.ComponentId });
                    table.ForeignKey(
                        name: "FK_SellerComponentDefaults_SellerSettings_SellerId",
                        column: x => x.SellerId,
                        principalTable: "SellerSettings",
                        principalColumn: "SellerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ComponentLevels",
                columns: table => new
                {
                    VersionId = table.Column<long>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<string>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Threshold = table.Column<long>(type: "INTEGER", nullable: false),
                    Value = table.Column<long>(type: "INTEGER", nullable: false),
                    Supervisor = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComponentLevels", x => new { x.VersionId, x.ComponentId, x.Position });
                    table.ForeignKey(
                        name: "FK_ComponentLevels_MethodComponents_VersionId_ComponentId",
                        columns: x => new { x.VersionId, x.ComponentId },
                        principalTable: "MethodComponents",
                        principalColumns: new[] { "VersionId", "ComponentId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PerformanceComponents",
                columns: table => new
                {
                    PerformanceId = table.Column<long>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<string>(type: "TEXT", nullable: false),
                    VersionId = table.Column<long>(type: "INTEGER", nullable: false),
                    Target = table.Column<long>(type: "INTEGER", nullable: true),
                    Rate = table.Column<long>(type: "INTEGER", nullable: true),
                    Reward = table.Column<long>(type: "INTEGER", nullable: true),
                    Sales = table.Column<long>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PerformanceComponents", x => new { x.PerformanceId, x.ComponentId });
                    table.ForeignKey(
                        name: "FK_PerformanceComponents_MethodComponents_VersionId_ComponentId",
                        columns: x => new { x.VersionId, x.ComponentId },
                        principalTable: "MethodComponents",
                        principalColumns: new[] { "VersionId", "ComponentId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PerformanceComponents_SellerPerformances_PerformanceId",
                        column: x => x.PerformanceId,
                        principalTable: "SellerPerformances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComponentLevels_VersionId_ComponentId_Threshold",
                table: "ComponentLevels",
                columns: new[] { "VersionId", "ComponentId", "Threshold" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MethodComponents_VersionId_Position",
                table: "MethodComponents",
                columns: new[] { "VersionId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PerformanceComponents_VersionId_ComponentId",
                table: "PerformanceComponents",
                columns: new[] { "VersionId", "ComponentId" });

#if INTERNATIONAL_EDITION
            const string sales = "Sales Commission";
            const string retail = "Retail Recruitment Reward";
            const string wholesale = "Wholesale Recruitment Reward";
#else
            const string sales = "پورسانت دوره";
            const string retail = "پاداش جذب و فعال‌سازی خرده‌فروش";
            const string wholesale = "پاداش جذب و فعال‌سازی عمده‌فروش";
#endif
            migrationBuilder.Sql($$"""
                INSERT INTO MethodComponents(VersionId, ComponentId, Type, DisplayName, Position)
                SELECT Id, MethodId || ':0', 0, '{{sales}}', 0 FROM CommissionMethodVersions UNION ALL
                SELECT Id, MethodId || ':1', 1, '{{retail}}', 1 FROM CommissionMethodVersions UNION ALL
                SELECT Id, MethodId || ':2', 2, '{{wholesale}}', 2 FROM CommissionMethodVersions;

                INSERT INTO ComponentLevels(VersionId, ComponentId, Position, Name, Threshold, Value, Supervisor)
                SELECT l.VersionId, v.MethodId || ':0', l.Position, l.Name, l.SalesMultiplier, l.CommissionMultiplier, l.SupervisorMultiplier
                FROM CommissionLevels l JOIN CommissionMethodVersions v ON v.Id = l.VersionId
                UNION ALL
                SELECT l.VersionId, v.MethodId || ':' || (l.Kind + 1), l.Position, l.Name, l.MinimumCount, l.Multiplier, 0
                FROM RewardLevels l JOIN CommissionMethodVersions v ON v.Id = l.VersionId;
                """);
            foreach (string table in new[] { "MethodComponents", "ComponentLevels" })
            {
                migrationBuilder.Sql($"""
                    CREATE TRIGGER Lock{table}Update BEFORE UPDATE ON {table}
                    BEGIN SELECT RAISE(ABORT, 'method component rules are versioned'); END;
                    CREATE TRIGGER Lock{table}Insert BEFORE INSERT ON {table}
                    WHEN EXISTS(SELECT 1 FROM SellerPerformances WHERE MethodVersionId = NEW.VersionId)
                    BEGIN SELECT RAISE(ABORT, 'method component rules are assigned'); END;
                    CREATE TRIGGER Lock{table}Delete BEFORE DELETE ON {table}
                    WHEN EXISTS(SELECT 1 FROM SellerPerformances WHERE MethodVersionId = OLD.VersionId)
                    BEGIN SELECT RAISE(ABORT, 'method component rules are assigned'); END;
                    """);
            }
            migrationBuilder.Sql("""
                CREATE TRIGGER GuardPerformanceComponentsInsert BEFORE INSERT ON PerformanceComponents
                WHEN NOT EXISTS(SELECT 1 FROM SellerPerformances s JOIN SalesPeriods p ON p.Id = s.PeriodId
                    WHERE s.Id = NEW.PerformanceId AND s.MethodVersionId = NEW.VersionId AND p.Status = 0)
                BEGIN SELECT RAISE(ABORT, 'component requires its assigned draft method version'); END;
                CREATE TRIGGER LockPerformanceComponentsUpdate BEFORE UPDATE ON PerformanceComponents
                WHEN OLD.PerformanceId IS NOT NEW.PerformanceId OR OLD.VersionId IS NOT NEW.VersionId
                    OR OLD.ComponentId IS NOT NEW.ComponentId OR OLD.Target IS NOT NEW.Target
                    OR OLD.Rate IS NOT NEW.Rate OR OLD.Reward IS NOT NEW.Reward
                    OR EXISTS(SELECT 1 FROM SellerPerformances s JOIN SalesPeriods p ON p.Id = s.PeriodId
                        WHERE s.Id = OLD.PerformanceId AND p.Status = 1)
                BEGIN SELECT RAISE(ABORT, 'component assignment or finalized performance is immutable'); END;
                CREATE TRIGGER LockPerformanceComponentsDelete BEFORE DELETE ON PerformanceComponents
                WHEN EXISTS(SELECT 1 FROM SellerPerformances s JOIN SalesPeriods p ON p.Id = s.PeriodId
                    WHERE s.Id = OLD.PerformanceId AND p.Status = 1)
                BEGIN SELECT RAISE(ABORT, 'finalized performance is immutable'); END;
                CREATE TRIGGER GuardComponentPayablesInsert BEFORE INSERT ON ComponentPayables
                WHEN NOT EXISTS(SELECT 1 FROM SellerPerformances s JOIN SalesPeriods p ON p.Id = s.PeriodId
                    JOIN MethodComponents c ON c.VersionId = s.MethodVersionId AND c.ComponentId = NEW.ComponentId
                    WHERE s.Id = NEW.PerformanceId AND p.Status = 0)
                BEGIN SELECT RAISE(ABORT, 'component payout requires a matching draft participation'); END;
                CREATE TRIGGER LockComponentPayablesUpdate BEFORE UPDATE ON ComponentPayables
                BEGIN SELECT RAISE(ABORT, 'component payout is immutable'); END;
                CREATE TRIGGER LockComponentPayablesDelete BEFORE DELETE ON ComponentPayables
                BEGIN SELECT RAISE(ABORT, 'component payout is immutable'); END;
                CREATE TRIGGER ValidateProductResult BEFORE INSERT ON CommissionResults
                WHEN typeof(NEW.Product) != 'integer' OR NEW.Product < 0 OR NEW.Product > 9223372036854775807 - NEW.Benefits
                BEGIN SELECT RAISE(ABORT, 'invalid aggregate product result'); END;
                CREATE TRIGGER EnforceDynamicPeriodFinalization BEFORE UPDATE OF Status ON SalesPeriods
                WHEN OLD.Status = 0 AND NEW.Status = 1 AND EXISTS(
                    SELECT 1 FROM SellerPerformances s JOIN CommissionMethodVersions v ON v.Id = s.MethodVersionId
                    WHERE s.PeriodId = NEW.Id AND v.Dynamic = 1 AND EXISTS(
                        SELECT 1 FROM MethodComponents c
                        LEFT JOIN PerformanceComponents a ON a.PerformanceId = s.Id AND a.ComponentId = c.ComponentId
                        LEFT JOIN ComponentPayables r ON r.PerformanceId = s.Id AND r.ComponentId = c.ComponentId
                        WHERE c.VersionId = v.Id AND (a.PerformanceId IS NULL OR r.PerformanceId IS NULL)))
                BEGIN SELECT RAISE(ABORT, 'finalized dynamic components are incomplete'); END;
                """);
            foreach (string action in new[] { "INSERT", "UPDATE", "DELETE" })
            {
                string locked = action == "UPDATE"
                    ? "Id IN (OLD.PeriodId, NEW.PeriodId)"
                    : $"Id = {(action == "INSERT" ? "NEW" : "OLD")}.PeriodId";
                migrationBuilder.Sql($"""
                    CREATE TRIGGER LockPeriodComponentNames{action} BEFORE {action} ON PeriodComponentNames
                    WHEN EXISTS(SELECT 1 FROM SalesPeriods WHERE Status = 1 AND {locked})
                    BEGIN SELECT RAISE(ABORT, 'finalized period component name is immutable'); END;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Restore the verified pre-upgrade backup to return to an older database schema.");
        }
    }
}
