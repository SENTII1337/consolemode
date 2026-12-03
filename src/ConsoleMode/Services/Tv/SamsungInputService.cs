using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>Windows display discovery and per-user pairing around the portable IP Remote client.</summary>
internal static class SamsungInputService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task SelectAsync(TvControlConfig config, TimeSpan approvalTimeout, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var endpoint = SamsungIpControl.Endpoint(config.SamsungHost);
            // Wait for the TV network after WoL, without using a toggle-power command.
            var deadline = DateTime.UtcNow.AddSeconds(18);
            while (true)
            {
                using var tcp = new TcpClient();
                using var attempt = CancellationTokenSource.CreateLinkedTokenSource(ct);
                attempt.CancelAfter(TimeSpan.FromSeconds(2));
                try { await tcp.ConnectAsync(endpoint.Host, endpoint.Port, attempt.Token); break; }
                catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException && !ct.IsCancellationRequested)
                {
                    ct.ThrowIfCancellationRequested();
                    if (DateTime.UtcNow >= deadline)
                        throw new TvControlException(LocalizationService.Get("TvSamsungIpUnavailable"));
                    await Task.Delay(1000, ct);
                }
            }

            // Samsung serves a self-signed certificate. Acceptance is scoped to this fixed IP
            // and handler: no proxy, redirects or global TLS validation changes.
            using var handler = new HttpClientHandler
            {
                UseProxy = false,
                AllowAutoRedirect = false,
                ServerCertificateCustomValidationCallback = (request, cert, _, _) =>
                    cert is not null && request.RequestUri == endpoint
            };
            using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            var remote = new SamsungIpControl(http, endpoint);
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.Host)));
            var path = Path.Combine(AppPaths.DataDir, $"samsung-ip-{key}.token");
            var token = "";
            if (File.Exists(path)) SecretProtector.TryUnprotect(File.ReadAllText(path), out token);
            if (string.IsNullOrWhiteSpace(token))
            {
                // Pair from an explicit Test or session start; a saved token skips the prompt.
                if (approvalTimeout < TvControlService.PairingTimeout)
                    throw new TvControlException(LocalizationService.Get("TvSamsungPairRequired"));
                using var pairing = CancellationTokenSource.CreateLinkedTokenSource(ct);
                pairing.CancelAfter(approvalTimeout);
                token = await remote.PairAsync(pairing.Token);
                Directory.CreateDirectory(AppPaths.DataDir);
                File.WriteAllText(path, SecretProtector.Protect(token));
            }
            int input;
            try
            {
                // Some TVs remove HDMI hotplug in standby. Power the panel first, then
                // read fresh EDID for the selected stable display id, never another screen.
                input = await remote.TurnOnAndSelectAsync(token,
                    cancellationToken => DetectInputAsync(config.SamsungMonitorId, cancellationToken), ct);
            }
            catch (TvControlException) when (remote.AuthorizationRejected)
            {
                File.Delete(path); // Next explicit Test may request authorization again.
                throw;
            }
            config.SamsungDetectedInput = input;
            AppLog.Write($"TV Samsung: ligada (powerOn); entrada HDMI {input} detectada no EDID e confirmada pela TV");
        }
        finally { Gate.Release(); }
    }

    private static async Task<int> DetectInputAsync(string stableId, CancellationToken ct)
    {
        var monitors = new MonitorService();
        var deadline = Environment.TickCount64 + 5000;
        do
        {
            ct.ThrowIfCancellationRequested();
            var monitor = monitors.Find(stableId, forceRefresh: true);
            if (monitor is not null && monitor.ShortId.StartsWith("SAM", StringComparison.OrdinalIgnoreCase)
                && monitor.HdmiInput is int input) return input;
            await Task.Delay(500, ct);
        } while (Environment.TickCount64 < deadline);
        throw new TvControlException(LocalizationService.Get("TvSamsungInputUnknown"));
    }
}
