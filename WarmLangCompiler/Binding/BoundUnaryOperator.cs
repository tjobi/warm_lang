using WarmLangAST;
using WarmLangCompiler.Symbols;

namespace WarmLangCompiler.Binding;

public sealed class BoundUnaryOperator
{
    public BoundUnaryOperator(BoundUnaryOperatorKind kind, OperatorKind op, TypeSymbol left, TypeSymbol resultType)
    {
        Kind = kind;
        Operator = op;
        Type = resultType;
        TypeLeft = left;
    }

    public BoundUnaryOperatorKind Kind { get; }
    public OperatorKind Operator { get; }
    public TypeSymbol TypeLeft { get; }
    public TypeSymbol Type { get; }

    public static BoundUnaryOperator? Bind(BinderTypeScope typeScope, OperatorKind op, BoundExpression left)
    {
        foreach (var dop in _definedOperators)
        {
            if(dop.Operator == op && typeScope.TypeEquality(left.Type, dop.TypeLeft))
            {
                return dop;
            }
        }
        return OperatorOnGenericType(typeScope, op, left.Type);
    }

    private static BoundUnaryOperator? OperatorOnGenericType(BinderTypeScope typeScope, OperatorKind op, TypeSymbol left)
    {
        //TODO: Should we cache these?
        return (op,left) switch
        {
            (OperatorKind.LeftArrow, _) when typeScope.IsListTypeAndGetNested(left, out var inner)
                => new BoundUnaryOperator(BoundUnaryOperatorKind.ListRemoveLast,op, left, inner),
            _ => null, 
        };
    }

    private static readonly BoundUnaryOperator[] _definedOperators = new BoundUnaryOperator[]
    {
        new(BoundUnaryOperatorKind.UnaryPlus,  OperatorKind.Add, TypeSymbol.Int, TypeSymbol.Int),
        new(BoundUnaryOperatorKind.UnaryMinus, OperatorKind.Mul, TypeSymbol.Int, TypeSymbol.Int),
        new(BoundUnaryOperatorKind.LogicalNOT, OperatorKind.Not, TypeSymbol.Bool, TypeSymbol.Bool),
    };
}

public enum BoundUnaryOperatorKind 
{
    UnaryMinus, UnaryPlus, LogicalNOT, ListRemoveLast
}