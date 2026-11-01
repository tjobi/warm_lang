using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public sealed class TypedNameAccess(ILocatable loc, Variable symbol) : TypedAccess(loc, symbol.Type)
{
    public Variable Var { get; } = symbol;

    public TypedNameAccess(Variable symbol) : this(symbol.Location.AsLocatable(), symbol) { }

    public override string ToString() => Var;
}
