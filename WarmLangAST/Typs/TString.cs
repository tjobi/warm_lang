namespace WarmLangAST.Typs;

public sealed class TString : Typ
{
    internal TString(TextLocation location) : base(location) { }

    public override string ToString() => "string";
}