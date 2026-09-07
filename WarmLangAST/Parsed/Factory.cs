using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

public static class Factory
{
    public static ConstExpression Integer(int value, ILocatable loc) => Integer(value, loc);
    public static ConstExpression Integer(int value, TextLocation locatable) => new(value, locatable);

    public static ConstExpression String(string value, ILocatable loc) => String(value, loc);
    public static ConstExpression String(string value, TextLocation locatable)
    {
        return new ConstExpression(new StringConstant(value, locatable)); 
    }

    public static ConstExpression Boolean(bool value, ILocatable loc) => Boolean(value, loc);
    public static ConstExpression Boolean(bool value, TextLocation locatable)
    {
        return new ConstExpression(new BoolConstant(value, locatable));
    }

    public static ConstExpression Null(ILocatable loc) => Null(loc);
    public static ConstExpression Null(TextLocation locatable)
    {
        return new ConstExpression(new NullConstant(locatable));
    }

    public static Operator Operator(OperatorKind kind, ILocatable loc) => Operator(kind, loc);
    public static Operator Operator(OperatorKind kind, TextLocation locatable)
    {
        return new Operator(kind, locatable);
    }

    public static LocatableName Name(string name, ILocatable loc) => Name(name, loc);
    public static LocatableName Name(string name, TextLocation locatable)
    {
        return new LocatableName(name, locatable);
    }

    public static BinaryExpression BinaryExpression(ExpressionNode left, Operator op, ExpressionNode right)
    {
        return new BinaryExpression(left, op, right);
    }

    public static ExprStatement ExprStatement(ExpressionNode expr)
    {
        return new ExprStatement(expr);
    }

    public static VarDeclaration VarDeclaration(LocatableName name, Typ type, ExpressionNode initializer)
    {
        return new VarDeclaration(type, name, initializer);
    }

    public static ListInitExpression ListLiteral(TextLocation left, IEnumerable<ExpressionNode> elements, TextLocation right)
        => ListLiteral(left.AsLocatable(), elements, right.AsLocatable());
    public static ListInitExpression ListLiteral(ILocatable left, IEnumerable<ExpressionNode> elements, ILocatable right)
    {
        return new ListInitExpression(left, [.. elements], right);
    }

    public static AccessExpression AccessName(LocatableName name)
    {
        return new AccessExpression(new NameAccess.NameAccess(name));
    }

    public static TList ListTyp(Typ elementType, TextLocation location)
    {
        return new TList(location, elementType);
    }

    public static TInt IntTyp(TextLocation location)
    {
        return new TInt(location);
    }
    
}