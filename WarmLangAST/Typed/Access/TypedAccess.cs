using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public abstract class TypedAccess(ILocatable Location, Typ type) : ILocatable
{
    public Typ Type { get; } = type;

    public TextLocation Location { get; } = Location.Location;

    public abstract override string ToString();
}

public sealed class TypedInvalidAccess : TypedAccess 
{
    public TypedInvalidAccess(): base(TextLocation.EmptyFile.AsLocatable(), Typ.WithNoLocation.Error) { }

    public override string ToString() => "InvalidAccess";
}

public abstract class TypedAccessWithTarget(ILocatable loc, TypedAccess target, Typ type) : TypedAccess(loc, type)
{
    public TypedAccess Target { get; } = target;
}
