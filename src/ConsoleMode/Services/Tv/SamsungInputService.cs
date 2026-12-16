using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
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
            var options = SamsungPreferences.For(config);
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
            config.SamsungProgress = SamsungStage.Identified;
            config.SamsungHost = tv.Host;
            config.MacAddress = tv.MacAddress.Length > 0 ? tv.MacAddress : previousMac;
            config.SamsungDeviceId = tv.DeviceId.Length > 0 ? tv.DeviceId : previousDeviceId;
            config.SamsungConnectionUpdated = config.SamsungHost != previousHost
                || config.MacAddress != previousMac || config.SamsungDeviceId != previousDeviceId;
            if (config.SamsungConnectionUpdated)
            {
                config.SamsungProfiles = SamsungPreferences.Remember(config.SamsungProfiles,
                    config.MacAddress, config.SamsungDeviceId, options);
                AppLog.Write("TV Samsung: conexão da TV conhecida atualizada pela descoberta local");
            }
            var endpoint = SamsungIpControl.Endpoint(config.SamsungHost);
            // Wait for IP Remote after the identity endpoint becomes available.
            var deadline = Environment.TickCount64 + 18000;
            while (true)
            {
                using var tcp = new TcpClient();
                using var attempt = CancellationTokenSource.CreateLinkedTokenSource(ct);
                attempt.CancelAfter(TimeSpan.FromSeconds(2));
                try { await tcp.ConnectAsync(endpoint.Host, endpoint.Port, attempt.Token); break; }
                catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException && !ct.IsCancellationRequested)
                {
                    ct.ThrowIfCancellationRequested();
                    if (Environment.TickCount64 >= deadline)
                        throw new TvControlException(LocalizationService.Get("TvSamsungIpUnavailable"));
                    await Task.Delay(1000, ct);
                }
            }

            // Samsung serves a self-signed certificate. Acceptance is scoped to this fixed IP
            // and handler: no proxy, redirects or global TLS validation changes.
            var peer = new SamsungSessionCertificate(endpoint);
            using var handler = CreateHandler(peer);
            using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            config.SamsungProgress = SamsungStage.RemoteReady;
            TimeSpan? wait = options.ConfirmationSeconds > 0 ? TimeSpan.FromSeconds(options.ConfirmationSeconds) : null;
            var remote = new SamsungIpControl(http, endpoint, selectionTimeout: wait, powerTimeout: wait);
            var tokenNames = SamsungRecovery.TokenCandidates(previousHost, config.SamsungHost,
                previousMac, config.MacAddress, previousDeviceId, config.SamsungDeviceId);
            var store = new SamsungPairingStore(AppPaths.DataDir, tokenNames, SecretProtector.Protect, SecretProtector.Unprotect);
            var token = store.Load(out var migrate);
            if (token is null)
            {
                // Pair from an explicit Test or session start; a saved token skips the prompt.
                if (approvalTimeout < TvControlService.PairingTimeout)
                    throw new TvControlException(LocalizationService.Get("TvSamsungPairRequired"));
                using var pairing = CancellationTokenSource.CreateLinkedTokenSource(ct);
                pairing.CancelAfter(approvalTimeout);
                token = await remote.PairAsync(pairing.Token);
                if (!store.Save(token)) throw new TvControlException(LocalizationService.Get("TvSamsungPairRequired"));
            }
            int input;
            try
            {
                // Some TVs remove HDMI hotplug in standby. Power the panel first, then
                // read fresh EDID for the selected stable display id, never another screen.
                await remote.PowerOnAsync(token, ct);
                config.SamsungProgress = SamsungStage.PowerConfirmed;
                input = await SamsungPreferences.ResolveInputAsync(options,
                    cancellationToken => DetectInputAsync(config.SamsungMonitorId, cancellationToken), ct);
                await remote.SelectAsync(token, input, ct);
            }
            catch (TvControlException) when (remote.AuthorizationRejected)
            {
                // Invalidate only the current identity. The old address may have been reassigned.
                try { store.Reject(); }
                catch (Exception ex) { AppLog.Write($"TV Samsung: autorização recusada, não foi possível marcar a cópia ({ex.GetType().Name})"); }
                throw;
            }
            catch (TvControlException ex)
            {
                AppLog.Write($"TV Samsung: seleção HDMI não confirmada; método={ex.RpcMethod ?? "desconhecido"}, código={ex.RpcCode?.ToString() ?? "sem código RPC"}");
                throw;
            }
            config.SamsungDetectedInput = input;
            config.SamsungProgress = SamsungStage.InputConfirmed;
            config.SamsungWake = SamsungWakeProof.Create(config, tv.DeviceId, peer.Fingerprint, remote.ConfirmedWakeCommand);
            if (options.StandbyAfterWake && config.SamsungWake is null)
                AppLog.Write("evento=tv acao=manter_ligada motivo=sem_confirmacao_de_despertar");
            if (migrate)
            {
                try
                {
                    if (store.Save(token)) AppLog.Write("TV Samsung: autorização confirmada e migrada para a identidade estável");
                }
                catch (Exception ex) { AppLog.Write($"TV Samsung: migração pendente ({ex.GetType().Name})"); }
            }
            AppLog.Write($"evento=tv estado=confirmado entrada=HDMI{input} origem={(options.HdmiOverride > 0 ? "manual" : "EDID")}");
        }
        finally { Gate.Release(); }
    }

    private static HttpClientHandler CreateHandler(SamsungSessionCertificate peer) => new()
    {
        UseProxy = false,
        AllowAutoRedirect = false,
        ServerCertificateCustomValidationCallback = (request, cert, _, _) =>
            cert is not null && peer.Accept(request.RequestUri, cert.GetCertHashString(HashAlgorithmName.SHA256))
    };

    internal static async Task StandbyAsync(TvControlConfig config, CancellationToken ct)
    {
        if (config.SamsungWake is not { Armed: true } proof) return;
        await Gate.WaitAsync(ct);
        try
        {
            // No search, re-pairing, old IP token, or new certificate on restore.
            var tv = await SamsungDiscovery.ReadAsync(config.SamsungHost, ConsoleMode.Native.NetworkNeighbor.ReadMac, ct);
            if (!proof.Matches(tv))
            {
                AppLog.Write("evento=tv acao=manter_ligada motivo=identidade_nao_confirmada");
                return;
            }
            var name = SamsungRecovery.TokenFileName(config.MacAddress, config.SamsungDeviceId);
            var store = new SamsungPairingStore(AppPaths.DataDir, [name], SecretProtector.Protect, SecretProtector.Unprotect);
            if (store.Load(out var migrate) is not { } token || migrate)
            {
                AppLog.Write("evento=tv acao=manter_ligada motivo=sem_autorizacao");
                return;
            }
            var endpoint = SamsungIpControl.Endpoint(tv!.Host);
            using var handler = CreateHandler(new SamsungSessionCertificate(endpoint, proof.Fingerprint));
            using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            var remote = new SamsungIpControl(http, endpoint);
            var off = await remote.StandbyAsync(token, proof.Input, ct);
            AppLog.Write($"evento=tv acao=repouso confirmado={off}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Write($"evento=tv acao=repouso confirmado=false erro={ex.GetType().Name}");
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
            if (HdmiEdid.SamsungInput(monitors.CurrentLayout(), stableId) is int input)
            {
                AppLog.Write($"TV Samsung: entrada HDMI {input} detectada nos dados EDID da tela selecionada");
                return input;
            }
            await Task.Delay(500, ct);
        } while (Environment.TickCount64 < deadline);
        throw new TvControlException(LocalizationService.Get("TvSamsungInputUnknown"));
    }
}
