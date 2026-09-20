namespace WarmLangCompiler.Interpreter;

using System.Text;
using WarmLangCompiler.Interpreter.Values;
using WarmLangAST.Typed;

public sealed class VariableEnv : IAssignableEnv<Variable,Value>
{
    private readonly List<Dictionary<Variable,Value>> env;

    private Dictionary<Variable, Value> _globalScope => env[0];
    public VariableEnv()
    {
        env = [[]];
    }

    public (Value, IEnv<Variable, Value>) Declare(Variable name, Value value)
    {
        Dictionary<Variable, Value> scope;
        if(name is GlobalVariable)
            scope = _globalScope;
        else
            scope = env.Last();
        scope[name] = value;
        return (value, this);
    }

    public (Value, IAssignableEnv<Variable, Value>) Assign(Variable name, Value value)
    {
        if(name is GlobalVariable && _globalScope.ContainsKey(name))
        {
            _globalScope[name] = value;
            return (value, this);
        } else {
            for (int i = env.Count - 1; i >= 0 ; i--)
            {
                var scope = env[i];
                if(scope.ContainsKey(name))
                {
                    scope[name] = value;
                    return (value, this);
                }
            }
        }
        throw new Exception($"Name {name} does not exist");
    }

    public Value Lookup(Variable name)
    {
        if(name is GlobalVariable && _globalScope.TryGetValue(name, out var value))
            return value;
        else 
        {
            for (int i = env.Count - 1; i >= 0 ; i--)
            {
                var scope = env[i];
                if(scope.TryGetValue(name, out var res))
                {
                    return res;
                }
            }
        }
        throw new Exception($"Variable {name} has not been declared.");
    }

    public IEnv<Variable, Value> Pop()
    {
        if(env.Count > 0)
            env.RemoveAt(env.Count-1);
        return this;
    }

    public IEnv<Variable, Value> Push()
    {
        env.Add(new Dictionary<Variable, Value>());
        return this;
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < env.Count; i++)
        {
            var layer = env[i];
            sb.Append($"Layer: {i}");
            for (int j = 0; j < i; j++)
            {
                sb.Append(' ');
            }
            foreach(var variable in layer.Keys)
            {
                if (variable is ScopedVariableSymbol s)
                    sb.Append($"('{s.BelongsTo?.Name})");
                sb.Append($"{variable}-({layer[variable]}),");
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }
}