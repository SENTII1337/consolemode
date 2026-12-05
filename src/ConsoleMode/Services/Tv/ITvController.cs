using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>One way of reaching the TV (network API, CEC adapter…).</summary>
public interface ITvController
{
    /// <summary>Turns the TV on; switches to the PC input when supported.</summary>
    Task TurnOnAsync(TvControlConfig config, TimeSpan approvalTimeout, CancellationToken ct);

    /// <summary>Puts the TV in standby.</summary>
    Task RestoreAsync(TvControlConfig config, CancellationToken ct);
}

/// <summary>A failure worth showing to the user as is (already localized).</summary>
public sealed class TvControlException(string message, string? rpcMethod = null, int? rpcCode = null) : Exception(message)
{
    /// <summary>Safe protocol diagnostics; request payloads and access tokens are never included.</summary>
    public string? RpcMethod { get; } = rpcMethod;
    public int? RpcCode { get; } = rpcCode;
}
