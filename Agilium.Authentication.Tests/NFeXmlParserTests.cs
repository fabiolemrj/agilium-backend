using Agilium.Manager.Application.Purchases;

namespace Agilium.Authentication.Tests;

public sealed class NFeXmlParserTests
{
    private const string AccessKey = "43230714239748000156550010000131081557406941";

    [Fact]
    public void ParsesTheNFeHeaderItemsAndTaxes()
    {
        var result = NFeXmlParser.Parse(BuildXml());

        Assert.True(result.Succeeded);
        var document = result.Document!;
        Assert.Equal(AccessKey, document.AccessKey);
        Assert.Equal("4.00", document.Version);
        Assert.Equal("55", document.Model);
        Assert.Equal("1", document.Series);
        Assert.Equal("13108", document.Number);
        Assert.Equal(new DateTime(2023, 7, 25), document.IssuedAt);
        Assert.Equal("14239748000156", document.Supplier.Document);
        Assert.Equal("JR INDUSTRIA E COMERCIO DE PAPEL EIRELI", document.Supplier.Name);
        Assert.Equal("JR EMBALAGEM", document.Supplier.TradeName);
        Assert.Equal("0390176427", document.Supplier.StateRegistration);
        Assert.Equal("5435193174", document.Supplier.Phone);
        Assert.Equal("RUA ANGELO GIRARDELLO", document.Supplier.Street);
        Assert.Equal("145", document.Supplier.Number);
        Assert.Equal("INDUSTRIAL", document.Supplier.District);
        Assert.Equal("ERECHIM", document.Supplier.City);
        Assert.Equal("RS", document.Supplier.State);
        Assert.Equal("99706254", document.Supplier.ZipCode);
        Assert.Equal("BRASIL", document.Supplier.Country);
        Assert.Equal("50488395000191", document.RecipientDocument);
        Assert.Equal("HAPPY BIRTHDAY FESTAS LTDA", document.RecipientName);
        Assert.Equal(1661.05, document.BaseIcms, 3);
        Assert.Equal(199.34, document.Icms, 3);
        Assert.Equal(1541.05, document.Products, 3);
        Assert.Equal(1661.05, document.Total, 3);
        Assert.Equal(120, document.Freight, 3);
        Assert.Equal("Pedido 999", document.Observation);

        var item = Assert.Single(document.Items);
        Assert.Equal(1, item.Number);
        Assert.Equal("BK26", item.SupplierCode);
        Assert.Equal("SACOLA PRETA 26X12", item.Description);
        Assert.Equal("PAC", item.Unit);
        Assert.Equal(2, item.Quantity, 3);
        Assert.Equal(36.142, item.UnitPrice, 3);
        Assert.Equal(72.28, item.Total, 3);
        Assert.Equal(6102, item.Cfop);
        Assert.Equal("7890000000011", item.Ean);
        Assert.Equal("48194000", item.Ncm);
        Assert.Equal("00", item.IcmsCst);
        Assert.Equal(9.72, item.IcmsValue, 3);
        Assert.Equal("01", item.PisCst);
        Assert.Equal("01", item.CofinsCst);
        Assert.Null(item.Cest);
    }

