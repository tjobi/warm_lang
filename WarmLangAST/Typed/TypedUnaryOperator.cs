using WarmLangAST.Typs;
using static WarmLangAST.Typs.Typ.WithNoLocation;

namespace WarmLangAST.Typed;

public sealed class TypedUnaryOperator(TypedUnaryOperatorKind kind, OperatorKind op, Typ left, Typ resultType)
{
    public TypedUnaryOperatorKind Kind { get; } = kind;
    public OperatorKind Operator { get; } = op;
    public Typ TypeLeft { get; } = left;
    public Typ Type { get; } = resultType;

    public static TypedUnaryOperator? Bind(ITypeContext ctx, OperatorKind op, TypedExpression left)
    {
        foreach (var dop in _definedOperators)
        {
            if(dop.Operator == op && ctx.Equality(left.Type, dop.TypeLeft))
            {
                return dop;
            }
        }
        return OperatorOnGenericType(ctx, op, left.Type);
    }

    private static TypedUnaryOperator? OperatorOnGenericType(ITypeContext typeScope, OperatorKind op, Typ left)
    {
        //TODO: Should we cache these?
        return (op,left) switch
        {
            (OperatorKind.LeftArrow, _) when typeScope.IsListTypeAndGetNested(left, out var inner)
                => new TypedUnaryOperator(TypedUnaryOperatorKind.ListRemoveLast, op, left, inner),
            _ => null, 
        };
    }

    private static readonly TypedUnaryOperator[] _definedOperators =
    [
        new(TypedUnaryOperatorKind.UnaryPlus,  OperatorKind.Add, Int, Int),
        new(TypedUnaryOperatorKind.UnaryMinus, OperatorKind.Mul, Int, Int),
        new(TypedUnaryOperatorKind.LogicalNOT, OperatorKind.Not, Bool, Bool),
    ];
}

public enum TypedUnaryOperatorKind 
{
    UnaryMinus, UnaryPlus, LogicalNOT, ListRemoveLast
}