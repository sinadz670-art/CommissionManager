using CommissionManager.Domain;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommissionManager.Infrastructure.Migrations;

[DbContext(typeof(CommissionDb))]
[Migration(Id)]
internal sealed class InitialSchema : Migration
{
    internal const string Id = "20261206000100_InitialSchema";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
#if INTERNATIONAL_EDITION
        migrationBuilder.Sql(FormattableString.Invariant($"PRAGMA application_id = {EditionProfile.DatabaseApplicationId};"));
#endif
        migrationBuilder.Sql("""
        CREATE TABLE CommissionMethods (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, NameKey TEXT NOT NULL UNIQUE,
         Archived INTEGER NOT NULL CHECK (Archived IN (0,1))
        );
        CREATE TABLE CommissionMethodVersions (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, MethodId INTEGER NOT NULL REFERENCES CommissionMethods(Id) ON DELETE CASCADE,
         Name TEXT NOT NULL, Number INTEGER NOT NULL CHECK (Number > 0), UNIQUE(MethodId, Number)
        );
        CREATE TABLE CommissionLevels (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, VersionId INTEGER NOT NULL REFERENCES CommissionMethodVersions(Id) ON DELETE CASCADE,
         Position INTEGER NOT NULL, Name TEXT NOT NULL, SalesMultiplier INTEGER NOT NULL CHECK(SalesMultiplier BETWEEN 0 AND 100000000),
         CommissionMultiplier INTEGER NOT NULL CHECK(CommissionMultiplier BETWEEN 0 AND 100000000),
         SupervisorMultiplier INTEGER NOT NULL CHECK(SupervisorMultiplier BETWEEN 0 AND 100000000), UNIQUE(VersionId, SalesMultiplier)
        );
        CREATE TABLE RewardLevels (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, VersionId INTEGER NOT NULL REFERENCES CommissionMethodVersions(Id) ON DELETE CASCADE,
         Kind INTEGER NOT NULL CHECK (Kind IN (0,1)), Position INTEGER NOT NULL, Name TEXT NOT NULL,
         MinimumCount INTEGER NOT NULL CHECK(MinimumCount >= 0), Multiplier INTEGER NOT NULL CHECK(Multiplier BETWEEN 0 AND 100000000),
         UNIQUE(VersionId, Kind, MinimumCount)
        );
        CREATE TABLE Sellers (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Alias TEXT NOT NULL, Code TEXT NOT NULL,
         CodeKey TEXT NOT NULL UNIQUE, Customers INTEGER NOT NULL CHECK(Customers >= 0),
         Status INTEGER NOT NULL CHECK(Status IN (0,1,2))
        );
        CREATE TABLE SellerSettings (
         SellerId INTEGER PRIMARY KEY REFERENCES Sellers(Id) ON DELETE CASCADE,
         MethodId INTEGER NOT NULL REFERENCES CommissionMethods(Id) ON DELETE RESTRICT,
         SalesTarget INTEGER NOT NULL CHECK(SalesTarget > 0), Rate INTEGER NOT NULL CHECK(Rate BETWEEN 0 AND 1000000),
         RetailReward INTEGER NOT NULL CHECK(RetailReward >= 0), WholesaleReward INTEGER NOT NULL CHECK(WholesaleReward >= 0)
        );
        CREATE INDEX IX_SellerSettings_MethodId ON SellerSettings(MethodId);
        CREATE TABLE SalesPeriods (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, Year INTEGER NOT NULL CHECK(Year > 0), Month INTEGER NOT NULL CHECK(Month BETWEEN 1 AND 12),
         Campaign TEXT NOT NULL, Start TEXT NOT NULL, End TEXT NOT NULL CHECK(End >= Start), Notes TEXT NOT NULL,
         Status INTEGER NOT NULL CHECK(Status IN (0,1)), Revision INTEGER NOT NULL CHECK(Revision >= 1), FinalizedAt TEXT,
         PreviousPeriodId INTEGER UNIQUE REFERENCES SalesPeriods(Id) ON DELETE RESTRICT,
         CHECK((Status = 0 AND FinalizedAt IS NULL) OR (Status = 1 AND FinalizedAt IS NOT NULL))
        );
        CREATE INDEX IX_SalesPeriods_Year_Month_Start ON SalesPeriods(Year, Month, Start);
        CREATE TABLE SellerPerformances (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, PeriodId INTEGER NOT NULL REFERENCES SalesPeriods(Id) ON DELETE RESTRICT,
         SellerId INTEGER NOT NULL REFERENCES Sellers(Id) ON DELETE RESTRICT, Name TEXT NOT NULL, Alias TEXT NOT NULL,
         Code TEXT NOT NULL, Customers INTEGER NOT NULL CHECK(Customers >= 0),
         MethodVersionId INTEGER NOT NULL REFERENCES CommissionMethodVersions(Id) ON DELETE RESTRICT,
         SalesTarget INTEGER NOT NULL CHECK(SalesTarget > 0), Rate INTEGER NOT NULL CHECK(Rate BETWEEN 0 AND 1000000),
         RetailReward INTEGER NOT NULL CHECK(RetailReward >= 0), WholesaleReward INTEGER NOT NULL CHECK(WholesaleReward >= 0),
         Sales INTEGER NOT NULL CHECK(Sales >= 0), PeriodCustomers INTEGER NOT NULL CHECK(PeriodCustomers >= 0),
         Invoices INTEGER NOT NULL CHECK(Invoices >= 0), RetailCount INTEGER NOT NULL CHECK(RetailCount >= 0),
         WholesaleCount INTEGER NOT NULL CHECK(WholesaleCount >= 0), UNIQUE(PeriodId, SellerId)
        );
        CREATE INDEX IX_SellerPerformances_SellerId ON SellerPerformances(SellerId);
        CREATE INDEX IX_SellerPerformances_MethodVersionId ON SellerPerformances(MethodVersionId);
        CREATE TABLE CommissionResults (
         PerformanceId INTEGER PRIMARY KEY REFERENCES SellerPerformances(Id) ON DELETE RESTRICT,
         Commission INTEGER NOT NULL CHECK(Commission >= 0), Retail INTEGER NOT NULL CHECK(Retail >= 0),
         Wholesale INTEGER NOT NULL CHECK(Wholesale >= 0), Benefits INTEGER NOT NULL CHECK(Benefits = Commission + Retail + Wholesale)
        );
        CREATE TABLE SupervisorResults (
         PerformanceId INTEGER PRIMARY KEY REFERENCES SellerPerformances(Id) ON DELETE RESTRICT,
         Amount INTEGER NOT NULL CHECK(Amount >= 0)
        );
        CREATE TABLE CalculationSnapshots (
         PerformanceId INTEGER PRIMARY KEY REFERENCES SellerPerformances(Id) ON DELETE RESTRICT, ReportJson TEXT NOT NULL CHECK(json_valid(ReportJson))
        );
        CREATE TABLE AuditLogs (
         Id INTEGER PRIMARY KEY AUTOINCREMENT, At TEXT NOT NULL, Operation TEXT NOT NULL, Subject TEXT NOT NULL, Detail TEXT NOT NULL
        );
        CREATE TRIGGER EnforcePeriodFinalization BEFORE UPDATE OF Status ON SalesPeriods
        WHEN NEW.Status = 1 AND (
         NOT EXISTS (SELECT 1 FROM SellerPerformances WHERE PeriodId = NEW.Id) OR
         EXISTS (SELECT 1 FROM SellerPerformances p
          LEFT JOIN CommissionResults c ON c.PerformanceId = p.Id
          LEFT JOIN SupervisorResults s ON s.PerformanceId = p.Id
          LEFT JOIN CalculationSnapshots r ON r.PerformanceId = p.Id
          WHERE p.PeriodId = NEW.Id AND (c.PerformanceId IS NULL OR s.PerformanceId IS NULL OR r.PerformanceId IS NULL))
        )
        BEGIN SELECT RAISE(ABORT, 'incomplete financial snapshot'); END;
        CREATE TRIGGER LockPeriodUPDATE BEFORE UPDATE ON SalesPeriods WHEN OLD.Status = 1
        BEGIN SELECT RAISE(ABORT, 'finalized period'); END;
        CREATE TRIGGER LockPeriodDELETE BEFORE DELETE ON SalesPeriods WHEN OLD.Status = 1
        BEGIN SELECT RAISE(ABORT, 'finalized period'); END;
        CREATE TRIGGER LockPerformanceINSERT BEFORE INSERT ON SellerPerformances
        WHEN (SELECT Status FROM SalesPeriods WHERE Id = NEW.PeriodId) = 1
        BEGIN SELECT RAISE(ABORT, 'finalized period'); END;
        CREATE TRIGGER LockPerformanceUPDATE BEFORE UPDATE ON SellerPerformances
        WHEN (SELECT Status FROM SalesPeriods WHERE Id = OLD.PeriodId) = 1 OR (SELECT Status FROM SalesPeriods WHERE Id = NEW.PeriodId) = 1
        BEGIN SELECT RAISE(ABORT, 'finalized period'); END;
        CREATE TRIGGER LockPerformanceDELETE BEFORE DELETE ON SellerPerformances
        WHEN (SELECT Status FROM SalesPeriods WHERE Id = OLD.PeriodId) = 1
        BEGIN SELECT RAISE(ABORT, 'finalized period'); END;
        CREATE TRIGGER LockCommissionResultsUPDATE BEFORE UPDATE ON CommissionResults
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockCommissionResultsDELETE BEFORE DELETE ON CommissionResults
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockSupervisorResultsUPDATE BEFORE UPDATE ON SupervisorResults
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockSupervisorResultsDELETE BEFORE DELETE ON SupervisorResults
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockCalculationSnapshotsUPDATE BEFORE UPDATE ON CalculationSnapshots
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockCalculationSnapshotsDELETE BEFORE DELETE ON CalculationSnapshots
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockAuditLogsUPDATE BEFORE UPDATE ON AuditLogs
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockAuditLogsDELETE BEFORE DELETE ON AuditLogs
        BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
        CREATE TRIGGER LockCommissionMethodVersionsUpdate BEFORE UPDATE ON CommissionMethodVersions
        BEGIN SELECT RAISE(ABORT, 'immutable method version'); END;
        CREATE TRIGGER LockCommissionLevelsUpdate BEFORE UPDATE ON CommissionLevels
        BEGIN SELECT RAISE(ABORT, 'immutable method version'); END;
        CREATE TRIGGER LockRewardLevelsUpdate BEFORE UPDATE ON RewardLevels
        BEGIN SELECT RAISE(ABORT, 'immutable method version'); END;
        """);

    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Commission Manager migrations are forward-only. Restore a verified pre-upgrade backup.");
}
