using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public class TypedThisAcccess(ILocatable loc, Typ type) : TypedAccess(loc, type)
{
    public override string ToString() => "#this";
}
