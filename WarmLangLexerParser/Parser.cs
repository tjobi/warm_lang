using System.Diagnostics.CodeAnalysis;
using WarmLangAST;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;
using WarmLangAST.Parsed.NameAccess;
using WarmLangUtility.ErrorReporting;
using static WarmLangLexerParser.TokenKind;

namespace WarmLangLexerParser;

public class Parser
{
    private readonly IList<SyntaxToken> tokens;
    private readonly ErrorWarrningBag _diag;
    private int currentToken;

    public Parser(IList<SyntaxToken> tokens, ErrorWarrningBag diag)
    {
        this.tokens = tokens;
        currentToken = 0;
        _diag = diag;
    }

    private SyntaxToken Current => Peek(0);
    private bool NotEndOfFile => Current.Kind != TEOF;
    private SyntaxToken Peek(int offset)
    {
        var index = currentToken + offset;
        if (index >= tokens.Count)
            return tokens[^1];
        return tokens[index];
    }

    private SyntaxToken NextToken()
    {
        return tokens[currentToken++];
    }

    private SyntaxToken MatchKind(TokenKind kind)
    {
        if (Current.Kind == kind)
        {
            return NextToken();
        }
        _diag.ReportUnexpectedToken(kind, Current.Kind, Current.Location);
        return new SyntaxToken(TBadToken, Current.Location);
    }

    private SyntaxToken MatchKinds(params TokenKind[] kinds) => MatchKinds(kinds);

    private SyntaxToken MatchKinds(IEnumerable<TokenKind> kinds)
    {
        if (kinds.Contains(Current.Kind))
        {
            return NextToken();
        }
        _diag.ReportUnexpectedTokenFromMany(kinds.ToArray(), Current.Kind, Current.Location);
        return new SyntaxToken(TBadToken, Current.Location);
    }

    private int GetCheckpoint() => currentToken;
    private void RestoreCheckpoint(int checkpoint) => currentToken = checkpoint;

    public ASTRoot Parse()
    {
        ASTRoot root = ParseEntry();
        //Our language should finish parsing with an End Of File, no?
        var _ = MatchKind(TEOF);
        return root;
    }

    private ASTRoot ParseEntry()
    {
        var statements = new List<TopLevelNode>();
        while (NotEndOfFile)
        {
            var statement = ParseTopLevelNode();
            statements.Add(statement);
        }
        TextLocation location;
        if (statements.Count > 0)
            location = TextLocation.FromTo(statements[0].Location, statements[^1].Location);
        else
            location = TextLocation.EmptyFile;
        return new ASTRoot(statements, location);
    }

    private TopLevelNode ParseTopLevelNode()
    {
        switch (Current.Kind)
        {
            case TType:
                return ParseTypeDeclaration();
            default:
                var statement = ParseStatement();
                return statement switch
                {
                    VarDeclaration var => new TopLevelVarDeclaration(var),
                    FuncDeclaration var => new TopLevelFuncDeclaration(var),
                    _ => new TopLevelArbitraryStament(statement),
                };
        }
    }

    private TopLevelNode ParseTypeDeclaration()
    {
        var typeToken = NextToken();
        var nameToken = ParseName();

        List<TParameter>? typeParams = null;
        if (Current.Kind == TLessThan) typeParams = ParseTypeParameters();

        MatchKind(TEqual);

        if (Current.Kind != TCurLeft)
        {
            ParseType(); //Eat whatever is being aliased
            MatchKind(TSemiColon); //Eat semicolon?
            var loc = TextLocation.FromTo(typeToken.Location, Current.Location);
            _diag.Report("Parser doesn't support alias (yet)", isError: true, loc);
            return new TopLevelError(loc);
        }

        var fields = new List<FieldDeclaration>();
        var curlOpen = MatchKind(TCurLeft);
        while (NotEndOfFile && Current.Kind != TCurRight)
        {
            var type = ParseType();
            var name = ParseName();
            fields.Add(new(type, name));
            var semicolon = MatchKind(TSemiColon);
        }
        var curlClose = MatchKind(TCurRight);
        return new TopLevelTypeDeclaration(typeToken, nameToken, typeParams, curlOpen, fields, curlClose);
    }

