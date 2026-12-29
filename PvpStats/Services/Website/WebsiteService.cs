using PvpStats.Types;
using PvpStats.Types.Match;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace PvpStats.Services.Website;

/// <summary>
/// Shares ranked matches with the website, once the player has said yes. What
/// was sent is marked on the match itself, so anything that fails is simply
/// still unsent, and goes with the next match or the next start.
/// </summary>
internal sealed class WebsiteService : IDisposable {
    /// <summary>Where the website is. While this is empty nothing about sharing is shown.</summary>
    private const string DefaultAddress = "https://ccstats.vercel.app";
    /// <summary>The first ranked season the website has.</summary>
    private const string FirstSeason = "20";

    private readonly Plugin _plugin;
    private readonly WebsiteClient? _client;
    private readonly Uri? _address;
    private readonly CancellationTokenSource _cancel = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    //refused by the website: not tried again until the next start
    private readonly HashSet<string> _refused = [];

    internal bool Available => _client != null;
    internal bool Busy => _lock.CurrentCount == 0;
    /// <summary>The last thing worth telling the player.</summary>
    internal string Status { get; private set; } = "";
    /// <summary>Matches that could be sent and were not.</summary>
    internal int Unsent { get; private set; }
    /// <summary>Everyone the ranked matches it takes were played on, with their page on the website once they are verified.</summary>
    internal IReadOnlyList<(PlayerAlias Alias, string? Page)> Characters { get; private set; } = [];
    /// <summary>What goes in a character's Lodestone profile. Null until the website has given it.</summary>
    internal string? Link { get; private set; }

    internal WebsiteService(Plugin plugin) {
        _plugin = plugin;
        var address = WebsiteClient.ParseAddress(plugin.Configuration.WebsiteAddress ?? DefaultAddress);
        if(address == null) return;
        _address = address;
        _client = new WebsiteClient(address);
    }

    public void Dispose() {
        _cancel.Cancel();
        _client?.Dispose();
    }

    /// <summary>Whether there is a question the player has not answered yet.</summary>
    internal bool HasQuestion => Available && (_plugin.Configuration.ShareMatchesCC == null
        || (_plugin.Configuration.ShareMatchesCC == true && (_plugin.Configuration.ShareDetailsCC == null
            || (_plugin.Configuration.ShareDetailsCC == true && _plugin.Configuration.ShareTimelineCC == null))));

    /// <summary>Turns sharing on from now on, or off. Matches from before stay until asked for.</summary>
    internal void SetSharing(bool share) {
        _plugin.Configuration.ShareMatchesCC = share;
        if(share) {
            _plugin.Configuration.ShareMatchesFrom ??= DateTime.UtcNow;
            _plugin.Configuration.ShareDetailsCC ??= true;
            _plugin.Configuration.ShareTimelineCC ??= true;
        }
        Save();
        SendNew();
    }

    /// <summary>Whether the Advanced columns and the 2D replay go along. Turning it on sends them for matches already sent.</summary>
    internal void SetDetails(bool share) {
        _plugin.Configuration.ShareDetailsCC = share;
        if(share) _plugin.Configuration.ShareTimelineCC ??= true;
        Save();
        if(share) SendAgain();
    }

    /// <summary>Whether the timeline, graphs and actions go along too. Turning it on sends them for matches already sent.</summary>
    internal void SetTimeline(bool share) {
        _plugin.Configuration.ShareTimelineCC = share;
        Save();
        if(share) SendAgain();
    }

    private void SendAgain() => Run(async client => {
        await Mark(x => x.IsShared, false);
        await Send(client);
    });

    internal void SendPast() {
        _plugin.Configuration.ShareMatchesFrom = DateTime.MinValue;
        Save();
        SendNew();
    }

    /// <summary>Sends what is waiting. If the player stopped sharing, only makes sure the website knows.</summary>
    internal void SendNew() {
        if(_plugin.Configuration.ShareMatchesCC == true) {
            Run(Send);
        } else if(_plugin.Configuration.WebsiteToken != null && _plugin.Configuration.WebsiteSharing != false) {
            Run(Load);
        }
    }

