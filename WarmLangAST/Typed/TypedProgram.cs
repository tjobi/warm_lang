using System.Collections.Immutable;

namespace WarmLangAST.Typed;

public sealed class TypedProgram(Function? main, 
                                 ImmutableDictionary<Function, TypedBlockStatement> functions,
                                 ImmutableArray<TypedVarDeclaration> globalVariables, 
                                 ITypeContext typectx)
{
    public ITypeContext TypeContext {get;} = typectx;
    public Function? Main { get; init; } = main;
    public ImmutableDictionary<Function, TypedBlockStatement> Functions { get; init; } = functions; 
    public ImmutableArray<TypedVarDeclaration> GlobalVariables { get; init; } = globalVariables;

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();
        if(Main is not null)
            sb.AppendLine($"Main: {Main}");
        foreach(var (func, body) in Functions)
        {
            sb.AppendLine($"Function: {func}");
            sb.AppendLine($"Body: {body}");
        }
        foreach(var global in GlobalVariables)
        {
            sb.AppendLine($"Global: {global}");
        }
        return sb.ToString();
    }
}
