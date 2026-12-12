using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace LinguaBot.E2E.Infrastructure;

public sealed class EdgeBrowserProbe : IAsyncDisposable
{
    private Process? _process;
    private ClientWebSocket? _ws;
    private CancellationTokenSource? _recvCts;
    private Task? _recvTask;
    private string _userDataDir = string.Empty;
    private int _nextId;
    private bool _isOffline;

    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly List<string> _uncaughtErrors = new();
    private readonly object _errLock = new();
    private TaskCompletionSource<bool>? _loadTcs;

    private EdgeBrowserProbe() { }

    public static async Task<EdgeBrowserProbe> LaunchAsync()
    {
        var probe = new EdgeBrowserProbe();
        await probe.StartAsync();
        return probe;
    }

    private static string FindEdgePath()
    {
        var candidates = new[]
        {
            @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files\Microsoft\Edge\Application\msedge.exe"
        };
        foreach (var path in candidates)
        {
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("Microsoft Edge (msedge.exe) not found on host.");
    }

    private async Task StartAsync()
    {
        var edgePath = FindEdgePath();
        _userDataDir = Path.Combine(Path.GetTempPath(), $"linguabot_edge_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_userDataDir);

        var args = string.Join(" ", new[]
        {
            "--headless=new",
            "--disable-gpu",
            "--remote-debugging-port=0",
            $"--user-data-dir=\"{_userDataDir}\"",
            "--no-first-run",
            "--no-default-browser-check",
            "--disable-extensions",
            "--disable-background-networking",
            "--mute-audio",
            "\"about:blank\""
        });

        var psi = new ProcessStartInfo
        {
            FileName = edgePath,
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        _process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch msedge.exe.");

        var activePortFile = Path.Combine(_userDataDir, "DevToolsActivePort");
        var deadline = DateTime.UtcNow.AddSeconds(15);
        int port = 0;

        while (DateTime.UtcNow < deadline)
        {
            if (_process.HasExited)
            {
                throw new InvalidOperationException($"Edge exited prematurely with code {_process.ExitCode}.");
            }

            if (File.Exists(activePortFile))
            {
                try
                {
                    var lines = await File.ReadAllLinesAsync(activePortFile);
                    if (lines.Length >= 1 && int.TryParse(lines[0].Trim(), out int parsedPort) && parsedPort > 0)
                    {
                        port = parsedPort;
                        break;
                    }
                }
                catch
                {
                    // File might still be written
                }
            }
            await Task.Delay(50);
        }

        if (port == 0)
        {
            throw new TimeoutException("Edge did not write DevToolsActivePort within 15s.");
        }

        string? pageWsUrl = null;
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) })
        {
            var listDeadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < listDeadline)
            {
                try
                {
                    var json = await http.GetStringAsync($"http://127.0.0.1:{port}/json/list");
                    using var doc = JsonDocument.Parse(json);
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        if (item.TryGetProperty("type", out var t) && t.GetString() == "page" &&
                            item.TryGetProperty("webSocketDebuggerUrl", out var wsProp))
                        {
                            pageWsUrl = wsProp.GetString();
                            break;
                        }
                    }
                    if (!string.IsNullOrEmpty(pageWsUrl)) break;
                }
                catch
                {
                    // Retry
                }
                await Task.Delay(50);
            }
        }

        if (string.IsNullOrEmpty(pageWsUrl))
        {
            throw new InvalidOperationException($"Could not discover Edge page target on port {port}.");
        }

        _ws = new ClientWebSocket();
        await _ws.ConnectAsync(new Uri(pageWsUrl), CancellationToken.None);

        _recvCts = new CancellationTokenSource();
        _recvTask = Task.Run(() => ReceiveLoopAsync(_recvCts.Token));

        await SendCommandAsync("Page.enable");
        await SendCommandAsync("Runtime.enable");
        await SendCommandAsync("Log.enable");
        await SendCommandAsync("Network.enable");
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (_ws != null && _ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult res;
                do
                {
                    res = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (res.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buffer, 0, res.Count);
                } while (!res.EndOfMessage);

                var msg = Encoding.UTF8.GetString(ms.ToArray());
                using var doc = JsonDocument.Parse(msg);
                var root = doc.RootElement;

                if (root.TryGetProperty("id", out var idProp) && idProp.TryGetInt32(out int id))
                {
                    if (_pending.TryRemove(id, out var tcs))
                    {
                        if (root.TryGetProperty("error", out var errProp))
                        {
                            tcs.TrySetException(new InvalidOperationException($"CDP error: {errProp}"));
                        }
                        else if (root.TryGetProperty("result", out var resProp))
                        {
                            tcs.TrySetResult(resProp.Clone());
                        }
                        else
                        {
                            tcs.TrySetResult(default);
                        }
                    }
                }
                else if (root.TryGetProperty("method", out var methodProp))
                {
                    var method = methodProp.GetString();
                    if (method == "Page.loadEventFired")
                    {
                        _loadTcs?.TrySetResult(true);
                    }
                    else if (method == "Runtime.exceptionThrown" &&
                             root.TryGetProperty("params", out var p))
                    {
                        var text = p.ToString();
                        lock (_errLock) _uncaughtErrors.Add($"Runtime.exceptionThrown: {text}");
                    }
                    else if (method == "Log.entryAdded" &&
                             root.TryGetProperty("params", out var lp) &&
                             lp.TryGetProperty("entry", out var entry) &&
                             entry.TryGetProperty("level", out var lvl) &&
                             lvl.GetString() == "error")
                    {
                        var text = entry.TryGetProperty("text", out var txt) ? txt.GetString() ?? "" : "";
                        var source = entry.TryGetProperty("source", out var src) ? src.GetString() ?? "" : "";
                        var url = entry.TryGetProperty("url", out var urlProp) ? urlProp.GetString() ?? "" : "";
                        // Suppress expected offline network disconnect logs when probe intentionally sets offline mode
                        if (_isOffline && (source == "network" || text.Contains("ERR_INTERNET_DISCONNECTED", StringComparison.OrdinalIgnoreCase) || text.Contains("Failed to load resource", StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }
                        // Ignore benign browser favicon.ico 404 noise if no favicon is served
                        if (url.EndsWith("/favicon.ico", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        lock (_errLock) _uncaughtErrors.Add($"Log.error ({source}) [{url}]: {text}");
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            foreach (var kv in _pending)
            {
                kv.Value.TrySetException(ex);
            }
        }
    }

    public async Task<JsonElement> SendCommandAsync(string method, object? parameters = null, int timeoutMs = 15000)
    {
        if (_ws == null || _ws.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("CDP WebSocket is not open.");
        }

        int id = Interlocked.Increment(ref _nextId);
        var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        var payload = parameters is null
            ? JsonSerializer.Serialize(new { id, method })
            : JsonSerializer.Serialize(new { id, method, @params = parameters });

        var bytes = Encoding.UTF8.GetBytes(payload);
        await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);

        using var cts = new CancellationTokenSource(timeoutMs);
        using var reg = cts.Token.Register(() => tcs.TrySetCanceled());
        return await tcs.Task;
    }

    public async Task NavigateAndWaitAsync(string url, int timeoutMs = 25000)
    {
        _loadTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await SendCommandAsync("Page.navigate", new { url }, timeoutMs);
        await _loadTcs.Task.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));
        await WaitForConditionAsync("document.readyState === 'complete'", timeoutMs);
        await Task.Delay(250);
    }

    public async Task ReloadAsync(int timeoutMs = 25000)
    {
        _loadTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await SendCommandAsync("Page.reload", new { ignoreCache = false }, timeoutMs);
        await _loadTcs.Task.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));
        await WaitForConditionAsync("document.readyState === 'complete'", timeoutMs);
        await Task.Delay(250);
    }

    public async Task<T> EvaluateAsync<T>(string jsExpression, int timeoutMs = 15000)
    {
        var result = await SendCommandAsync("Runtime.evaluate", new
        {
            expression = jsExpression,
            returnByValue = true,
            awaitPromise = true
        }, timeoutMs);

        if (result.TryGetProperty("exceptionDetails", out var ex))
        {
            throw new InvalidOperationException($"JS evaluation exception for '{jsExpression}': {ex}");
        }

        if (!result.TryGetProperty("result", out var resObj))
        {
            return default!;
        }

        if (!resObj.TryGetProperty("value", out var valProp) || valProp.ValueKind == JsonValueKind.Null || valProp.ValueKind == JsonValueKind.Undefined)
        {
            return default!;
        }

        if (typeof(T) == typeof(JsonElement))
        {
            return (T)(object)valProp.Clone();
        }

        return JsonSerializer.Deserialize<T>(valProp.GetRawText(), ApiClient.JsonOptions)!;
    }

    public async Task EvaluateVoidAsync(string jsExpression, int timeoutMs = 15000)
    {
        var result = await SendCommandAsync("Runtime.evaluate", new
        {
            expression = jsExpression,
            returnByValue = false,
            awaitPromise = true
        }, timeoutMs);

        if (result.TryGetProperty("exceptionDetails", out var ex))
        {
            throw new InvalidOperationException($"JS evaluation exception for '{jsExpression}': {ex}");
        }
    }

    public async Task WaitForConditionAsync(string jsBooleanExpression, int timeoutMs = 10000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (await EvaluateAsync<bool>($"Boolean({jsBooleanExpression})"))
                {
                    return;
                }
            }
            catch
            {
                // Might be mid-navigation
            }
            await Task.Delay(80);
        }
        throw new TimeoutException($"Timed out waiting for JS condition: {jsBooleanExpression}");
    }

    public Task WaitForSelectorAsync(string selector, int timeoutMs = 10000, bool requireVisible = false)
    {
        var escaped = JsonSerializer.Serialize(selector);
        var expr = requireVisible
            ? $"(() => {{ const el = document.querySelector({escaped}); return !!el && !el.hidden && el.offsetParent !== null; }})()"
            : $"Boolean(document.querySelector({escaped}))";
        return WaitForConditionAsync(expr, timeoutMs);
    }

    public async Task ClickAsync(string selector, int timeoutMs = 10000)
    {
        await WaitForSelectorAsync(selector, timeoutMs);
        var escaped = JsonSerializer.Serialize(selector);
        await EvaluateVoidAsync($"(() => {{ const el = document.querySelector({escaped}); if (!el) throw new Error('Missing: ' + {escaped}); el.click(); }})()");
    }

    public async Task FillAsync(string selector, string value, int timeoutMs = 10000)
    {
        await WaitForSelectorAsync(selector, timeoutMs);
        var escapedSel = JsonSerializer.Serialize(selector);
        var escapedVal = JsonSerializer.Serialize(value);
        await EvaluateVoidAsync($@"(() => {{
            const el = document.querySelector({escapedSel});
            if (!el) throw new Error('Missing: ' + {escapedSel});
            el.focus();
            el.value = {escapedVal};
            el.dispatchEvent(new Event('input', {{ bubbles: true }}));
            el.dispatchEvent(new Event('change', {{ bubbles: true }}));
        }})()");
    }

    public async Task SetOfflineAsync(bool offline)
    {
        _isOffline = offline;
        await SendCommandAsync("Network.emulateNetworkConditions", new
        {
            offline,
            latency = 0,
            downloadThroughput = offline ? 0 : -1,
            uploadThroughput = offline ? 0 : -1
        });
        await Task.Delay(150);
    }

    public async Task SetColorSchemeAsync(string scheme)
    {
        await SendCommandAsync("Emulation.setEmulatedMedia", new
        {
            media = "",
            features = new[]
            {
                new { name = "prefers-color-scheme", value = scheme }
            }
        });
        await Task.Delay(150);
    }

    public async Task GrantNotificationsPermissionAsync(string origin)
    {
        try
        {
            await SendCommandAsync("Browser.grantPermissions", new
            {
                origin,
                permissions = new[] { "notifications" }
            });
        }
        catch
        {
            // Ignore if page target doesn't support Browser domain directly
        }
    }

    public IReadOnlyList<string> GetUncaughtErrors()
    {
        lock (_errLock)
        {
            return _uncaughtErrors.ToList();
        }
    }

    public void ClearUncaughtErrors()
    {
        lock (_errLock)
        {
            _uncaughtErrors.Clear();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            _recvCts?.Cancel();
            if (_ws != null && _ws.State == WebSocketState.Open)
            {
                await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None)
                    .WaitAsync(TimeSpan.FromSeconds(2));
            }
        }
        catch { }
        finally
        {
            _ws?.Dispose();
            _recvCts?.Dispose();
        }

        if (_recvTask != null)
        {
            try { await _recvTask.WaitAsync(TimeSpan.FromSeconds(1)); } catch { }
        }

        if (_process != null)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                    await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
                }
            }
            catch { }
            finally
            {
                _process.Dispose();
                _process = null;
            }
        }

        if (!string.IsNullOrEmpty(_userDataDir) && Directory.Exists(_userDataDir))
        {
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    Directory.Delete(_userDataDir, recursive: true);
                    break;
                }
                catch
                {
                    await Task.Delay(150);
                }
            }
        }
    }
}
