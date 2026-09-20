using System.Collections.Immutable;
using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedObjectInitExpression : TypedExpression
{
    public TypedObjectInitExpression(ExpressionNode node, Typ type, ImmutableArray<(MemberField, TypedExpression)> initializedMembers) : base(node, type)
    {
        InitializedMembers = initializedMembers;
    }

    public ImmutableArray<(MemberField Field, TypedExpression Value)> InitializedMembers { get; }
}