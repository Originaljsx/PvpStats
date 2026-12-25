using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Helpers;

/// <summary>
/// Reads limit gauges in Crystalline Conflict. The game only gives the exact number for
/// yourself, but draws everyone's as a small bar in the two team lists. Where that bar is
/// was worked out by SeitonSense (github.com/Tykku/SeitonSense, MIT).
/// </summary>
internal sealed unsafe class LimitGaugeReader {
    private static readonly string[] TeamLists = ["PvPMKSPartyList1", "PvPMKSPartyList3"];
    private const uint FirstRow = 6;
    private const int RowCount = 5;
    private const uint NameNode = 21;
    private const uint GaugeNode = 2;
    private const uint GaugeLayerA = 3;
    private const uint GaugeLayerB = 4;

    //whose row each one is. kept because a cast is shown in place of the name
    private readonly string?[] _rows = new string?[TeamLists.Length * RowCount];
    private string _firstMismatch = "";

    /// <summary>Your own gauge in percent, or null when it is not a PvP one.</summary>
    private static byte? ReadExact() {
        var controller = LimitBreakController.Instance();
        if(controller == null || !controller->IsPvP || controller->BarUnits == 0) return null;
        return (byte)Math.Clamp(MathF.Round(controller->CurrentUnits * 100f / controller->BarUnits), 0, 100);
    }

    public void Update(IGameGui gameGui, LimitGaugeTrack track, float time, IReadOnlyDictionary<string, IPlayerCharacter> players, string? localAlias) {
        byte? exact = localAlias != null ? ReadExact() : null;
        if(exact is { } own) track.AddExact(localAlias!, time, own);

        for(int list = 0; list < TeamLists.Length; list++) {
            var addon = (AtkUnitBase*)gameGui.GetAddonByName(TeamLists[list]).Address;
            if(addon == null || !addon->IsVisible) continue;
            for(int i = 0; i < RowCount; i++) {
                var row = addon->GetComponentByNodeId(FirstRow + (uint)i);
                if(row == null) continue;
                ref string? alias = ref _rows[list * RowCount + i];
                var nameNode = row->GetTextNodeById(NameNode);
                string shown = nameNode != null ? nameNode->GetText().ToString() : "";
                var matches = players.Where(x => LimitGaugeTrack.NameMatches(shown, x.Value.Name.TextValue)).Take(2).ToList();
                if(matches.Count == 1) alias = matches[0].Key;
                if(alias == null) continue;

                var gauge = row->GetComponentById(GaugeNode);
                if(gauge == null) continue;
                float? a = Width(gauge, GaugeLayerA), b = Width(gauge, GaugeLayerB);
                if(LimitGaugeTrack.PercentOf(a, b) is not { } percent) continue;
                if(alias != localAlias) {
                    track.AddBar(alias, time, percent);
                } else if(exact is { } real) {
                    int agreed = track.Agreed;
                    track.Check(percent, real);
                    if(track.Agreed == agreed && _firstMismatch == "") _firstMismatch = $", first difference: layers {a}/{b} for {real}%";
                }
            }
        }
    }

    private static float? Width(AtkComponentBase* gauge, uint id) {
        var node = gauge->GetNineGridNodeById(id);
        if(node == null || !node->AtkResNode.IsVisible()) return null;
        return node->AtkResNode.Width * node->AtkResNode.ScaleX;
    }

    /// <summary>For the log: how well the bars matched.</summary>
    public string Describe(LimitGaugeTrack track) =>
        $"Limit gauges: {_rows.Count(x => x != null)}/10 rows matched to players, own bar agreed {track.Agreed}/{track.Checks}, others {(track.BarsTrusted ? "kept" : "dropped")}{_firstMismatch}";
}
