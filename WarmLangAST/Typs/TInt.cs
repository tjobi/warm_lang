namespace WarmLangAST.Typs;

public sealed class TInt : Typ
{
    internal TInt(TextLocation location) : base(location) { }

    public override string ToString() => "int";
}