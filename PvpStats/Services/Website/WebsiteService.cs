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

//uploads ranked matches if the player opted in
//sent matches are flagged in the database, so failed ones are retried after the next match or on startup
internal sealed class WebsiteService : IDisposable {
    //sharing is hidden in the UI if this is empty
    private const string DefaultAddress = "https://ccstats.vercel.app";
    private const string FirstSeason = "12";

    private readonly Plugin _plugin;
    private readonly WebsiteClient? _client;
    private readonly Uri? _address;
    private readonly CancellationTokenSource _cancel = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    //rejected by the website, don't retry until restart
    private readonly HashSet<string> _refused = [];

    internal bool Available => _client != null;
    internal bool Busy => _lock.CurrentCount == 0;
    //shown in the settings
    internal string Status { get; private set; } = "";
    internal int Unsent { get; private set; }
    //the logged in character and any with ranked matches. Page is null until verified
    internal IReadOnlyList<(PlayerAlias Alias, string? Page)> Characters { get; private set; } = [];
    //the last checked character, if the Lodestone search didn't have it
    internal PlayerAlias? NotFound { get; private set; }
    //goes in the character's Lodestone profile. null until the website sends it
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

    internal bool HasQuestion => Available && (_plugin.Configuration.ShareMatchesCC == null
        || (_plugin.Configuration.ShareMatchesCC == true && (_plugin.Configuration.ShareDetailsCC == null
            || (_plugin.Configuration.ShareDetailsCC == true && _plugin.Configuration.ShareTimelineCC == null))));

    //only affects new matches, older ones are sent on request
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

    //Advanced columns and 2D replay. turning it on resends matches that were already uploaded
    internal void SetDetails(bool share) {
        _plugin.Configuration.ShareDetailsCC = share;
        if(share) _plugin.Configuration.ShareTimelineCC ??= true;
        Save();
        if(share) SendAgain();
    }

    //timeline, graphs and actions. turning it on resends matches that were already uploaded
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

    //if sharing is off, only tells the website that
    internal void SendNew() {
        if(_plugin.Configuration.ShareMatchesCC == true) {
            Run(Send);
        } else if(_plugin.Configuration.WebsiteToken != null && _plugin.Configuration.WebsiteSharing != false) {
            Run(Load);
        }
    }

    private async Task TellSharing(WebsiteClient client, string token) {
        var sharing = _plugin.Configuration.ShareMatchesCC == true;
        if((_plugin.Configuration.WebsiteSharing ?? true) == sharing) return;
        await client.SetSharing(token, sharing, _cancel.Token);
        _plugin.Configuration.WebsiteSharing = sharing;
        Save();
    }

    internal void Refresh() => Run(Load);

    //also sends the character's older matches once verified
    internal void Check(PlayerAlias alias, string? link = null) => Run(async client => {
        Status = $"Checking {alias.Name}...";
        try {
            await client.CheckCharacter(await Token(client), alias.Name, alias.HomeWorld, link, _cancel.Token);
            NotFound = null;
        } catch(WebsiteException e) when(e.Status == HttpStatusCode.NotFound) {
            NotFound = alias;
            throw;
        }
        if(_plugin.Configuration.ShareMatchesCC == true) {
            _plugin.Configuration.ShareMatchesFrom = DateTime.MinValue;
            Save();
            //matches sent before the character was verified aren't on the website
            await Mark(x => x.IsShared && alias.Equals(x.LocalPlayer), false);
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
                //plugin is unloading
            } catch(WebsiteException e) {
                _plugin.Log.Warning($"Website: {e.Message}");
                Status = e.Message;
                if(e.Status == HttpStatusCode.Unauthorized) {
                    //token is no longer valid, get a new one next time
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
            //the website rejects matches from unverified characters
            var verified = (await client.Account(token, _cancel.Token)).Characters;
            waiting = waiting.Where(x => verified.Any(y => x.LocalPlayer!.Equals($"{y.Name} {y.World}"))).ToList();
        }
        if(waiting.Count > 0) {
            var token = await Token(client);
            int sent = 0, refused = 0;
            string? reason = null;
            foreach(var batch in waiting.Chunk(WebsiteClient.BatchSize)) {
                //sharing was turned off in the meantime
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
                    refused++;
                    reason ??= result.Reason;
                    _plugin.Log.Warning($"Website: refused match {result.ClientId}: {result.Reason}");
                }
                var accepted = results.Where(x => x.Status is "created" or "duplicate").Select(x => x.ClientId).ToHashSet();
                await Mark(x => accepted.Contains(x.Id.ToString()), true);
                sent += accepted.Count;
            }
            Status = $"Uploaded {sent} {(sent == 1 ? "match" : "matches")}.";
            if(refused > 0) Status += $" The website refused {refused} ({reason}).";
        }
        await SendRanksBefore(client);
        await Load(client);
    }

    //once per install, for matches uploaded by older versions. if it fails, it's tried again after the next match
    private async Task SendRanksBefore(WebsiteClient client) {
        if(_plugin.Configuration.RanksBeforeSent || _plugin.Configuration.WebsiteToken is not { } token) return;
        var matches = (await Matches()).Where(x => x.IsShared).Select(WebsiteMatch.RankBefore).OfType<object>().ToList();
        try {
            foreach(var batch in matches.Chunk(WebsiteClient.RankBatchSize)) {
                if(_plugin.Configuration.ShareMatchesCC != true) return;
                await client.UploadRanks(token, batch, _cancel.Token);
            }
        } catch(WebsiteException e) when(e.Status != HttpStatusCode.Unauthorized) {
            _plugin.Log.Warning($"Website: couldn't send the ranks before older matches: {e.Message}");
            return;
        }
        _plugin.Configuration.RanksBeforeSent = true;
        Save();
    }

    private async Task Load(WebsiteClient client) {
        var matches = await Matches();
        var played = matches.GroupBy(x => x.LocalPlayer!.FullName, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count()).Select(x => x.First().LocalPlayer!).ToList();
        //no matches here yet after a name change or on a new computer
        if(_plugin.GameState.CurrentPlayer is { } current && !played.Any(x => x.Equals(current))) played.Insert(0, current);
        Characters = played.Select(x => (x, (string?)null)).ToList();
        //never opted in, so there's nothing to tell the website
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

    //ranked matches since FirstSeason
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
                    //send the scoreboard anyway
                    _plugin.Log.Error(e, $"Website: could not read the details of match {x.Id}.");
                }
            }
            return WebsiteMatch.Create(x, null, false);
        }).ToList());

    //reload the matches so changes made during the upload aren't overwritten
    private async Task Mark(Func<CrystallineConflictMatch, bool> which, bool shared) =>
        await await _plugin.DataQueue.QueueDataOperation(async () => {
            var matches = _plugin.CCCache.Matches.Where(which).ToList();
            if(matches.Count == 0) return;
            matches.ForEach(x => x.IsShared = shared);
            await _plugin.Storage.UpdateCCMatches(matches);
        });

    private void Save() => _plugin.DataQueue.QueueDataOperation(_plugin.Configuration.Save);
}
