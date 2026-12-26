using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace PvpStats.Windows;

/// <summary>Asks once whether to share ranked matches. Closing it without an answer asks again next time.</summary>
internal class ShareWindow : Window {
    internal const string WhatIsSent =
        "Sent, for your ranked Crystalline Conflict matches from this season on: the scoreboard with the Advanced columns, the 2D replay, and your own rank after the match.\n\n" +
        "Everyone in those matches is shown with their character name, you included.\n\n" +
        "Not sent: chat, account IDs, or any other game mode.";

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
        ImGui.TextWrapped("PvP Tracker Plus has a website, ccstats.vercel.app, with standings, player profiles and match history. Do you want to be on it?");
        ImGui.Spacing();
        ImGui.TextWrapped(WhatIsSent);
        ImGui.Spacing();
        ImGui.TextWrapped("If you share, you get a link to put in your Lodestone profile. Once that is checked, your matches from this season are sent too. " +
            "You can stop or delete what you sent at any time under Settings, Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Share", size)) Answer(true);
        ImGui.SameLine();
        if(ImGui.Button("Don't share", size)) Answer(false);
    }

    //for players who agreed to share before replays were part of it
    private void DrawDetailsQuestion() {
        ImGui.TextWrapped("You share your ranked matches on ccstats.vercel.app. The website can now also show the Advanced columns and the 2D replay of a match, with where all ten players moved.");
        ImGui.Spacing();
        ImGui.TextWrapped("Do you want to send those too? Your matches from this season are then sent again once, with them included. " +
            "Everyone in a match is now shown with their character name, you included.");
        ImGui.Spacing();
        ImGui.TextWrapped("You can change this at any time under Settings, Website.");
        ImGui.Spacing();
        var size = new Vector2(120f, 0f) * ImGuiHelpers.GlobalScale;
        if(ImGui.Button("Send them", size)) AnswerDetails(true);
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
