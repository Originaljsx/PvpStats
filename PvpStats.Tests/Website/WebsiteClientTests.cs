using PvpStats.Services.Website;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace PvpStats.Tests.Website;

//runs WebsiteClient against a local HttpListener
public sealed class WebsiteClientTests : IDisposable {
    private readonly HttpListener _server = new();
    private readonly WebsiteClient _client;
    private readonly List<(string Method, string Path, string? Authorization, string Body)> _asked = [];

    public WebsiteClientTests() {
        using TcpListener free = new(IPAddress.Loopback, 0);
        free.Start();
        var address = $"http://localhost:{((IPEndPoint)free.LocalEndpoint).Port}/";
        free.Stop();
        _server.Prefixes.Add(address);
        _server.Start();
        _client = new(new Uri(address));
    }

    public void Dispose() {
        _client.Dispose();
        _server.Close();
    }

    private async Task<T> Answered<T>(Task<T> call, int status, string answer, string? location = null) {
        var context = await _server.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        using(StreamReader reader = new(context.Request.InputStream)) {
            _asked.Add((context.Request.HttpMethod, context.Request.Url!.AbsolutePath, context.Request.Headers["Authorization"], await reader.ReadToEndAsync()));
        }
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        if(location != null) context.Response.RedirectLocation = location;
        await context.Response.OutputStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(answer));
        context.Response.Close();
        return await call.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Uploads_matches_as_they_are_written() {
        var sample = WebsiteMatch.Create(SampleMatch.Create(), null, false);
        var results = await Answered(_client.Upload("secret", [sample], CancellationToken.None), 200,
            """{"results":[{"clientId":"a","status":"created"},{"clientId":"b","status":"rejected","reason":"map: unknown"}]}""");
        Assert.Equal([new("a", "created", null), new("b", "rejected", "map: unknown")], results);
        var (method, path, authorization, body) = Assert.Single(_asked);
        Assert.Equal(("POST", "/api/v1/matches", "Bearer secret"), (method, path, authorization));
        var match = Assert.Single(JsonDocument.Parse(body).RootElement.GetProperty("matches").EnumerateArray());
        //key casing is preserved
        Assert.Equal(100, match.GetProperty("progress").GetProperty("Astra").GetDouble());
        Assert.Equal(JsonSerializer.Serialize(sample), match.GetRawText());
    }

    [Fact]
    public async Task Uploads_ranks_before_older_matches() {
        async Task<bool> Upload() {
            await _client.UploadRanks("secret", [WebsiteMatch.RankBefore(SampleMatch.Create())!], CancellationToken.None);
            return true;
        }
        await Answered(Upload(), 200, """{"stored":1}""");
        var (method, path, authorization, body) = Assert.Single(_asked);
        Assert.Equal(("POST", "/api/v1/ranks", "Bearer secret"), (method, path, authorization));
        Assert.StartsWith("""{"matches":[{"map":"CloudNine",""", body);
    }

    [Fact]
    public async Task Registers_without_a_token() {
        Assert.Equal("new", await Answered(_client.Register(CancellationToken.None), 200, """{"token":"new"}"""));
        Assert.Equal(("POST", "/api/v1/register", null, "{}"), Assert.Single(_asked));
    }

    [Fact]
    public async Task Sends_the_pasted_Lodestone_link() {
        await Answered((Task<JsonElement>)_client.CheckCharacter("secret", "Aa Alpha", "Jenova", "https://na.finalfantasyxiv.com/lodestone/character/1/", CancellationToken.None), 200, "{}");
        Assert.Equal(("POST", "/api/v1/characters", "Bearer secret",
            """{"name":"Aa Alpha","world":"Jenova","link":"https://na.finalfantasyxiv.com/lodestone/character/1/"}"""), Assert.Single(_asked));
    }

    [Theory]
    [InlineData(429, """{"error":"Too many uploads."}""", "Too many uploads.")]
    [InlineData(502, "<html>", "Website error 502.")]
    [InlineData(200, "<html>", "Got an unexpected response from the website.")]
    public async Task Says_why_the_website_said_no(int status, string answer, string message) {
        var error = await Assert.ThrowsAsync<WebsiteException>(() => Answered(_client.Account("secret", CancellationToken.None), status, answer));
        Assert.Equal((message, (HttpStatusCode?)status), (error.Message, error.Status));
    }

    [Fact]
    public async Task Does_not_follow_the_website_elsewhere_with_the_token() {
        var error = await Assert.ThrowsAsync<WebsiteException>(() => Answered(_client.Account("secret", CancellationToken.None), 302, "", "/elsewhere"));
        Assert.Equal(HttpStatusCode.Redirect, error.Status);
        Assert.Single(_asked);
    }

    [Theory]
    [InlineData("https://ccstats.vercel.app", true)]
    [InlineData("http://localhost:3000", true)]
    [InlineData("http://ccstats.vercel.app", false)]
    [InlineData("ftp://ccstats.vercel.app", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Uses_only_safe_addresses(string? address, bool allowed) => Assert.Equal(allowed, WebsiteClient.ParseAddress(address) != null);
}
