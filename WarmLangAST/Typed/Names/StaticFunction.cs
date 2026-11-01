using System.Collections.Immutable;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class StaticFunction(LocatableName name,
                                   ImmutableArray<TParameter>? typeParameters,
                                   ImmutableArray<Parameter> parameters,
                                   TFun fType,
                                   bool isGlobal = true)
 : Function(name, typeParameters, parameters, fType, isGlobal: isGlobal)
{
}