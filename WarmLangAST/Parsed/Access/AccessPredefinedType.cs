using WarmLangAST.Typs;

namespace WarmLangAST.Parsed.NameAccess;

public sealed class AccessPredefinedType(Typ typ) : Access(typ.Location)
{
    public Typ Type { get; } = typ;

    public override string ToString() => Type.ToString();
}