    [Fact]
    public void IgnoresSemGtinAndReadsCestWhenPresent()
    {
        var xml = BuildXml().Replace(
            "<cEAN>7890000000011</cEAN>",
            "<cEAN>SEM GTIN</cEAN><CEST>0600100</CEST>",
            StringComparison.Ordinal);

        var document = NFeXmlParser.Parse(xml).Document!;

        var item = Assert.Single(document.Items);
        Assert.Null(item.Ean);
        Assert.Equal("0600100", item.Cest);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<nfeProc><NFe>")]
    public void RejectsMissingOrInvalidXml(string? xml)
    {
        var result = NFeXmlParser.Parse(xml);

        Assert.False(result.Succeeded);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void RejectsXmlWithoutInfNFe()
    {
        var result = NFeXmlParser.Parse("<root><other>value</other></root>");

        Assert.False(result.Succeeded);
        Assert.Contains("infNFe", result.Error);
    }

    [Fact]
    public void RejectsXmlWithoutAccessKey()
    {
        var xml = BuildXml().Replace($"Id=\"NFe{AccessKey}\"", "Id=\"NFe123\"", StringComparison.Ordinal)
            .Replace($"<chNFe>{AccessKey}</chNFe>", "<chNFe>123</chNFe>", StringComparison.Ordinal);

        var result = NFeXmlParser.Parse(xml);

        Assert.False(result.Succeeded);
        Assert.Contains("access key", result.Error);
    }

    [Fact]
    public void RejectsXmlWithoutItems()
    {
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <nfeProc xmlns="http://www.portalfiscal.inf.br/nfe">
              <NFe><infNFe Id="NFe43230714239748000156550010000131081557406941">
                <ide><serie>1</serie><nNF>1</nNF></ide>
                <emit><CNPJ>14239748000156</CNPJ><xNome>FORNECEDOR</xNome></emit>
              </infNFe></NFe>
            </nfeProc>
            """;

        var result = NFeXmlParser.Parse(xml);

        Assert.False(result.Succeeded);
        Assert.Contains("items", result.Error);
    }

    [Fact]
    public void RejectsItemWithoutDescription()
    {
        var xml = BuildXml().Replace(
            "<xProd>SACOLA PRETA 26X12</xProd>",
            "<xProd />",
            StringComparison.Ordinal);

        var result = NFeXmlParser.Parse(xml);

        Assert.False(result.Succeeded);
        Assert.Contains("description", result.Error);
    }

    [Fact]
    public void TruncatesLongValuesToTheLegacyColumnSizes()
    {
        var longDescription = new string('A', 140);
        var xml = BuildXml().Replace(
            "<xProd>SACOLA PRETA 26X12</xProd>",
            $"<xProd>{longDescription}</xProd>",
            StringComparison.Ordinal);

        var item = Assert.Single(NFeXmlParser.Parse(xml).Document!.Items);

        Assert.Equal(100, item.Description.Length);
    }

    private static string BuildXml() =>
        $$"""
        <?xml version="1.0" encoding="UTF-8"?>
        <nfeProc xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
          <NFe xmlns="http://www.portalfiscal.inf.br/nfe">
            <infNFe Id="NFe{{AccessKey}}" versao="4.00">
              <ide>
                <mod>55</mod><serie>1</serie><nNF>13108</nNF>
                <dhEmi>2023-07-25T15:35:51-03:00</dhEmi>
              </ide>
              <emit>
                <CNPJ>14239748000156</CNPJ>
                <xNome>JR INDUSTRIA E COMERCIO DE PAPEL EIRELI</xNome>
                <xFant>JR EMBALAGEM</xFant>
                <enderEmit>
                  <xLgr>RUA ANGELO GIRARDELLO</xLgr><nro>145</nro>
                  <xBairro>INDUSTRIAL</xBairro><xMun>ERECHIM</xMun><UF>RS</UF>
                  <CEP>99706254</CEP><xPais>BRASIL</xPais><fone>5435193174</fone>
                </enderEmit>
                <IE>0390176427</IE>
              </emit>
              <dest>
                <CNPJ>50488395000191</CNPJ>
                <xNome>HAPPY BIRTHDAY FESTAS LTDA</xNome>
              </dest>
              <det nItem="1">
                <prod>
                  <cProd>BK26</cProd><cEAN>7890000000011</cEAN>
                  <xProd>SACOLA PRETA 26X12</xProd><NCM>48194000</NCM>
                  <CFOP>6102</CFOP><uCom>PAC</uCom><qCom>2</qCom>
                  <vUnCom>36.142</vUnCom><vProd>72.28</vProd>
                </prod>
                <imposto>
                  <ICMS><ICMS00><orig>0</orig><CST>00</CST><vBC>81.00</vBC>
                    <pICMS>12.00</pICMS><vICMS>9.72</vICMS></ICMS00></ICMS>
                  <PIS><PISAliq><CST>01</CST><vBC>81.00</vBC>
                    <pPIS>0.65</pPIS><vPIS>0.53</vPIS></PISAliq></PIS>
                  <COFINS><COFINSAliq><CST>01</CST><vBC>81.00</vBC>
                    <pCOFINS>3.00</pCOFINS><vCOFINS>2.43</vCOFINS></COFINSAliq></COFINS>
                </imposto>
              </det>
              <total>
                <ICMSTot>
                  <vBC>1661.05</vBC><vICMS>199.34</vICMS><vProd>1541.05</vProd>
                  <vFrete>120.00</vFrete><vNF>1661.05</vNF>
                </ICMSTot>
              </total>
              <infAdic><infCpl>Pedido 999</infCpl></infAdic>
            </infNFe>
          </NFe>
          <protNFe versao="4.00">
            <infProt><chNFe>{{AccessKey}}</chNFe><cStat>100</cStat></infProt>
          </protNFe>
        </nfeProc>
        """;
}
