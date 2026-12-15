using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommissionManager.Infrastructure.Migrations;

[DbContext(typeof(CommissionDb))]
[Migration("20261213000100_ComponentSupervisorRates")]
internal sealed class ComponentSupervisorRates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE MethodComponents ADD COLUMN SupervisorPercent INTEGER
            CHECK (SupervisorPercent IS NULL OR (typeof(SupervisorPercent) = 'integer' AND SupervisorPercent BETWEEN 0 AND 100000000));
        ALTER TABLE SellerSettings ADD COLUMN SupervisorOverridesJson TEXT;
        ALTER TABLE SellerPerformances ADD COLUMN SupervisorOverridesJson TEXT;
        CREATE TRIGGER LockAssignedSupervisorRates BEFORE UPDATE OF SupervisorOverridesJson ON SellerPerformances
            WHEN NEW.SupervisorOverridesJson IS NOT OLD.SupervisorOverridesJson
            BEGIN SELECT RAISE(ABORT, 'Assigned supervisor rates are immutable'); END;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the verified pre-upgrade backup.");
}
