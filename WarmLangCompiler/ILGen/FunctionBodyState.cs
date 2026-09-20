using Mono.Cecil.Cil;
using WarmLangAST.Typed;
using WarmLangCompiler.Typed.Lower;

namespace WarmLangCompiler.ILGen;

public sealed class FunctionBodyState(Function func)
{
    public Dictionary<Label, Instruction> Labels { get; } = [];
    public Dictionary<Variable, VariableDefinition> Locals { get; } = [];
    public Dictionary<int, Label> AwaitingLabels { get; } = [];
    public Function Func { get; } = func;
}