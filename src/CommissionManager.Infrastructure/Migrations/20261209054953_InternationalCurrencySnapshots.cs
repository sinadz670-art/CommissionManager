using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommissionManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InternationalCurrencySnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CurrencyJson",
                table: "SalesPeriods",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyJson",
                table: "CommissionMethods",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql("""
                CREATE TRIGGER LockPeriodCurrency BEFORE UPDATE OF CurrencyJson ON SalesPeriods
                WHEN OLD.CurrencyJson IS NOT NEW.CurrencyJson
                BEGIN SELECT RAISE(ABORT, 'period currency is immutable'); END;
                CREATE TRIGGER LockMethodCurrency BEFORE UPDATE OF CurrencyJson ON CommissionMethods
                WHEN OLD.CurrencyJson IS NOT NEW.CurrencyJson
                BEGIN SELECT RAISE(ABORT, 'method currency is immutable'); END;
                CREATE TRIGGER LockParticipationPeriod BEFORE UPDATE OF PeriodId ON SellerPerformances
                WHEN OLD.PeriodId IS NOT NEW.PeriodId
                BEGIN SELECT RAISE(ABORT, 'participation period is immutable'); END;
                CREATE TRIGGER MatchParticipationCurrency BEFORE INSERT ON SellerPerformances
                WHEN NOT EXISTS (
                    SELECT 1 FROM SalesPeriods p
                    JOIN CommissionMethodVersions v ON v.Id = NEW.MethodVersionId
                    JOIN CommissionMethods m ON m.Id = v.MethodId
                    WHERE p.Id = NEW.PeriodId
                    AND COALESCE(json_extract(p.CurrencyJson, '$.Code'), 'IRR') = COALESCE(json_extract(m.CurrencyJson, '$.Code'), 'IRR')
                    AND COALESCE(json_extract(p.CurrencyJson, '$.Decimals'), 0) = COALESCE(json_extract(m.CurrencyJson, '$.Decimals'), 0)
                    AND COALESCE(json_extract(p.CurrencyJson, '$.Name'), 'Iranian Rial') = COALESCE(json_extract(m.CurrencyJson, '$.Name'), 'Iranian Rial')
                )
                BEGIN SELECT RAISE(ABORT, 'participation currency does not match method currency'); END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Restore an edition-specific backup to return to an older schema.");
        }
    }
}