    private StatementNode ParseStatement()
    {
        return Current.Kind switch
        {
            TCurLeft => ParseBlockStatement(),
            TIf => ParseIfStatement(),
            TWhile => ParseWhileStatement(),
            TReturn => ParseReturnStatement(),
            TFunc => ParseFunctionDeclaration(),
            TokenKind.TVar => ParseVariableDeclaration(null),
            _ when IsStartOfVariableDeclaration(out var type) => ParseVariableDeclaration(type),
            TType => ParseStatementError(),
            _ => ParseExpressionStatement()
        };
    }

    private StatementNode ParseReturnStatement()
    {
        var returnToken = MatchKind(TReturn);
        ExpressionNode? expr = null;
        if (Current.Kind != TSemiColon)
        {
            expr = ParseExpression();
        }
        var semicolon = MatchKind(TSemiColon);
        return new ReturnStatement(returnToken, expr);
    }

    private StatementNode ParseWhileStatement()
    {
        var whileToken = MatchKind(TWhile);
        var condition = ParseExpression();
        var exprList = new List<ExpressionNode>();
        if (Current.Kind == TColon) //Then it looks like "while condition : cont(,cont)*" 
        {
            var colon = MatchKind(TColon);
            var parseCont = true;
            do
            {
                var expr = ParseExpression();
                exprList.Add(expr);
                if (Current.Kind == TComma)
                {
                    var comma = NextToken();
                }
                else
                {
                    parseCont = false;
                }
            } while (NotEndOfFile && parseCont);
        }
        var tokenBeforeBody = Current;
        var body = ParseBlockStatement();
        if (tokenBeforeBody.Kind != TCurLeft)
        {
            _diag.ReportWhileExpectedBlockStatement(tokenBeforeBody);
        }
        return new WhileStatement(whileToken, condition, body, exprList);
    }

    private StatementNode ParseIfStatement()
    {
        var ifToken = MatchKind(TIf);
        var condition = ParseExpression();
        var thenStmnt = ParseBlockStatement();
        if (Current.Kind != TElse) //Could be an EOF if the statement looks like "if <cond> then <stmnt>"
        {
            return new IfStatement(ifToken, condition, thenStmnt, null);
        }
        var elseToken = MatchKind(TElse);
        StatementNode elseStmnt;
        if (Current.Kind != TCurLeft)
        {
            if (Current.Kind != TIf)
                _diag.ReportExpectedIfStatement(Current);
            elseStmnt = ParseIfStatement();
        }
        else
        {
            elseStmnt = ParseBlockStatement();
        }
        return new IfStatement(ifToken, condition, thenStmnt, elseStmnt);
    }

    private BlockStatement ParseBlockStatement()
    {
        var statements = new List<StatementNode>();
        var open = MatchKind(TCurLeft);
        while (NotEndOfFile && Current.Kind != TCurRight)
        {
            var statement = ParseStatement();
            statements.Add(statement);
        }
        var close = MatchKind(TCurRight);
        return new BlockStatement(open, statements, close);
    }

    private StatementNode ParseVariableDeclaration(Typ? type)
    {
        TextLocation loc;
        if (type is null)
        {
            var varToken = NextToken();
            loc = varToken.Location;
        }
        else
        {
            loc = type.Location;
        }
        var name = ParseName();
        var equal = NextToken(); // throw away the '='
        var rhs = ParseExpression(); //Parse the right hand side of a "int x = rhs"
        var semicolon = MatchKind(TSemiColon);
        return new VarDeclaration(loc, type, name, equal, rhs);
    }


    private StatementNode ParseFunctionDeclaration()
    {
        var funcKeyword = MatchKind(TFunc);

        if (TryParseType(out var toExtend, out var consumedTokens) && Current.Kind == TDot)
        {
            MatchKind(TDot);
        }
        else
        {
            toExtend = null;
            currentToken -= consumedTokens;
        }

        var name = ParseName();

        //case id<T>()
        var typeParams = ParseTypeParameters();

        var _ = MatchKind(TParLeft);
        //Params are tuples of:  "function myFunc(int x, int y)" -> (int, x) -> (ParameterType, ParameterName)
        var parameters = ParseParameterList();
        Typ? returnType = null;
        if (Current.Kind != TCurLeft)
        {
            returnType = ParseType();
        }
        var body = (BlockStatement)ParseBlockStatement();
        return new FuncDeclaration(toExtend, funcKeyword, name, typeParams, parameters, returnType, body);
    }

