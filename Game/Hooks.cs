using SE2Core;

namespace SE2DrillBalancer.Game;

/// <summary>
/// The plugin's features and every game hook/member each one needs. SE2Core checks that everything
/// exists before patching, and switches off just the affected feature after a breaking game update.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    public static Feature Balance = null!;

    public static void Declare()
    {
        // Ore a drill couldn't push into cargo is evened out between the ship's drills.
        Balance = Feature.Define("Balance ore between drills", DrillBalance.Declare);
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump). Nothing to poll.</summary>
    public static void Tick()
    {
    }
}
