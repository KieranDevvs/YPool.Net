namespace YPool.Common.Pool.Kernel;

/// <summary>Sums up what the ticks of a shot have logged. The rules judge by this and nothing else.</summary>
public static class Reports
{
    //@ ensures Sound(result)
    public static Report Nothing() => new(-1, false, 0u, -1);

    /// <summary>With what happened in one more tick of a shot at ball <paramref name="struck"/>.</summary>
    //@ requires 0 <= logged <= Table.LogSize && Table.Real(log, logged) && Sound(report)
    //@ ensures Sound(result)
    //@ reveal Table.Real()
    public static Report With(Report report, in ContactLog log, int logged, int struck)
    {
        //@ invariant 0 <= entry <= logged <= Table.LogSize && (forall i :: entry <= i < logged ==> Table.IsReal(log[i])) && Sound(report)
        //@ ensures Sound(result)
        //@ decreases logged - entry
        for (var entry = 0; entry < logged; entry++)
        {
            //@ assert Table.IsReal(log[entry])
            report = WithOne(report, log[entry], struck);
        }

        return report;
    }

    //@ ghost predicate Sound(report: Report) { -1 <= report.FirstHit < Table.Count }
    /// <summary>With one more thing that happened.</summary>
    //@ requires Table.IsReal(contact) && Sound(report)
    //@ ensures Sound(result)
    public static Report WithOne(Report report, Contact contact, int struck) =>
        contact.Kind == ContactKind.Cushion ? report with { Cushion = true }
        : contact.Kind == ContactKind.Ball ? (report.FirstHit >= 0 ? report : report with { FirstHit = contact.Ball == struck ? contact.Other : contact.Ball })
        : contact.Kind == ContactKind.Pocket
            ? report with { Potted = BallSet.Either(report.Potted, BallSet.Only(contact.Ball)), EightPocket = contact.Ball == PoolRules.EightBall ? contact.Other : report.EightPocket }
            : report;
}
