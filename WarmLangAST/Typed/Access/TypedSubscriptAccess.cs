using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public sealed class TypedSubscriptAccess(TypedAccess target, TypedExpression index, Typ resultType, bool isReadOnly = false) 
    : TypedAccessWithTarget(TextLocation.FromTo(target.Location, index.Location).AsLocatable(), target, resultType)
{
    public TypedExpression Index { get; } = index;
    public bool IsReadOnly { get; } = isReadOnly;

    public override string ToString() => $"(SubscriptAccess {Target}[{Index}])";
}
