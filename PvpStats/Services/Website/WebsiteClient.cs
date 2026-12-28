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

/// <summary>What the website said no with, in words that can be shown as they are.</summary>
public class WebsiteException(HttpStatusCode? status, string message) : Exception(message) {
    public HttpStatusCode? Status { get; } = status;
}

public record WebsiteCharacter(string Name, string World, string Id);
public record WebsiteAccount(string Code, List<WebsiteCharacter> Characters);
public record WebsiteResult(string? ClientId, string Status, string? Reason);

/// <summary>The calls the website takes. Knows nothing of the game or the plugin.</summary>
public sealed class WebsiteClient : IDisposable {
    /// <summary>Matches sent at once. The website takes 50, but with their replays that is a lot to send.</summary>
    public const int BatchSize = 20;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    //names are sent as they are written: the web defaults would turn Astra into astra
    private static readonly JsonSerializerOptions AsWritten = new();
    private readonly HttpClient _http;

    public WebsiteClient(Uri address) {
        //a redirect could carry the token to another site
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(60),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PvpStatsPlus");
    }

    /// <summary>The address if it is one that may be used: https, or this PC for testing.</summary>
    public static Uri? ParseAddress(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ? uri : null;

    public async Task<string> Register(CancellationToken cancel) =>
        (await Send<TokenAnswer>(HttpMethod.Post, "/api/v1/register", null, new { }, cancel)).Token;

    public async Task<List<WebsiteResult>> Upload(string token, IEnumerable<object> matches, CancellationToken cancel) =>
        (await Send<UploadAnswer>(HttpMethod.Post, "/api/v1/matches", token, new { matches = matches.ToArray() }, cancel)).Results;

    public Task<WebsiteAccount> Account(string token, CancellationToken cancel) =>
        Send<WebsiteAccount>(HttpMethod.Get, "/api/v1/me", token, null, cancel);

    public Task CheckCharacter(string token, string name, string world, CancellationToken cancel) =>
        Send<JsonElement>(HttpMethod.Post, "/api/v1/characters", token, new { name, world }, cancel);

    /// <summary>Tells it whether sharing is on. Changes nothing about what was already sent.</summary>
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
                //not from the website itself, so there is only the status
            }
            throw new WebsiteException(response.StatusCode, reason ?? $"Website error {(int)response.StatusCode}.");
        }
    }

    public void Dispose() => _http.Dispose();

    private record TokenAnswer(string Token);
    private record UploadAnswer(List<WebsiteResult> Results);
    private record ErrorAnswer(string? Error);
}
