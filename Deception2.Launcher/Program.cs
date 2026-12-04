using Verdite.Launcher;

// Kagero: Deception II -- the shipped entry point.
//
// The launcher is Verdite Core's (tools/verdite-core/launcher): it settles where
// files live, asks for a disc, builds the game from it on first run and hands
// over. This is what it needs to know about this port. See docs/PACKAGING.md.
//
// The fork keeps its data and release announcements separate from upstream.

return Launcher.Run(new LauncherGame
{
    Name = "KageroHDMillennia",
    DisplayName = "Kagero HD Millennia",
    AppId = "kagero-hd-millennia",
    CompatibilityId = "deception2",
    EnableDiagnostics = true,
    PreviousDataNames = ["Deception2"],
    PreviousAppIds = ["deception2"],
    GameTitle = "Kagero: Deception II",
    Serial = "SLUS-00677",

    // Discs a player is likely to reach for. Any other serial is refused by the boot-file check;
    // these say which game it actually is.
    WrongDiscs = new Dictionary<string, string>
    {
        ["SLUS-00340"] =
            "This is Tecmo's Deception (SLUS-00340), which is a different game. " +
            "This port is Kagero: Deception II (SLUS-00677).",
        ["SLUS-90041"] =
            "This is the Kagero: Deception II demo (SLUS-90041). " +
            "This port is the retail disc (SLUS-00677).",
        ["SLUS-00158"] =
            "This is King's Field (SLUS-00158), which is a different game. " +
            "This port is Kagero: Deception II (SLUS-00677).",
        ["SLUS-00255"] =
            "This is King's Field II (SLUS-00255), which is a different game. " +
            "This port is Kagero: Deception II (SLUS-00677).",
    },

    RecompilerConfig = "Deception.json",
    // The game assembly, matching Deception.csproj. The launcher assembly is
    // Deception2Launcher so this process can load Deception.dll into the default
    // context without colliding with itself.
    GameAssembly = "Deception",
    UpdateRepository = "astec10/deception2-recomp",

    // Session boundaries have not been validated for update notifications.
    PlayAfter = _ => null,
}, args);
