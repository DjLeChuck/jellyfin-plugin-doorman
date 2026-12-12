using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Jellyfin.Plugin.NetworkAccess.Infrastructure;

// DispatchProxy rather than hand-written decorators: members that are not intercepted are forwarded,
// so a member added to the interface by a future Jellyfin version breaks nothing.
public abstract class InterceptingProxy<T> : DispatchProxy
    where T : class
{
    protected T Inner { get; private set; } = null!;

    internal void Attach(T inner) => Inner = inner;

    protected sealed override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        return Intercept(targetMethod, args ?? []);
    }

    protected virtual object? Intercept(MethodInfo method, object?[] args) => Forward(method, args);

    protected object? Forward(MethodInfo method, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(method);

        try
        {
            return method.Invoke(Inner, args);
        }
        // Reflection wraps the exception: unwrap it so callers see the original type and stack.
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}

public static class InterceptingProxy
{
    public static T Create<T, TProxy>(T inner, Action<TProxy> configure)
        where T : class
        where TProxy : InterceptingProxy<T>
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(configure);

        var service = DispatchProxy.Create<T, TProxy>();
        var proxy = (TProxy)(object)service;
        proxy.Attach(inner);
        configure(proxy);
        return service;
    }

    public static string[] FindMissingMethods<T>(params string[] expectedMethodNames)
    {
        var existing = typeof(T).GetMethods().Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        return expectedMethodNames.Where(n => !existing.Contains(n)).ToArray();
    }
}
