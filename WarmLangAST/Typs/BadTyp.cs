namespace WarmLangAST.Typs;

public sealed class BadTyp : Typ
{
    public BadTyp(TextLocation location) : base(location) { }

    public override string ToString() => "BadTyp";
}