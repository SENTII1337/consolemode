using System.Net.Http;
using System.Net.Sockets;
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
            var previousHost = config.SamsungHost ?? "";
            var previousMac = config.MacAddress ?? "";
            var previousDeviceId = config.SamsungDeviceId ?? "";
            // The controller already sent WoL. Verify identity before using a token: DHCP
            // may have assigned the saved IP to another TV while this one was asleep.
            var tv = await SamsungRecovery.ResolveAsync(previousHost, previousMac, previousDeviceId,
                (host, cancellationToken) => SamsungDiscovery.ReadAsync(host, ConsoleMode.Native.NetworkNeighbor.ReadMac, cancellationToken),
                cancellationToken => SamsungDiscovery.FindAsync(ConsoleMode.Native.NetworkNeighbor.ReadMac, cancellationToken), ct);
            if (tv is null)
                throw new TvControlException(LocalizationService.Get("TvSamsungRecoveryNotFound"));
            config.SamsungHost = tv.Host;
            config.MacAddress = tv.MacAddress.Length > 0 ? tv.MacAddress : previousMac;
            config.SamsungDeviceId = tv.DeviceId.Length > 0 ? tv.DeviceId : previousDeviceId;
            config.SamsungConnectionUpdated = config.SamsungHost != previousHost
                || config.MacAddress != previousMac || config.SamsungDeviceId != previousDeviceId;
            if (config.SamsungConnectionUpdated)
                AppLog.Write("TV Samsung: conexão da TV conhecida atualizada pela descoberta local");
            var endpoint = SamsungIpControl.Endpoint(config.SamsungHost);
            // Wait for IP Remote after the identity endpoint becomes available.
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
            var tokenNames = SamsungRecovery.TokenCandidates(previousHost, config.SamsungHost,
                previousMac, config.MacAddress, previousDeviceId, config.SamsungDeviceId);
            var path = Path.Combine(AppPaths.DataDir, tokenNames[0]);
            var token = "";
            foreach (var name in tokenNames)
            {
                var candidate = Path.Combine(AppPaths.DataDir, name);
                if (!File.Exists(candidate)
                    || !SecretProtector.TryUnprotect(File.ReadAllText(candidate), out var saved)
                    || string.IsNullOrWhiteSpace(saved)) continue;
                token = saved;
                if (candidate != path)
                {
                    Directory.CreateDirectory(AppPaths.DataDir);
                    File.WriteAllText(path, SecretProtector.Protect(token));
                    AppLog.Write("TV Samsung: autorização migrada para a identidade estável da TV");
                }
                break;
            }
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
                // Remove legacy copies too, or the next attempt would re-import an expired token.
                foreach (var name in tokenNames) File.Delete(Path.Combine(AppPaths.DataDir, name));
                throw;
            }
            catch (TvControlException ex)
            {
                AppLog.Write($"TV Samsung: seleção HDMI não confirmada; método={ex.RpcMethod ?? "desconhecido"}, código={ex.RpcCode?.ToString() ?? "sem código RPC"}");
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
                && monitor.HdmiInput is int input)
            {
                AppLog.Write($"TV Samsung: entrada HDMI {input} detectada nos dados EDID da tela selecionada");
                return input;
            }
            await Task.Delay(500, ct);
        } while (Environment.TickCount64 < deadline);
        throw new TvControlException(LocalizationService.Get("TvSamsungInputUnknown"));
    }
}
