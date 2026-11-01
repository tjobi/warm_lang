using WarmLangAST.Parsed;
using WarmLangAST.Typed;
using WarmLangAST.Typed.Utility;

namespace WarmLangCompiler.Typed.Lower;

public sealed class TypedConditionalGoto : TypedStatement
{
    public TypedConditionalGoto(StatementNode node, TypedExpression condition, Label labelTrue, Label labelFalse, bool fallThroughBranch = true) : base(node)
    {
        Condition = condition;
        LabelTrue = labelTrue;
        LabelFalse = labelFalse;
        FallThroughBranch = fallThroughBranch;
    }

    public TypedExpression Condition { get; }
    public Label LabelTrue { get; }
    public Label LabelFalse { get; }
    public bool FallThroughBranch { get; }

    public bool FallsThroughTrueBranch => FallThroughBranch;

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedConditionalGoto(this);
    }

    public override string ToString() => $"if {Condition} goto <{LabelTrue}>; else goto <{LabelFalse}>";
}