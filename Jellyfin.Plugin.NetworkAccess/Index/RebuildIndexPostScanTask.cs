using System;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.NetworkAccess.Index;

public class RebuildIndexPostScanTask : ILibraryPostScanTask
{
    private readonly RemoteVersionIndex _index;

    public RebuildIndexPostScanTask(RemoteVersionIndex index)
    {
        _index = index;
    }

    public Task Run(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        cancellationToken.ThrowIfCancellationRequested();

        _index.Rebuild();
        progress.Report(100);
        return Task.CompletedTask;
    }
}
