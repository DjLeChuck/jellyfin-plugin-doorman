using System;

namespace Jellyfin.Plugin.Doorman.Index;

// The index could not tell what to hide.
public sealed class IndexUnavailableException : Exception
{
    private const string Text = "Doorman cannot tell what to hide: its index could not be built.";

    public IndexUnavailableException()
        : base(Text)
    {
    }

    public IndexUnavailableException(string message)
        : base(message)
    {
    }

    public IndexUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public IndexUnavailableException(Exception innerException)
        : base(Text, innerException)
    {
    }
}
