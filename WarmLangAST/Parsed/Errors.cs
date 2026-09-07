namespace WarmLangAST.Parsed;

public sealed class ErrorExpression : ExpressionNode
{
    public ErrorExpression(ILocatable token) :base(token.Location) { }

    public ErrorExpression(TextLocation loc) :base(loc) { }

    public override string ToString() => $"ParseErr({Location.StartLine},{Location.StartColumn})";
}

public sealed class ErrorStatement : StatementNode
{
    public ErrorStatement(TextLocation location) : base(location) { }
    public ErrorStatement(ILocatable start, ILocatable end) : this(TextLocation.FromTo(start, end)) { }

    public override string ToString() => $"ParseStatementErr({Location})";
}
