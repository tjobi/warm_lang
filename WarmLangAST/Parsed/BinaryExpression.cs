namespace WarmLangAST.Parsed;

public class BinaryExpression : ExpressionNode
{
    public ExpressionNode Left { get; }
    public ExpressionNode Right { get; }
    public Operator Operator { get; set; }

    public string Operation => Operator.ToString();

    public BinaryExpression(ExpressionNode left, Operator op, ExpressionNode right)
    :base(TextLocation.FromTo(left.Location, right.Location))
    {
        Left = left;
        Right = right;
        Operator = op;
    }

    public override string ToString()
    {
        var leftStr = Left.ToString();
        var rightStr = Right.ToString();
        return $"({leftStr} {Operation} {rightStr})";
    }
}