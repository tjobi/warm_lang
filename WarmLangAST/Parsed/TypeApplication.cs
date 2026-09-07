using WarmLangAST.Typs;
using WarmLangAST.Parsed.NameAccess;

namespace WarmLangAST.Parsed;

public sealed class FuncTypeApplication : ExpressionNode
{
    public FuncTypeApplication(Access access, ILocatable openAngle, List<Typ> typeParams, ILocatable closeAngle)
    : base(TextLocation.FromTo(openAngle, closeAngle))
    {
        AppliedOn = access;
        TypeParams = typeParams;
    }

    public Access AppliedOn { get; }
    public List<Typ> TypeParams { get; }

    public override string ToString()
    {
        return $"{AppliedOn}<{string.Join(", ", TypeParams)}>";
    }
}