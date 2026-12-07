using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommissionManager.Infrastructure.Migrations;

[DbContext(typeof(CommissionDb))]
[Migration("20261207000100_LockPerformanceStandardValues")]
internal sealed class LockPerformanceStandardValues : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TRIGGER LockPerformanceStandardValues
        BEFORE UPDATE OF SalesTarget, Rate, RetailReward, WholesaleReward ON SellerPerformances
        WHEN OLD.SalesTarget IS NOT NEW.SalesTarget OR OLD.Rate IS NOT NEW.Rate
            OR OLD.RetailReward IS NOT NEW.RetailReward OR OLD.WholesaleReward IS NOT NEW.WholesaleReward
        BEGIN SELECT RAISE(ABORT, 'period standard values are immutable'); END;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TRIGGER LockPerformanceStandardValues");
}
