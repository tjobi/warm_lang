namespace WarmLangAST.Typs;

public sealed class TBool : Typ
{
    internal TBool(TextLocation location) : base(location) { }

    public override string ToString() => "bool";
}