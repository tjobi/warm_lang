using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedFuncAccess : TypedAccess
{
    public TypedFuncAccess(ILocatable location, Function func) : base(location, func.Type)
    {
        Func = func;
    }

    public TypedFuncAccess(ILocatable loc, TypedAccess target, Function func, Typ type) : base(loc, type)
    {
        Func = func;
        Target = target;
    }

    public Function Func { get; }

    /// <value><c>Target</c> represent the target of a method reference</value>
    /// <remarks><c>obj</c> is the <c>Target</c> in <code>var f = obj.Method;</code></remarks>
    /// TODO: is really just an ugly closure ;(
    public TypedAccess? Target { get; } = null;

    public override string ToString() => $"Access {Func}";
}