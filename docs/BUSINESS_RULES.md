# Business rules

This document describes the application's calculation rules. Methods, thresholds and rewards are configurable. The numerical examples are illustrative, and all monetary amounts use Rial.

## Sales commission

A level begins at the seller's standard sales target multiplied by its configured sales percentage divided by 100. For example, 75% of 1,000,000,000 is 750,000,000. Compare sales against exact decimal thresholds. The lower boundary is inclusive and the next level's lower boundary is the exclusive upper boundary. The largest level has no upper boundary.

The highest reached level determines the rate on the entire sales amount. The effective rate is the standard commission rate multiplied by the reached level's seller multiplier divided by 100. Below the lowest threshold, both the seller and supervisor receive zero sales commission.

## Recruitment and activation

Retail and wholesale have separate thresholds and separate standard reward amounts. The highest qualifying count threshold determines the reward for each group. Counts between thresholds keep the amount of the previous level. For example, given 2 at 100% and 4 at 250%, 2 and 3 pay 100% and 4 pays 250%. Counts below the first qualifying reward threshold earn zero for that group. Sales eligibility has no effect on either reward.

## Supervisor

For each seller, multiply the seller's standard commission rate by the achieved level's supervisor multiplier and divide by 100. Apply this rate to that seller's entire period sales. Seller commission, seller step multiplier and recruitment rewards do not affect the supervisor result. The supervisor report sums each rounded seller contribution.

## Amounts

Values are entered and reported in Rial. Keep thresholds, rates and intermediate values in decimal. Round seller commission, each recruitment reward and each supervisor contribution independently with `Math.Round(value, 0, MidpointRounding.AwayFromZero)`. Sum the rounded components. Persist monetary amounts as SQLite integers in whole Rial. Save the approved financial policy and engine version in every finalized snapshot.

The finalization workflow requires a known approved policy with the matching versioned supervisor formula.

## Assigned period settings

When a seller joins a period, the system copies their assigned method version, standard sales target, standard commission rate, standard retail reward and standard wholesale reward. Those values stay fixed for that participation. A revision inherits them from the original participation. Performance editing changes only sales, period customers, invoices, and the two recruitment counts.