    private List<TParameter> ParseTypeParameters()
    {
        var typeParams = new List<TParameter>();
        if (Current.Kind == TLessThan)
        {
            var openAngle = NextToken();
            var parseTypeParameters = true;
            while (parseTypeParameters && NotEndOfFile)
            {
                var typeParamName = ParseName();
                typeParams.Add(Typ.Parameter(typeParamName));
                if (Current.Kind == TComma) { NextToken(); }
                else parseTypeParameters = false;
            }
            var closeAngle = MatchKind(TGreaterThan);
        }
        return typeParams;
    }

    private List<(Typ, LocatableName)> ParseParameterList()
    {
        List<(Typ, LocatableName)> paramNames = [];
        if (Current.Kind == TParRight)
        {
            var parClose = NextToken();
            return paramNames;
        }

        var parseParameter = true;
        while (parseParameter
                //&& Current.Kind != TParRight
                && NotEndOfFile)
        {
            var paramType = ParseType();
            var paramName = ParseName();
            paramNames.Add((paramType, paramName));
            if (Current.Kind == TComma)
            {
                var comma = MatchKind(TComma);
            }
            else
            {
                parseParameter = false;
            }
        }
        var paramClose = MatchKind(TParRight);
        return paramNames;
    }

    private StatementNode ParseStatementError()
    {
        //TODO: Other types of statement errors?
        //TODO: Is this really the way we want to deal with this? Is there a more elegant route of letting the binder?
        var errorToken = Current;
        var typeDecl = ParseTypeDeclaration();
        _diag.ReportKeywordOnlyAllowedInTopScope(errorToken.Kind, typeDecl.Location);
        return new ErrorStatement(typeDecl.Location);
    }

    private StatementNode ParseExpressionStatement()
    {
        //Lifts an expression to a statement, x + 5;
        // the semicolon makes it a statement.
        var expr = ParseExpression();
        var semicolon = MatchKind(TSemiColon);
        return new ExprStatement(expr);
    }

    private ExpressionNode ParseExpression() => ParseSubExpression();

    private ExpressionNode ParseSubExpression(int parentPrecedence = 0)
    {
        ExpressionNode left;
        var precedence = Current.Kind.GetUnaryPrecedence();
        //If it returns -1, it is certainly not a Unary operator, so go to else-branch and parse a normal BinaryExpression

        //TODO: Precdence check unecessary?
        if (Current.Kind.IsPrefixUnaryOperator())
        {
            var op = ParseOperator();
            var expr = ParseSubExpression(precedence);
            left = new UnaryExpression(op, expr);
        }
        else
        {
            left = ParsePrimaryExpression();
        }
        return ParseContinuedExpression(left, parentPrecedence);
    }

    private ExpressionNode ParseContinuedExpression(ExpressionNode left, int parentPrecedence = 0)
    {
        switch (Current.Kind)
        {
            case TEqual:
                {
                    var op = ParseOperator();
                    var rhs = ParseSubExpression();
                    return new AssignmentExpression(left, op, rhs);
                }
            default:
                return ParseBinaryExpression(left, parentPrecedence);
        }
    }

    private ExpressionNode ParseBinaryExpression(ExpressionNode left, int parentPrecedence = 0)
    {
        while (true)
        {
            var precedence = Current.Kind.GetBinaryPrecedence();
            if (precedence == -1 || precedence <= parentPrecedence)
            {
                break;
            }
            var operatorToken = ParseOperator();
            var right = ParseSubExpression(precedence);
            left = new BinaryExpression(left, operatorToken, right);
        }
        return left;
    }

    private Operator ParseOperator()
    {
        var opToken = NextToken();
        if (!opToken.Kind.TryToOperator(out var op))
        {
            _diag.ReportInvalidOperator(opToken);
            return new Operator(OperatorKind.UnknownOp, opToken.Location);
        }
        return new Operator(op, opToken.Location);
    }

