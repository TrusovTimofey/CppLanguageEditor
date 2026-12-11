using CppLanguageEditor.Models;

namespace CppLanguageEditor.Parsing;

public sealed class FloatConstantParser
{
    private string _source = string.Empty;
    private int _pos;
    private readonly List<EditorError> _errors = new();

    public IReadOnlyList<EditorError> Parse(string source)
    {
        _source = source ?? string.Empty;
        _pos = 0;
        _errors.Clear();

        while (_pos < _source.Length)
        {
            SkipNonCode();
            if (_pos >= _source.Length) break;

            if (TryReadWordAt(_pos, out string word, out int wordEnd) &&
                (word == "const" || word == "constexpr"))
            {
                int declarationStart = _pos;
                if (LooksLikeFloatingDeclaration(declarationStart))
                {
                    try
                    {
                        _pos = declarationStart;
                        ProgramDeclaration();
                    }
                    catch (ParseException ex)
                    {
                        AddError(ex.Position, ex.Message, ex.Length);
                        RecoverDeclaration(Math.Max(ex.Position, declarationStart));
                    }
                    continue;
                }
                _pos = wordEnd;
                continue;
            }
            _pos++;
        }
        return _errors.ToArray();
    }

    private bool LooksLikeFloatingDeclaration(int start)
    {
        int p = start;
        ReadWord(_source, ref p);
        SkipWhite(_source, ref p);
        string type = ReadWord(_source, ref p);
        if (type == "float" || type == "double") return true;
        if (type != "long") return false;
        SkipWhite(_source, ref p);
        return ReadWord(_source, ref p) == "double";
    }

    private void ProgramDeclaration()
    {
        WSOpt();
        Declaration();
    }

    private void Declaration()
    {
        Specifier();
        RequireWS("После const/constexpr должен быть пробел перед типом.");
        Type();
        RequireWS("После типа должен быть пробел перед именем константы.");
        ConstList();
        WSOpt();
        Expect(';', "Ожидалась ';' в конце объявления вещественной константы.");
    }

    private void Specifier()
    {
        if (TryKeyword("constexpr")) return;
        if (TryKeyword("const")) return;
        Fail("Ожидалось ключевое слово const или constexpr.");
    }

    private void Type()
    {
        if (TryKeyword("float") || TryKeyword("double")) return;
        if (TryKeyword("long"))
        {
            RequireWS("После long должен следовать тип double.");
            if (!TryKeyword("double")) Fail("После long ожидалось ключевое слово double.");
            return;
        }
        Fail("Ожидался вещественный тип float, double или long double.");
    }

    private void ConstList()
    {
        Const();
        while (true)
        {
            int beforeSpace = _pos;
            WSOpt();
            if (!Take(',')) { _pos = beforeSpace; return; }
            WSOpt();
            Const();
        }
    }

    private void Const()
    {
        ID();
        WSOpt();
        Expect('=', "Ожидался знак '=' после имени константы.");
        WSOpt();
        Value();
    }

    private void Value()
    {
        if (Current is '+' or '-') _pos++;
        FLOAT_LITERAL();
    }

    private void FLOAT_LITERAL()
    {
        if (Take('.'))
        {
            Digits();
            ExponentOpt();
            SuffixOpt();
            return;
        }
        Digits();
        if (Take('.'))
        {
            DigitsOpt();
            ExponentOpt();
        }
        else
        {
            Exponent();
        }
        SuffixOpt();
    }

    private void DigitsOpt() { if (char.IsDigit(Current)) Digits(); }
    private void ExponentOpt() { if (Current is 'e' or 'E') Exponent(); }
    private void Exponent()
    {
        if (!Take('e') && !Take('E')) Fail("Ожидалась экспоненциальная часть вещественного числа.");
        SignOpt();
        Digits();
    }
    private void SignOpt() { if (!Take('+')) Take('-'); }
    private void SuffixOpt() { if (Current is 'f' or 'F' or 'l' or 'L') _pos++; }

    private void Digits()
    {
        if (!char.IsDigit(Current)) Fail("Ожидалась хотя бы одна цифра в вещественной константе.");
        do { _pos++; } while (char.IsDigit(Current));
    }

