namespace WarmLangCompiler.Binding;

using WarmLangCompiler.Symbols;
using WarmLangAST.Parsed;
using WarmLangAST;

public class BoundConstantExpression : BoundExpression
{
    public Constant Constant { get; }
    public BoundConstantExpression(ConstExpression ce, TypeSymbol type)
        : base(ce, type)
    { 
        Constant = ce.Value;
    }
}