using WarmLangAST.Typed;

namespace WarmLangCompiler.Lowering.ControlFlow;

internal sealed record Edge(BasicBlock From, BasicBlock To, TypedExpression? Condition = null);
