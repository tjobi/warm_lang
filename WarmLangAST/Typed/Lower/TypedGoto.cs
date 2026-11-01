using WarmLangAST.Parsed;
using WarmLangAST.Typed;
using WarmLangAST.Typed.Utility;

namespace WarmLangCompiler.Typed.Lower;

public sealed class TypedGoto : TypedStatement
{
    public TypedGoto(StatementNode node, Label label) : base(node)
    {
        Label = label;
    }

    public Label Label { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedGoto(this);
    }

    public override string ToString() => $"goto <{Label}>";
}
