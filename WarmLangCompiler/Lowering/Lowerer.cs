using System.Collections.Immutable;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangAST.Parsed;
using WarmLangCompiler.Typed.Lower;

namespace WarmLangCompiler.Lowering;

public class Lowerer(TypedProgram program)
{   
    private int _nextLabelNum = 0;
    private readonly ITypeContext ctx = program.TypeContext;
    public TypedProgram RewriteProgram()
    {
        var loweredFunctions = program.Functions
                               .Select(kv => (kv.Key, LowerBody(kv.Key, kv.Value)))
                               .ToImmutableDictionary(kv => kv.Key, kv => kv.Item2);
        return new TypedProgram(program.Main, loweredFunctions, program.GlobalVariables, program.TypeContext);
    }

    private Label GenerateLabel() => new(_nextLabelNum++);

    private TypedBlockStatement Block(TypedStatement syntax, params TypedStatement[] statements)
    {
        return new(syntax.Node, [.. statements]);
    }

    public TypedBlockStatement LowerBody(Function function, TypedBlockStatement blockStatement)
    {
        return Flatten(function, RewriteBlockStatement(blockStatement));
    }

    private TypedBlockStatement Flatten(Function? function, TypedBlockStatement statement)
    {
        var flatStatements = ImmutableArray.CreateBuilder<TypedStatement>();
        var stack = new Stack<TypedStatement>();

        foreach(var stmnt in statement.Statements)
        {
            stack.Push(stmnt);
            while(stack.Count != 0)
            {
                var current = stack.Pop();
                if(current is TypedBlockStatement bs)
                {
                    for (int i = bs.Statements.Length - 1; i >= 0 ; i--)
                    {
                        stack.Push(bs.Statements[i]);
                    }
                } else 
                {
                    flatStatements.Add(current);
                }
            }
        }
        if (function is not null)
        {
            var last = flatStatements.LastOrDefault();
            var funcReturnsVoid = ctx.Equality(function.ReturnType, Typ.WithNoLocation.Void);
            if (funcReturnsVoid && last is null or not TypedReturnStatement)
            {
                flatStatements.Add(new TypedReturnStatement(statement.Node));
            }
        }

        return new TypedBlockStatement(statement.Node, flatStatements.ToImmutable());
    }

    public TypedStatement RewriteStatement(TypedStatement statement)
    {
        return statement switch
        {
            TypedWhileStatement wile => RewriteWhileStatement(wile),
            TypedIfStatement iff when iff.Else is not null => RewriteIfElseStatement(iff),
            TypedIfStatement iff => RewriteIfStatement(iff),
            TypedBlockStatement block => RewriteBlockStatement(block),
            _ => statement,
        };
    }

    private TypedBlockStatement RewriteBlockStatement(TypedBlockStatement block)
    {
        var statements = ImmutableArray.CreateBuilder<TypedStatement>();

        foreach(var stmnt in block.Statements)
        {
            if (stmnt is TypedFunctionDeclaration) continue;
            var rwrten = RewriteStatement(stmnt); 
            statements.Add(rwrten);
        }
        var rewritten = new TypedBlockStatement(block.Node, statements.ToImmutable());
        return rewritten;
    }

    private TypedStatement RewriteWhileStatement(TypedWhileStatement wile)
    {
        //   goto <labelCondition>
        // labelWhilebody:
        //   <whileBody>
        //   <whileContinuation>
        // labelCondition:
        //   if (condition) goto <labelWhileBody>; else goto <labelWhileEnd>;
        // labelWhileEnd:
        // ..
        var labelCondition = GenerateLabel();
        var labelWhileBody = GenerateLabel();
        var labelWhileEnd = GenerateLabel();
        var builder = ImmutableArray.CreateBuilder<TypedStatement>();
        builder.Add(new TypedGoto(wile.Node, labelCondition));
        builder.Add(new TypedLabel(wile.Node, labelWhileBody));
        builder.Add(wile.Body);
        foreach(var cont in wile.Continue)
        {
            builder.Add(new TypedExprStatement(new ExprStatement(cont.Node), cont));
        }
        builder.Add(new TypedLabel(wile.Node, labelCondition));
        builder.Add(new TypedConditionalGoto(wile.Node, wile.Condition, labelWhileBody, labelWhileEnd, fallThroughBranch: false));
        builder.Add(new TypedLabel(wile.Node, labelWhileEnd));
        return RewriteStatement(new TypedBlockStatement(wile.Node, builder.ToImmutable()));
    }

    private TypedStatement RewriteIfStatement(TypedIfStatement iff)
    {
        //   if (condition) goto <labelThent>; else goto <labelEnd>
        // labelThen
        //   *code for thenBranch*
        // labelEnd:
        var labelThen = GenerateLabel();
        var labelEnd = GenerateLabel();
        var result = Block(iff,
            new TypedConditionalGoto(iff.Node, iff.Condition, labelThen, labelEnd),
            new TypedLabel(iff.Node, labelThen),
            iff.Then,
            new TypedLabel(iff.Node, labelEnd)
        );
        return RewriteStatement(result);
    }

    private TypedStatement RewriteIfElseStatement(TypedIfStatement iff)
    {
        //   if (condition) goto labelThen; else goto <labelElse>;
        // labelThen:
        //   *code for thenBranch*
        //   goto <labelIfElseEnd>
        // labelElse:
        //   <elseBranch>
        // labelIfElseEnd:
        var labelThen = GenerateLabel();
        var labelElse = GenerateLabel();
        var labelEnd = GenerateLabel();
        var result = Block(iff,
            new TypedConditionalGoto(iff.Node, iff.Condition, labelThen, labelElse),
            new TypedLabel(iff.Node, labelThen),
            iff.Then,
            new TypedGoto(iff.Node, labelEnd),
            new TypedLabel(iff.Node, labelElse),
            iff.Else!,
            new TypedLabel(iff.Node, labelEnd)
        );
        return RewriteStatement(result);
    }
}