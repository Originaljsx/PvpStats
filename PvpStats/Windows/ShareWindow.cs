using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace PvpStats.Windows;

/// <summary>Asks once whether to share ranked matches. Closing it without an answer asks again next time.</summary>
internal class ShareWindow : Window {
    internal const string WhatIsSent =
        "Sent: the final scoreboard of your ranked Crystalline Conflict matches, and your own rank after them.\n\n" +
        "Nobody is named on the website until they verify that a character is theirs, you included. " +
        "Everyone else is shown as a job and a rank.\n\n" +
        "Not sent: chat, replays, account IDs, or any other game mode.";

    private readonly Plugin _plugin;

    public ShareWindow(Plugin plugin) : base("Share your ranked matches?") {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(420, 600),
        };
        Flags |= ImGuiWindowFlags.NoCollapse;
    }

    public override void Draw() {
        ImGui.TextWrapped("PvP Tracker Plus has a website, ccstats.vercel.app, with standings, player profiles and match history. Do you want to be on it?");
        ImGui.Spacing();
        ImGui.TextWrapped(WhatIsSent);
        ImGui.Spacing();
        ImGui.TextWrapped("If you share, you get a link to put in your Lodestone profile. Once that is checked, your past matches are sent too. " +
            "You can stop or delete what you sent at any time under Settings, Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Share", size)) Answer(true);
        ImGui.SameLine();
        if(ImGui.Button("Don't share", size)) Answer(false);
    }

    private void Answer(bool share) {
        _plugin.Website.SetSharing(share);
        IsOpen = false;
        if(share) _plugin.WindowManager.ConfigWindow.OpenWebsite();
    }
}
