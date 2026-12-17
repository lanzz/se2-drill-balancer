using System.Runtime.CompilerServices;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;

namespace SE2DrillBalancer.Game;

/// <summary>
/// Which grids make up one ship: joined by pistons, rotors and hinges, but not by connectors.
/// The game's own CubeGridComponent.GetAllGridsInShip() also includes everything docked through a
/// connector, so it can't be used here. Server scene's thread only.
/// </summary>
internal static class ShipGrids
{
    private const long MaxAgeMs = 1000;

    private sealed class Entry
    {
        public readonly HashSet<CubeGridComponent> Grids = new();
        public long Expires;
    }

    // Weak keys: a grid that's gone takes its entry with it.
    private static readonly ConditionalWeakTable<CubeGridComponent, Entry> Cache = new();

    public static bool SameShip(CubeGridComponent a, CubeGridComponent b)
    {
        if (a == b)
            return true;
        var entry = Cache.GetOrCreateValue(a);
        long now = Environment.TickCount64;
        if (now >= entry.Expires)
        {
            entry.Expires = now + MaxAgeMs;
            Collect(a, entry.Grids);
        }
        return entry.Grids.Contains(b);
    }

    private static void Collect(CubeGridComponent start, HashSet<CubeGridComponent> grids)
    {
        grids.Clear();
        grids.Add(start);
        var queue = new Queue<CubeGridComponent>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var grid))
        {
            grid.VisitAllBlocksWithComponent<CubeBlockComponent>(block =>
            {
                foreach (var component in block.Entity.Components)
                {
                    if (component is MechanicalBlockComponent { ConnectedEntity: { } connected } and not ConnectorComponent
                        && connected.TryGet<CubeBlockComponent>()?.Grid is { } next && grids.Add(next))
                        queue.Enqueue(next);
                }
            }, includeSubgrids: false);
        }
    }
}
