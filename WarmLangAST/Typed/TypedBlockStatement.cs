using System.Collections.Immutable;
using System.Text;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public class TypedBlockStatement : TypedStatement
{
    public TypedBlockStatement(StatementNode syntax, ImmutableArray<TypedStatement> statements) 
    : base(syntax)
    {
        Statements = statements;
    }

    public ImmutableArray<TypedStatement> Statements { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedBlockStatement(this);
    }

    public override string ToString()
    {
        var sb = new StringBuilder().Append('{');
        foreach(var stmnt in Statements)
        {
            sb.Append(stmnt);
            if(stmnt != Statements[^1])
                sb.Append(", ");
        }
        return sb.Append('}').ToString();
    }
}
