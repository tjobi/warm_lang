using System.Collections.Immutable;
using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;
using WarmLangAST.Typed.Utility;
using System.Text;

namespace WarmLangAST.Typed;

public sealed class TypedObjectInitExpression : TypedExpression
{
    public TypedObjectInitExpression(ExpressionNode node, Typ type, ImmutableArray<(MemberField, TypedExpression)> initializedMembers) : base(node, type)
    {
        InitializedMembers = initializedMembers;
    }

    public ImmutableArray<(MemberField Field, TypedExpression Value)> InitializedMembers { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedObjectInitExpression(this);
    }

    public override string ToString()
    {
        var sb = new StringBuilder("new ");
        sb.Append(Type);
        sb.Append("{ ");
        for (int i = 0; i < InitializedMembers.Length; i++)
        {
            var (name, val) = InitializedMembers[i];
            sb.Append(name);
            sb.Append(" = ");
            sb.Append(val);
            if (i < InitializedMembers.Length - 1)
                sb.Append(", ");
        }
        sb.Append(" }");
        return sb.ToString();
    }
}