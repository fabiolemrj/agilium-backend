using System.Globalization;
using System.Text;

namespace Agilium.Manager.Application.Help;

/// <summary>
/// Converts the legacy RTF help content (stored in the <c>ajuda.conteudo</c> blob) into
/// readable plain text. Destinations such as font tables, stylesheets, images and metadata
/// are discarded; paragraph and line breaks are preserved.
/// </summary>
public static class RtfTextConverter
{
    private static readonly HashSet<string> DestinationWords = new(StringComparer.Ordinal)
    {
        "fonttbl", "colortbl", "stylesheet", "info", "pict", "object", "objdata", "header",
        "headerl", "headerr", "headerf", "footer", "footerl", "footerr", "footerf",
        "listtable", "listoverridetable", "listtext", "listpicture", "listlevel", "pntext",
        "generator", "themedata", "colorschememapping", "latentstyles", "datastore",
        "xmlnstbl", "rsidtbl", "fldinst", "bkmkstart", "bkmkend", "nonshppict", "shpinst",
        "company", "filetbl", "revtbl", "upr", "mmathPr", "fchars", "lchars", "falt", "fname",
        "ftnsep", "ftnsepc", "ftncn", "aftnsep", "aftnsepc", "aftncn", "annotation", "atnid",
        "atnauthor"
    };

    private static readonly Dictionary<string, string> SymbolWords = new(StringComparer.Ordinal)
    {
        ["par"] = "\n",
        ["line"] = "\n",
        ["sect"] = "\n",
        ["page"] = "\n",
        ["tab"] = "\t",
        ["emdash"] = "\u2014",
        ["endash"] = "\u2013",
        ["bullet"] = "\u2022",
        ["lquote"] = "\u2018",
        ["rquote"] = "\u2019",
        ["ldblquote"] = "\u201C",
        ["rdblquote"] = "\u201D",
        ["emspace"] = " ",
        ["enspace"] = " ",
        ["qmspace"] = " "
    };

    private static readonly char[] Cp1252High =
    [
        '\u20AC', '\u0081', '\u201A', '\u0192', '\u201E', '\u2026', '\u2020', '\u2021',
        '\u02C6', '\u2030', '\u0160', '\u2039', '\u0152', '\u008D', '\u017D', '\u008F',
        '\u0090', '\u2018', '\u2019', '\u201C', '\u201D', '\u2022', '\u2013', '\u2014',
        '\u02DC', '\u2122', '\u0161', '\u203A', '\u0153', '\u009D', '\u017E', '\u0178'
    ];

    public static string Convert(byte[]? rtfContent)
    {
        if (rtfContent is null || rtfContent.Length == 0)
        {
            return string.Empty;
        }

        var rtf = Encoding.Latin1.GetString(rtfContent);
        var output = new StringBuilder((rtfContent.Length / 4) + 16);
        var stack = new Stack<bool>();
        var skipping = false;
        var index = 0;

        while (index < rtf.Length)
        {
            var current = rtf[index];
            if (current == '{')
            {
                stack.Push(skipping);
                index++;
                continue;
            }

            if (current == '}')
            {
                skipping = stack.Count > 0 && stack.Pop();
                index++;
                continue;
            }

            if (current == '\\')
            {
                index++;
                if (index >= rtf.Length)
                {
                    break;
                }

                var next = rtf[index];
                if (char.IsLetter(next))
                {
                    var wordStart = index;
                    while (index < rtf.Length && char.IsLetter(rtf[index]))
                    {
                        index++;
                    }

                    var word = rtf[wordStart..index];
                    var hasParameter = false;
                    var parameterStart = index;
                    if (index < rtf.Length && (rtf[index] == '-' || char.IsDigit(rtf[index])))
                    {
                        hasParameter = true;
                        index++;
                        while (index < rtf.Length && char.IsDigit(rtf[index]))
                        {
                            index++;
                        }
                    }

                    var parameter = hasParameter
                        ? int.Parse(rtf[parameterStart..index], CultureInfo.InvariantCulture)
                        : 0;

                    if (index < rtf.Length && rtf[index] == ' ')
                    {
                        index++;
                    }

                    if (DestinationWords.Contains(word))
                    {
                        skipping = true;
                        continue;
                    }

                    if (word == "bin" && hasParameter && parameter > 0)
                    {
                        index = Math.Min(rtf.Length, index + parameter);
                        continue;
                    }

                    if (skipping)
                    {
                        continue;
                    }

                    if (word == "u" && hasParameter)
                    {
                        var codePoint = parameter < 0 ? parameter + 65536 : parameter;
                        if (codePoint is > 0 and <= 0xFFFF)
                        {
                            output.Append((char)codePoint);
                        }

                        // The control word is followed by a one-character fallback (\'hh or ?).
                        if (index < rtf.Length && rtf[index] == '?')
                        {
                            index++;
                        }
                        else if (index + 3 < rtf.Length
                            && rtf[index] == '\\'
                            && rtf[index + 1] == '\''
                            && IsHex(rtf[index + 2])
                            && IsHex(rtf[index + 3]))
                        {
                            index += 4;
                        }

                        continue;
                    }

                    if (SymbolWords.TryGetValue(word, out var symbol))
                    {
                        output.Append(symbol);
                    }

                    continue;
                }

                // Control symbols.
                index++;
                if (skipping)
                {
                    continue;
                }

                switch (next)
                {
                    case '*':
                        skipping = true;
                        break;
                    case '\\':
                    case '{':
                    case '}':
                        output.Append(next);
                        break;
                    case '~':
                        output.Append('\u00A0');
                        break;
                    case '_':
                        output.Append('-');
                        break;
                    case '-':
                        break;
                    case '\r':
                    case '\n':
                        output.Append('\n');
                        break;
                    case '\'':
                        if (index + 1 < rtf.Length
                            && IsHex(rtf[index])
                            && IsHex(rtf[index + 1]))
                        {
                            var hex = rtf.Substring(index, 2);
                            index += 2;
                            output.Append(DecodeCp1252((byte)System.Convert.ToInt32(hex, 16)));
                        }

                        break;
                }

                continue;
            }

            index++;
            if (current is '\r' or '\n')
            {
                continue;
            }

            if (!skipping)
            {
                output.Append(current);
            }
        }

        return Normalize(output.ToString());
    }

    private static bool IsHex(char value) =>
        (value >= '0' && value <= '9')
        || (value >= 'a' && value <= 'f')
        || (value >= 'A' && value <= 'F');

    private static char DecodeCp1252(byte value) =>
        value is >= 0x80 and <= 0x9F ? Cp1252High[value - 0x80] : (char)value;

    private static string Normalize(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var result = string.Join('\n', lines.Select(line => line.TrimEnd()));
        while (result.Contains("\n\n\n", StringComparison.Ordinal))
        {
            result = result.Replace("\n\n\n", "\n\n", StringComparison.Ordinal);
        }

        return result.Trim();
    }
}
