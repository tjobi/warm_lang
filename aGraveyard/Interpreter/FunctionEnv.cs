using System.Collections.Immutable;
using WarmLangCompiler.Binding;
using WarmLangAST.Typed;

namespace WarmLangCompiler.Interpreter;

public sealed class FunctionEnv : IEnv<Function, TypedBlockStatement>
{
    private readonly IList<IDictionary<Function, TypedBlockStatement>> environment;

    public FunctionEnv()
    {
        environment = new List<IDictionary<Function, TypedBlockStatement>>
        {
            new Dictionary<Function, TypedBlockStatement>()
        };
    }

    public FunctionEnv(IImmutableDictionary<Function, TypedBlockStatement> initial)
    :this()
    {
        if(environment.Count == 0)
            environment.Add(new Dictionary<Function, TypedBlockStatement>());
        var globalScope = environment[0];
        foreach(var funcAndBody in initial)
        {
            globalScope.Add(funcAndBody);
        }
    }

    public (TypedBlockStatement, IEnv<Function, TypedBlockStatement>) Declare(Function name, TypedBlockStatement body)
    {
        var latestFuncScope = environment[^1];
        if(latestFuncScope.ContainsKey(name))
            throw new Exception("BoundFuncEnv -> Function is already defined");
        
        latestFuncScope.Add(name, body);
        return (body, this);
    }

    public TypedBlockStatement? Lookup(Function name)
    {
        for (int i = environment.Count - 1; i >= 0 ; i--)
        {
            var scope = environment[i];
            if(scope.TryGetValue(name, out var res))
            {
                return res;
            }
        }
        return null;
    }

    public IEnv<Function, TypedBlockStatement> Pop()
    {
        if(environment.Count > 0)
            environment.RemoveAt(environment.Count-1);
        return this;
    }

    public IEnv<Function, TypedBlockStatement> Push()
    {
        environment.Add(new Dictionary<Function, TypedBlockStatement>());
        return this;
    }
}