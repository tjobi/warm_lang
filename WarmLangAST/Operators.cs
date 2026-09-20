namespace WarmLangAST;

public enum OperatorKind
{
    Add, Sub, Mul, Div, Mod, Pow,
    And, Or, Not, LeftArrow,
    Equal, NotEqual, LessThan, LessThanEqual, GreaterThan, GreaterThanEqual,
    Concat, // ::
    Assign, 
    Dot, // select '.' operator
    ONew, //maybe new is an operator, I don't know
    UnknownOp
}

public sealed class Operator(OperatorKind kind, TextLocation Location) : ILocatable
{
    public OperatorKind Kind { get; init; } = kind;
    public TextLocation Location { get; init; } = Location;
    public override string ToString() => Kind.AsString();
    public bool IsPrefixUnaryOperator() => Kind.IsPrefixUnaryOperator();

    public static implicit operator OperatorKind(Operator op) => op.Kind;
}

public static class OperatorKindExtensions
{
    public static string AsString(this OperatorKind kind) => kind switch
    {
        OperatorKind.Add => "+",
        OperatorKind.Sub => "-",
        OperatorKind.Mul => "*",
        OperatorKind.Div => "/",
        OperatorKind.Mod => "%",
        OperatorKind.Pow => "**",
        OperatorKind.And => "&&",
        OperatorKind.Or => "||",
        OperatorKind.Not => "!",
        OperatorKind.Equal => "==",
        OperatorKind.NotEqual => "!=",
        OperatorKind.LessThan => "<",
        OperatorKind.LessThanEqual => "<=",
        OperatorKind.GreaterThan => ">",
        OperatorKind.GreaterThanEqual => ">=",
        OperatorKind.Assign => "=",
        OperatorKind.Dot => ".",
        OperatorKind.LeftArrow => "<-",
        OperatorKind.ONew => "new",
        OperatorKind.Concat => "::",
        OperatorKind.UnknownOp => "unknown",
        _ => throw new NotImplementedException($"Operator {kind} not implemented.")
    };

    public static bool IsPrefixUnaryOperator(this OperatorKind kind) => kind switch
    {
        OperatorKind.Not
        or OperatorKind.Add
        or OperatorKind.Sub
        or OperatorKind.LeftArrow => true,
        _ => false
    };
}
