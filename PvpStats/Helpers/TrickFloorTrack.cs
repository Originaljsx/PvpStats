using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Helpers;

/// <summary>
/// When each trick floor of Clockwork Castletown was stepped on and set off, before it flipped. The game
/// sends the state of each mat as a director update that names it by a number, not a place (thanks to mrblip
/// for the states). So the numbers are matched to places by which mat changes state as one flips.
/// No game dependencies.
/// </summary>
internal sealed class TrickFloorTrack {
    //director update commands that change an object of the arena have this as their command
    public const uint Command = 0;
    //states of a mat
    public const uint SteppedOn = 0x40008;
    //it will flip now, whoever is on it
    public const uint Triggered = 0x100020;
    public const uint Flipped = 0x10080;

    //the flip and its state change arrive this close together
    private const float FlipWindow = 1.5f;
    //a flip comes about 5s after someone steps on the mat
    private const float MaximumWait = 12f;
    //two flips this close are of the same mat
    private const float SamePlace = 1f;

    private readonly List<(uint Mat, uint State, float Time)> _changes = [];
    //every state, also ones not known here, for the log
    private readonly Dictionary<uint, int> _seen = [];

    public void Add(uint mat, uint state, float time) {
        _seen[state] = _seen.GetValueOrDefault(state) + 1;
        if(state is SteppedOn or Triggered or Flipped) _changes.Add((mat, state, time));
    }

    /// <summary>For each flip, when its mat was stepped on and when it was set off. Null where that is not known.</summary>
    public List<(float? SteppedOn, float? Triggered)> Match(IReadOnlyList<(float Time, float X, float Z)> flips) {
        List<(float X, float Z)> places = [];
        List<int> placeOf = [];
        foreach(var flip in flips) {
            int place = places.FindIndex(p => MathF.Abs(p.X - flip.X) < SamePlace && MathF.Abs(p.Z - flip.Z) < SamePlace);
            if(place < 0) {
                place = places.Count;
                places.Add((flip.X, flip.Z));
            }
            placeOf.Add(place);
        }

        //two mats can flip at nearly the same time, so the number and place that go together most often win
        Dictionary<(uint Mat, int Place), (int Times, float Off)> together = [];
        for(int i = 0; i < flips.Count; i++) {
            foreach(var group in _changes.Where(x => x.State == Flipped && MathF.Abs(x.Time - flips[i].Time) <= FlipWindow).GroupBy(x => x.Mat)) {
                var (times, off) = together.GetValueOrDefault((group.Key, placeOf[i]));
                together[(group.Key, placeOf[i])] = (times + 1, off + group.Min(x => MathF.Abs(x.Time - flips[i].Time)));
            }
        }
        Dictionary<int, uint> matAt = [];
        foreach(var (pair, _) in together.OrderByDescending(x => x.Value.Times).ThenBy(x => x.Value.Off / x.Value.Times)) {
            if(!matAt.ContainsKey(pair.Place) && !matAt.ContainsValue(pair.Mat)) matAt[pair.Place] = pair.Mat;
        }

        List<(float?, float?)> found = [];
        for(int i = 0; i < flips.Count; i++) {
            if(!matAt.TryGetValue(placeOf[i], out uint mat)) {
                found.Add((null, null));
                continue;
            }
            float time = flips[i].Time;
            //not from before the mat's previous flip
            float previous = Enumerable.Range(0, flips.Count).Where(j => placeOf[j] == placeOf[i] && flips[j].Time < time).Select(j => flips[j].Time).DefaultIfEmpty(float.NegativeInfinity).Max();
            float from = MathF.Max(previous, time - MaximumWait);
            float? Last(uint state) => _changes.Where(x => x.Mat == mat && x.State == state && x.Time > from && x.Time <= time).Select(x => (float?)x.Time).Max();
            float? First(uint state) => _changes.Where(x => x.Mat == mat && x.State == state && x.Time > from && x.Time <= time).Select(x => (float?)x.Time).Min();
            found.Add((First(SteppedOn), Last(Triggered)));
        }
        return found;
    }

    /// <summary>For the log: which states came, and for how many flips they were matched.</summary>
    public string Describe(IReadOnlyList<(float Time, float X, float Z)> flips) {
        var found = Match(flips);
        string states = string.Join(", ", _seen.OrderBy(x => x.Key).Select(x => $"0x{x.Key:X} x{x.Value}"));
        return $"Trick floors: {flips.Count} flips, stepping on known for {found.Count(x => x.SteppedOn != null)}, set off for {found.Count(x => x.Triggered != null)}; states {states}";
    }
}
