using Antlr4.Runtime;
using CppLanguageEditor.Models;

namespace CppLanguageEditor.Parsing;

public sealed class AntlrFloatConstantParser
{
    public IReadOnlyList<EditorError> Parse(string source)
    {
        source ??= string.Empty;
        var errors = new List<EditorError>();

        var input = new AntlrInputStream(source);
        var lexer = new FloatConstantsLexer(input);

        var tokenStream = new CommonTokenStream(lexer);
        tokenStream.Fill();
        IList<IToken> allTokens = tokenStream.GetTokens();

        for (int i = 0; i < allTokens.Count; i++)
        {
            IToken token = allTokens[i];
            if (token.Type is not (FloatConstantsLexer.CONST or FloatConstantsLexer.CONSTEXPR))
                continue;

            int typeIndex = i + 1;
            if (!IsFloatingType(allTokens, typeIndex))
                continue;

            var declarationTokens = new List<IToken>();
            for (int j = i; j < allTokens.Count; j++)
            {
                IToken current = allTokens[j];
                if (j > i && current.Type is FloatConstantsLexer.CONST or FloatConstantsLexer.CONSTEXPR)
                    break;

                declarationTokens.Add(current);
                if (current.Type == FloatConstantsLexer.SEMI)
                    break;
                if (current.Type == TokenConstants.EOF)
                    break;
            }

            if (declarationTokens.Count == 0 || declarationTokens[^1].Type != TokenConstants.EOF)
            {
                IToken last = declarationTokens.Count > 0 ? declarationTokens[^1] : token;
                declarationTokens.Add(new CommonToken(TokenConstants.EOF)
                {
                    Line = last.Line,
                    Column = last.Column + Math.Max(0, last.StopIndex - last.StartIndex + 1),
                    StartIndex = last.StopIndex + 1,
                    StopIndex = last.StopIndex
                });
            }

            var localStream = new CommonTokenStream(new ListTokenSource(declarationTokens));
            var parser = new FloatConstantsParser(localStream);
            parser.RemoveErrorListeners();
            parser.AddErrorListener(new AntlrErrorListener(errors, source));
            parser.declarationUnit();

            int lastIndex = declarationTokens[^1].TokenIndex;
            while (i + 1 < allTokens.Count && allTokens[i + 1].TokenIndex <= lastIndex)
                i++;
        }

        return errors
            .OrderBy(e => e.Line)
            .ThenBy(e => e.Column)
            .ToArray();
    }

    private static bool IsFloatingType(IList<IToken> tokens, int index)
    {
        if (index >= tokens.Count) return false;
        int type = tokens[index].Type;
        if (type is FloatConstantsLexer.FLOAT or FloatConstantsLexer.DOUBLE)
            return true;
        return type == FloatConstantsLexer.LONG && index + 1 < tokens.Count &&
               tokens[index + 1].Type == FloatConstantsLexer.DOUBLE;
    }

    private sealed class AntlrErrorListener(List<EditorError> errors, string source) : BaseErrorListener
    {
        public override void SyntaxError(
            TextWriter output,
            IRecognizer recognizer,
            IToken offendingSymbol,
            int line,
            int charPositionInLine,
            string msg,
            RecognitionException e)
        {
            int index = offendingSymbol?.StartIndex ?? source.Length;
            int length = offendingSymbol is null || offendingSymbol.Type == TokenConstants.EOF
                ? 1
                : Math.Max(1, offendingSymbol.StopIndex - offendingSymbol.StartIndex + 1);

            if (offendingSymbol?.Type == TokenConstants.EOF)
            {
                index = Math.Clamp(index, 0, source.Length);
                length = 1;
            }

            errors.Add(new EditorError
            {
                Line = Math.Max(1, line),
                Column = Math.Max(1, charPositionInLine + 1),
                Length = length,
                Message = $"Синтаксическая ошибка ANTLR: {msg}"
            });
        }
    }
}
