namespace WarmLangAST.Typs;

public sealed class TVar(int id, TextLocation loc) : Typ(loc)
{
    public int Id { get; } = id;

    public override string ToString() => $"TVar({Id})";
}