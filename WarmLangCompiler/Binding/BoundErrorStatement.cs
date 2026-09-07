using WarmLangAST.Parsed;

namespace WarmLangCompiler.Binding;

public sealed class BoundErrorStatement : BoundStatement
{
    public BoundErrorStatement(StatementNode node)
    : base(node) { }

    public override string ToString() => $"Error ({NodeString()})";
}