    /// <summary>Lets the website know when sharing was turned off, or on again.</summary>
    private async Task TellSharing(WebsiteClient client, string token) {
        var sharing = _plugin.Configuration.ShareMatchesCC == true;
        if((_plugin.Configuration.WebsiteSharing ?? true) == sharing) return;
        await client.SetSharing(token, sharing, _cancel.Token);
        _plugin.Configuration.WebsiteSharing = sharing;
        Save();
    }

    internal void Refresh() => Run(Load);

    /// <summary>Verifies a character and, once it is, sends what was played before that.</summary>
    internal void Check(PlayerAlias alias) => Run(async client => {
        Status = $"Checking {alias.Name}...";
        await client.CheckCharacter(await Token(client), alias.Name, alias.HomeWorld, _cancel.Token);
        if(_plugin.Configuration.ShareMatchesCC == true) {
            _plugin.Configuration.ShareMatchesFrom = DateTime.MinValue;
            Save();
        }
        await Send(client);
        Status = $"{alias.Name} is verified. You can remove the link from your profile.";
    });

    internal void DeleteData() => Run(async client => {
        _plugin.Configuration.ShareMatchesCC = false;
        if(_plugin.Configuration.WebsiteToken is { } token) await client.DeleteAccount(token, _cancel.Token);
        _plugin.Configuration.WebsiteToken = null;
        _plugin.Configuration.WebsiteSharing = null;
        _plugin.Configuration.ShareMatchesFrom = null;
        Link = null;
        Save();
        await Mark(x => x.IsShared, false);
        await Load(client);
        Status = "Your website data was deleted and sharing is off.";
    });

    private void Run(Func<WebsiteClient, Task> work) {
        if(_client is not { } client) return;
        Task.Run(async () => {
            try {
                await _lock.WaitAsync(_cancel.Token);
                try {
                    await work(client);
                } finally {
                    _lock.Release();
                }
            } catch(OperationCanceledException) {
                //the plugin is closing
            } catch(WebsiteException e) {
                _plugin.Log.Warning($"Website: {e.Message}");
                Status = e.Message;
                if(e.Status == HttpStatusCode.Unauthorized) {
                    //it no longer knows this install, so the next try starts anew
                    _plugin.Configuration.WebsiteToken = null;
                    _plugin.Configuration.WebsiteSharing = null;
                    Link = null;
                    Save();
                    await Mark(x => x.IsShared, false);
                }
            } catch(Exception e) {
                _plugin.Log.Error(e, "Website: failed.");
                Status = "Something went wrong. Check /xllog for details.";
            }
        });
    }

    private async Task Send(WebsiteClient client) {
        if(_plugin.Configuration.ShareMatchesCC != true) {
            await Load(client);
            return;
        }
        var from = _plugin.Configuration.ShareMatchesFrom ?? DateTime.UtcNow;
        var waiting = (await Matches()).Where(x => !x.IsShared && x.MatchEndTime >= from && !_refused.Contains(x.Id.ToString()))
            .OrderBy(x => x.MatchEndTime).ToList();
        if(waiting.Count > 0) {
            var token = await Token(client);
            //the website only takes matches of verified characters
            var verified = (await client.Account(token, _cancel.Token)).Characters;
            waiting = waiting.Where(x => verified.Any(y => x.LocalPlayer!.Equals($"{y.Name} {y.World}"))).ToList();
        }
        if(waiting.Count > 0) {
            var token = await Token(client);
            int sent = 0;
            foreach(var batch in waiting.Chunk(WebsiteClient.BatchSize)) {
                //turned off half way
                if(_plugin.Configuration.ShareMatchesCC != true) break;
                Status = $"Uploading {sent}/{waiting.Count}...";
                var content = await Contents(batch);
                List<WebsiteResult> results;
                for(int tries = 0; ; tries++) {
                    try {
                        results = await client.Upload(token, content, _cancel.Token);
                        break;
                    } catch(WebsiteException e) when(e.Status == HttpStatusCode.TooManyRequests && tries < 5) {
                        Status = $"Uploaded {sent}/{waiting.Count}. The website is busy, retrying in a minute.";
                        await Task.Delay(TimeSpan.FromMinutes(1), _cancel.Token);
                    }
                }
                foreach(var result in results.Where(x => x.Status == "rejected" && x.ClientId != null)) {
                    _refused.Add(result.ClientId!);
                    _plugin.Log.Warning($"Website: refused match {result.ClientId}: {result.Reason}");
                }
                var accepted = results.Where(x => x.Status is "created" or "duplicate").Select(x => x.ClientId).ToHashSet();
                await Mark(x => accepted.Contains(x.Id.ToString()), true);
                sent += accepted.Count;
            }
            Status = $"Uploaded {sent} {(sent == 1 ? "match" : "matches")}.";
        }
        await Load(client);
    }

