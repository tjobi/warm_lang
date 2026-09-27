using static WarmLangAST.OperatorKind;
using static WarmLangAST.Typs.Typ.WithNoLocation;
using static WarmLangAST.Typed.TypedBinaryOperatorKind;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedBinaryOperator
{
    private TypedBinaryOperator(OperatorKind op, TypedBinaryOperatorKind kind, Typ type)
    : this(op, kind, type, type, type)
    { }
    public TypedBinaryOperator(OperatorKind opKind, TypedBinaryOperatorKind kind, Typ typeLeft, Typ typeRight, Typ resultType)
    {
        OpTokenKind = opKind;
        Kind = kind;
        TypeLeft = typeLeft;
        TypeRight = typeRight;
        Type = resultType;
    }

    public OperatorKind OpTokenKind { get; }
    public TypedBinaryOperatorKind Kind { get; }
    public Typ TypeLeft { get; }
    public Typ TypeRight { get; }
    public Typ Type { get; } //ResultType

    public static TypedBinaryOperator? Bind(ITypeContext ctx, Operator op, TypedExpression left, TypedExpression right)
    {
        for (int i = 0; i < _definedOperators.Length; i++)
        {
            var dop = _definedOperators[i];
            if(dop.OpTokenKind == op.Kind && ctx.Equality(left.Type, dop.TypeLeft) && ctx.Equality(right.Type, dop.TypeRight))
            {
                return dop;
            }
        }
        return OperatorOnGenericType(ctx, op, left.Type, right.Type);
    }

    private static TypedBinaryOperator? OperatorOnGenericType(ITypeContext ctx, Operator op, Typ left, Typ right)
    {
        var isLeftList = ctx.IsListTypeAndGetNested(left, out var leftNested);
        var isRightList = ctx.IsListTypeAndGetNested(right, out var rightNested);
        if(isLeftList && isRightList)
        {
            var sameNested = ctx.Equality(leftNested!,rightNested!);
            return op.Kind switch 
            {
                //List concat '+' operator
                Add when sameNested => new(op, ListConcat, left, right, left),
                //List equality '==' & '!=' operator
                Equal when sameNested => new(op, TypedBinaryOperatorKind.Equals, left, right, Bool),
                NotEqual when sameNested => new(op, NotEquals, left, right, Bool),
                _ => null,
            };
        }

        //TODO: Should we cache these?
        return (op.Kind, left, right) switch
        {
            (Equal,_,_)     when ctx.Equality(left, right) => 
                new(op, TypedBinaryOperatorKind.Equals, ctx.Substitute(left), ctx.Substitute(right), Bool),
            (NotEqual,_,_)  when ctx.Equality(left, right) => 
                new(op, TypedBinaryOperatorKind.Equals, ctx.Substitute(left), ctx.Substitute(right), Bool),
            //List add '::' operator
            (Concat, _, _)  when isLeftList && ctx.Equality(leftNested!, right) => new(op, ListAdd, left, right, left),
            _ => null,
        };
    }

    private static readonly TypedBinaryOperator[] _definedOperators = [
        //Basic int operators
        new(Add, Addition, Int),
        new(Mul, Multiplication, Int),
        new(Sub, Subtraction, Int),
        new(Div, Division, Int),
        new(Pow, Power, Int),
        //Equaility and relation on ints
        new(OperatorKind.LessThan, TypedBinaryOperatorKind.LessThan, Int, Int, Bool),
        new(OperatorKind.LessThanEqual, TypedBinaryOperatorKind.LessThanEqual, Int, Int, Bool),
        new(OperatorKind.GreaterThan, TypedBinaryOperatorKind.GreaterThan, Int, Int, Bool),
        new(OperatorKind.GreaterThanEqual, TypedBinaryOperatorKind.GreaterThanEqual, Int, Int, Bool),
        new(Equal, TypedBinaryOperatorKind.Equals, Int, Int, Bool),
        new(NotEqual, NotEquals, Int, Int, Bool),
        
        //builin for bools
        new(Equal, TypedBinaryOperatorKind.Equals, Bool),
        new(NotEqual, NotEquals, Bool),
        new(And, LogicAND, Bool),
        new(Or, LogicOR, Bool),

        //builtin for string 
        new(Add, StringConcat, TypString),
        new(Equal, TypedBinaryOperatorKind.Equals, TypString, TypString, Bool),
        new(NotEqual, NotEquals, TypString, TypString, Bool),
    ];
}
