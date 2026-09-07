namespace WarmLangLexerParser;

using System.Text;
using WarmLangUtility;
using WarmLangUtility.ErrorReporting;

public static class ParserLexerErrors
{
    extension(ErrorWarrningBag bag)
    {
        public void ReportInvalidCharacter(char c, int line, int col)
        {
            var message = $"Invalid character '{c}'";
            bag.Report(message, true, line, col);
        }

        public void ReportExpectedIdentifierInParamDeclaration(SyntaxToken token)
        {
            var message = $"Identifier expected, got: '{token.Kind}'";
            bag.Report(message, true, token.Location);
        }

        public void ReportInvalidExpression(SyntaxToken token)
        {
            var message = $"Invalid expression term '{token.Kind}'";
            bag.Report(message, true, token.Location);
        }

        public void ReportInvalidOperator(SyntaxToken token)
        {
            var message = $"Invalid operator '{token.Kind}'";
            bag.Report(message, true, token.Location);
        }

        public void ReportUnexpectedToken(TokenKind expected, TokenKind received, TextLocation location)
        {
            var message = $"Invalid token expected: '{expected}' but got '{received}'";
            bag.Report(message, true, location.StartLine, location.StartColumn);
        }

        public void ReportUnexpectedTokenFromMany(TokenKind[] kinds, TokenKind received, TextLocation location)
        {
            var sb = new StringBuilder().Append('<');
            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                sb.Append(kind);
                if (i < kinds.Length - 1)
                {
                    sb.Append(", ");
                }
            }
            sb.Append('>');
            var message = $"Invalid token expected to be in: '{sb}' but got '{received}'";
            bag.Report(message, true, location);
        }

        public void ReportWhileExpectedBlockStatement(SyntaxToken read)
        {
            var message = "The body of a while statement must be a block {}";
            bag.Report(message, true, read.Location);
        }

        internal void ReportExpectedIfStatement(SyntaxToken falseToken)
        {
            var message = "Expected an if-block to form an else-if (or a regular block)";
            bag.Report(message, true, falseToken.Location);
        }

        public void ReportNewLineStringLiteral(TextLocation textLocation)
        {
            var message = "Newline in constant";
            bag.Report(message, true, textLocation);
        }

        public void ReportKeywordOnlyAllowedInTopScope(TokenKind keyword, TextLocation location)
        {
            var message = $"The keyword '{keyword.AsString()}' may only appear in the top level";
            bag.Report(message, true, location);
        }

        public void ReportTrailingCommaInParameterList(TextLocation location)
        {
            var message = "Trailing comma in parameter list - please remove the comma";
            bag.Report(message, true, location);
        }

        public void ReportInvalidNumber(TextLocation location, string text)
        {
            var message = $"The number '{text}' is not a valid integer";
            bag.Report(message, true, location);
        }
    }
}