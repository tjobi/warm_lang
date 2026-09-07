namespace WarmLangAST.Parsed;


public sealed class UnaryExpression : ExpressionNode
{
    public ExpressionNode Expression { get; }
    public Operator Operator { get; }
    public string Operation => Operator.ToString();

    public UnaryExpression(Operator op, ExpressionNode expr)
    :base(TextLocation.FromTo(op.Location, expr.Location))
    {
        Expression = expr;
        Operator = op;
    }
    public override string ToString()
    {
        if(Operator.IsPrefixUnaryOperator())
        {
            return $"({Operation}{Expression})";
        }
        return $"({Expression}{Operation})";
    }
}