using System.Collections.Immutable;
using WarmLangAST;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangCompiler.TypeCheck;

namespace WarmLangCompiler.Lowering;

public sealed class EliminateLocalFunctions(TypedProgram program)
{
    private readonly ITypeContext ctx = program.TypeContext;

    public TypedProgram RewriteProgram()
    {
        var loweredFunctions = program.Functions
            .Select(kv => (kv.Key, Value: RewriteFunction(kv.Key, kv.Value)))
            .ToImmutableDictionary(kv => kv.Key, kv => kv.Value);

        return new TypedProgram(program.Main, loweredFunctions, program.GlobalVariables, ctx);
    }

    private TypedBlockStatement RewriteFunction(Function function, TypedBlockStatement body)
    {
        return body;
    }

    private TypedStatement RewriteStatement(TypedStatement statement, Dictionary<Function, Function> liftedFunctions)
    {
        switch (statement)
        {
            case TypedBlockStatement block:
                var statements = ImmutableArray.CreateBuilder<TypedStatement>();
                foreach(var stmnt in block.Statements)
                {
                    if (stmnt is TypedFunctionDeclaration fun)
                    {
                       //Goal is to instead of declaration
                       // We leave an object:
                       // class closure_1<FreeTypeParemeters> {
                       //    freevariables: ...
                       //    T invoke(fun.args) { return lifted_fun.name(this, fun.args) }
                       // }
                       // and then in the body we 
                       //   var fun.name = new closure_1<FreeTypeParameters>(freevariables);
                       // and any use of the function is then just
                       //   fun.name.invoke(fun.args)
                       //
                    }
                    var rwrten = RewriteStatement(stmnt, liftedFunctions); 
                    statements.Add(rwrten);
                }
                return new TypedBlockStatement(block.Node, statements.ToImmutable());
            case TypedFunctionDeclaration fun:
                throw new Exception("shouldn't happen");
            default:
                return statement;
            
        }
    }

    /** The point is that a local function may use variables and/or type parameters from the enclosing function, 
      * so we need to find these and add them to the lifted function. ...
      */
    private (HashSet<Variable> FreeVariables, HashSet<TParameter> FreeTypeVariables) FreeVariables(TypedBlockStatement typedBlockStatement)
    {
        var freeVars = new HashSet<Variable>();
        var freeTypeVars = new HashSet<TParameter>();
        return (freeVars, freeTypeVars);
    }
}