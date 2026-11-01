using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedFunctionDeclaration : TypedStatement
{
    public TypedFunctionDeclaration(StatementNode node, Function symbol) : base(node)
    {
        Func = symbol;
    }

    public Function Func { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedFunctionDeclaration(this);
    }

    public override string ToString() => $"(function {Func})";
}