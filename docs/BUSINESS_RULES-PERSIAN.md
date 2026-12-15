# Business rules

## v1.2.3 supervisor payments

Each component has one independent supervisor percentage. This applies to sales,
retail recruitment, wholesale recruitment and each product, including fixed
products. New components start at zero. Seller overrides take precedence, even
when the override is exactly zero. Use the method-rate button to resume inheritance.
Rates follow the existing nonnegative percentage precision of four decimal places.

1. Calculate and round the seller component payout in the period's minor unit.
2. Multiply that payout by the assigned percentage and divide by 100.
3. Round the contribution to one minor unit, with midpoints away from zero.
4. Sum contributions across components and sellers. Never deduct a contribution
   from the seller or include supervisor details in the seller-facing workbook.

A product standard of 101 minor units at a qualifying 50% pays 51. A supervisor
share of 50% on that payout pays 26. An explicit 0% pays zero instead.

**Compatibility.** A blank rate is available only on legacy sales components.
It retains the previous tier formula. Setting any numeric rate replaces that
formula, including when a seller overrides it. Old reward assignments without
a rate contribute zero. Method versions are immutable. Participation captures
seller exceptions by stable ID and keeps the assigned version. Revisions copy
the original assignment. Finalized snapshots are read without recalculation.

This document describes the application's calculation rules. Methods, thresholds and rewards are configurable. The numerical examples are illustrative, and all monetary amounts use Rial.

## Sales commission

A level begins at the seller's standard sales target multiplied by its configured sales percentage divided by 100. For example, 75% of 1,000,000,000 is 750,000,000. Compare sales against exact decimal thresholds. The lower boundary is inclusive and the next level's lower boundary is the exclusive upper boundary. The largest level has no upper boundary.

The highest reached level determines the rate on the entire sales amount. The effective rate is the standard commission rate multiplied by the reached level's seller multiplier divided by 100. Below the lowest threshold, both the seller and supervisor receive zero sales commission.

## Recruitment and activation

Retail and wholesale have separate thresholds and separate standard reward amounts. The highest qualifying count threshold determines the reward for each group. Counts between thresholds keep the amount of the previous level. For example, given 2 at 100% and 4 at 250%, 2 and 3 pay 100% and 4 pays 250%. Counts below the first qualifying reward threshold earn zero for that group. Sales eligibility has no effect on either reward.

## Supervisor

Under the legacy supervisor rule, for each assigned Period Commission component, multiply its captured seller standard commission rate by that component's achieved level supervisor multiplier and divide by 100. Apply the rate to that component's entire actual sales amount. Round each component contribution independently. The supervisor total for a seller is the sum of their rounded contributions, and the period total is the sum across sellers. Seller commission, the seller commission multiplier, recruitment rewards and Product Sales have no effect on the supervisor result.

## Product Sales

Each Product Sales component uses its own nonnegative whole quantity. Its levels use distinct nonnegative integer minimum quantities and fixed nonnegative Rial amounts. The highest minimum at or below the actual quantity determines the single payout. Below the lowest threshold, the payout is zero. The report displays an inclusive integer maximum of the next threshold minus one and labels the last band «بدون سقف».

For levels at 5 units paying 50,000,000 Rial and 10 units paying 120,000,000 Rial, 4 units pay zero, 5 and 9 units pay 50,000,000 Rial, and 10 or more units pay 120,000,000 Rial. A zero threshold explicitly qualifies zero units. Every Product Sales instance is independent. The seller receives its fixed payout even if sales commission is zero. The total seller benefits sum all assigned seller payouts, including Product Sales.

## Amounts

Values are entered and reported in Rial. Keep thresholds, rates and intermediate values in decimal. Round seller commission, each recruitment reward and each supervisor contribution independently with `Math.Round(value, 0, MidpointRounding.AwayFromZero)`. Sum the rounded components. Persist monetary amounts as SQLite integers in whole Rial. Save the approved financial policy and engine version in every finalized snapshot.

The finalization workflow requires a known approved policy with the matching versioned supervisor formula.

## Assigned period settings

When a seller joins a period, the system copies their assigned method version and the standard values needed by each assigned component. Product Sales uses the method's fixed levels and has no seller-specific standard amount. Performance editing accepts period customers, invoices and each component's actual sales or count. A revision inherits the original assignments, standards and performance. A user who authenticates with the Base Settings password may set a display name for a component in a draft period. The alias affects display only and is kept in the finalized snapshot.

Dashboard financial totals are for the selected period revision. The recent list excludes a finalized revision after its replacement is finalized. Reports still expose earlier revisions through period selection and history. Where multiple Period Commission inputs might represent the same sales, the dashboard omits the aggregate sales amount. Approved commission and supervisor amounts are still calculated independently for each configured component.

## v1.2.1 Product Sales rewards

The owner approved a separate standard monetary reward amount for each product
component. Base Settings defines the standard and the quantity tiers. A seller
can inherit it or set an explicit override. Each new period participation
captures the effective amount and exact method version. A seller setting or
method change affects only future assignments.

Reward = standard reward amount × highest qualifying tier rate ÷ 100.
Quantity selects the tier. It does not multiply the reward. A quantity below
every tier pays zero. For example, a standard of 101 Rial at 50% yields 51 Rial.
A USD standard of 1.01 at 50% yields USD 0.51. A KWD standard of 0.101 at 50%
yields KWD 0.051. The engine rounds once in the period's minor unit using the
existing midpoint policy. Before v1.2.3 product rewards carried no supervisor share.

The versioned migration adds four columns to MethodComponents. Existing product
rows have the fixed-reward mode. The existing fixed amount remains an integer
minor-unit value. Percentage levels use the same fixed-scale decimal
representation as recruitment rates. Existing assignments and finalized
snapshot JSON are not rewritten. A product that should use the new rules must
be configured independently with an explicit standard amount and its own tiers.

## v1.2.2 legacy product conversion

In Base Settings, open the existing method and choose **Configure percentage
reward** on the fixed product. The editor copies the product name, tier names
and quantities into the unsaved replacement. Enter the new monetary standard
and each percentage, then save the new method version. A new component ID
separates the two calculation modes. Existing participation settings, fixed
amounts and finalized snapshots continue using their original method versions.
The v1.2.2 rules excluded supervisor payments from products.
