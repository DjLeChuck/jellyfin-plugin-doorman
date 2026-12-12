using System;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.NetworkAccess.Diagnostics;

internal static partial class Log
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Network Access index built in {ElapsedMs} ms: {Videos} videos, {Blocked} blocked versions, {Hidden} hidden items, {SqlIds} ids sent to SQL")]
    public static partial void IndexBuilt(ILogger logger, long elapsedMs, int videos, int blocked, int hidden, int sqlIds);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Network Access index rebuild failed, keeping the previous snapshot")]
    public static partial void IndexRebuildFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Network Access initialization failed")]
    public static partial void InitializationFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Network Access: all hooks in place")]
    public static partial void Healthy(ILogger logger);

    [LoggerMessage(EventId = 5, Level = LogLevel.Error, Message = "Network Access is NOT fully active, remote clients may see restricted media: {Status}")]
    public static partial void Unhealthy(ILogger logger, string status);

    [LoggerMessage(EventId = 6, Level = LogLevel.Debug, Message = "Network Access denied {Path} for a remote client: {Reason}")]
    public static partial void Denied(ILogger logger, string path, string reason);
}