    private ExpressionNode ParsePrimaryExpression()
    {
        ExpressionNode res;
        switch (Current.Kind)
        {
            case TStringLiteral:
            case TTrue:
            case TFalse:
            case TConst:
                {
                    res = ParseConstExpression();
                }
                break;
            case TNull:
                {
                    var nullToken = NextToken();
                    res = new ConstExpression(new NullConstant(nullToken.Location));
                }
                break;
            case TParLeft:
                {
                    //Check if it is a lambda (A a) => ...;
                    //Likely to be some sort of precendence needed here because
                    // (A a) => a + 2 is NOT ((A a) => a) + 2;
                    if (IsPossibleLambdaExpression())
                    {
                        res = ParseLambdaExpression();
                    }
                    else
                    {
                        res = ParseParenthesesExpression();
                    }
                }
                break;
            case TBracketLeft:
                {
                    res = ParseListInitializtionExpression();
                }
                break;
            case TokenKind.TBool or TokenKind.TInt or TokenKind.TString:
                {
                    var typeToken = ParseType();
                    res = new AccessExpression(new AccessPredefinedType(typeToken));
                }
                break;
            case TIdentifier:
                {
                    var nameToken = ParseName();
                    res = new AccessExpression(new NameAccess(nameToken));
                }
                break;
            case TNew:
                {
                    res = ParseObjectInitializer();
                }
                break;
            default:
                {
                    var nextToken = Current.Kind == TEOF ? Current : NextToken();
                    _diag.ReportInvalidExpression(nextToken);
                    return new ErrorExpression(nextToken);
                }
        }
        return ParsePostfixExpression(res);
    }

    private ExpressionNode ParsePostfixExpression(ExpressionNode res)
    {
        //TODO: how do we account for operator precedence? What if I want a postfix unary operator with some precedence?
        while (true)
        {
            switch (Current.Kind)
            {
                case TParLeft:
                    {
                        res = ParseCallExpression(res);
                    }
                    continue;
                case TLessThan:
                    {
                        //if (TryParseTypeArguments(out var typeArgs, end: TParLeft))
                        if (TryParseTypeArguments(out var typeArgs))
                        {
                            var (openAngle, args, closeAngle) = typeArgs.Value;
                            var resAccess = AccessFromExpression(res);
                            res = new FuncTypeApplication(resAccess, openAngle, args, closeAngle);
                        }
                        else return res;
                    }
                    continue;
                case TBracketLeft:
                    {
                        var open = MatchKind(TBracketLeft);
                        var expr = ParseExpression();
                        var close = MatchKind(TBracketRight);
                        var subscript = new SubscriptAccess(AccessFromExpression(res), expr);
                        res = new AccessExpression(subscript);
                    }
                    continue;
                case TDot:
                    {
                        var dot = MatchKind(TDot);
                        var member = ParseName();
                        var memberAcess = new MemberAccess(AccessFromExpression(res), member);
                        res = new AccessExpression(memberAcess);
                    }
                    continue;
                default:
                    return res;
            }
        }
    }

    private ExpressionNode ParseParenthesesExpression()
    {
        var openPar = MatchKind(TParLeft);
        var expr = ParseSubExpression();
        var closePar = MatchKind(TParRight);
        return expr;
    }

    private ExpressionNode ParseConstExpression()
    {
        var token = NextToken();
        var cst = token.Kind switch
        {
            TTrue => Constant.FromValue(true, token),
            TFalse => Constant.FromValue(false, token),
            TConst => Constant.FromValue(token.IntValue!, token),
            TStringLiteral => Constant.FromValue(token.Name!, token),
            _ => throw new Exception($"Parser doesn't know how to parse {token.Kind} as a constant")
        };
        return new ConstExpression(cst);
    }

    private ExpressionNode ParseListInitializtionExpression()
    {
        //Allow list initialization like [] or [1,2,3,4]?
        if (Current.Kind == TBracketLeft && Peek(1).Kind == TBracketRight)
            return ParseEmptyListInitializationExpression();

        var bracketOpen = MatchKind(TBracketLeft);
        var staticElements = new List<ExpressionNode>();
        var isReading = true;
        while (isReading && NotEndOfFile)
        {
            var next = ParseExpression();
            staticElements.Add(next);
            if (Current.Kind != TComma)
            {
                isReading = false;
            }
            else
            {
                var comma = NextToken();
            }
        }
        var bracketClose = MatchKind(TBracketRight);
        return new ListInitExpression(bracketOpen, staticElements, bracketClose);
    }

    private ExpressionNode ParseEmptyListInitializationExpression()
    {
        var open = MatchKind(TBracketLeft);
        var close = MatchKind(TBracketRight);
        TryParseType(out Typ? type);
        return new ListInitExpression(open, close, type);
    }

