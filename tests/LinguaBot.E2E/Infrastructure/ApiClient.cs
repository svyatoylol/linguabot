using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace LinguaBot.E2E.Infrastructure;

public sealed record ApiResponse(
    HttpStatusCode StatusCode,
    string Body,
    byte[] Bytes,
    string? ContentType,
    IReadOnlyList<string> SetCookieHeaders,
    long ElapsedMs)
{
    public bool IsSuccessStatusCode => (int)StatusCode is >= 200 and <= 299;

    public JsonElement Json
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Body))
                throw new InvalidOperationException($"Response body is empty (HTTP {(int)StatusCode}).");
            using var doc = JsonDocument.Parse(Body);
            return doc.RootElement.Clone();
        }
    }

    public bool TryGetJson(out JsonElement element)
    {
        element = default;
        if (string.IsNullOrWhiteSpace(Body)) return false;
        try
        {
            using var doc = JsonDocument.Parse(Body);
            element = doc.RootElement.Clone();
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class ApiClient : IDisposable
{
    private readonly SocketsHttpHandler _handler;
    private readonly HttpClient _http;
    public CookieContainer Cookies { get; }
    public Uri BaseUri { get; }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public ApiClient(string baseUrl, bool allowAutoRedirect = false)
    {
        BaseUri = new Uri(baseUrl.TrimEnd('/') + "/");
        Cookies = new CookieContainer();
        _handler = new SocketsHttpHandler
        {
            UseCookies = true,
            CookieContainer = Cookies,
            AllowAutoRedirect = allowAutoRedirect,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };
        _http = new HttpClient(_handler)
        {
            BaseAddress = BaseUri,
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public string? GetCookieValue(string name)
    {
        return Cookies.GetCookies(BaseUri)
            .Cast<Cookie>()
            .FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.Ordinal))
            ?.Value;
    }

    public void SetCookie(string name, string value)
    {
        Cookies.Add(BaseUri, new Cookie(name, value, "/"));
    }

    public Task<ApiResponse> GetAsync(string path, IDictionary<string, string>? headers = null)
        => SendAsync(HttpMethod.Get, path, null, headers);

    public Task<ApiResponse> PostJsonAsync(string path, object? body = null, IDictionary<string, string>? headers = null)
        => SendJsonAsync(HttpMethod.Post, path, body, headers);

    public Task<ApiResponse> PatchJsonAsync(string path, object? body = null, IDictionary<string, string>? headers = null)
        => SendJsonAsync(HttpMethod.Patch, path, body, headers);

    public Task<ApiResponse> DeleteAsync(string path, IDictionary<string, string>? headers = null)
        => SendAsync(HttpMethod.Delete, path, null, headers);

    public async Task<ApiResponse> PostMultipartAsync(
        string path,
        string fieldName,
        string fileName,
        byte[] fileBytes,
        string contentType = "audio/webm")
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, fieldName, fileName);
        return await SendAsync(HttpMethod.Post, path, form, null);
    }

    private Task<ApiResponse> SendJsonAsync(
        HttpMethod method,
        string path,
        object? body,
        IDictionary<string, string>? headers)
    {
        var json = body is null ? "{}" : JsonSerializer.Serialize(body, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        return SendAsync(method, path, content, headers);
    }

    public async Task<ApiResponse> SendAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        IDictionary<string, string>? headers)
    {
        using var req = new HttpRequestMessage(method, path.TrimStart('/'));
        if (content != null) req.Content = content;
        if (headers != null)
        {
            foreach (var kv in headers)
            {
                req.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            }
        }

        var sw = Stopwatch.StartNew();
        using var resp = await _http.SendAsync(req);
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        sw.Stop();

        var setCookies = resp.Headers.TryGetValues("Set-Cookie", out var scVals)
            ? scVals.ToList()
            : new List<string>();
        var bodyStr = Encoding.UTF8.GetString(bytes);
        var ctype = resp.Content.Headers.ContentType?.ToString();

        return new ApiResponse(resp.StatusCode, bodyStr, bytes, ctype, setCookies, sw.ElapsedMilliseconds);
    }

    public async Task<ClientWebSocket> ConnectWebSocketAsync(string relativeWsPath, CancellationToken ct = default)
    {
        var wsUriBuilder = new UriBuilder(BaseUri)
        {
            Scheme = BaseUri.Scheme == "https" ? "wss" : "ws"
        };
        var baseStr = wsUriBuilder.Uri.ToString().TrimEnd('/');
        var fullUri = new Uri($"{baseStr}/{relativeWsPath.TrimStart('/')}");

        var ws = new ClientWebSocket();
        ws.Options.Cookies = Cookies;
        await ws.ConnectAsync(fullUri, ct);
        return ws;
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
    }
}
