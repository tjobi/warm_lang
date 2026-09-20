using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public class TypedStaticAccess(ILocatable loc, Typ type) : TypedAccess(loc, type)
{
    public override string ToString() => $"(Static access {Type})";
}