namespace WarmLangLexerParser;

using System.Diagnostics.CodeAnalysis;
using WarmLangAST;
using static TokenKind;
public static class TokenKindExtension
{
    public static string AsString(this TokenKind kind)
    {
        return kind switch 
        {
            TPlus               => "+",
            TStar               => "*",
            TDoubleStar         => "**",
            TSlash              => "/",
            TMinus              => "-",
            TEqualEqual         => "==",
            TLessThan           => "<",
            TLessThanEqual      => "<=",
            TGreaterThan        => ">",
            TGreaterThanEqual   => ">=",
            TDoubleColon        => "::",
            TColonBang          => ":!",
            TLeftArrow          => "<-",
            TEqual              => "=",
            TBang               => "!",
            TBangEqual          => "!=",
            TInt                => "int",
            TBool               => "bool",
            TString             => "string",
            TSeqAND             => "&&",
            TSeqOR              => "||",
            TType               => "type",
            _ => kind.ToString()
        };
    }

    public static bool IsPossibleType(this TokenKind kind) => kind switch
    {
        TInt => true,
        TBool => true,
        TIdentifier => true,
        TString => true,
        TVoid => true,
        _ => false,
    };

    public static IEnumerable<TokenKind> GetPossibleTypeKinds()
    {
        foreach(var kind in Enum.GetValues<TokenKind>())
        {
            if(kind.IsPossibleType())
                yield return kind;
        }
    }

    public static bool TryToOperator(this TokenKind kind, [NotNullWhen(true)] out OperatorKind op)
    {
        op = kind switch
        {
            TPlus => OperatorKind.Add,
            TMinus => OperatorKind.Sub,
            TStar => OperatorKind.Mul,
            TSlash => OperatorKind.Div,
            TBang => OperatorKind.Not,
            TBangEqual => OperatorKind.NotEqual,
            TEqualEqual => OperatorKind.Equal,
            TLessThan => OperatorKind.LessThan,
            TLessThanEqual => OperatorKind.LessThanEqual,
            TGreaterThan => OperatorKind.GreaterThan,
            TGreaterThanEqual => OperatorKind.GreaterThanEqual,
            TSeqAND => OperatorKind.And,
            TSeqOR => OperatorKind.Or,
            TLeftArrow => OperatorKind.LeftArrow,
            TEqual => OperatorKind.Assign,
            TDot => OperatorKind.Dot,
            TDoubleColon => OperatorKind.Concat,
            _ => OperatorKind.UnknownOp,
        };
        return op != OperatorKind.UnknownOp;
    }
}