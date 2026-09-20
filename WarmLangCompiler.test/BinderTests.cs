// namespace WarmLangCompiler.test;

// using System.Collections.Immutable;
// using WarmLangAST.Parsed;
// using WarmLangAST.Typs;
// using WarmLangLexerParser;
// using WarmLangUtility;
// using WarmLangUtility.ErrorReporting;
// using WarmLangCompiler.Binding.Lower;
// using WarmLangAST.Parsed.NameAccess;
// using WarmLangAST;

// public class BinderTests
// {
//     private readonly ErrorWarrningBag _diag;

//     private static readonly Typ _syntaxInt = new TInt(new TextLocation(1,1, length:3));
//     private static readonly Typ _syntaxIntList = new TList(new TextLocation(1,1,length:3+2),_syntaxInt);

//     private readonly Binder _binder;
//     private readonly BinderTypeScope _binderTypeScope;
//     public BinderTests()
//     {
//         _diag = new ErrorWarrningBag();
//         _binder = new Binder(_diag);

//         _binderTypeScope = new BinderTypeScope(_diag);


//     }

//     private static BlockStatement CreateBlockStatement(params StatementNode[] statements) => new(MakeToken(TCurLeft,1,1), statements.ToList(), MakeToken(TCurRight,1,1));
//     private static TypedBlockStatement CreateBoundBlockStatement(StatementNode syntax, params TypedStatement[] statements) => new(syntax, statements.ToImmutableArray());
//     private TypedProgram CreateBoundProgram(params TypedStatement[] statements) 
//     {
//         var globals = statements.Where(s => s is TypedVarDeclaration).Select(s => (TypedVarDeclaration)s).ToImmutableArray();
//         var body = statements.Where(s => s is not TypedFunctionDeclaration or TypedVarDeclaration).ToImmutableArray();
//         var scriptMain = FunctionFactory.CreateMain("__wl_script_main");
//         var typeInfo = _binderTypeScope.ToProgramTypeMemberInformation();

//         var functions = ImmutableDictionary<Function, TypedBlockStatement>.Empty
//         .Add(
//             scriptMain, Lowerer.LowerBody(scriptMain, new TypedBlockStatement(body[0].Node, body), _binderTypeScope)
//         );
//         // var typeMembers = new ReadOnlyDictionary<Typ,IList<MemberSymbol>>(BuiltinMembers.CreateMembersForBuiltins());

//         // var typeInfoDict = new Dictionary<Typ, TypeInformation>();
//         // foreach(var (type, fields) in BuiltinMembers.CreateMembersForBuiltins())
//         // {
//         //     typeInfoDict[type] = new TypeInformation(type, fields.ToList(), new());
//         // }

//         // var declaredTypes = new List<Typ>().AsReadOnly();
//         // var typeInfo = new TypeMemberInformation(typeInfoDict.AsReadOnly(), declaredTypes);


//         return new TypedProgram(null, scriptMain, functions, typeInfo, globals);
//     }
//     private static ConstExpression ConstCreater(int val) => new(val, new TextLocation(1,1));
//     private static LocatableName MakeName(string name) => Factory.Name(name, new TextLocation(1,1, length:name.Length));

//     private static ASTRoot MakeRoot(params StatementNode[] statements)
//     {
//         var children = statements.Select(s => (TopLevelNode) (s switch {
//                                                 VarDeclaration var => new TopLevelVarDeclaration(var),
//                                                 FuncDeclaration func => new TopLevelFuncDeclaration(func),
//                                                 _ => new TopLevelArbitraryStament(s)
//                                                 }))
//                                   .ToList();
//         return new ASTRoot(children);
//     }

//     [Fact]
//     public void BindVariableDeclarationForConstantInteger()
//     {
//         //int x = 5;
//         var vardecl = new VarDeclaration(_syntaxInt,MakeName("x"), ConstCreater(5));
//         var input = MakeRoot(vardecl);    
//         var expected = CreateBoundProgram(
//             new TypedVarDeclaration(vardecl, 
//                 new GlobalVariableSymbol("x", Typ.Int), 
//                 new TypedConstantExpression(ConstCreater(5), Typ.Int))
//         );

//         var boundProgram = _binder.BindProgram(input);

