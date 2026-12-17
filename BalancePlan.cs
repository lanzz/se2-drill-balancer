namespace SE2DrillBalancer;

/// <summary>
/// Decides how much ore one drill gives to each other drill. Plain numbers, no game types.
///
/// A drill only gives away its own excess above the average fill level, in whole units (1 unit of
/// ore = 1 kg), so balancing never creates fractional amounts. Every unit moved narrows the gap
/// between the two drills, so drills taking turns can't undo each other's work or go in circles.
/// </summary>
internal static class BalancePlan
{
    /// <summary>Largest fill-level difference (0..1) that isn't worth moving ore for.</summary>
    public const double MaxTolerance = 0.01;

    /// <summary>
    /// The allowed difference shrinks with the drill's free space, down to none when it's full:
    /// a full drill loses what it mines, so it must share as long as any other drill has room.
    /// </summary>
    private static double ToleranceAt(double fill) => Math.Clamp((1 - fill) / 2, 0, MaxTolerance);

    /// <summary>
    /// Fills <paramref name="give"/> with the whole units to move to each of <paramref name="others"/>,
    /// emptiest (by fill level) first. Returns false when there's nothing worth moving.
    /// </summary>
    /// <param name="unitMass">Mass of one unit of the ore being moved.</param>
    /// <param name="available">Units of that ore in this drill.</param>
    public static bool TryCompute(Tank own, double unitMass, double available, ReadOnlySpan<Tank> others, Span<double> give)
    {
        give.Clear();
        double mass = own.Mass, capacity = own.Capacity;
        foreach (var other in others)
        {
            mass += other.Mass;
            capacity += other.Capacity;
        }
        if (own.Capacity <= 0 || capacity <= 0 || unitMass <= 0)
            return false;

        double average = mass / capacity;
        if (own.Fill - average <= ToleranceAt(own.Fill))
            return false;

        available = Math.Floor(available);
        double excess = (own.Mass - average * own.Capacity) / unitMass;
        double units = Math.Min(available, Math.Floor(excess));
        double given = 0;

        // The bulk: lift the others towards the average, emptiest first, never past it.
        while (given < units)
        {
            int emptiest = -1;
            for (int i = 0; i < others.Length; i++)
            {
                if (give[i] == 0 && UnitsTo(average, others[i], unitMass) >= 1
                    && (emptiest < 0 || others[i].Fill < others[emptiest].Fill))
                    emptiest = i;
            }
            if (emptiest < 0)
                break;
            give[emptiest] = Math.Min(units - given, UnitsTo(average, others[emptiest], unitMass));
            given += give[emptiest];
        }

        // The rest, lost to rounding above: single units, as long as each one narrows the gap
        // (for drills of the same size: the other one has over 1 unit less) and fits completely.
        // Only this drill's own excess, so it stops within 1 unit of the average.
        while (given < available && given < excess)
        {
            int emptiest = -1;
            double lowest = (own.Mass - (given + 0.5) * unitMass) / own.Capacity;
            for (int i = 0; i < others.Length; i++)
            {
                double fill = (others[i].Mass + (give[i] + 0.5) * unitMass) / others[i].Capacity;
                if (fill < lowest - 1e-9 && others[i].Mass + (give[i] + 1) * unitMass <= others[i].Capacity)
                {
                    emptiest = i;
                    lowest = fill;
                }
            }
            if (emptiest < 0)
                break;
            give[emptiest]++;
            given++;
        }
        return given > 0;
    }

    private static double UnitsTo(double average, Tank tank, double unitMass) =>
        Math.Floor((average * tank.Capacity - tank.Mass) / unitMass);

    /// <summary>One drill's contents: current and maximum mass.</summary>
    public readonly record struct Tank(double Mass, double Capacity)
    {
        public double Fill => Capacity > 0 ? Mass / Capacity : 1;
    }
}
