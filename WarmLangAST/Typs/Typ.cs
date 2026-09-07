namespace WarmLangAST.Typs;

public abstract class Typ(TextLocation location) : ILocatable
{
    public TextLocation Location { get; } = location;

    public abstract override string ToString();

    public static bool operator ==(Typ? a, Typ? b) => TypEquals(a, b);
    public static bool operator !=(Typ? a, Typ? b) => !TypEquals(a, b);
    public override bool Equals(object? obj) => obj is Typ other && TypEquals(this, other);
    public override int GetHashCode() => ToString().GetHashCode();

    public static bool TypEquals(Typ? a, Typ? b)
    {
        if (a is null && b is null)
            return true;
        if (a is null || b is null)
            return false;
        switch (a, b)
        {
            case (BadTyp, BadTyp):
            case (TInt, TInt):
            case (TBool, TBool):
            case (TString, TString):
                return true;
            case (TList aList, TList bList):
                return TypEquals(aList.InnerType, bList.InnerType);
            case (TName an, TName bn):
                return an.Name == bn.Name;
            case (TParameter parameter, TParameter otherParameter):
                return parameter.Name == otherParameter.Name;
            case (TApp aApp, TApp bApp):
                if (!TypEquals(aApp.GenericType, bApp.GenericType))
                    return false;
                if (aApp.TypeArguments.Count != bApp.TypeArguments.Count)
                    return false;
                for (int i = 0; i < aApp.TypeArguments.Count; i++)
                {
                    if (!TypEquals(aApp.TypeArguments[i], bApp.TypeArguments[i]))
                        return false;
                }
                return true;
            case (TFun aFunc, TFun bFunc):
                if (!TypEquals(aFunc.ReturnType, bFunc.ReturnType))
                    return false;
                if (aFunc.ParameterTypes.Count != bFunc.ParameterTypes.Count)
                    return false;
                for (int i = 0; i < aFunc.ParameterTypes.Count; i++)
                {
                    if (!TypEquals(aFunc.ParameterTypes[i], bFunc.ParameterTypes[i]))
                        return false;
                }
                return true;
            default:
                return false;
        }
    }
}
