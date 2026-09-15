using System;

namespace NamedNPCProperty;

internal static class VanillaProperties
{
    // Silverpine 1.7.3's existing location names. These are labels, not ownership
    // instructions: a public tavern room and its owner's bedroom differ in-game.
    // Protect subareas as well, including additions made by world-generation mods.
    private static readonly string[] Names =
    {
        "Abandoned Shed", "Acacia's Den", "Aldric's Store", "Bathhouse",
        "Celandine's and Oriana's Home", "Dungeon", "Gareth's Tavern", "Guild Hall",
        "Hayden's Bakery", "Hayden's House", "Jail", "Orson's Hunting Cabin",
        "Redmere House", "Rosalyn's Shop", "Watchtower"
    };

    internal static bool Contains(string label)
    {
        string name = PropertyNames.Normalize(label);
        foreach (string native in Names)
            if (name.Equals(native, StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith(native + " - ", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
