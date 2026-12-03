using System;
using System.Diagnostics;
using System.Threading.Tasks;
using YPool.Common.Tests.Fuzz;
using YPool.Common.Tests.Reference;

namespace YPool.PhysicsFuzz;

/// <summary>
/// Plays shots tick by tick against the double-precision reference (<see cref="ReferenceTable"/>): each tick starts
/// both from the engine's state, so a difference is that tick's alone, and the kinds of difference say where 16.16
/// arithmetic makes the engine do other than its model.
/// </summary>
internal static class ReferenceRun
{
    public static int Run(int shots, long seed)
    {
        var watch = Stopwatch.StartNew();
        var total = new ReferenceComparison();
        var gate = new object();

        Parallel.For(0, Environment.ProcessorCount, thread =>
        {
            var mine = new ReferenceComparison();

            for (var number = (long)thread; number < shots; number += Environment.ProcessorCount)
            {
                mine.Run(ShotGenerator.Generate(seed, number));
            }

            lock (gate)
            {
                total.Merge(mine);
            }
        });

        Console.WriteLine($"seed {seed}, {shots:N0} shots against the reference in {watch.Elapsed.TotalSeconds:F1} s");

        foreach (var line in total.Summary())
        {
            Console.WriteLine(line);
        }

        return 0;
    }
}
