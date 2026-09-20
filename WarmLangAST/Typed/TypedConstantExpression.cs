namespace WarmLangAST.Typed;

using WarmLangAST.Typs;
using WarmLangAST.Parsed;
using WarmLangAST;

public class TypedConstantExpression : TypedExpression
{
    public Constant Constant { get; }
    public TypedConstantExpression(ConstExpression ce, Typ type)
        : base(ce, type)
    { 
        Constant = ce.Value;
    }
}