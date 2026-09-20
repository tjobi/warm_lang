namespace WarmLangCompiler.Symbols;

public abstract class VariableSymbol(string name, Typ type) : EntitySymbol(name, type)
{
    public override string ToString() => $"{Type} {Name}";
}

public abstract class ScopedVariableSymbol : VariableSymbol
{
    public ScopedVariableSymbol(string name, Typ type)
    : base(name, type) { }

    public ScopedVariableSymbol(string name, Typ type, FunctionSymbol belongsTo)
    : this(name, type)
    {
        BelongsTo = belongsTo;
    }

    public FunctionSymbol? BelongsTo { get; set; }

    public FunctionSymbol BelongsToOrThrow => BelongsTo ?? throw new Exception($"Some assumption is wrong - {this} doesn't belong to any function");
}

public sealed class LocalVariableSymbol : ScopedVariableSymbol
{
    public LocalVariableSymbol(string name, Typ type, FunctionSymbol belongsTo)
    : base(name, type, belongsTo) { }
}