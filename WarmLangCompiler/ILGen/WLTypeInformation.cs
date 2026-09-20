using Mono.Cecil;
using WarmLangAST.Typed;
using WarmLangAST.Typs;


namespace WarmLangCompiler.ILGen;
public sealed class WLTypeInformation
{
    public WLTypeInformation(Typ wltype, TypeDefinition typeDef, MethodDefinition constructor, Dictionary<string, FieldReference> memberSymbolToField)
    {
        WlType = wltype;
        TypeDef = typeDef;
        Constructor = constructor;
        Fields = memberSymbolToField;
    }

    public WLTypeInformation(Typ wltype, MethodReference constructor, Dictionary<string, FieldReference> memberSymbolToField)
    {
        WlType = wltype;
        TypeDef = null!;
        Constructor = constructor;
        Fields = memberSymbolToField;
    }

    public Typ WlType { get; }
    public TypeDefinition TypeDef { get; }
    public MethodReference Constructor { get; }
    public Dictionary<string, FieldReference> Fields { get; }
}