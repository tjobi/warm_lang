namespace WarmLangAST.Typs;

public sealed class TInt(TextLocation location) : Typ(location)
{
    public override string ToString() => "int";
}