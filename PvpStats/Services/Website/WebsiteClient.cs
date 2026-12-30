using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PvpStats.Services.Website;

//error message from the website, safe to show to the user
public class WebsiteException(HttpStatusCode? status, string message) : Exception(message) {
    public HttpStatusCode? Status { get; } = status;
}

public record WebsiteCharacter(string Name, string World, string Id);
public record WebsiteAccount(string Code, List<WebsiteCharacter> Characters);
public record WebsiteResult(string? ClientId, string Status, string? Reason);

public sealed class WebsiteClient : IDisposable {
    //matches per request. the website allows 50, but replays make them large
    public const int BatchSize = 20;
    //the website allows 1000
    public const int RankBatchSize = 500;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    //the web defaults would camelCase dictionary keys
    private static readonly JsonSerializerOptions AsWritten = new();
    private readonly HttpClient _http;

    public WebsiteClient(Uri address) {
        //don't send the token to another host
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(60),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PvpStatsPlus");
    }

    //https only, except localhost for testing
    public static Uri? ParseAddress(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ? uri : null;

    public async Task<string> Register(CancellationToken cancel) =>
        (await Send<TokenAnswer>(HttpMethod.Post, "/api/v1/register", null, new { }, cancel)).Token;

    public async Task<List<WebsiteResult>> Upload(string token, IEnumerable<object> matches, CancellationToken cancel) =>
        (await Send<UploadAnswer>(HttpMethod.Post, "/api/v1/matches", token, new { matches = matches.ToArray() }, cancel)).Results;

    //ranks before matches that were already uploaded
    public async Task UploadRanks(string token, IEnumerable<object> matches, CancellationToken cancel) {
        using var response = await Request(HttpMethod.Post, "/api/v1/ranks", token, new { matches = matches.ToArray() }, cancel);
    }

    public Task<WebsiteAccount> Account(string token, CancellationToken cancel) =>
        Send<WebsiteAccount>(HttpMethod.Get, "/api/v1/me", token, null, cancel);

    //link to the character's Lodestone page, for characters hidden from its search
    public Task CheckCharacter(string token, string name, string world, string? link, CancellationToken cancel) =>
        Send<JsonElement>(HttpMethod.Post, "/api/v1/characters", token, new { name, world, link }, cancel);

    //doesn't affect matches already sent
    public async Task SetSharing(string token, bool sharing, CancellationToken cancel) {
        using var response = await Request(HttpMethod.Put, "/api/v1/me", token, new { sharing }, cancel);
    }

    public async Task DeleteAccount(string token, CancellationToken cancel) {
        using var response = await Request(HttpMethod.Delete, "/api/v1/me", token, null, cancel);
    }

    private async Task<T> Send<T>(HttpMethod method, string path, string? token, object? body, CancellationToken cancel) {
        using var response = await Request(method, path, token, body, cancel);
        try {
            return await response.Content.ReadFromJsonAsync<T>(Json, cancel) ?? throw new JsonException();
        } catch(JsonException) {
            throw new WebsiteException(response.StatusCode, "Got an unexpected response from the website.");
        }
    }

    private async Task<HttpResponseMessage> Request(HttpMethod method, string path, string? token, object? body, CancellationToken cancel) {
        using var request = new HttpRequestMessage(method, path);
        if(token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if(body != null) request.Content = JsonContent.Create(body, body.GetType(), options: AsWritten);
        HttpResponseMessage response;
        try {
            response = await _http.SendAsync(request, cancel);
        } catch(Exception e) when(e is HttpRequestException || (e is TaskCanceledException && !cancel.IsCancellationRequested)) {
            throw new WebsiteException(null, "Couldn't reach the website.");
        }
        if(response.IsSuccessStatusCode) return response;
        using(response) {
            string? reason = null;
            try {
                reason = (await response.Content.ReadFromJsonAsync<ErrorAnswer>(Json, cancel))?.Error;
            } catch(Exception e) when(e is JsonException or NotSupportedException) {
                //not a JSON error from the website, use the status code
            }
            throw new WebsiteException(response.StatusCode, reason ?? $"Website error {(int)response.StatusCode}.");
        }
    }

    public void Dispose() => _http.Dispose();

    private record TokenAnswer(string Token);
    private record UploadAnswer(List<WebsiteResult> Results);
    private record ErrorAnswer(string? Error);
}
