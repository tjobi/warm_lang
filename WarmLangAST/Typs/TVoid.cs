namespace WarmLangAST.Typs;

public sealed class TVoid : Typ
{
    internal TVoid(TextLocation loc) : base(loc) { }

    public override string ToString() => "void";
}