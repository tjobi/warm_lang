using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public abstract class TypedName : LocatableName
{
    public Typ Type { get; }

    public TypedName(LocatableName name, Typ type) : this(name.Name, type, name.Location){}

    public TypedName(string name, Typ type, TextLocation location) : base(name, location)
    {
        Type = type;
    }

    public static bool operator ==(TypedName? left, TypedName? right) 
    {
        if (left is null || right is null) return false;
        return left.Equals(right);
    }
    public static bool operator !=(TypedName? left, TypedName? right) => !(left == right);

    public override bool Equals(object? obj)
    {
        if (obj is TypedName other)
        {
            return Name == other.Name && Type.Equals(other.Type);
        }
        return false;
    }

    public override int GetHashCode()
    {
        return Name.GetHashCode() ^ Type.GetHashCode();
    }
}
