using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedFuncTypeApplication : TypedExpression
{
    public TypedFuncTypeApplication(ExpressionNode node, TypedAccess access, FunctionTypeApp funcSymbol) 
    : base(node, funcSymbol.Type)
    {
        Access = access;
        Specialized = funcSymbol;
    }

    public TypedAccess Access { get; }
    public FunctionTypeApp Specialized { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedFuncTypeApplication(this);
    }

    public override string ToString()
    {
        return $"({Access}<{string.Join(",", Specialized.TypeArguments)}>)";
    }
}