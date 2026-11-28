using WarmLangCompiler.Utils;
using WarmLangCompiler.ILGen;
using WarmLangLexerParser;
using WarmLangAST.Parsed;
using WarmLangUtility.ErrorReporting;
using WarmLangCompiler.TypeCheck;
using WarmLangCompiler.Lowering;
using WarmLangUtility;

var DEFAULT_PROGRAM = "SyntaxTest/test.wl";

if (ArgsParser.ParseArgs(args, DEFAULT_PROGRAM) is not ParsedArgs pArgs)
    return (int)ExitCodes.InvalidArgs;

var program = pArgs.Program;
var outfile = pArgs.OutPath ?? Path.Combine(Directory.GetCurrentDirectory(), Path.GetFileName(program));
if(Path.GetExtension(outfile) != ".dll")
{
    outfile = Path.ChangeExtension(outfile, ".dll");
}

var logger = new ConsoleLogger(pArgs.HasDebugOptions);
var diagnostics = new ErrorWarrningBag();
var lexer = Lexer.FromFile(program, diagnostics);
var tokens = lexer.Lex();

if(pArgs.LexerDebug)
{
    foreach(var token in tokens) Console.WriteLine(token);
    if(diagnostics.Any())
    {
        Console.WriteLine("--Lexer problems--");
        DisplayErrorsAndWarnings();
    }
}

var parser = new Parser(tokens, diagnostics);
var root = parser.Parse();
if(pArgs.ParserDebug)
{
    Console.WriteLine($"Parsed:\n\t{root}");
    if(diagnostics.Any())
    {
        Console.WriteLine("--Parser problems--");
        DisplayErrorsAndWarnings();
    }
}

var checker = new TypeChecker(diagnostics);
var typedProgram = checker.TypeCheck(root);
if(pArgs.BinderDebug) Console.WriteLine($"Bound: {typedProgram}");

if(diagnostics.AnyError())
{
    Console.WriteLine("--Compilation failed on: --");
    DisplayErrorsAndWarnings();
    Console.WriteLine("Exitting...");
    return (int)ExitCodes.CompilationError;
}

typedProgram = new EliminateLocalFunctions(diagnostics, logger, typedProgram).RewriteProgram();
typedProgram = new Lowerer(typedProgram).RewriteProgram();

File.WriteAllText(outfile, string.Empty);

Emitter.EmitProgram(outfile, typedProgram, diagnostics, logger, debug: pArgs.EmitterDebug);
DisplayErrorsAndWarnings();
if (diagnostics.AnyError())
{
    logger.Log("Exitting...");
    return (int)ExitCodes.CompilationError;
}
DefaultRuntimeConfig.Write(outfile);
logger.Log($"Compiled '{program}' to '{outfile}'");
return (int)ExitCodes.Success;


void DisplayErrorsAndWarnings()
{
    foreach (var record in diagnostics)
    {
        if (record.IsError) logger.LogError(record);
        else logger.LogWarning(record);
    }
}