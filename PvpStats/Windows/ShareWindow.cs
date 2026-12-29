using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace PvpStats.Windows;

/// <summary>Asks once whether to share ranked matches. Closing it without an answer asks again next time.</summary>
internal class ShareWindow : Window {
    internal const string WhatIsSent =
        "Uploads the scoreboard, advanced stats, 2D replay, timeline, graphs, actions and your rank for ranked Crystalline Conflict matches from Season 12 on.\n\n" +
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
            if(_plugin.Configuration.ShareDetailsCC == true) {
                DrawTimelineQuestion();
            } else {
                DrawDetailsQuestion();
            }
            return;
        }
        ImGui.TextWrapped("Upload your ranked matches to ccstats.vercel.app? It has standings, player profiles and match history.");
        ImGui.Spacing();
        ImGui.TextWrapped(WhatIsSent);
        ImGui.Spacing();
        ImGui.TextWrapped("To verify your character, you'll get a link to put in your Lodestone profile. Matches you already played from Season 12 on upload after that. " +
            "You can turn this off or delete your data in Settings > Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Share", size)) Answer(true);
        ImGui.SameLine();
        if(ImGui.Button("Don't share", size)) Answer(false);
    }

    //for players who agreed to share before replays were part of it
    private void DrawDetailsQuestion() {
        ImGui.TextWrapped("ccstats.vercel.app now supports advanced stats, 2D replays, timelines, graphs and actions. They show where all ten players moved and what they used.");
        ImGui.Spacing();
        ImGui.TextWrapped("Upload them too? Your matches from Season 12 on will be uploaded again to add them. " +
            "All ten players' character names are now public on the website.");
        ImGui.Spacing();
        ImGui.TextWrapped("You can change this in Settings > Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Upload them", size)) AnswerDetails(true);
        ImGui.SameLine();
        if(ImGui.Button("Scoreboard only", size)) AnswerDetails(false);
    }

    //for players who already share replays from before the timeline was part of it
    private void DrawTimelineQuestion() {
        ImGui.TextWrapped("ccstats.vercel.app now supports the Timeline, Graphs and Actions tabs. They show what all ten players used, and when.");
        ImGui.Spacing();
        ImGui.TextWrapped("Upload them too? Your matches from Season 12 on will be uploaded again to add them.");
        ImGui.Spacing();
        ImGui.TextWrapped("You can change this in Settings > Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Upload them", size)) AnswerTimeline(true);
        ImGui.SameLine();
        if(ImGui.Button("Don't upload", size)) AnswerTimeline(false);
    }

    private void AnswerTimeline(bool share) {
        _plugin.Website.SetTimeline(share);
        IsOpen = false;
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
