using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommissionManager.Infrastructure.Migrations;

[DbContext(typeof(CommissionDb))]
[Migration("20261210000100_MethodComponentDefaultsAndProductRates")]
internal sealed class MethodComponentDefaultsAndProductRates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE MethodComponents ADD COLUMN DefaultTarget INTEGER;
        ALTER TABLE MethodComponents ADD COLUMN DefaultRate INTEGER;
        ALTER TABLE MethodComponents ADD COLUMN DefaultReward INTEGER;
        ALTER TABLE MethodComponents ADD COLUMN UsesRewardRate INTEGER NOT NULL DEFAULT 0;

        -- Preserve explicit standards from legacy seller columns wherever a matching
        -- legacy component still exists. Leave entered component overrides untouched.
        INSERT OR IGNORE INTO SellerComponentDefaults (SellerId, ComponentId, Target, Rate, Reward)
        SELECT settings.SellerId, component.ComponentId,
            CASE component.Type WHEN 0 THEN settings.SalesTarget END,
            CASE component.Type WHEN 0 THEN settings.Rate END,
            CASE component.Type WHEN 1 THEN settings.RetailReward WHEN 2 THEN settings.WholesaleReward END
        FROM SellerSettings settings
        JOIN CommissionMethodVersions version ON version.MethodId = settings.MethodId
            AND version.Number = (SELECT MAX(last.Number) FROM CommissionMethodVersions last WHERE last.MethodId = settings.MethodId)
            AND version.Dynamic = 1
        JOIN MethodComponents component ON component.VersionId = version.Id
            AND component.Type BETWEEN 0 AND 2
            AND component.ComponentId = settings.MethodId || ':' || component.Type;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the verified pre-upgrade backup.");
}
