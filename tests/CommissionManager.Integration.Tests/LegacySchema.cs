namespace CommissionManager.Integration.Tests;

internal static class LegacySchema
{
    // Make a pre-1.2 database from a fixture containing only legacy rows. Never use on a live profile.
    internal const string RemoveComponents = """
        DROP TRIGGER LockPeriodCurrency;
        DROP TRIGGER LockMethodCurrency;
        DROP TRIGGER MatchParticipationCurrency;
        DROP TRIGGER LockParticipationPeriod;
        ALTER TABLE SalesPeriods DROP COLUMN CurrencyJson;
        ALTER TABLE CommissionMethods DROP COLUMN CurrencyJson;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_InternationalCurrencySnapshots';
        DROP TRIGGER LockAssignedSupervisorRates;
        ALTER TABLE SellerSettings DROP COLUMN SupervisorOverridesJson;
        ALTER TABLE SellerPerformances DROP COLUMN SupervisorOverridesJson;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_ComponentSupervisorRates';
        DROP TABLE ComponentPayables;
        DROP TABLE PerformanceComponents;
        DROP TABLE ComponentLevels;
        DROP TABLE PeriodComponentNames;
        DROP TABLE SellerComponentDefaults;
        DROP TABLE MethodComponents;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_MethodComponentDefaultsAndProductRates';
        DROP TRIGGER ValidateProductResult;
        DROP TRIGGER EnforceDynamicPeriodFinalization;
        ALTER TABLE CommissionResults DROP COLUMN Product;
        ALTER TABLE CommissionMethodVersions DROP COLUMN Dynamic;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_DynamicCommissionComponents';
        """;
}
