using System.Diagnostics.CodeAnalysis;
using System.Text;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using static WarmLangAST.Typs.Typ.WithNoLocation;

namespace WarmLangCompiler.TypeCheck;

public sealed class Conversion
{
    private static readonly Conversion None = new(false, false, false);
    private static readonly Conversion Implicit = new (true, false, false);
    private static readonly Conversion Explicit = new (true, true, false);    
    private static readonly Conversion Identity = new(true, false, true);

    private Conversion(bool exists, bool isExplicit, bool isIdentity)
    {
        Exists = exists;
        IsExplicit = isExplicit;
        IsIdentity = isIdentity;
    }

    public bool Exists { get; }
    public bool IsExplicit { get; }
    public bool IsImplicit => Exists && !IsExplicit;
    public bool IsIdentity { get; }
    public bool IsNone() => this == None;

    public static Conversion GetConversion(ITypeContext ctx, Typ from, Typ to)
    {
        if(ctx.Equality(from, Error) || ctx.Equality(to, Error)) return None;
        if(ctx.Equality(from, to)) return Implicit;
        
        if(ctx.Equality(Int, from))
        {
            if(ctx.Equality(TypString, to))  return Explicit;
            if(ctx.Equality(to, Bool))       return Explicit;
        }
        
        if(ctx.Equality(Bool, from))
        {
            if(ctx.Equality(to, Int))        return Explicit;
            if(ctx.Equality(TypString, to))  return Explicit;
        }

        if(ctx.Equality(TypString, from))
        {
            if(ctx.Equality(to, Int))
                return Explicit;
        }

        //Everything is explicitly convertible to a string - Could even remove the checks for Int and Bool above 
        if(!ctx.EqualityAny(from, [ TypString, Typ.WithNoLocation.Void ]) 
            && ctx.Equality(to, TypString))
            return Explicit;

        return None;
    }

    public override string ToString()
    {
        var sb = new StringBuilder().Append("Conv(");

        if(Exists)
        {
            sb.Append("Exists,");
            sb.Append(IsExplicit ? "Explicit" : "Implicit");
            if(IsIdentity)
            {
                sb.Append(',');
                sb.Append("Identity");
            }
        }
        else
        {
            sb.Append("None");
        }
        return sb.Append(')').ToString();
    }
}