using WarmLangCompiler.Utils;
using WarmLangCompiler.ILGen;
using WarmLangLexerParser;
using WarmLangAST.Parsed;
using WarmLangUtility.ErrorReporting;
using WarmLangCompiler.TypeCheck;
using WarmLangCompiler.Lowering;

var DEFAULT_PROGRAM = "SyntaxTest/test.wl";

ParsedArgs? parsedArgs = ArgsParser.ParseArgs(args, DEFAULT_PROGRAM);
if (parsedArgs is null) return (int)ExitCodes.InvalidArgs;
ParsedArgs pArgs = parsedArgs.Value;

var program = pArgs.Program;
var outfile = pArgs.OutPath ?? Path.Combine(Directory.GetCurrentDirectory(), Path.GetFileName(program));
if(Path.GetExtension(outfile) != ".dll")
{
    outfile = Path.ChangeExtension(outfile, ".dll");
}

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

typedProgram = new EliminateLocalFunctions(diagnostics, typedProgram).RewriteProgram();

Console.WriteLine($"Eliminated local functions: {typedProgram}");

typedProgram = new Lowerer(typedProgram).RewriteProgram();

File.WriteAllText(outfile, string.Empty);

Emitter.EmitProgram(outfile, typedProgram, diagnostics, debug: pArgs.EmitterDebug);
DisplayErrorsAndWarnings();
if (diagnostics.AnyError())
{
    Console.WriteLine("Exitting...");
    return (int)ExitCodes.CompilationError;
}
DefaultRuntimeConfig.Write(outfile);
Console.WriteLine($"Compiled '{program}' to '{outfile}'");
return (int)ExitCodes.Success;


void DisplayErrorsAndWarnings()
{
    foreach (var record in diagnostics)
    {
        if (record.IsError) Console.ForegroundColor = ConsoleColor.Red;
        else Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(record);
    }
    Console.ResetColor();
}