    private ExpressionNode ParseCallExpression(ExpressionNode called) => ParseCallExpression(AccessFromExpression(called));
    private ExpressionNode ParseCallExpression(Access called)
    {
        var openPar = MatchKind(TParLeft);
        var args = new List<ExpressionNode>();
        if (Current.Kind != TParRight)
        {
            var isReadingArgs = true;
            while (isReadingArgs && NotEndOfFile)
            //&& Current.Kind != TParRight) //removed, so we don't allow -> stuff like "myFunc(2,)"
            {
                var arg = ParseExpression();
                args.Add(arg);
                if (Current.Kind == TComma)
                {
                    var comma = MatchKind(TComma);
                }
                else
                {
                    isReadingArgs = false;
                }
            }
        }

        var closePar = MatchKind(TParRight);
        return new CallExpression(called, openPar, args, closePar);
    }

    private ExpressionNode ParseObjectInitializer()
    {
        MatchKind(TNew);
        var nameToken = ParseType(); //MatchKind(TIdentifier);
        var curLeft = MatchKind(TCurLeft);
        var values = new List<(LocatableName, ExpressionNode)>();
        var isReading = Current.Kind != TCurRight;
        while (NotEndOfFile && isReading)
        {
            var lhs = ParseName();
            MatchKind(TEqual);
            var rhs = ParseExpression();
            values.Add((lhs, rhs));
            isReading = Current.Kind == TComma && NextToken().Kind == TComma;
        }
        var curRight = MatchKind(TCurRight);
        return new ObjectInitExpression(nameToken, curLeft, values, curRight);
    }

    private Typ ParseType()
    {
        if (!TryParseType(out var type, out _, force: true))
            throw new Exception($"{nameof(ParseType)} - failed to parse a type. Something is wrong with the parser");
        return type!;
    }

    private bool TryParseType([NotNullWhen(true)] out Typ? type) => TryParseType(out type, out var _);
    private bool TryParseType([NotNullWhen(true)] out Typ? type, out int consumedTokens, bool force = false)
    {
        var checkpoint = currentToken;
        consumedTokens = 0;
        if (!force && !Current.Kind.IsPossibleType())
        {
            type = null;
            return false;
        }
        var typeToken = MatchKinds(TokenKindExtension.GetPossibleTypeKinds());


        static Typ FromSyntaxToken(SyntaxToken token)
        {
            if(!token.Kind.IsPossibleType())
                return Typ.Bad(token.Location);
            return token.Kind switch
            {
                TokenKind.TInt => Typ.Int(token.Location),
                TokenKind.TBool => Typ.Bool(token.Location),
                TokenKind.TString => Typ.String(token.Location), 
                TokenKind.TVoid => Typ.Void(token.Location),
                TIdentifier => Typ.Name(token.ToName()), //user-defined types
                //fine to throw an exception here, means we need to implement another case 
                _ => throw new NotImplementedException($"{nameof(Typ)} doesn't recognize {token.Kind} yet")
            };
        }

        type = FromSyntaxToken(typeToken);

        if (Current.Kind == TLessThan) //Parse: type<
        {
            if (TryParseTypeArguments(out var typeArgs))
            {
                var (angleOpen, typeArguments, angleClose) = typeArgs.Value;
                var loc = TextLocation.FromTo(typeToken, angleClose);
                if (type is TName {Name: "Func"})
                {
                    if (typeArguments.Count == 1)
                        type = Typ.Fun(typeArguments[0], Enumerable.Empty<Typ>(), loc);
                    else 
                        type = Typ.Fun(typeArguments[^1], typeArguments[..^1], loc);
                }
                else 
                    type = Typ.App(type, typeArguments, loc);
            }
        }

        while (NotEndOfFile && Current.Kind == TBracketLeft)
        {
            var bracketOpen = NextToken();
            SyntaxToken bracketClose;
            if (force)
            {
                bracketClose = MatchKind(TBracketRight);
            }
            else
            {
                if (Current.Kind != TBracketRight)
                {
                    currentToken = checkpoint;
                    return false;
                }
                bracketClose = NextToken();
            }
            var location = TextLocation.FromTo(typeToken.Location, bracketClose.Location);
            type = Typ.List(location, type);
        }
        consumedTokens = currentToken - checkpoint;
        return true;
    }

