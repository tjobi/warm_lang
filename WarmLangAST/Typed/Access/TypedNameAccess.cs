using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public sealed class TypedNameAccess(ILocatable loc, Variable symbol) : TypedAccess(loc, symbol.Type)
{
    public Variable Var { get; } = symbol;

    public override string ToString() => $"(NameAccess {Var})";
}
