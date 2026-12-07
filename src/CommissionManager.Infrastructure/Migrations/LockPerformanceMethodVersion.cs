using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommissionManager.Infrastructure.Migrations;

[DbContext(typeof(CommissionDb))]
[Migration("20261206000200_LockPerformanceMethodVersion")]
internal sealed class LockPerformanceMethodVersion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TRIGGER LockPerformanceMethodVersion BEFORE UPDATE OF MethodVersionId ON SellerPerformances
        WHEN OLD.MethodVersionId <> NEW.MethodVersionId
        BEGIN SELECT RAISE(ABORT, 'period method version is immutable'); END;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TRIGGER LockPerformanceMethodVersion");
}
