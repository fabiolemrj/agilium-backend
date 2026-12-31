using System.Text;
using Agilium.Manager.Application.Help;

namespace Agilium.Authentication.Tests;

public sealed class RtfTextConverterTests
{
    [Fact]
    public void EmptyOrNullContentReturnsEmptyText()
    {
        Assert.Equal(string.Empty, RtfTextConverter.Convert(null));
        Assert.Equal(string.Empty, RtfTextConverter.Convert([]));
    }

    [Fact]
    public void SkipsDestinationsAndKeepsParagraphs()
    {
        const string rtf =
            "{\\rtf1\\ansi\\ansicpg1252\\deff0{\\fonttbl{\\f0\\fswiss Verdana;}}" +
            "{\\colortbl;\\red0\\green0\\blue0;}" +
            "{\\*\\generator Test;}" +
            "\\pard\\plain\\f0\\fs20 Primeiro par\\'e1grafo.\\par " +
            "Segunda linha\\line terceira linha.\\par }";

        var text = RtfTextConverter.Convert(Encoding.Latin1.GetBytes(rtf));

        Assert.Equal("Primeiro parágrafo.\nSegunda linha\nterceira linha.", text);
    }

    [Fact]
    public void DecodesUnicodeEscapesAndSymbols()
    {
        const string rtf =
            "{\\rtf1\\ansi {\\b T\\'ed}tulo}\\par\\par" +
            "\\u8220?Aspas\\u8221? \\u8211? tra\\'e7o \\bullet item}";

        var text = RtfTextConverter.Convert(Encoding.Latin1.GetBytes(rtf));

        Assert.Contains("Título", text);
        Assert.Contains("\u201CAspas\u201D \u2013 traço \u2022item", text);
        Assert.DoesNotContain("\n\n\n", text);
    }

    [Fact]
    public void SkipsEmbeddedPictures()
    {
        const string rtf =
            "{\\rtf1\\ansi Antes {\\pict\\pngblip\\picw100 89504e470d0a1a0a} Depois}";

        var text = RtfTextConverter.Convert(Encoding.Latin1.GetBytes(rtf));

        Assert.Equal("Antes Depois", text.Replace("  ", " ", StringComparison.Ordinal));
        Assert.DoesNotContain("89504e47", text, StringComparison.OrdinalIgnoreCase);
    }
}
