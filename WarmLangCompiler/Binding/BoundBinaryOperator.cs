using WarmLangCompiler.Symbols;
using WarmLangLexerParser;
using static WarmLangLexerParser.TokenKind;
using static WarmLangAST.OperatorKind;
using static WarmLangCompiler.Symbols.TypeSymbol;
using static WarmLangCompiler.Binding.BoundBinaryOperatorKind;
using WarmLangAST;

namespace WarmLangCompiler.Binding;

public sealed class BoundBinaryOperator
{
    private BoundBinaryOperator(OperatorKind op, BoundBinaryOperatorKind kind, TypeSymbol type)
    : this(op, kind, type, type, type)
    { }
    public BoundBinaryOperator(OperatorKind opKind, BoundBinaryOperatorKind kind, TypeSymbol typeLeft, TypeSymbol typeRight, TypeSymbol resultType)
    {
        OpTokenKind = opKind;
        Kind = kind;
        TypeLeft = typeLeft;
        TypeRight = typeRight;
        Type = resultType;
    }

    public OperatorKind OpTokenKind { get; }
    public BoundBinaryOperatorKind Kind { get; }
    public TypeSymbol TypeLeft { get; }
    public TypeSymbol TypeRight { get; }
    public TypeSymbol Type { get; } //ResultType

    public static BoundBinaryOperator? Bind(BinderTypeScope typeScope, OperatorKind op, BoundExpression left, BoundExpression right)
    {
        for (int i = 0; i < _definedOperators.Length; i++)
        {
            var dop = _definedOperators[i];
            if(dop.OpTokenKind == op && typeScope.TypeEquality(left.Type, dop.TypeLeft) && typeScope.TypeEquality(right.Type, dop.TypeRight))
            {
                return dop;
            }
        }
        return OperatorOnGenericType(typeScope, op, left.Type, right.Type);
    }

    private static BoundBinaryOperator? OperatorOnGenericType(BinderTypeScope typeScope, OperatorKind op, TypeSymbol left, TypeSymbol right)
    {
        var isLeftList = typeScope.IsListTypeAndGetNested(left, out var leftNested);
        var isRightList = typeScope.IsListTypeAndGetNested(right, out var rightNested);
        if(isLeftList && isRightList)
        {
            var sameNested = typeScope.TypeEquality(leftNested!,rightNested!);
            return op switch 
            {
                //List concat '+' operator
                Add when sameNested => new(op, ListConcat, left, right, left),
                //List equality '==' & '!=' operator
                Equal when sameNested => new(op, BoundBinaryOperatorKind.Equals, left, right, Bool),
                NotEqual when sameNested => new(op, NotEquals, left, right, Bool),
                _ => null,
            };
        }

        //TODO: Should we cache these?
        return (op, left, right) switch
        {
            //List add '::' operator
            (Concat, _, _) when isLeftList && typeScope.TypeEquality(leftNested!, right) => new(op, ListAdd, left, right, left),
            //Operators on null
            (Equal, _, _)
                when left == Null && !right.IsValueType
                 || right == Null && !left.IsValueType => new(op, BoundBinaryOperatorKind.Equals, Bool),
            (NotEqual, _, _)
                when left == Null && !right.IsValueType
                 || right == Null && !left.IsValueType => new(op, NotEquals, Bool),
            //No operator matches
            _ => null,
        };
    }

    private static readonly BoundBinaryOperator[] _definedOperators = [
        //Basic int operators
        new(Add, Addition, Int),
        new(Mul, Multiplication, Int),
        new(Sub, Subtraction, Int),
        new(Div, Division, Int),
        new(Pow, Power, Int),
        //Equaility and relation on ints
        new(OperatorKind.LessThan, BoundBinaryOperatorKind.LessThan, Int, Int, Bool),
        new(OperatorKind.LessThanEqual, BoundBinaryOperatorKind.LessThanEqual, Int, Int, Bool),
        new(OperatorKind.GreaterThan, BoundBinaryOperatorKind.GreaterThan, Int, Int, Bool),
        new(OperatorKind.GreaterThanEqual, BoundBinaryOperatorKind.GreaterThanEqual, Int, Int, Bool),
        new(Equal, BoundBinaryOperatorKind.Equals, Int, Int, Bool),
        new(NotEqual, NotEquals, Int, Int, Bool),
        
        //builin for bools
        new(Equal, BoundBinaryOperatorKind.Equals, Bool),
        new(NotEqual, NotEquals, Bool),
        new(And, LogicAND, Bool),
        new(Or, LogicOR, Bool),

        //builtin for string 
        new(Add, StringConcat, TypeSymbol.String),
        new(Equal, BoundBinaryOperatorKind.Equals, TypeSymbol.String, TypeSymbol.String, Bool),
        new(NotEqual, NotEquals, TypeSymbol.String, TypeSymbol.String, Bool),
    ];
}