//         //Some funky fluent assertions happen when using "BeEquivalentTo" on the boundProgram
//         //boundProgram.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
//         boundProgram.GlobalVariables.Should().BeEquivalentTo(expected.GlobalVariables);
//         boundProgram.Entry.Should().BeEquivalentTo(expected.Entry);
//         _diag.Should().BeEmpty();
//     }

//     [Fact]
//     public void BindVariableDeclarationOfTypeIntToList()
//     {
//         //int x = [5];
//         var rhs = new ListInitExpression(
//                     MakeToken(TBracketLeft,1,1),
//                     new List<ExpressionNode>()
//                     {
//                         ConstCreater(5)
//                     },
//                     MakeToken(TBracketRight,1,1));
//         var varDecl = new VarDeclaration(_syntaxInt,MakeName("x"),rhs);
//         var input = MakeRoot(varDecl);
//         var rhsType = _binderTypeScope.GetOrCreateListType(Typ.Int);
//         var expected = CreateBoundProgram(
//             new TypedVarDeclaration(varDecl,new GlobalVariableSymbol("x", Typ.Int),
//                 new TypedListExpression(
//                     rhs, rhsType,
//                     new TypedExpression[]{new TypedConstantExpression(ConstCreater(5), Typ.Int)}.ToImmutableArray())
//             )
//         );
//         var expectedErrorBag = new ErrorWarrningBag();
//         expectedErrorBag.ReportCannotConvertToType(rhs.Location, Typ.Int, rhsType);

//         var boundProgram = _binder.BindProgram(input);

//         boundProgram.Should().NotBeEquivalentTo(expected);
//         _diag.Should().BeEquivalentTo(expectedErrorBag);
//     }

//     [Fact]
//     public void BindVariableDeclarationOfEmptyList()
//     {
//         //int[] x = [];
//         string input = "int[] x = [];";
//         var parsed = new Parser(Lexer.FromString(input, _diag).Lex(), _diag).Parse();

//         //test
//         var bound = _binder.BindProgram(parsed);

//         bound.ToString().Should().Be("__wl_script_main() {(List`15<P0> x = []), (return)}");
//         _diag.Should().BeEmpty();
//         _diag.Should().BeEmpty();
//     }

//     [Fact]
//     public void BindAccessToUndeclaredVariable()
//     {
//         //x;
//         var nameAccess = new NameAccess(Factory.Name("x", new TextLocation(0,0)));
//         var accessExpr = new AccessExpression(nameAccess);
//         var exprStmnt = new ExprStatement(accessExpr);
//         var input = MakeRoot(exprStmnt);
//         var expected = CreateBoundProgram(new TypedErrorStatement(exprStmnt));

//         var expectedErrorBag = new ErrorWarrningBag();
//         expectedErrorBag.ReportNameDoesNotExist(nameAccess.Location, nameAccess.Name);

//         var boundProgram = _binder.BindProgram(input);

        
//         boundProgram.GlobalVariables.Should().BeEquivalentTo(expected.GlobalVariables);
//         boundProgram.Entry.Should().BeEquivalentTo(expected.Entry);
//         _diag.Should().BeEquivalentTo(expectedErrorBag);
//     }

//     [Fact]
//     public void BindListConcatenationWithEmptyListWithExplicitType()
//     {
//         // [] int + [2];
//         string input = "[] int + [2];";
//         var parsed = new Parser(Lexer.FromString(input, _diag).Lex(), _diag).Parse();

//         //test
//         var bound = _binder.BindProgram(parsed);

//         bound.ToString().Should().Be("__wl_script_main() {(((int)[] + [Cst 2]);), (return)}");
//         _diag.Should().BeEmpty();
//     }

//     [Fact]
//     public void BindListConcatenationWithEmptyListWithNoExplicitTypeSucceeds()
//     {
//         // [] + [2];
//         string input = "[] + [2];";
//         var parsed = new Parser(Lexer.FromString(input, _diag).Lex(), _diag).Parse();

//         //test
//         var bound = _binder.BindProgram(parsed);

//         bound.ToString().Should().Be("__wl_script_main() {(([] + [Cst 2]);), (return)}");
//         _diag.Should().BeEmpty();
//     }
// }