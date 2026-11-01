namespace WarmLangAST.Typed;

using WarmLangAST.Typs;
using WarmLangAST.Parsed;
using WarmLangAST;
using WarmLangAST.Typed.Utility;

public class TypedConstantExpression : TypedExpression
{
    public Constant Constant { get; }
    public TypedConstantExpression(ConstExpression ce, Typ type)
        : base(ce, type)
    { 
        Constant = ce.Value;
    }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedConstantExpression(this);
    }

    public override string ToString() => Constant?.ToString() ?? "?null";
}