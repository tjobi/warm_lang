namespace WarmLangAST.Parsed;
using WarmLangAST.Parsed.NameAccess;

public sealed class AssignmentExpression : ExpressionNode
{
    public Access Access { get; }
    public ExpressionNode RightHandSide { get; }

    public Operator Operator { get; }

    public string Operation => Operator.ToString();

    public AssignmentExpression(Access target, Operator op, ExpressionNode rightHandSide)
    :base(TextLocation.FromTo(target.Location, rightHandSide.Location))
    {
        Access = target;
        RightHandSide = rightHandSide;
        Operator = op;
    }

    public AssignmentExpression(ExpressionNode expr, Operator op, ExpressionNode rightHandSide)
    : this(expr is AccessExpression ae ? ae.Access : new ExprAccess(expr), op, rightHandSide) { }
    
    public override string ToString() => $"(Assign {Access} = {RightHandSide})";
}