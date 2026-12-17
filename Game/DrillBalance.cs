using System.Reflection;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Inventories;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.PersistentRequests;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace SE2DrillBalancer.Game;

/// <summary>
/// Adds a second step to the game's own drill auto-push.
///
/// Every working drill has a permanent PersistentRequestPush that empties it into whatever the
/// conveyors reach, except other drills (their inventories refuse automatic pushes). It runs again
/// whenever the drill's contents change or space opens up elsewhere. Run() finishes the whole push
/// before it returns, so ore still in the drill afterwards is ore no other inventory would take -
/// only that is evened out here, which keeps cargo first at all times.
///
/// Threading: the game runs these requests one after another (one per grid per tick, grids in
/// sequence, all on the server scene's thread), so drills take turns, also across subgrids.
/// </summary>
internal static class DrillBalance
{
    private static FieldInfo? _inventoryField;

    // Scratch lists, reused: everything here runs on the server scene's thread only.
    private static readonly List<ItemDefinition> Ores = new();
    private static readonly List<InventoryComponent> Drills = new();
    private static readonly List<BalancePlan.Tank> Tanks = new();

    private static bool _announced;
    private static long _nextLogAt;

    public static void Declare(Feature f)
    {
        _inventoryField = f.NeedField(typeof(PersistentRequestPush), "_inventory");
        f.Postfix(typeof(PersistentRequestPush), "Run", typeof(DrillBalance), nameof(AfterPush));
    }

    private static void AfterPush(PersistentRequestPush __instance, InventorySystemComponent system)
    {
        // Changing how ore is shared is a rule change for everyone in the world: single player only.
        if (GameFeatureConfig.MultiplayerEnabled)
            return;
        if (_inventoryField?.GetValue(__instance) is not InventoryComponent own
            || !own.HasAnyItem() || !IsWorkingDrill(own) || !system.IsInventoryReady(own))
            return;

        if (!_announced)
        {
            _announced = true;
            Log.Write("First drill with ore left after its push: balancing is active.");
        }

        Ores.Clear();
        foreach (var stack in own.Items)
        {
            if (!Ores.Contains(stack.Definition))
                Ores.Add(stack.Definition);
        }

        // Per ore, because sorters can let different ores reach different drills.
        foreach (var ore in Ores)
            BalanceOre(own, ore);

        Drills.Clear(); // don't keep blocks of a closed world alive
        Ores.Clear();
    }

    private static void BalanceOre(InventoryComponent own, ItemDefinition ore)
    {
        double massPerUnit = (double)ore.MassPerUnit;
        if (massPerUnit <= 0)
            return;

        FindDrills(own, ore);
        if (Drills.Count == 0)
            return;

        Tanks.Clear();
        foreach (var drill in Drills)
            Tanks.Add(TankOf(drill));

        var before = TankOf(own);
        Span<double> give = Drills.Count <= 64 ? stackalloc double[Drills.Count] : new double[Drills.Count];
        if (!BalancePlan.TryCompute(before, massPerUnit, (double)own.CountItem(ore), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Tanks), give))
            return;

        int receivers = 0;
        for (int i = 0; i < Drills.Count; i++)
        {
            if (give[i] <= 0)
                continue;
            // The game clamps to what this drill holds and what fits in the other one.
            var moved = own.TransferByDef(Drills[i], ore, null, (FixedPoint)give[i], allowPartial: true);
            if (moved > 0)
                receivers++;
        }
        if (receivers > 0)
            LogTransfer(before, TankOf(own), receivers);
    }

    /// <summary>Other working drills on the same ship that the conveyors (and sorters) let this ore reach.</summary>
    private static void FindDrills(InventoryComponent own, ItemDefinition ore)
    {
        Drills.Clear();
        var ownGrid = GridOf(own);
        if (ownGrid == null)
            return;

        foreach (var other in ConveyorSystemComponent.IterateReachableInventories(own, ore))
        {
            if (other != own && IsWorkingDrill(other) && GridOf(other) is { } grid
                && ShipGrids.SameShip(ownGrid, grid) && !Drills.Contains(other))
                Drills.Add(other);
        }
    }

    /// <summary>A drill that is off, broken or unpowered doesn't push, so ore sent there would be stuck.</summary>
    private static bool IsWorkingDrill(InventoryComponent inventory)
    {
        bool isDrill = false;
        foreach (var component in inventory.Entity.Components)
        {
            if (component is DrillComponent)
            {
                isDrill = true;
                break;
            }
        }
        return isDrill && !inventory.Entity.Data.Has<DisabledTag>();
    }

    private static CubeGridComponent? GridOf(InventoryComponent inventory) =>
        inventory.Entity.TryGet<CubeBlockComponent>()?.Grid;

    private static BalancePlan.Tank TankOf(InventoryComponent inventory)
    {
        var (max, current) = inventory.Mass;
        return new BalancePlan.Tank((double)current, (double)max);
    }

    private static void LogTransfer(BalancePlan.Tank before, BalancePlan.Tank after, int receivers)
    {
        long now = Environment.TickCount64;
        if (now < _nextLogAt)
            return;
        _nextLogAt = now + 5000;
        Log.Write($"Balanced a drill from {before.Fill:P1} to {after.Fill:P1} into {receivers} other drill(s), {Drills.Count} reachable.");
    }
}
