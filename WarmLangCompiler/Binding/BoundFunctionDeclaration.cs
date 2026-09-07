using WarmLangCompiler.Symbols;
using WarmLangAST.Parsed;

namespace WarmLangCompiler.Binding;

public sealed class BoundFunctionDeclaration : BoundStatement
{
    public BoundFunctionDeclaration(StatementNode node, FunctionSymbol symbol) : base(node)
    {
        Symbol = symbol;
    }

    public FunctionSymbol Symbol { get; }

    public override string ToString() => $"(function {Symbol})";
}