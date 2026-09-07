using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

using ParameterList = IList<(Typ type, LocatableName name)>;
using TypeParameterList = IList<TParameter>;

public sealed class FuncDeclaration : StatementNode //should it be a different thing entirely?
{
    public Typ? OwnerType { get; }
    public LocatableName NameToken { get; }
    public TypeParameterList TypeParams { get; }
    public ParameterList Params { get; }
    public Typ? ReturnType { get; }
    public BlockStatement Body { get; }

    public FuncDeclaration(ILocatable funcKeyword, LocatableName nameToken, ParameterList parameters, BlockStatement body)
    :this(null, funcKeyword, nameToken, [], parameters, null, body) 
    { }

    public FuncDeclaration(Typ? ownerType, ILocatable funcKeyword, LocatableName nameToken, 
                           TypeParameterList typeParams, ParameterList parameters, 
                           Typ? returnType, BlockStatement body)
    : base(TextLocation.FromTo(funcKeyword.Location, body.Location))
    {
        OwnerType = ownerType;
        NameToken = nameToken;
        TypeParams = typeParams;
        Params = parameters;
        ReturnType = returnType;
        Body = body;
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        if(OwnerType is not null)
            sb.Append($"{OwnerType}.");
        sb.Append(NameToken.Name);

        if(TypeParams.Count > 0)
        {
            sb.Append('<');
            sb.Append(string.Join(", ", TypeParams));
            sb.Append('>');
        }

        sb.Append('(');
        for (int i = 0; i < Params.Count; i++)
        {
            var (typ, name) = Params[i];
            if(i > 0)
                sb.Append(',');
            sb.Append(typ.ToString()).Append(' ');
            sb.Append(name.Name!);
        }
        if(ReturnType is not null)
        {
            sb.Append($") : {ReturnType} => ");
        } else 
        {
            sb.Append(") => ");
        }
        sb.Append(Body);
        return sb.ToString();
    }
}