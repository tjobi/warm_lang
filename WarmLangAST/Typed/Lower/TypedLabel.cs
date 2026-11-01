using WarmLangAST.Parsed;
using WarmLangAST.Typed;
using WarmLangAST.Typed.Utility;

namespace WarmLangCompiler.Typed.Lower;

public sealed class TypedLabel : TypedStatement
{
    public TypedLabel(StatementNode node, Label label) : base(node)
    {
        Label = label;
    }

    public Label Label { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedLabel(this);
    }

    public override string ToString() => $"{Label}:";
}