using System;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doorman.Diagnostics;

internal static partial class Log
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Doorman index built in {ElapsedMs} ms: {Videos} videos")]
    public static partial void IndexBuilt(ILogger logger, long elapsedMs, int videos);

    [LoggerMessage(EventId = 7, Level = LogLevel.Information, Message = "Doorman profile [{Rules}]: {Blocked} blocked versions, {Hidden} hidden items, {SqlIds} ids sent to SQL")]
    public static partial void ProfileBuilt(ILogger logger, string rules, int blocked, int hidden, int sqlIds);

    [LoggerMessage(EventId = 8, Level = LogLevel.Error, Message = "Doorman configuration: {Problem}")]
    public static partial void ConfigurationProblem(ILogger logger, string problem);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Doorman index rebuild failed, keeping the previous snapshot")]
    public static partial void IndexRebuildFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 9, Level = LogLevel.Error, Message = "Doorman profile computation failed")]
    public static partial void ProfileFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 10, Level = LogLevel.Warning, Message = "Doorman: a request forwarded by {Proxy} is classed {Zone} from that address, not from the client's. If it is a reverse proxy, add it to the known proxies of Jellyfin")]
    public static partial void UndeclaredProxy(ILogger logger, string proxy, string zone);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Doorman initialization failed")]
    public static partial void InitializationFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Doorman: all hooks in place")]
    public static partial void Healthy(ILogger logger);

    [LoggerMessage(EventId = 5, Level = LogLevel.Error, Message = "Doorman is NOT fully active, clients may see restricted media: {Status}")]
    public static partial void Unhealthy(ILogger logger, string status);

    [LoggerMessage(EventId = 6, Level = LogLevel.Debug, Message = "Doorman denied {Path} for this client: {Reason}")]
    public static partial void Denied(ILogger logger, string path, string reason);
}
