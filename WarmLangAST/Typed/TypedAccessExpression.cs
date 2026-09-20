using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedAccessExpression : TypedExpression
{
    public TypedAccessExpression(ExpressionNode node, Typ type, TypedAccess access)
    : base(node, type)
    {
        Access = access;
    }

    public TypedAccessExpression(ExpressionNode node, TypedAccess access)
    : this(node, access.Type, access) { }

    public TypedAccessExpression(ExpressionNode node, Variable symbol)
    : this(node, symbol.Type, new TypedNameAccess(symbol, symbol))
    { }

    public TypedAccess Access { get; }
}