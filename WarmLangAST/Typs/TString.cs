namespace WarmLangAST.Typs;

public sealed class TString(TextLocation location) : Typ(location)
{
    public override string ToString() => "string";
}