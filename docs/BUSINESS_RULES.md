# International Edition financial rules

## Monetary model

One currency applies to a period. The currency definition includes the code, name, symbol, decimal precision, scale, display style, and rounding policy. A method has its own fixed currency. Assign a seller only when the method definition matches the period code, name, and decimal precision. Preserve previously assigned settings and currency in revisions and finalized snapshots.

The database stores amounts as integer minor units. Amounts with decimal precision use the scale 10 to the power of the currency’s decimal places. The scale is 1 for JPY, 100 for USD and EUR, and 1,000 for KWD. Input parsing rejects negative values, excessive precision, and amounts outside the storage range. Custom units support zero through six decimal places.

Calculations use C# decimal in minor units. Intermediate rates and thresholds remain exact. Round each seller commission, recruitment reward, and applicable supervisor commission independently to one minor unit using `MidpointRounding.AwayFromZero`, then sum the rounded payables. Product tier rewards are stored as exact minor units.

## Preserved formulas

- Sales commission uses the highest reached tier. The threshold is the seller’s standard sales target times the tier threshold percentage divided by 100. Apply the tier’s effective commission rate to the full sales amount. Below the lowest tier earns zero.
- Retail and wholesale recruitment are independent. Use the highest qualifying count and apply its multiplier to the component’s standard reward.
- Product Sales uses the highest qualifying quantity threshold, inclusive. It pays the fixed configured reward once. Sales commission eligibility has no effect on product or recruitment rewards.
- Supervisor commission is calculated independently for each Sales Commission component. Multiply its captured standard seller rate by the tier’s supervisor multiplier, then apply that rate to sales. Recruitment, Product Sales, and the seller’s tier commission multiplier have no effect on supervisor pay.
- Display a tier’s inclusive upper limit as the ceiling of the next threshold in minor units, minus one minor unit. Convert the result for display. A USD threshold of 1,000.00 displays the preceding maximum as USD 999.99.

The dashboard shows totals for the selected period and supports filtering by currency. Historical rows carry their own currency code. There is no automatic currency conversion.

## Examples

USD 125.756 rounds to USD 125.76. USD 125.754 rounds to USD 125.75. JPY 125.50 rounds to JPY 126. KWD 125.7564 rounds to KWD 125.756. The separate Persian edition retains its approved whole-Rial rules.