    private async Task Load(WebsiteClient client) {
        var matches = await Matches();
        var played = matches.GroupBy(x => x.LocalPlayer!.FullName, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count()).Select(x => x.First().LocalPlayer!).ToList();
        Characters = played.Select(x => (x, (string?)null)).ToList();
        //whoever has not said yes is not known to the website at all
        if(_plugin.Configuration.ShareMatchesCC != true && _plugin.Configuration.WebsiteToken == null) return;
        var token = await Token(client);
        await TellSharing(client, token);
        var account = await client.Account(token, _cancel.Token);
        Link = new Uri(_address!, $"/v/{account.Code}").ToString();
        Characters = played.Select(x => (x, account.Characters.Where(y => x.Equals($"{y.Name} {y.World}"))
            .Select(y => new Uri(_address!, $"/players/{y.Id}").ToString()).FirstOrDefault())).ToList();
        Unsent = matches.Count(x => !x.IsShared && !_refused.Contains(x.Id.ToString())
            && account.Characters.Any(y => x.LocalPlayer!.Equals($"{y.Name} {y.World}")));
    }

    private async Task<string> Token(WebsiteClient client) {
        if(_plugin.Configuration.WebsiteToken is { } known) return known;
        var token = await client.Register(_cancel.Token);
        _plugin.Configuration.WebsiteToken = token;
        Save();
        return token;
    }

    /// <summary>What the website takes: ranked matches from its first season on, by the same dates as the season filter.</summary>
    private Task<List<CrystallineConflictMatch>> Matches() {
        var first = GamePeriod.Season.First(x => x.Name == FirstSeason).StartDate.ToUniversalTime();
        return _plugin.DataQueue.QueueDataOperation(() => _plugin.CCCache.Matches
            .Where(x => WebsiteMatch.IsShareable(x) && x.MatchEndTime!.Value.ToUniversalTime() >= first).ToList());
    }

    private Task<List<object>> Contents(CrystallineConflictMatch[] matches) =>
        _plugin.DataQueue.QueueDataOperation(() => matches.Select(x => {
            if(_plugin.Configuration.ShareDetailsCC == true) {
                try {
                    return WebsiteMatch.Create(x, _plugin.CCCache.GetTimeline(x), _plugin.Configuration.ShareTimelineCC == true);
                } catch(Exception e) {
                    //the scoreboard is still worth sending
                    _plugin.Log.Error(e, $"Website: could not read the details of match {x.Id}.");
                }
            }
            return WebsiteMatch.Create(x, null, false);
        }).ToList());

    //looks the matches up again, so nothing changed on them while they were being sent is lost
    private async Task Mark(Func<CrystallineConflictMatch, bool> which, bool shared) =>
        await await _plugin.DataQueue.QueueDataOperation(async () => {
            var matches = _plugin.CCCache.Matches.Where(which).ToList();
            if(matches.Count == 0) return;
            matches.ForEach(x => x.IsShared = shared);
            await _plugin.Storage.UpdateCCMatches(matches);
        });

    private void Save() => _plugin.DataQueue.QueueDataOperation(_plugin.Configuration.Save);
}
