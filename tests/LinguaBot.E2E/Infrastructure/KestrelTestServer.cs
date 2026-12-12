using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace LinguaBot.E2E.Infrastructure;

public sealed class KestrelTestServer : IAsyncLifetime
{
    private Process? _process;
    private readonly List<string> _stdout = new();
    private readonly List<string> _stderr = new();
    private readonly object _logLock = new();

    public string EnvironmentName { get; }
    public int Port { get; private set; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";
    public string TempDir { get; private set; } = string.Empty;
    public string StorePath { get; private set; } = string.Empty;
    public string RepoRoot { get; private set; } = string.Empty;
    public string AppDir { get; private set; } = string.Empty;

    public KestrelTestServer() : this("Production")
    {
    }

    private KestrelTestServer(string environmentName)
    {
        EnvironmentName = string.IsNullOrWhiteSpace(environmentName) ? "Production" : environmentName;
    }

    public static async Task<KestrelTestServer> CreateStartedAsync(string environmentName = "Production")
    {
        var server = new KestrelTestServer(environmentName);
        await server.InitializeAsync();
        return server;
    }

    public async Task InitializeAsync()
    {
        RepoRoot = FindRepoRoot();
        AppDir = Path.Combine(RepoRoot, "WebApplication1", "WebApplication1");
        var appDll = Path.Combine(AppDir, "bin", "Debug", "net8.0", "WebApplication1.dll");
        if (!File.Exists(appDll))
        {
            var releaseDll = Path.Combine(AppDir, "bin", "Release", "net8.0", "WebApplication1.dll");
            if (File.Exists(releaseDll))
            {
                appDll = releaseDll;
            }
            else
            {
                throw new FileNotFoundException(
                    $"WebApplication1.dll not found at '{appDll}'. Build WebApplication1 first or run run_e2e.ps1 -BuildApp.");
            }
        }

        Port = GetFreeLoopbackPort();
        TempDir = Path.Combine(Path.GetTempPath(), $"linguabot_e2e_{Guid.NewGuid():N}");
        Directory.CreateDirectory(TempDir);
        StorePath = Path.Combine(TempDir, "e2e_store.json");

        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"\"{appDll}\" --urls \"{BaseUrl}\"",
            WorkingDirectory = AppDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        psi.Environment["Storage__Path"] = StorePath;
        psi.Environment["ConnectionStrings__DefaultConnection"] =
            "Host=127.0.0.1;Port=59999;Database=e2e_disabled;Username=e2e;Password=e2e;Timeout=1;Command Timeout=1";
        psi.Environment["Ai__Provider"] = "offline";
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = EnvironmentName;
        psi.Environment["Gemini__ApiKey"] = "";
        psi.Environment["Groq__ApiKey"] = "";
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        _process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (_logLock) _stdout.Add(e.Data);
            }
        };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (_logLock) _stderr.Add(e.Data);
            }
        };

        if (!_process.Start())
        {
            throw new InvalidOperationException("Failed to start Kestrel child process.");
        }

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        await WaitForHealthAsync(TimeSpan.FromSeconds(20));
    }

    private async Task WaitForHealthAsync(TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (_process != null && _process.HasExited)
            {
                throw new InvalidOperationException(
                    $"Kestrel exited prematurely with code {_process.ExitCode}.\nLogs:\n{GetCombinedLogs()}");
            }

            try
            {
                using var resp = await http.GetAsync($"{BaseUrl}/api/health");
                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    return;
                }
            }
            catch
            {
                // Still starting up
            }

            await Task.Delay(100);
        }

        throw new TimeoutException(
            $"Kestrel did not respond HTTP 200 on {BaseUrl}/api/health within {timeout.TotalSeconds}s.\nLogs:\n{GetCombinedLogs()}");
    }

    public ApiClient CreateApiClient(bool allowAutoRedirect = false)
    {
        return new ApiClient(BaseUrl, allowAutoRedirect);
    }

    public string GetCombinedLogs()
    {
        lock (_logLock)
        {
            return string.Join(Environment.NewLine,
                _stdout.Select(l => "[OUT] " + l).Concat(_stderr.Select(l => "[ERR] " + l)));
        }
    }

    public bool HasPostgres42703Error()
    {
        return GetCombinedLogs().Contains("42703", StringComparison.OrdinalIgnoreCase);
    }

    private static int GetFreeLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "WebApplication1", "WebApplication1", "WebApplication1.csproj");
            if (File.Exists(candidate))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException(
            $"Could not locate repository root containing WebApplication1/WebApplication1/WebApplication1.csproj starting from '{AppContext.BaseDirectory}'.");
    }

    public async Task DisposeAsync()
    {
        if (_process != null)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                    await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                }
            }
            catch
            {
                // Best effort cleanup
            }
            finally
            {
                _process.Dispose();
                _process = null;
            }
        }

        if (!string.IsNullOrEmpty(TempDir) && Directory.Exists(TempDir))
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    Directory.Delete(TempDir, recursive: true);
                    break;
                }
                catch
                {
                    await Task.Delay(100);
                }
            }
        }
    }
}
