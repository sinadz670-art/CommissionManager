# International Edition financial rules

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

## Monetary model

One currency applies to a period. The currency definition includes the code, name, symbol, decimal precision, scale, display style, and rounding policy. A method has its own fixed currency. Assign a seller only when the method definition matches the period code, name, and decimal precision. Preserve previously assigned settings and currency in revisions and finalized snapshots.

The database stores amounts as integer minor units. Amounts with decimal precision use the scale 10 to the power of the currency’s decimal places. The scale is 1 for JPY, 100 for USD and EUR, and 1,000 for KWD. Input parsing rejects negative values, excessive precision, and amounts outside the storage range. Custom units support zero through six decimal places.

Calculations use C# decimal in minor units. Intermediate rates and thresholds remain exact. Round each seller commission, recruitment reward, and applicable supervisor commission independently to one minor unit using `MidpointRounding.AwayFromZero`, then sum the rounded payables. Product tier rewards are stored as exact minor units.

## Preserved formulas

- Sales commission uses the highest reached tier. The threshold is the seller’s standard sales target times the tier threshold percentage divided by 100. Apply the tier’s effective commission rate to the full sales amount. Below the lowest tier earns zero.
- Retail and wholesale recruitment are independent. Use the highest qualifying count and apply its multiplier to the component’s standard reward.
- Legacy fixed Product Sales uses the highest qualifying quantity threshold, inclusive. It pays the fixed configured reward once. Sales commission eligibility has no effect on product or recruitment rewards.
- Under the legacy rule, supervisor commission is calculated independently for each Sales Commission component. Multiply its captured standard seller rate by the tier’s supervisor multiplier, then apply that rate to sales. Recruitment, Product Sales, and the seller’s tier commission multiplier have no effect on supervisor pay.
- Display a tier’s inclusive upper limit as the ceiling of the next threshold in minor units, minus one minor unit. Convert the result for display. A USD threshold of 1,000.00 displays the preceding maximum as USD 999.99.

The dashboard shows totals for the selected period and supports filtering by currency. Historical rows carry their own currency code. There is no automatic currency conversion.

## Examples

USD 125.756 rounds to USD 125.76. USD 125.754 rounds to USD 125.75. JPY 125.50 rounds to JPY 126. KWD 125.7564 rounds to KWD 125.756. The separate Persian edition retains its approved whole-Rial rules.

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
