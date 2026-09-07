namespace WarmLangLexerParser.test;
using WarmLangUtility.Read;
using WarmLangUtility.ErrorReporting;
using System.Text;
using static SyntaxToken;
using static TokenKind;
using WarmLangLexerParser;
using WarmLangAST.Typs;
using WarmLangAST.Parsed;
using WarmLangUtility;
using WarmLangAST;
using WarmLangAST.Parsed.NameAccess;
using FluentAssertions.Data;
using TypeSyntaxInt = WarmLangAST.Typs.TInt;
using TypeSyntaxList = WarmLangAST.Typs.TList;
using TypeSyntaxString = WarmLangAST.Typs.TString;
using TypeSyntaxNode = WarmLangAST.Typs.Typ;

public class LexerParserTests
{
    private readonly IFileReader _reader;
    private readonly ErrorWarrningBag _diag;

    public LexerParserTests()
    {
        _reader = Substitute.For<IFileReader>();
        _diag = new ErrorWarrningBag();
    }

    private Lexer GetLexer(string input)
    {
        byte[] memory = Encoding.UTF8.GetBytes(input);
        MemoryStream memoryStream = new(memory);
        _reader.GetStreamReader().Returns(new StreamReader(memoryStream));
        FileWindow window = new(_reader);
        return new Lexer(window, _diag);
    }

    private Parser GetParser(Lexer lexer) => new(lexer.Lex(), _diag);
    private Parser GetParser(IList<SyntaxToken> tokens) => new(tokens, _diag);

    private Parser GetParserFromString(string input) => GetParser(GetLexer(input));

    private BlockStatement MakeEntryBlock(TextLocation start, TextLocation end, params StatementNode[] statements)
    {
        var open = MakeToken(TBadToken, start);
        var close = MakeToken(TBadToken, end);
        return new BlockStatement(open, statements.ToList(), close);
    }

    private static LocatableName MakeName(string name, int line, int col) => new(name, new TextLocation(line, col, length: name.Length));
    private static LocatableName MakeName(string name, TextLocation location) => new(name, location);

    private static NameAccess MakeAccess(SyntaxToken token) => new(token.ToName());

    private BlockStatement MakeEntryBlock(string input, params StatementNode[] statements)
    => MakeEntryBlock(new TextLocation(1, 1), new TextLocation(1, input.Length + 1), statements);

    private static ASTRoot MakeRoot(params StatementNode[] topLevelStatements)
    {
        var children = topLevelStatements.Select(s => (TopLevelNode)(s switch
        {
            VarDeclaration var => new TopLevelVarDeclaration(var),
            FuncDeclaration func => new TopLevelFuncDeclaration(func),
            _ => new TopLevelArbitraryStament(s)
        })).ToList();
        return new ASTRoot(children);
    }

    [Fact]
    public void TestLexerCommentShouldSucceed()
    {
        string input =
@"//This here is my comment 1
2 + 2;
//comment two
";
        var expected = new List<SyntaxToken>()
        {
            MakeToken(TConst,2,1, intValue: 2),
            MakeToken(TPlus,2,3),
            MakeToken(TConst,2,5, intValue: 2),
            MakeToken(TSemiColon,2,6),
            MakeToken(TEOF, 3,14)
        };

        var lexer = GetLexer(input);
        var res = lexer.Lex();

        res.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void TestLexerEmptyLineShouldSucceed()
    {
        string input = //keep the string as is, or screws with the line numbers you'd expect, hehe :)
@"int x = 25;

x;

";

        var expectedRes = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TInt,new TextLocation(1,1,length:3)),
            MakeToken(TIdentifier,1, 5, "x"),
            MakeToken(TEqual,1,7),
            MakeToken(TConst,new TextLocation(1,9,length:2), intValue:25),
            MakeToken(TSemiColon,1,11),
            MakeToken(TIdentifier,3,1, "x"),
            MakeToken(TSemiColon,3,2),
            MakeToken(TEOF, 5, 1)
        };


        var lexer = GetLexer(input);
        var res = lexer.Lex();

