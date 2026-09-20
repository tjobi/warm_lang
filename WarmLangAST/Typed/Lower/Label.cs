namespace WarmLangCompiler.Typed.Lower;

public class Label
{
    public Label(int labelNum)
    {
        Name = $"L{labelNum}";
    }

    public string Name { get; }

    public override string ToString() => Name;
}