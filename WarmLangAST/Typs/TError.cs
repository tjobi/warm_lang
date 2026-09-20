namespace WarmLangAST.Typs;

public sealed class TError : Typ
{
    internal TError(TextLocation location) : base(location) { }

    public override string ToString()
    {
        throw new NotImplementedException();
    }
}