    private void ID()
    {
        if (!(char.IsAsciiLetter(Current) || Current == '_'))
            Fail("Ожидался идентификатор константы.");
        _pos++;
        while (char.IsAsciiLetterOrDigit(Current) || Current == '_') _pos++;
    }

    private void WS() { if (!char.IsWhiteSpace(Current)) Fail("Ожидался пробельный символ."); WSOpt(); }
    private void WSOpt() { while (char.IsWhiteSpace(Current)) _pos++; }
    private void RequireWS(string message) { if (!char.IsWhiteSpace(Current)) Fail(message); WSOpt(); }

    private void Expect(char c, string message) { if (!Take(c)) Fail(message); }
    private bool Take(char c) { if (Current != c) return false; _pos++; return true; }
    private char Current => _pos < _source.Length ? _source[_pos] : '\0';
    private bool TryKeyword(string keyword)
    {
        if (!_source.AsSpan(_pos).StartsWith(keyword, StringComparison.Ordinal)) return false;
        int end = _pos + keyword.Length;
        if (end < _source.Length && (char.IsAsciiLetterOrDigit(_source[end]) || _source[end] == '_')) return false;
        _pos = end;
        return true;
    }

    private static string ReadWord(string source, ref int p) { int start = p; while (p < source.Length && (char.IsAsciiLetterOrDigit(source[p]) || source[p] == '_')) p++; return source[start..p]; }
    private string ReadWordAtCurrent() { int s = _pos; while (char.IsAsciiLetterOrDigit(Current) || Current == '_') _pos++; return _source[s.._pos]; }
    private bool TryReadWordAt(int p, out string word, out int end)
    {
        word = string.Empty; end = p;
        if (p > 0 && (char.IsAsciiLetterOrDigit(_source[p - 1]) || _source[p - 1] == '_')) return false;
        if (!(char.IsAsciiLetter(_source[p]) || _source[p] == '_')) return false;
        int q = p + 1;
        while (q < _source.Length && (char.IsAsciiLetterOrDigit(_source[q]) || _source[q] == '_')) q++;
        word = _source[p..q]; end = q; return true;
    }
    private static void SkipWhite(string source, ref int p) { while (p < source.Length && char.IsWhiteSpace(source[p])) p++; }

    private void SkipNonCode()
    {
        while (_pos < _source.Length)
        {
            if (char.IsWhiteSpace(Current)) { _pos++; continue; }
            if (Current == '/' && Peek(1) == '/')
            { _pos += 2; while (_pos < _source.Length && Current is not '\r' and not '\n') _pos++; continue; }
            if (Current == '/' && Peek(1) == '*')
            { _pos += 2; while (_pos < _source.Length && !(Current == '*' && Peek(1) == '/')) _pos++; if (_pos < _source.Length) _pos += 2; continue; }
            if (Current is '"' or '\'')
            { char quote = Current; _pos++; while (_pos < _source.Length) { if (Current == '\\') { _pos = Math.Min(_pos + 2, _source.Length); continue; } if (Current == quote) { _pos++; break; } _pos++; } continue; }
            break;
        }
    }
    private char Peek(int offset) => _pos + offset < _source.Length ? _source[_pos + offset] : '\0';

    private void RecoverDeclaration(int from)
    {
        _pos = Math.Clamp(from, 0, _source.Length);
        while (_pos < _source.Length && Current != ';' && Current is not '\r' and not '\n') _pos++;
        if (Current == ';') _pos++;
    }

    private void AddError(int index, string message, int length)
    {
        index = Math.Clamp(index, 0, _source.Length);
        int line = 1, column = 1;
        for (int i = 0; i < index; i++)
        {
            if (_source[i] == '\n') { line++; column = 1; }
            else if (_source[i] != '\r') column++;
        }
        int lineEnd = index;
        while (lineEnd < _source.Length && _source[lineEnd] is not '\r' and not '\n') lineEnd++;
        int highlightLength = Math.Max(1, Math.Min(Math.Max(length, 1), Math.Max(1, lineEnd - index)));
        _errors.Add(new EditorError { Line = line, Column = column, Length = highlightLength, Message = message });
    }

    private void Fail(string message) => throw new ParseException(_pos, message);
    private sealed class ParseException(int position, string message) : Exception(message)
    { public int Position { get; } = position; public int Length => 1; }
}
