namespace WarmLangAST.Typs;

public abstract class Typ(TextLocation location) : ILocatable
{
    public TextLocation Location { get; } = location;

    public abstract override string ToString();

    public static bool operator ==(Typ? a, Typ? b) => TypEquals(a, b);
    public static bool operator !=(Typ? a, Typ? b) => !TypEquals(a, b);
    public override bool Equals(object? obj) => obj is Typ other && TypEquals(this, other);
    public override int GetHashCode() => ToString().GetHashCode();

    private static readonly EqualityComparer<Typ> TypComparer = EqualityComparer<Typ>.Create(TypEquals);

    public static bool TypEquals(Typ? a, Typ? b)
    {
        if (a is null && b is null)
            return true;
        if (a is null || b is null)
            return false;
        switch (a, b)
        {
            case (TError, TError):
            case (BadTyp, BadTyp):
            case (TInt, TInt):
            case (TBool, TBool):
            case (TString, TString):
            case (TVoid, TVoid):
                return true;
            case (TName an, TName bn):
                return an.Name == bn.Name;
            case (TParameter parameter, TParameter otherParameter):
                return parameter.Name == otherParameter.Name;
            case (TApp aApp, TApp bApp):
                return TypEquals(aApp.Type, bApp.Type)
                    && aApp.TypeArguments.SequenceEqual(bApp.TypeArguments, TypComparer);
            case (TFun aFunc, TFun bFunc):
                return TypEquals(aFunc.ReturnType, bFunc.ReturnType)
                    && aFunc.ParameterTypes.SequenceEqual(bFunc.ParameterTypes, TypComparer);
            default:
                return false;
        }
    }

    private static TName ListType(TextLocation loc) => new("List", loc);

    // Difference between BadTyp and TError:
    //   BadType: is a bad parse
    //   TError : is a typing error ....
    public static BadTyp Bad(TextLocation location) => new(location);
    public static TError Error(TextLocation location) => new(location);
    public static TVoid Void(TextLocation location) => new(location);
    public static TInt Int(TextLocation location) => new(location);
    public static TBool Bool(TextLocation location) => new(location);
    public static TString String(TextLocation location) => new(location); 
    public static TApp List(TextLocation location, Typ innerType) => App(ListType(location), [innerType], location);
    public static TName Name(LocatableName name) => new(name.Name, name.Location);
    public static TName Name(string name, TextLocation location) => new(name, location);
    public static TParameter Parameter(LocatableName name) => new(name);
    public static TParameter Parameter(string name, TextLocation location) => new(new LocatableName(name, location));
    public static TVar Var(int id, TextLocation location) => new(id, location);
    public static TFun Fun(Typ returnType, IEnumerable<Typ> parameterTypes, TextLocation location) 
    {
        return new TFun(returnType, [..parameterTypes], location);
    }
    public static TFun Fun(Typ returnType, IReadOnlyList<Typ> parameterTypes, TextLocation location) 
    {
        return new TFun(returnType, parameterTypes, location);
    }
    public static TApp App(Typ t1, IEnumerable<Typ> typeArguments, TextLocation location) 
    {
        return new TApp(t1, [..typeArguments], location.AsLocatable());
    }

    public static class WithNoLocation
    {
        public static readonly TError Error = new(TextLocation.EmptyFile);
        public static readonly TVoid Void = new(TextLocation.EmptyFile);
        public static readonly TVoid TypVoid = Void;
        public static readonly TInt Int = new(TextLocation.EmptyFile);
        public static readonly TBool Bool = new(TextLocation.EmptyFile);
        public static readonly TString String = new(TextLocation.EmptyFile);
        public static readonly TString TypString = String;
        public static readonly TName ListName = ListType(TextLocation.EmptyFile);
        public static TApp List(Typ innerType) => App(ListName, [innerType], TextLocation.EmptyFile);
        public static TName Name(string name) => new(name, TextLocation.EmptyFile);
        public static TParameter TypParameter(string name) => new(new LocatableName(name, TextLocation.EmptyFile));
        public static TFun Fun(Typ ret, IEnumerable<Typ> paramTypes) => new(ret, [..paramTypes], TextLocation.EmptyFile);
    }
}
