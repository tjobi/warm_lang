namespace WarmLangCompiler.Symbols;

public abstract class Symbol
{
    public Symbol(string name)
    {
        Name = name;
    }

    public string Name { get; }
}

public abstract class EntitySymbol : Symbol
{
    public EntitySymbol(string name, Typ type) : base(name)
    {
        Type = type;
    }

    public Typ Type { get; }

    public abstract override string ToString();
}