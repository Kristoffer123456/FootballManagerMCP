using System.Diagnostics;
using System.Net.NetworkInformation;
using BepInEx.Logging;

namespace FootballManager.Plugin;

// Starts the MCPFM API with the game, so the tools work without starting it by hand. It is started only when a command is
// set in the config and nothing already listens on its port (the user's own API, or one in Docker, is left alone), and
// stopped with the game: an API left running would keep answering with the code it started with.
internal sealed class ApiLauncher(string command, string arguments, string workingDirectory, int port, string logFile, ManualLogSource log)
    : IDisposable
{
    private readonly object _logLock = new();
    private Process? _process;
    private StreamWriter? _log;

    public void Start()
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        if (IsListening(port))
        {
            log.LogInfo($"Something already listens on port {port}: the MCPFM API isn't started.");
            return;
        }

        try
        {
            _log = new StreamWriter(logFile, append: false) { AutoFlush = true };
            var start = new ProcessStartInfo(command, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? Environment.CurrentDirectory : workingDirectory
            };

            _process = Process.Start(start) ?? throw new InvalidOperationException("no process was started");
            _process.OutputDataReceived += (_, line) => Write(line.Data);
            _process.ErrorDataReceived += (_, line) => Write(line.Data);
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Dispose();
            log.LogInfo($"Started the MCPFM API on port {port} (process {_process.Id}); its output goes to {logFile}.");
        }
        catch (Exception exception)
        {
            log.LogError($"Couldn't start the MCPFM API ({command} {arguments}): {exception.Message}");
        }
    }

    public void Dispose()
    {
        var process = Interlocked.Exchange(ref _process, null);

        try
        {
            if (process is { HasExited: false })
            {
                // dotnet run starts the API as a child of its own: the whole tree goes.
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception exception)
        {
            log.LogWarning($"Couldn't stop the MCPFM API: {exception.Message}");
        }

        lock (_logLock)
        {
            _log?.Dispose();
            _log = null;
        }
    }

    private void Write(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_logLock)
        {
            _log?.WriteLine(line);
        }
    }

    private static bool IsListening(int port)
    {
        return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => endpoint.Port == port);
    }
}
