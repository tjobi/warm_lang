namespace WarmLangAST.Parsed;

public sealed class ConstExpression : ExpressionNode
{
    public Constant Value { get; private init; }

    public ConstExpression(Constant constant)
    :base(constant.Location)
    {
        Value = constant;
    }

    public ConstExpression(int value, TextLocation location)
    :base(location)
    {
        Value = new IntConstant(value, location);
    }

    public override string ToString() => $"Cst {Value}";
}
