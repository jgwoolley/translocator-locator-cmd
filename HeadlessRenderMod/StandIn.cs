using System.Reflection;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>
/// Implements an interface at runtime: a call goes to the override with its name, else to the target if that has the
/// member, else it is reported once and returns nothing. Used to pass for the client API on a server.
/// </summary>
public class StandIn : DispatchProxy
{
    /// <summary>An override gets the call's arguments; it sets <c>out</c> parameters by writing to the array.</summary>
    public delegate object? Override(object?[] args);

    private Type type = null!;
    private object? target;
    private Dictionary<string, Override> overrides = null!;
    private Action<string> report = null!;

    /// <param name="overrides">By method name; a property's getter is "get_Name".</param>
    /// <param name="report">Called with "IInterface.Member" for calls nothing handles.</param>
    public static T For<T>(object? target, Dictionary<string, Override> overrides, Action<string> report) where T : class
    {
        var proxy = Create<T, StandIn>();
        var standIn = (StandIn)(object)proxy;
        (standIn.type, standIn.target, standIn.overrides, standIn.report) = (typeof(T), target, overrides, report);
        return proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (overrides.TryGetValue(method!.Name, out var handler)) return handler(args ?? []);
        if (target != null && method.DeclaringType!.IsInstanceOfType(target))
            return method.Invoke(target, BindingFlags.DoNotWrapExceptions, null, args, null);

        report(type.Name + "." + method.Name.Replace("get_", ""));
        return method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
    }
}
