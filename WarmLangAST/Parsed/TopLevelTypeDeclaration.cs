using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

public sealed class TopLevelTypeDeclaration : TopLevelNode
{
    public TopLevelTypeDeclaration(ILocatable typeKeyword, LocatableName typeName, 
                                   IList<TParameter>? typeParameters,
                                   ILocatable curlOpen, IList<FieldDeclaration> members, 
                                   ILocatable curlClose)
    : base(TextLocation.FromTo(typeKeyword, curlClose))
    {
        Type = new TName(typeName);
        TypeParameters = typeParameters;
        Members = members;
    }

    public TName Type { get; }
    public IList<FieldDeclaration> Members { get; }
    public IList<TParameter>? TypeParameters { get; }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append("Type: ").Append(Type.Name);
        if(TypeParameters is not null)
        {
            sb.Append('<').AppendJoin(",", TypeParameters).Append('>');
        }
        sb.Append(" = {");
        for (int i = 0; i < Members.Count; i++)
        {
            sb.Append(Members[i]);
            if(i < Members.Count - 1) sb.Append(", ");
        }
        sb.Append('}');
        return sb.ToString();

    }
}
