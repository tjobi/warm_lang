namespace WarmLangAST;

public abstract class Constant(TextLocation location) : ILocatable
{
    public TextLocation Location { get; } = location;
    public abstract object GetValue();
    public T GetTypedValue<T>() 
    {
        if(GetValue() is T v) 
        {
            return v;
        }
        throw new Exception($"{nameof(Constant)} someone had a wrong assumption of value '{GetValue()}' - typeof({GetValue().GetType()})");
    }

    public static Constant FromValue(object val, ILocatable location) => FromValue(val, location.Location);
    public static Constant FromValue(object val, TextLocation location)
    {
        return val switch
        {
            int i => new IntConstant(i, location),
            bool b => new BoolConstant(b, location),
            string s => new StringConstant(s, location),
            _ => throw new ArgumentException($"Unsupported constant type: {val.GetType()}")
        };
    }
}

public sealed class IntConstant(int value, TextLocation location) : Constant(location)
{
    public int Value { get; } = value;

    public override string ToString() => Value.ToString();
    public override object GetValue() => Value;
}

public sealed class BoolConstant(bool value, TextLocation location) : Constant(location)
{
    public bool Value { get; } = value;
    public override string ToString() => Value ? "true" : "false";
    public override object GetValue() => Value;
}

public sealed class StringConstant(string value, TextLocation location) : Constant(location)
{
    public string Value { get; } = value;
    public override string ToString() => $"\"{Value}\"";
    public override object GetValue() => Value;
}

public sealed class NullConstant(TextLocation location) : Constant(location)
{
    public override string ToString() => "null";
    public override object GetValue() => null!;
}
