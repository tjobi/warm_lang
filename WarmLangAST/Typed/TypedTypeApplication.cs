using WarmLangAST.Typed;
using WarmLangAST.Parsed;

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
}