using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public sealed class TypedPredefinedTypeAccess(ILocatable loc, Typ type) : TypedAccess(loc, type)
{
    public override string ToString() => $"(AccessPredef {Type})";
}