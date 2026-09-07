namespace WarmLangAST.Parsed;

public sealed class ReturnStatement : StatementNode
{
    public ReturnStatement(ILocatable returnToken, ExpressionNode? expression)
    : base(TextLocation.FromTo(returnToken.Location, expression?.Location ?? returnToken.Location))
    {
        ReturnLocation = returnToken;
        Expression = expression;
    }

    public ILocatable ReturnLocation { get; }
    public ExpressionNode? Expression { get; }

    public override string ToString() => $"return {Expression?.ToString() ?? string.Empty};";
}