namespace WarmLangAST.Typs;

public sealed class TBool(TextLocation location) : Typ(location)
{
    public override string ToString() => "bool";
}