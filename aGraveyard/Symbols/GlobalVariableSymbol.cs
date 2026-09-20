namespace WarmLangCompiler.Symbols;

public class GlobalVariableSymbol : VariableSymbol
{
    public GlobalVariableSymbol(string name, Typ type) : base(name, type) { }

    public override string ToString() => $"Global:{base.ToString()}";
}