    private bool IsStartOfVariableDeclaration([NotNullWhen(true)] out Typ? type)
    {
        type = null;
        var checkpoint = currentToken;
        if (!TryParseType(out var typ)) return false;

        if (Current.Kind != TIdentifier && Peek(1).Kind != TEqual)
        {
            currentToken = checkpoint;
            return false;
        }
        type = typ;
        return true;
    }

    private static Access AccessFromExpression(ExpressionNode expr) => expr is AccessExpression ae ? ae.Access : new ExprAccess(expr);

    private bool TryParseTypeArguments(
        [NotNullWhen(true)] out (SyntaxToken AngleOpen, List<Typ> TypeArguments, SyntaxToken AngleClose)? res,
        TokenKind? end = null
    )
    {
        var checkpoint = currentToken;
        res = null;
        if (Current.Kind != TLessThan) return false;

        var openAngle = NextToken();
        var typeParams = new List<Typ>();
        var ateSome = false;
        while (TryParseType(out Typ? type) && NotEndOfFile)
        {
            typeParams.Add(type);
            ateSome = true;
            if (Current.Kind != TComma) break;
            MatchKind(TComma);
        }
        if (ateSome && Current.Kind == TGreaterThan
           && (end is null || (end is not null && Peek(1).Kind == end)))
        {
            var closeAngle = NextToken();
            res = (openAngle, typeParams, closeAngle);
            return true;
        }
        currentToken = checkpoint;
        return false;
    }

    private bool IsPossibleLambdaExpression()
    {
        var checkpoint = GetCheckpoint();
        if (Current.Kind != TParLeft) return false;
        
        _ = NextToken();
        int depth = 1;
        //Consume any token even if (a) or (A a, A a) or ((a) => a) ...
        while (depth > 0 && NotEndOfFile)
        {
            if (Current.Kind is TParLeft) depth++;
            if (Current.Kind is TParRight) depth--;
            _ = NextToken();
        }
        var isPossible = Current.Kind is TArrow;
        RestoreCheckpoint(checkpoint);
        return isPossible;
    }

    private ExpressionNode ParseLambdaExpression()
    {
        //We could probably split here into specified vs. not, but let's just use null for that ?
        var parameters = new List<(Typ?, LocatableName)>();
        var openPar = MatchKind(TParLeft);
        var depth = 1;
        var isReading = true;
        while (isReading && NotEndOfFile)
        {
            if (Current.Kind is TParLeft) depth++;
            if (Current.Kind is TParRight && --depth == 0) break;

            //Provide a prettier error message here - if a user puts (a,b,c,) => ... 
            Typ? type = null;
            if (Peek(1).Kind is not TComma and not TParRight && TryParseType(out type)) { }
            if (TryParseName(out var name)) parameters.Add((type, name));
            if (Current.Kind is not TComma) isReading = false;
            else
            {
                NextToken(); //Consume the comma
                if (Current.Kind is TParRight) _diag.ReportTrailingCommaInParameterList(Current.Location);
            }
        }

        _ = MatchKind(TParRight);
        _ = MatchKind(TArrow);

        BlockStatement? lambdaBody;
        if (Current.Kind != TCurLeft)
        {
            var lambdaExpr = ParseExpression();
            var synthToken = new SyntaxToken(TBadToken, lambdaExpr.Location);
            var synthReturn = new ReturnStatement(synthToken, lambdaExpr);
            lambdaBody = new BlockStatement(synthToken, [synthReturn], synthToken);
        }
        else
        {
            lambdaBody = ParseBlockStatement();
        }

        var location = TextLocation.FromTo(openPar.Location, lambdaBody.Location);
        return new LambdaExpression(location, parameters, lambdaBody);
    }

    public LocatableName ParseName()
    {
        var nameToken = MatchKind(TIdentifier);
        if (nameToken is { Kind: TIdentifier, Name: not null })
            return new LocatableName(nameToken.Name!, nameToken.Location);
        return new LocatableName(string.Empty, nameToken.Location);
    }

    public bool TryParseName([NotNullWhen(true)] out LocatableName? name)
    {
        if (Current.Kind == TIdentifier)
        {
            var nameToken = NextToken();
            name = nameToken.ToName();
            return true;
        }
        name = null;
        return false;
    }
}
