using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace PvpStats.Windows;

/// <summary>Asks once whether to share ranked matches. Closing it without an answer asks again next time.</summary>
internal class ShareWindow : Window {
    internal const string WhatIsSent =
        "Uploads the scoreboard, advanced stats, 2D replay and your rank for ranked Crystalline Conflict matches from this season.\n\n" +
        "All ten players' character names are public on the website.\n\n" +
        "Chat, account IDs and other game modes are never uploaded.";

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
        if(_plugin.Configuration.ShareMatchesCC == true) {
            DrawDetailsQuestion();
            return;
        }
        ImGui.TextWrapped("Upload your ranked matches to ccstats.vercel.app? It has standings, player profiles and match history.");
        ImGui.Spacing();
        ImGui.TextWrapped(WhatIsSent);
        ImGui.Spacing();
        ImGui.TextWrapped("To verify your character, you'll get a link to put in your Lodestone profile. Matches you already played this season upload after that. " +
            "You can turn this off or delete your data in Settings > Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Share", size)) Answer(true);
        ImGui.SameLine();
        if(ImGui.Button("Don't share", size)) Answer(false);
    }

    //for players who agreed to share before replays were part of it
    private void DrawDetailsQuestion() {
        ImGui.TextWrapped("ccstats.vercel.app now supports advanced stats and 2D replays. Replays show where all ten players moved.");
        ImGui.Spacing();
        ImGui.TextWrapped("Upload them too? Your matches from this season will be uploaded again to add them. " +
            "All ten players' character names are now public on the website.");
        ImGui.Spacing();
        ImGui.TextWrapped("You can change this in Settings > Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Upload them", size)) AnswerDetails(true);
        ImGui.SameLine();
        if(ImGui.Button("Scoreboard only", size)) AnswerDetails(false);
    }

    private void AnswerDetails(bool share) {
        _plugin.Website.SetDetails(share);
        IsOpen = false;
    }

    private void Answer(bool share) {
        _plugin.Website.SetSharing(share);
        IsOpen = false;
        if(share) _plugin.WindowManager.ConfigWindow.OpenWebsite();
    }
}