        res.Should().BeEquivalentTo(expectedRes);
    }

    [Fact]
    public void TestVarDeclarationShouldSucceed()
    {
        //AAA
        string input = "int x = 25;";
        var expectedRes = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TInt,new TextLocation(1,1, length:3)),
            MakeToken(TIdentifier,1,5, "x"),
            MakeToken(TEqual,1,7),
            MakeToken(TConst,new TextLocation(1,9,length:2),intValue:25),
            MakeToken(TSemiColon,1,11),
            MakeToken(TEOF,1,12),
        };

        var lexer = GetLexer(input);
        var res = lexer.Lex();

        res.Should().BeEquivalentTo(expectedRes);
    }

    [Fact]
    public void TestLexerForNumericFollowedByEOF()
    {
        //AAA
        string input = "int x = 25";
        var expectedTokens = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TInt,new TextLocation(1,1,length:3)),
            MakeToken(TIdentifier,1,5, "x"),
            MakeToken(TEqual,1,7),
            MakeToken(TConst,new TextLocation(1,9,length:2), intValue:25)
        };

        var lexer = GetLexer(input);
        var tokens = lexer.Lex();

        tokens.Should().ContainInConsecutiveOrder(expectedTokens);
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerForIdentifierFollowedByEOF()
    {
        //AAA
        string input = "int x = yyyyyy";
        var expectedTokens = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TInt,new TextLocation(1,1,length:3)),
            MakeToken(TIdentifier,1,5, "x"),
            MakeToken(TEqual,1,7),
            MakeToken(TIdentifier,new TextLocation(1,9,length:6), "yyyyyy"),
            MakeToken(TEOF, 1,15)
        };

        var lexer = GetLexer(input);
        var tokens = lexer.Lex();

        tokens.Should().ContainInConsecutiveOrder(expectedTokens);
        _diag.Should().BeEmpty();
    }

    [Theory]
    [InlineData("5*(4+4);", "Root: {(Cst 5 * (Cst 4 + Cst 4));}")]
    [InlineData("5*4+4;", "Root: {((Cst 5 * Cst 4) + Cst 4);}")]
    [InlineData("(5*(4+4))*5;", "Root: {((Cst 5 * (Cst 4 + Cst 4)) * Cst 5);}")]
    public void TestLexerParserPrecedenceShouldSucceed(string input, string expected)
    {
        //AAA
        var lexer = GetLexer(input);
        var parser = GetParser(lexer);
        var res = parser.Parse();

        res.ToString().Should().Be(expected);
    }

    [Fact]
    public void TestLexerVariableAssignment()
    {
        string input = "int x = 5; x = 10;";
        var expected = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TInt,new TextLocation(1,1,length:3)),
            MakeToken(TIdentifier,1,5,"x"),
            MakeToken(TEqual,1,7),
            MakeToken(TConst,1,9, intValue:5),
            MakeToken(TSemiColon,1,10),
            MakeToken(TIdentifier,1,12, "x"),
            MakeToken(TEqual,1,14),
            MakeToken(TConst,new TextLocation(1,16, length:2), intValue: 10),
            MakeToken(TSemiColon,1,18),
            MakeToken(TEOF,1,19)
        };

        var lexer = GetLexer(input);
        var res = lexer.Lex();

        res.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void TestLexerParserVariableAssignment()
    {
        string input = "int x = 5; x = 10;";
        var expected = MakeRoot(
            new VarDeclaration(
                new TInt(new TextLocation(1, 1, length: 3)),
                Factory.Name("x", new TextLocation(1, 5)),
                Factory.Integer(5, new TextLocation(1, 9))),
            new ExprStatement(
                new AssignmentExpression(
                    new NameAccess(MakeName("x", 1, 12)),
                    new Operator(OperatorKind.Assign, new TextLocation(1, 14)),
                    new ConstExpression(new IntConstant(10, new TextLocation(1, 16, length: 2)))
                    )
            )
        );

        var lexer = GetLexer(input);
        var res = GetParser(lexer).Parse();

        res.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserVariableAssignment2()
    {
        string input = "x = 10;";
        var expectedNameToken = MakeName("x", 1, 1);
        ExpressionNode expectedExpr = Factory.Integer(10, new TextLocation(1, 5, length: 2));
        var expected = MakeRoot(
            new ExprStatement(
                new AssignmentExpression(
                    new NameAccess(expectedNameToken),
                    Factory.Operator(OperatorKind.Assign, new TextLocation(1, 3)),
                    expectedExpr)
            )
        );

        var lexer = GetLexer(input);
        var res = GetParser(lexer).Parse();

        res.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerIfElseStatement()
    {
        string input = "if 0 { 2; } else { 5; }";
        var expected = new List<SyntaxToken>()
        {
            MakeToken(TIf,new TextLocation(1,1, length:2)),
            MakeToken(TConst,1,4, intValue:0),
            MakeToken(TCurLeft,1,6),
            MakeToken(TConst,1,8,intValue:2),
            MakeToken(TSemiColon,1,9),
            MakeToken(TCurRight,1,11),
            MakeToken(TElse,new TextLocation(1,13,length:4)),
            MakeToken(TCurLeft,1,18),
            MakeToken(TConst,1,20,intValue:5),
            MakeToken(TSemiColon,1,21),
            MakeToken(TCurRight,1,23),
            MakeToken(TEOF, 1,24)
        };

        var lexer = GetLexer(input);
        var tokens = lexer.Lex();

        tokens.Should().ContainInOrder(expected);
    }

    [Fact]
    public void TestLexerParserIfThenElseStatement()
    {
        string input = "if 0 {2;} else {5;}";
        var expected = MakeRoot(
            new IfStatement(
                MakeToken(TIf, 1, 1, 1, 3),
                new ConstExpression(0, new TextLocation(1, 4)),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 6),
                    new List<StatementNode>()
                    {
                        new ExprStatement(new ConstExpression(2, new TextLocation(1,7)))
                    },
                    MakeToken(TCurLeft, 1, 9)
                ),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 16),
                    new List<StatementNode>()
                    {
                        new ExprStatement(new ConstExpression(5, new TextLocation(1,17)))
                    },
                    MakeToken(TCurLeft, 1, 19)
                )
            )
        );

        var lexer = GetLexer(input);
        var tokens = lexer.Lex();
        var res = GetParser(tokens).Parse();

        res.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserIfThenStatement()
    {
        string input = "if 0 { 2; }";
        var expected = MakeRoot(
            new IfStatement(
                MakeToken(TIf, 1, 1),
                Factory.Integer(0, new TextLocation(1,4)),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 6),
                    [ new ExprStatement(Factory.Integer(2, new TextLocation(1,8))), ],
                    MakeToken(TCurRight, 1, 11)
                ),
                null
            )
        );

        var lexer = GetLexer(input);
        var tokens = lexer.Lex();
        var res = GetParser(tokens).Parse();

        res.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerFunctionDeclarationKeyword()
    {
        var input = "function f(){ int x = 10; x; }";
        var expectedTokens = new List<SyntaxToken>()
        {
            MakeToken(TFunc, new TextLocation(1,1, length:8)),
            MakeToken(TIdentifier,1,10, "f"),
            MakeToken(TParLeft,1,11),
            MakeToken(TParRight,1,12),
            MakeToken(TCurLeft,1,13),
            MakeToken(TokenKind.TInt,new TextLocation(1,15, length:3)),
            MakeToken(TIdentifier,1,19, "x"),
            MakeToken(TEqual,1,21),
            MakeToken(TConst,new TextLocation(1,23, length:2),intValue:10),
            MakeToken(TSemiColon,1,25),
            MakeToken(TIdentifier,1,27,"x"),
            MakeToken(TSemiColon,1,28),
            MakeToken(TCurRight,1,30),
            MakeToken(TEOF,1,31),
        };

        var lexer = GetLexer(input);
        var res = lexer.Lex();

        res.Should().ContainInOrder(expectedTokens);
    }

    [Fact]
    public void TestLexerParserFunctionDeclarationKeywordNoParams()
    {
        var input = "function f(){ int x = 10; x; }";
        var expected = MakeRoot(
            new FuncDeclaration(
                MakeToken(TFunc, new TextLocation(1, 1, length: 8)),
                MakeName("f", 1, 10),
                [],
                new BlockStatement(MakeToken(TCurLeft, 1, 13),
                [
                    new VarDeclaration(
                        new TInt(new TextLocation(1,15,length:3)),
                        MakeName("x",1,19),
                        Factory.Integer(10, new TextLocation(1,23, length:2))
                    ),
                    new ExprStatement(new AccessExpression(new NameAccess(MakeName("x",1,27))))
                ],
                MakeToken(TCurRight, 1, 30))
            )
        );

        var lexer = GetLexer(input);
        var res = GetParser(lexer.Lex()).Parse();

        res.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserFunctionDeclarationKeyword()
    {
        var input = "function f(int y, int z, int l){ int x = 10; x + y; }";
        var expected = MakeRoot(
            new FuncDeclaration(
                MakeToken(TFunc, 1, 1, 1, 9),
                MakeName("f", 1, 10),
                new List<(Typ, LocatableName)>()
                {
                    (new TInt(new TextLocation(1,12,length:3)), MakeName("y",1,16)),
                    (new TInt(new TextLocation(1,19,length:3)), MakeName("z",1,23)),
                    (new TInt(new TextLocation(1,26,length:3)), MakeName("l",1,30))
                },
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 32),
                    [
                        new VarDeclaration(
                            new TInt(new TextLocation(1,34, length:3)),
                            MakeName("x",1,38),
                            new ConstExpression(10, new TextLocation(1,42,1,44))
                        ),
                        new ExprStatement(new BinaryExpression(
                            new AccessExpression(new NameAccess(MakeName("x",1,46))),
                            Factory.Operator(OperatorKind.Add, new TextLocation(1,48)),
                            new AccessExpression(new NameAccess(MakeName("y",1,50)))
                        ))
                    ],
                    MakeToken(TCurRight, 1, 53))
            )
        );

        var lexer = GetLexer(input);
        var res = GetParser(lexer.Lex()).Parse();

        res.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [Fact]
    public void TextLexerParserFunctionCall()
    {
        var input = "f();";
        var expected = MakeRoot(
            new ExprStatement(
                new CallExpression(
                    new NameAccess(MakeName("f", 1, 1)),
                    MakeToken(TParLeft, 1, 2),
                    new List<ExpressionNode>(),
                    MakeToken(TParRight, 1, 3))
            )
        );

        var lexer = GetLexer(input);
        var res = GetParser(lexer).Parse();

        res.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [Fact]
    public void TextLexerParserFunctionCallWithParams()
    {
        var input = "f(2+5,10);";
        var expected = MakeRoot(
            new ExprStatement(
                new CallExpression(
                    new NameAccess(MakeName("f",1, 1)),
                    MakeToken(TParLeft, 1, 2),
                    [
                        new BinaryExpression(
                            new ConstExpression(2, new TextLocation(1,3)),
                            Factory.Operator(OperatorKind.Add, new TextLocation(1,4)),
                            new ConstExpression(5, new TextLocation(1,5))
                        ),
                        new ConstExpression(10, new TextLocation(1,7,1,9))
                    ],
                    MakeToken(TParRight, 1, 9))
            )
        );

        var lexer = GetLexer(input);
        var res = GetParser(lexer).Parse();

        res.Should().BeEquivalentTo(expected, options =>
            options.RespectingRuntimeTypes()
        );
    }

    [Fact]
    public void TestLexerParserUnaryMinus()
    {
        var input = "int x = -1;";
        var expected = MakeRoot(
            new VarDeclaration(
                new TInt(new TextLocation(1, 1, length: 3)),
                MakeName("x", 1, 5),
                new UnaryExpression(
                    Factory.Operator(OperatorKind.Sub, new TextLocation(1, 9)),
                    new ConstExpression(1, new TextLocation(1, 10)))
            )
        );

        var lexer = GetLexer(input);
        var parser = GetParser(lexer);
        var res = parser.Parse();

        res.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserDoubleUnaryMinus()
    {
        var input = "int x = - -1;";
        var expected = MakeRoot(
            new VarDeclaration(
                new TInt(new TextLocation(1, 1, length: 3)),
                MakeName("x", 1, 5),
                new UnaryExpression(Factory.Operator(OperatorKind.Sub, new TextLocation(1, 9)),
                    new UnaryExpression(Factory.Operator(OperatorKind.Sub, new TextLocation(1, 11)), 
                                        Factory.Integer(1, new TextLocation(1, 12)))
                )
            )
            );

        var lexer = GetLexer(input);
        var parser = GetParser(lexer);
        var res = parser.Parse();

        res.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserDoubleUnaryPlus()
    {
        var input = "int x = + + 1;";
        var expected = MakeRoot(
            new VarDeclaration(
                new TInt(new TextLocation(1, 1, length: 3)),
                MakeName("x", 1, 5),
                new UnaryExpression(Factory.Operator(OperatorKind.Add, new TextLocation(1, 9)),
                    new UnaryExpression(Factory.Operator(OperatorKind.Add, new TextLocation(1, 11)), 
                                        Factory.Integer(1, new TextLocation(1, 13)))
                )
            )
        );

        var lexer = GetLexer(input);
        var parser = GetParser(lexer);
        var res = parser.Parse();

        res.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserForListInitialization()
    {
        var input = "int[] xs = [1,2,3+5];";
        var expected = MakeRoot(
            new VarDeclaration(
                new TypeSyntaxList(new TextLocation(1, 1, length: 5),
                    new TypeSyntaxInt(new TextLocation(1, 1, length: 3))),
                MakeName("xs", new TextLocation(1, 7, length: 2)),
                new ListInitExpression(
                    MakeToken(TBracketLeft, 1, 12),
                    new List<ExpressionNode>()
                    {
                        new ConstExpression(1, new TextLocation(1,13)),
                        new ConstExpression(2, new TextLocation(1,15)),
                        new BinaryExpression(
                            new ConstExpression(3, new TextLocation(1,17)),
                            Factory.Operator(OperatorKind.Add, new TextLocation(1,18)),
                            new ConstExpression(5, new TextLocation(1,19))
                        )
                    },
                    MakeToken(TBracketRight, 1, 20)))
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserForListSubscript()
    {
        var input = "xs[2]";
        var expected = MakeRoot(
            new ExprStatement(
                new AccessExpression(
                    new SubscriptAccess(
                        new NameAccess(MakeToken(TIdentifier, new TextLocation(1, 1, length: 2), "xs").ToName()),
                        new ConstExpression(2, new TextLocation(1, 4))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
    }

    [Fact]
    public void TestLexerParserForListElementAssignment()
    {
        var input = "xs[2] = 25;";
        var expected = MakeRoot(
            new ExprStatement(
                new AssignmentExpression(
                    new SubscriptAccess(
                        new NameAccess(MakeToken(TIdentifier, new TextLocation(1, 1, length: 2), "xs").ToName()),
                        new ConstExpression(2, new TextLocation(1, 4))
                    ),
                    Factory.Operator(OperatorKind.Assign, new TextLocation(1, 7)),
                    new ConstExpression(25, new TextLocation(1, 9, length: 2))
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserListElementAssignmentEqualsListElement()
    {
        var input = "xs[2] = xs[10];";
        var expected = MakeRoot(
            new ExprStatement(
                new AssignmentExpression(
                    new SubscriptAccess(
                        new NameAccess(MakeToken(TIdentifier, new TextLocation(1, 1, length: 2), "xs").ToName()),
                        new ConstExpression(2, new TextLocation(1, 4))
                    ),
                    Factory.Operator(OperatorKind.Assign, new TextLocation(1, 7)),
                    new AccessExpression(
                        new SubscriptAccess(
                            new NameAccess(MakeToken(TIdentifier, new TextLocation(1, 9, length: 2), "xs").ToName()),
                            new ConstExpression(10, new TextLocation(1, 12, length: 2)))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserForEmptyList()
    {
        var input = "int[] xs = [];";
        var expected = MakeRoot(
            new VarDeclaration(
                new TypeSyntaxList(
                    new TextLocation(1, 1, length: 3 + 2), new TypeSyntaxInt(new TextLocation(1, 1, length: 3))),
                MakeName("xs", new TextLocation(1, 7, length: 2)),
                new ListInitExpression(
                    MakeToken(TBracketLeft, 1, 12),
                    new List<ExpressionNode>(),
                    MakeToken(TBracketRight, 1, 13))
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserAddElementToList()
    {
        var input = "int[] xs = []; xs :: 5;";
        var expected = MakeRoot(
            Factory.VarDeclaration(
                MakeName("xs", new TextLocation(1, 7, length: 2)),
                Factory.ListTyp(
                    Factory.IntTyp(new TextLocation(1, 1, length: 3)),
                    new TextLocation(1, 1, length: 3 + 2)
                ),
                Factory.ListLiteral(new TextLocation(1, 12), [], new TextLocation(1, 13))
            ),
            Factory.ExprStatement(
                Factory.BinaryExpression(
                    Factory.AccessName(Factory.Name("xs", new TextLocation(1, 16, length: 2))),
                    Factory.Operator(OperatorKind.Concat, new TextLocation(1, 19, length: 2)),
                    Factory.Integer(5, new TextLocation(1, 22))
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserRemoveElementFromList()
    {
        var input = "<-xs;";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 1, length: 2)),
                    new AccessExpression(
                        new NameAccess(MakeName("xs", new TextLocation(1, 3, length: 2))))
            ))
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserRemoveAddPrecedence()
    {
        var input = "<- xs :: 20;";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 1, length: 2)),
                    new BinaryExpression(
                        new AccessExpression(new NameAccess(MakeName("xs", new TextLocation(1, 4, length: 2)))),
                        Factory.Operator(OperatorKind.Concat, new TextLocation(1, 7, length: 2)),
                        new ConstExpression(20, new TextLocation(1, 10, length: 2))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserSuffixUnaryPrecedence()
    {
        var input = "<- <- xs;";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 1, length: 2)),
                    new UnaryExpression(
                        Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 4, length: 2)),
                        new AccessExpression(new NameAccess(MakeName("xs", new TextLocation(1, 7, length: 2))))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParsePrefixAndSuffixPrecedence()
    {
        var input = "<- -xs;";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 1, length: 2)),
                    new UnaryExpression(
                        Factory.Operator(OperatorKind.Sub, new TextLocation(1, 4)),
                        new AccessExpression(new NameAccess(MakeName("xs", new TextLocation(1, 5, length: 2))))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParseParanthesisAndUnaryOperator()
    {
        var input = "-(<- xs);";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.Sub, new TextLocation(1, 1)),
                    new UnaryExpression(
                        Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 3, length: 2)),
                        new AccessExpression(
                            new NameAccess(MakeName("xs", new TextLocation(1, 6, length: 2))))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParseParanthesisAndFunctionCall()
    {
        var input = "-(func(2));";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.Sub, new TextLocation(1, 1)),
                    new CallExpression(
                        new NameAccess(MakeName("func", new TextLocation(1, 3, length: 4))),
                        MakeToken(TParLeft, 1, 7),
                        new List<ExpressionNode>() { new ConstExpression(2, new TextLocation(1, 8)) },
                        MakeToken(TParRight, 1, 9)
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParseParanthesisAndVariableAssignment()
    {
        var input = "<-(xs = []);";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 1, length: 2)),
                    new AssignmentExpression(
                        new NameAccess(MakeName("xs", new TextLocation(1, 4, length: 2))),
                        Factory.Operator(OperatorKind.Assign, new TextLocation(1, 7)),
                        new ListInitExpression(
                            MakeToken(TBracketLeft, 1, 9),
                            new List<ExpressionNode>(),
                            MakeToken(TBracketLeft, 1, 10))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParseDoubleSubscript()
    {
        var input = "xs[1][1];";
        var expected = MakeRoot(
            new ExprStatement(
                new AccessExpression(
                    new SubscriptAccess(
                        new SubscriptAccess(
                            new NameAccess(MakeName("xs", new TextLocation(1, 1, length: 2))),
                                new ConstExpression(1, new TextLocation(1, 4))),
                        new ConstExpression(1, new TextLocation(1, 7))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParseSubscriptIntoCallExpression()
    {
        var input = "returnsList()[1];";
        var expected = MakeRoot(
            new ExprStatement(
                new AccessExpression(
                    new SubscriptAccess(
                        new ExprAccess(
                            new CallExpression(
                                new NameAccess(MakeName("returnsList", new TextLocation(1, 1, 1, 12))),
                                MakeToken(TParLeft, 1, 12),
                                new List<ExpressionNode>(),
                                MakeToken(TParLeft, 1, 13)
                                )),
                        new ConstExpression(1, new TextLocation(1, 15))
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserLeftArrowFunctionCall()
    {
        var input = "<- f();";
        var expected = MakeRoot(
            new ExprStatement(
                new UnaryExpression(
                    Factory.Operator(OperatorKind.LeftArrow, new TextLocation(1, 1, length: 2)),
                    new CallExpression(
                        new NameAccess(MakeName("f", 1, 4)),
                        MakeToken(TParLeft, 1, 5),
                        new List<ExpressionNode>(),
                        MakeToken(TParRight, 1, 6)
                    )
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserMissingSemicolon()
    {
        var input = "x+2";
        var expected = MakeRoot(
            new ExprStatement(
                new BinaryExpression(
                    new AccessExpression(new NameAccess(MakeName("x", 1, 1))),
                    Factory.Operator(OperatorKind.Add, new TextLocation(1, 2)),
                    new ConstExpression(2, new TextLocation(1, 3))
                )
            )
        );
        var expectedDiag = new ErrorWarrningBag();
        expectedDiag.ReportUnexpectedToken(TSemiColon, TEOF, new TextLocation(1, 4));

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().ContainSingle();
        _diag.Should().BeEquivalentTo(expectedDiag);
    }

    [Fact]
    public void LexerParserMissingExpressionAndSemicolon()
    {
        var input = "x+;";
        var expected = MakeRoot(
            new ExprStatement(
                new BinaryExpression(
                    Factory.AccessName(MakeName("x", 1, 1)),
                    Factory.Operator(OperatorKind.Add, new TextLocation(1, 2)),
                    new ErrorExpression(MakeToken(TSemiColon, 1, 3))
                )
            )
        );

        var expectedDiag = new ErrorWarrningBag();
        expectedDiag.ReportInvalidExpression(MakeToken(TSemiColon, 1, 3));
        expectedDiag.ReportUnexpectedToken(TSemiColon, TEOF, new TextLocation(1, 4));

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().HaveCount(2);
        _diag.Should().BeEquivalentTo(expectedDiag);
    }

    [Fact]
    public void LexerParserWhileStatement()
    {
        var input = "while x {}";
        var expected = MakeRoot(
            new WhileStatement(
                MakeToken(TWhile, 1, 1, 1, 6),
                new AccessExpression(new NameAccess(MakeName("x", new TextLocation(1, 7)))),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 9),
                    new List<StatementNode>(),
                    MakeToken(TCurRight, 1, 10))
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserFaultyWhileStatement()
    {
        var input = "while x f();";
        var expected = MakeRoot(
            new WhileStatement(
                MakeToken(TWhile, new TextLocation(1, 1, length: 6)),
                new AccessExpression(new NameAccess(MakeName("x", 1, 7))),
                new BlockStatement(
                    MakeToken(TBadToken, 1, 9),
                    new List<StatementNode>()
                    {
                        new ExprStatement(
                            new CallExpression(
                                new NameAccess(MakeName("f",1,9)),
                                MakeToken(TParLeft,1,10),
                                new List<ExpressionNode>(),
                                MakeToken(TParRight,1,11)
                            )
                        )
                    },
                    MakeToken(TBadToken, 1, 13))
            )
        );
        var expectedErrorBag = new ErrorWarrningBag();
        expectedErrorBag.ReportWhileExpectedBlockStatement(MakeToken(TIdentifier, 1, 9));
        expectedErrorBag.ReportUnexpectedToken(TCurLeft, TIdentifier, new TextLocation(1, 9));
        expectedErrorBag.ReportUnexpectedToken(TCurRight, TEOF, new TextLocation(1, 13));


        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEquivalentTo(expectedErrorBag);
        _diag.Should().HaveCount(3);
    }

    [Fact]
    public void LexerParserWhileStatementWithCont()
    {
        var input = "while x : 2+2 {}";
        var expected = MakeRoot(
            new WhileStatement(
                MakeToken(TWhile, 1, 1, 1, 6),
                new AccessExpression(new NameAccess(MakeName("x", 1, 7))),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 15),
                    new List<StatementNode>(),
                    MakeToken(TCurRight, 1, 16)),
                new List<ExpressionNode>()
                {
                    new BinaryExpression(
                        new ConstExpression(2, new TextLocation(1,11)),
                        Factory.Operator(OperatorKind.Add, new TextLocation(1,12)),
                        new ConstExpression(2, new TextLocation(1,13))
                    )
                }
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserWhileStatementWithMoreThanOnecont()
    {
        var input = "while x : 2+2,5+5 {}";
        var expected = MakeRoot(
            new WhileStatement(
                MakeToken(TWhile, new TextLocation(1, 1, 1, 6)),
                new AccessExpression(new NameAccess(MakeName("x", new TextLocation(1, 7)))),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 19),
                    new List<StatementNode>(),
                    MakeToken(TCurRight, 1, 20)),
                new List<ExpressionNode>()
                {
                    new BinaryExpression(
                        new ConstExpression(2, new TextLocation(1,11)),
                        Factory.Operator(OperatorKind.Add, new TextLocation(1,12)),
                        new ConstExpression(2, new TextLocation(1,13))
                    ),
                    new BinaryExpression(
                        new ConstExpression(5,  new TextLocation(1,15)),
                        Factory.Operator(OperatorKind.Add, new TextLocation(1,16)),
                        new ConstExpression(5,  new TextLocation(1,17))
                    ),
                }
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserFunctionWithReturnType()
    {
        var input = "function f() int {2;}";
        var expected = MakeRoot(
            new FuncDeclaration(
                null,
                MakeToken(TFunc, new TextLocation(1, 1, length: 8)),
                MakeName("f", 1, 10),
                [],
                [],
                new TInt(new TextLocation(1, 14, 1, 17)),
                new BlockStatement(
                    MakeToken(TCurLeft, 1, 18),
                    new List<StatementNode>()
                    {
                        new ExprStatement(new ConstExpression(2, new TextLocation(1,19))),
                    },
                    MakeToken(TCurRight, 1, 21))
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }


    [Fact]
    public void TestReturnStatementNoExpression()
    {
        var input = "return;";
        var expected = MakeRoot(
            new ReturnStatement(MakeToken(TReturn, new TextLocation(1, 1, length: 6)), null)
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestReturnStatementWithExpression()
    {
        var input = "return 2+2;";
        var expected = MakeRoot(
            new ReturnStatement(
                MakeToken(TReturn, new TextLocation(1, 1, length: 6)),
                new BinaryExpression(
                    new ConstExpression(2, new TextLocation(1, 8)),
                    Factory.Operator(OperatorKind.Add, new TextLocation(1, 9)),
                    new ConstExpression(2, new TextLocation(1, 10))
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void TestLexerParserIfElse()
    {
        var input = "if 0 { } else if 1 { }";
        var expected = MakeRoot(
            new IfStatement(
                MakeToken(TIf, new TextLocation(1, 1, length: 2)),
                new ConstExpression(0, new TextLocation(1, 4)),
                new BlockStatement(MakeToken(TCurLeft, 1, 6), new List<StatementNode>(), MakeToken(TCurRight, 1, 8)),
                new IfStatement(
                    MakeToken(TIf, new TextLocation(1, 15, length: 2)),
                    new ConstExpression(1, new TextLocation(1, 18)),
                    new BlockStatement(MakeToken(TCurLeft, 1, 20), new List<StatementNode>(), MakeToken(TCurRight, 1, 22)),
                    null
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserTestStringLiteral()
    {
        var input = """string s = "hi there";""";
        var expected = MakeRoot(
            new VarDeclaration(
                new TypeSyntaxString(new TextLocation(1, 1, length: 6)),
                MakeName("s", 1, 8),
                new ConstExpression(
                    new StringConstant("hi there", new TextLocation(1, 12, length: 10))
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserTestStringLiteralPlus()
    {
        var input = """string s = "hi there" + "y";""";
        var expected = MakeRoot(
            new VarDeclaration(
                new TypeSyntaxString(new TextLocation(1, 1, length: 6)),
                MakeName("s", 1, 8),
                new BinaryExpression(
                    new ConstExpression(
                        new StringConstant("hi there", new TextLocation(1, 12, length: 10))),
                    Factory.Operator(OperatorKind.Add, new TextLocation(1, 23)),
                    new ConstExpression(
                        new StringConstant("y", new TextLocation(1, 25, length: 3)))
                )
            )
        );

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerStringLiteralNewLine()
    {
        var input = @"string s = ""h
h"";";
        var expected = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TString, new TextLocation(1,1,length:6)),
            MakeToken(TIdentifier,1,8,"s"),
            MakeToken(TEqual,1,10),
            new(TStringLiteral, new TextLocation(1,12,2,1), "h",0),
            MakeToken(TIdentifier,2,1, "h"),
            new(TStringLiteral,new TextLocation(2,2, length:3), ";",0), //length 3, because it counts the ""
            MakeToken(TEOF,2,5)
        };

        var lexer = GetLexer(input);
        var result = lexer.Lex();
        var expectedBag = new ErrorWarrningBag();
        expectedBag.ReportNewLineStringLiteral(new TextLocation(1, 12, 2, 1));

        result.Should().BeEquivalentTo(expected);
        _diag.Should().BeEquivalentTo(expectedBag);
    }

    [Fact]
    public void LexerStringEscaping()
    {
        var input = """string s = "y\ny";""";
        var expected = new List<SyntaxToken>()
        {
            MakeToken(TokenKind.TString, new TextLocation(1,1,length:6)),
            MakeToken(TIdentifier,1,8,"s"),
            MakeToken(TEqual,1,10),
            new(TStringLiteral, new TextLocation(1,12,length:6), "y\ny",0),
            MakeToken(TSemiColon,1,18),
            MakeToken(TEOF,1,19)
        };

        var lexer = GetLexer(input);
        var result = lexer.Lex();

        result[3].Name!.Should().Be("y\ny");
        result.Should().BeEquivalentTo(expected);
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserEmptyInput()
    {
        var input = "";

        var expected = MakeRoot();

        var parsed = GetParserFromString(input).Parse();

        parsed.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
    }

    [Fact]
    public void LexerParserMemberField()
    {
        var input = "s.len;";
        var expected = MakeRoot(
            new ExprStatement(
            new AccessExpression(
                new MemberAccess(
                    new NameAccess(MakeName("s", 1, 1)),
                    MakeName("len", new TextLocation(1, 3, length: 3))
                )
            )
        ));

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserMemberFunction()
    {
        var input = "s.Add();";
        var expected = MakeRoot(
            new ExprStatement(
                new CallExpression(
                    new MemberAccess(
                        new NameAccess(MakeName("s", 1, 1)),
                        MakeName("Add", new TextLocation(1, 3, length: 3))
                    ),
                    MakeToken(TParLeft, 1, 6),
                    new List<ExpressionNode>(),
                    MakeToken(TParRight, 1, 7)
                )

        ));

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserMemberFunctionChaining()
    {
        var input = "s.Filter().Map();";
        var expected = MakeRoot(
            new ExprStatement(
                new CallExpression(
                    new MemberAccess(
                        new ExprAccess(
                            new CallExpression(
                                new MemberAccess(
                                    new NameAccess(MakeName("s", 1, 1)),
                                    MakeName("Filter", new TextLocation(1, 3, length: 6))
                                ),
                                MakeToken(TParLeft, 1, 9),
                                new List<ExpressionNode>(),
                                MakeToken(TParRight, 1, 10)
                            )
                        ),
                        MakeName("Map", new TextLocation(1, 12, length: 3))
                    ),
                    MakeToken(TParLeft, 1, 15),
                    new List<ExpressionNode>(),
                    MakeToken(TParRight, 1, 16)
                )
        ));

        var parser = GetParser(GetLexer(input));
        var result = parser.Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    private static BlockStatement SynthLambdaBody(ExpressionNode expr)
    {
        var synthToken = MakeToken(TBadToken, expr.Location);
        return new BlockStatement(synthToken, [new ReturnStatement(synthToken, expr)], synthToken);
    }

    [Fact]
    public void LexerParserImplicitLambdaExpression()
    {
        var lambda = "(a) => 5";
        var input = $"var x = {lambda};";

        var declLoc = new TextLocation(1, 1, input.Length);
        var lambdaLoc = new TextLocation(1, 9, lambda.Length);
        var parameters = new List<(Typ?, LocatableName)>()
        {
            (null, MakeName("a", new TextLocation(1,10)))
        };
        var expected = MakeRoot(
            new VarDeclaration(declLoc, null, MakeName("x", new TextLocation(1, 5)),
                new LambdaExpression(lambdaLoc, parameters, SynthLambdaBody(new ConstExpression(5, new TextLocation(1, 16))))
            )
        );

        var result = GetParser(GetLexer(input)).Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }

    [Fact]
    public void LexerParserImplicitLambdaExpressionWithTrailingComma()
    {
        var lambda = "(a,) => 5";
        var input = $"var x = {lambda};";

        var declLoc = new TextLocation(1, 1, input.Length);
        var lambdaLoc = new TextLocation(1, 9, lambda.Length);
        var parameters = new List<(Typ?, LocatableName)>()
        {
            (null, MakeName("a", new TextLocation(1,10)))
        };

        var expected = MakeRoot(
            new VarDeclaration(declLoc, null, MakeName("x", new TextLocation(1, 5)),
                new LambdaExpression(lambdaLoc, parameters, SynthLambdaBody(new ConstExpression(5, new TextLocation(1, 17))))
            )
        );

        var expectedBag = new ErrorWarrningBag();
        expectedBag.ReportTrailingCommaInParameterList(new TextLocation(1, 12));

        var result = GetParser(GetLexer(input)).Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEquivalentTo(expectedBag);
    }

    [Fact]
    public void LexerParserImplicitLambdaExpressionWithParenthesis()
    {
        var lambda = "((a) => 5)";
        var input = $"var x = {lambda};";

        var declLoc = new TextLocation(1, 1, input.Length);
        var lambdaLoc = new TextLocation(1, 10, lambda.Length - 2);
        var parameters = new List<(Typ?, LocatableName)>()
        {
            (null, MakeName("a", new TextLocation(1,11)))
        };
        var expected = MakeRoot(
            new VarDeclaration(declLoc, null, MakeName("x", new TextLocation(1, 5)),
                new LambdaExpression(lambdaLoc, parameters, SynthLambdaBody(new ConstExpression(5, new TextLocation(1, 17))))
            )
        );

        var result = GetParser(GetLexer(input)).Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }
    
    [Fact]
    public void LexerParserExplicitTypingLambdaExpressionWithParenthesis()
    {
        var lambda = "(int a) => 5";
        var input = $"var x = {lambda};";

        var declLoc = new TextLocation(1, 1, input.Length);
        var lambdaLoc = new TextLocation(1, 9, lambda.Length);
        var parameters = new List<(Typ?, LocatableName)>()
        {
            (new TInt(new TextLocation(1,10, length: 3)), MakeName("a", new TextLocation(1,14)))
        };
        var expected = MakeRoot(
            new VarDeclaration(declLoc, null, MakeName("x", new TextLocation(1, 5)),
                new LambdaExpression(lambdaLoc, parameters, SynthLambdaBody(new ConstExpression(5, new TextLocation(1, 20))))
            )
        );

        var result = GetParser(GetLexer(input)).Parse();

        result.Should().BeEquivalentTo(expected, opt => opt.RespectingRuntimeTypes());
        _diag.Should().BeEmpty();
    }
}