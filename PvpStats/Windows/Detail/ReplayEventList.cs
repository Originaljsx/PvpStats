using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using PvpStats.Types.Event;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace PvpStats.Windows.Detail;

//never broken over two lines. Joined has no space before it
internal readonly record struct ReplayWord(string Text, Vector4? Color = null, uint Icon = 0, float Aspect = 1f, bool Joined = false);

//timeline under the player list in the replay. follows the replay until it's scrolled
internal sealed class ReplayEventList(Plugin plugin, Func<MatchEvent, List<ReplayWord>> describe) {
    private sealed class Row {
        public required DateTime Time;
        public required List<(ReplayWord Word, Vector2 Offset)> Words;
        public float Top;
        public float Height;
    }

    private List<MatchEvent>? _events;
    private List<Row> _rows = [];
    private (float Width, float FontSize) _layout;
    private float _scroll;
    private bool _away;

    public void Follow() => _away = false;

    //returns the time that was clicked
    public DateTime? Draw(Vector2 size, List<MatchEvent> events, DateTime now, Func<DateTime, string> clock) {
        using var child = ImRaii.Child("##replayEvents", size, true);
        if(!child) return null;
        float scale = ImGuiHelpers.GlobalScale;
        float fontSize = ImGui.GetFontSize();
        float width = ImGui.GetContentRegionAvail().X;
        float line = MathF.Max(20f * scale, fontSize + 2f);
        float textLeft = ImGui.CalcTextSize("00:00").X + 6f * scale;
        if(_events != events || _layout != (width, fontSize)) {
            _events = events;
            _layout = (width, fontSize);
            _rows = Arrange(events, width, textLeft, line, scale);
        }

        float height = ImGui.GetWindowHeight();
        int current = _rows.FindLastIndex(x => x.Time <= now);
        bool hovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
        var mouse = ImGui.GetIO().MousePos;
        var origin = ImGui.GetCursorScreenPos();
        bool onScrollbar = mouse.X > origin.X + width;
        if(hovered && (ImGui.GetIO().MouseWheel != 0 || onScrollbar && ImGui.IsMouseClicked(ImGuiMouseButton.Left))) _away = true;
        if(_away) {
            _scroll = ImGui.GetScrollY();
        } else if(_rows.Count > 0) {
            var row = _rows[Math.Max(0, current)];
            float target = Math.Clamp(row.Top + (row.Height - height) / 2f, 0, ImGui.GetScrollMaxY());
            _scroll += (target - _scroll) * MathF.Min(1f, ImGui.GetIO().DeltaTime * 12f);
            ImGui.SetScrollY(_scroll);
        }

        var drawList = ImGui.GetWindowDrawList();
        float top = ImGui.GetWindowPos().Y, bottom = top + height;
        int? under = null;
        for(int i = 0; i < _rows.Count; i++) {
            var row = _rows[i];
            var min = origin + new Vector2(0, row.Top);
            var max = min + new Vector2(width, row.Height);
            if(max.Y < top || min.Y > bottom) continue;
            bool over = hovered && !onScrollbar && mouse.Y >= min.Y && mouse.Y < max.Y;
            if(over) under = i;
            if(i == current || over) drawList.AddRectFilled(min, max, i == current ? 0x30FFFFFFu : 0x18FFFFFFu);
            if(i == current) drawList.AddRectFilled(min, new(min.X + 2f * scale, max.Y), ImGui.GetColorU32(plugin.Configuration.Colors.CCLocalPlayer));
            float opacity = i > current ? 0.5f : 1f;
            float textTop = (line - fontSize) / 2f;
            string time = clock(row.Time);
            drawList.AddText(new(min.X + textLeft - 6f * scale - ImGui.CalcTextSize(time).X, min.Y + textTop), Tint(new(0.7f, 0.7f, 0.7f, 1f), opacity), time);
            foreach(var (word, offset) in row.Words) {
                var at = min + offset;
                if(word.Icon != 0) {
                    float iconHeight = line - 2f;
                    drawList.AddImage(plugin.WindowManager.GetTextureHandle(word.Icon), at + new Vector2(0, 1f), at + new Vector2(iconHeight * word.Aspect, 1f + iconHeight), Vector2.Zero, Vector2.One, Tint(Vector4.One, opacity));
                    at.X += iconHeight * word.Aspect + 2f * scale;
                }
                drawList.AddText(at + new Vector2(0, textTop), Tint(word.Color ?? Vector4.One, opacity), word.Text);
            }
        }
        ImGui.Dummy(new(width, _rows.Count > 0 ? _rows[^1].Top + _rows[^1].Height : 0));

        if(_rows.Count == 0) {
            drawList.AddText(origin, 0xFF909090, "No events match.");
            return null;
        }
        if(_away) {
            string label = $"Back to {clock(now)}";
            float buttonWidth = ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2f;
            ImGui.SetCursorScreenPos(new(origin.X + (width - buttonWidth) / 2f, bottom - ImGui.GetFrameHeight() - 6f * scale));
            if(ImGui.Button($"{label}###replayEventsBack")) _away = false;
            if(ImGui.IsItemHovered()) return null;
        }
        if(under is not { } clicked) return null;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if(!ImGui.IsMouseClicked(ImGuiMouseButton.Left)) return null;
        _away = false;
        return _rows[clicked].Time;
    }

    private static uint Tint(Vector4 color, float opacity) => ImGui.ColorConvertFloat4ToU32(color with { W = color.W * opacity });

    private List<Row> Arrange(List<MatchEvent> events, float width, float textLeft, float line, float scale) {
        float space = ImGui.CalcTextSize(" ").X;
        float top = 0;
        List<Row> rows = [];
        foreach(var matchEvent in events.OrderBy(x => x.Timestamp)) {
            List<(ReplayWord, Vector2)> words = [];
            Vector2 at = new(textLeft, 0);
            foreach(var word in describe(matchEvent)) {
                float wordWidth = ImGui.CalcTextSize(word.Text).X + (word.Icon != 0 ? (line - 2f) * word.Aspect + 2f * scale : 0);
                if(at.X > textLeft && !word.Joined) at.X += space;
                if(at.X > textLeft && at.X + wordWidth > width) at = new(textLeft, at.Y + line);
                words.Add((word, at));
                at.X += wordWidth;
            }
            float height = at.Y + line + 4f * scale;
            rows.Add(new() { Time = matchEvent.Timestamp, Words = words, Top = top, Height = height });
            top += height;
        }
        return rows;
    }
}
