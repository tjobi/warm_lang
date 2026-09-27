using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public sealed class TypedSubscriptAccess(TypedAccess target, TypedExpression index, Typ retType, Function f, bool isReadOnly = false) 
    : TypedAccessWithTarget(TextLocation.FromTo(target.Location, index.Location).AsLocatable(), target, retType)
{
    public TypedExpression Index { get; } = index;
    public bool IsReadOnly { get; } = isReadOnly;
    public Function Function { get; } = f;

    public override string ToString() => $"(SubscriptAccess {Target}[{Index}])";
}
