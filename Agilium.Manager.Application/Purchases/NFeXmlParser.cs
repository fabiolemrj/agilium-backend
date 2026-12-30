using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Agilium.Manager.Application.Purchases;

public static class NFeXmlParserRules
{
    public const int MaximumXmlLength = 2_000_000;
    public const int MaximumItems = 500;
    public const string NoGtin = "SEM GTIN";
    public const int MaximumDescriptionLength = 100;
    public const int MaximumSupplierCodeLength = 30;
    public const int MaximumUnitLength = 5;
    public const int MaximumNcmLength = 20;
    public const int MaximumCestLength = 20;
    public const int MaximumEanLength = 50;
    public const int MaximumInvoiceNumberLength = 30;
    public const int MaximumInvoiceSerieLength = 30;
    public const int MaximumObservationLength = 500;
    public const int MaximumNameLength = 70;
    public const int MaximumDocumentLength = 20;
    public const int MaximumStreetLength = 90;
    public const int MaximumAddressNumberLength = 20;
    public const int MaximumAddressComplementLength = 40;
    public const int MaximumDistrictLength = 75;
    public const int MaximumZipCodeLength = 9;
    public const int MaximumCityLength = 65;
    public const int MaximumStateLength = 2;
    public const int MaximumCountryLength = 30;
    public const int MaximumContactLength = 100;
}

public static class NFeXmlParser
{
    public static NFeParseResult Parse(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return new NFeParseResult(null, "XML content is required.");
        }

        if (xml.Length > NFeXmlParserRules.MaximumXmlLength)
        {
            return new NFeParseResult(
                null,
                $"XML content must not exceed {NFeXmlParserRules.MaximumXmlLength} characters.");
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(xml, LoadOptions.None);
        }
        catch (XmlException)
        {
            return new NFeParseResult(null, "XML is not valid.");
        }

        var infNFe = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "infNFe");
        if (infNFe is null)
        {
            return new NFeParseResult(null, "NFe element (infNFe) was not found.");
        }

        var accessKey = ReadAccessKey(document, infNFe);
        if (accessKey is null)
        {
            return new NFeParseResult(null, "NFe access key (44 digits) was not found.");
        }

        var ide = Child(infNFe, "ide");
        var emit = Child(infNFe, "emit");
        if (emit is null)
        {
            return new NFeParseResult(null, "NFe issuer (emit) was not found.");
        }

        var supplier = ReadParty(emit, "enderEmit", includeContacts: true);
        if (supplier is null)
        {
            return new NFeParseResult(null, "NFe issuer document (CNPJ/CPF) was not found.");
        }

        var dest = Child(infNFe, "dest");
        var totals = Child(Child(infNFe, "total"), "ICMSTot");

        var items = new List<NFeXmlItem>();
        var detNodes = infNFe.Elements().Where(element => element.Name.LocalName == "det").ToList();
        if (detNodes.Count == 0)
        {
            return new NFeParseResult(null, "NFe has no items (det).");
        }

        if (detNodes.Count > NFeXmlParserRules.MaximumItems)
        {
            return new NFeParseResult(
                null,
                $"NFe must not have more than {NFeXmlParserRules.MaximumItems} items.");
        }

        var position = 0;
        foreach (var det in detNodes)
        {
            position++;
            var product = Child(det, "prod");
            if (product is null)
            {
                return new NFeParseResult(null, $"NFe item {position} has no product (prod).");
            }

            var description = Truncate(Text(product, "xProd"), NFeXmlParserRules.MaximumDescriptionLength);
            if (description is null)
            {
                return new NFeParseResult(null, $"NFe item {position} has no product description (xProd).");
            }

            var number = ParseInt(det.GetAttributeLocal("nItem")) ?? position;
            var quantity = ParseDecimal(product, "qCom");
            var unitPrice = ParseDecimal(product, "vUnCom");
            var total = ParseDecimal(product, "vProd");
            if (total <= 0 && quantity > 0 && unitPrice > 0)
            {
                total = Math.Round(quantity * unitPrice, 2);
            }

            var taxes = ReadTaxes(Child(det, "imposto"));
            items.Add(new NFeXmlItem(
                number,
                Truncate(Text(product, "cProd"), NFeXmlParserRules.MaximumSupplierCodeLength),
                description,
                Truncate(Text(product, "uCom"), NFeXmlParserRules.MaximumUnitLength) ?? "UN",
                quantity,
                unitPrice,
                total,
                ParseInt(Text(product, "CFOP")) ?? 0,
                ReadGtin(product),
                Truncate(Text(product, "NCM"), NFeXmlParserRules.MaximumNcmLength),
                Truncate(Text(product, "CEST"), NFeXmlParserRules.MaximumCestLength),
                taxes.IcmsCst,
                taxes.IcmsBase,
                taxes.IcmsRate,
                taxes.IcmsValue,
                taxes.IpiCst,
                taxes.IpiBase,
                taxes.IpiRate,
                taxes.IpiValue,
                taxes.PisCst,
                taxes.PisBase,
                taxes.PisRate,
                taxes.PisValue,
                taxes.CofinsCst,
                taxes.CofinsBase,
                taxes.CofinsRate,
                taxes.CofinsValue));
        }

        var products = ParseDecimal(totals, "vProd");
        if (products <= 0)
        {
            products = items.Sum(item => item.Total);
        }

        var totalValue = ParseDecimal(totals, "vNF");
        if (totalValue <= 0)
        {
            totalValue = products;
        }

        var observation = Truncate(
            Text(Child(infNFe, "infAdic"), "infCpl"),
            NFeXmlParserRules.MaximumObservationLength);

        var parsed = new NFeXmlDocument(
            accessKey,
            Truncate(infNFe.GetAttributeLocal("versao"), 10) ?? string.Empty,
            Text(ide, "mod") ?? "55",
            Truncate(Text(ide, "serie"), NFeXmlParserRules.MaximumInvoiceSerieLength) ?? "1",
            Truncate(Text(ide, "nNF"), NFeXmlParserRules.MaximumInvoiceNumberLength) ?? string.Empty,
            ReadIssuedAt(ide),
            supplier,
            Truncate(dest is null ? null : Text(dest, "CNPJ") ?? Text(dest, "CPF"), NFeXmlParserRules.MaximumDocumentLength),
            Truncate(dest is null ? null : Text(dest, "xNome"), NFeXmlParserRules.MaximumNameLength),
            ParseDecimal(totals, "vBC"),
            ParseDecimal(totals, "vICMS"),
            ParseDecimal(totals, "vICMSDeson"),
            ParseDecimal(totals, "vBCST"),
            ParseDecimal(totals, "vST"),
            ParseDecimal(totals, "vIPI"),
            ParseDecimal(totals, "vFrete"),
            ParseDecimal(totals, "vSeg"),
            ParseDecimal(totals, "vOutro"),
            products,
            ParseDecimal(totals, "vDesc"),
            totalValue,
            observation,
            items);

        return new NFeParseResult(parsed, null);
    }

    private static string? ReadAccessKey(XDocument document, XElement infNFe)
    {
        var id = infNFe.GetAttributeLocal("Id")?.Trim();
        if (!string.IsNullOrEmpty(id))
        {
            var candidate = id.StartsWith("NFe", StringComparison.OrdinalIgnoreCase)
                ? id[3..]
                : id;
            if (IsAccessKey(candidate))
            {
                return candidate;
            }
        }

        var prot = document.Descendants()
            .FirstOrDefault(element => element.Name.LocalName == "infProt");
        var protocolKey = prot is null ? null : Text(prot, "chNFe");
        return IsAccessKey(protocolKey) ? protocolKey : null;
    }

    private static bool IsAccessKey(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length == 44
        && value.All(char.IsDigit);

    private static NFeXmlParty? ReadParty(XElement party, string addressName, bool includeContacts)
    {
        var document = Text(party, "CNPJ") ?? Text(party, "CPF");
        var name = Text(party, "xNome");
        if (document is null || name is null)
        {
            return null;
        }

        var address = Child(party, addressName);
        var phone = includeContacts ? Text(address, "fone") : null;
        var email = includeContacts ? Text(party, "email") : null;
        return new NFeXmlParty(
            Truncate(document, NFeXmlParserRules.MaximumDocumentLength)!,
            Truncate(name, NFeXmlParserRules.MaximumNameLength)!,
            Truncate(Text(party, "xFant"), NFeXmlParserRules.MaximumNameLength),
            Truncate(Text(party, "IE"), 20),
            Truncate(phone, NFeXmlParserRules.MaximumContactLength),
            Truncate(email, NFeXmlParserRules.MaximumContactLength),
            Truncate(Text(address, "xLgr"), NFeXmlParserRules.MaximumStreetLength),
            Truncate(Text(address, "nro"), NFeXmlParserRules.MaximumAddressNumberLength),
            Truncate(Text(address, "xCpl"), NFeXmlParserRules.MaximumAddressComplementLength),
            Truncate(Text(address, "xBairro"), NFeXmlParserRules.MaximumDistrictLength),
            Truncate(Text(address, "xMun"), NFeXmlParserRules.MaximumCityLength),
            Truncate(Text(address, "UF"), NFeXmlParserRules.MaximumStateLength),
            Truncate(Text(address, "CEP"), NFeXmlParserRules.MaximumZipCodeLength),
            Truncate(Text(address, "xPais"), NFeXmlParserRules.MaximumCountryLength));
    }

    private static TaxValues ReadTaxes(XElement? imposto)
    {
        var icmsGroup = Child(Child(imposto, "ICMS"), null);
        var icmsCst = icmsGroup is null ? null : Text(icmsGroup, "CST") ?? Text(icmsGroup, "CSOSN");
        var ipiGroup = Child(Child(imposto, "IPI"), "IPITrib") ?? Child(Child(imposto, "IPI"), "IPINT");
        var pisGroup = FirstChild(Child(imposto, "PIS"));
        var cofinsGroup = FirstChild(Child(imposto, "COFINS"));

        return new TaxValues(
            Truncate(icmsCst, 3),
            icmsGroup is null ? 0 : ParseDecimal(icmsGroup, "vBC"),
            icmsGroup is null ? 0 : ParseDecimal(icmsGroup, "pICMS"),
            icmsGroup is null ? 0 : ParseDecimal(icmsGroup, "vICMS"),
            Truncate(ipiGroup is null ? null : Text(ipiGroup, "CST"), 3),
            ipiGroup is null ? 0 : ParseDecimal(ipiGroup, "vBC"),
            ipiGroup is null ? 0 : ParseDecimal(ipiGroup, "pIPI"),
            ipiGroup is null ? 0 : ParseDecimal(ipiGroup, "vIPI"),
            Truncate(pisGroup is null ? null : Text(pisGroup, "CST"), 3),
            pisGroup is null ? 0 : ParseDecimal(pisGroup, "vBC"),
            pisGroup is null ? 0 : ParseDecimal(pisGroup, "pPIS"),
            pisGroup is null ? 0 : ParseDecimal(pisGroup, "vPIS"),
            Truncate(cofinsGroup is null ? null : Text(cofinsGroup, "CST"), 3),
            cofinsGroup is null ? 0 : ParseDecimal(cofinsGroup, "vBC"),
            cofinsGroup is null ? 0 : ParseDecimal(cofinsGroup, "pCOFINS"),
            cofinsGroup is null ? 0 : ParseDecimal(cofinsGroup, "vCOFINS"));
    }

    private static DateTime? ReadIssuedAt(XElement? ide)
    {
        var value = Text(ide, "dhEmi") ?? Text(ide, "dEmi");
        if (value is null)
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal,
            out var issuedAt)
            ? issuedAt.DateTime.Date
            : null;
    }

    private static string? ReadGtin(XElement product)
    {
        var gtin = Text(product, "cEAN");
        if (gtin is null || gtin.Equals(NFeXmlParserRules.NoGtin, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Truncate(gtin, NFeXmlParserRules.MaximumEanLength);
    }

    private static XElement? Child(XElement? parent, string? localName)
    {
        if (parent is null)
        {
            return null;
        }

        return localName is null
            ? parent.Elements().FirstOrDefault()
            : parent.Elements().FirstOrDefault(element => element.Name.LocalName == localName);
    }

    private static XElement? FirstChild(XElement? parent) =>
        parent?.Elements().FirstOrDefault();

    private static string? Text(XElement? parent, string localName)
    {
        var value = Child(parent, localName)?.Value;
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private static double ParseDecimal(XElement? parent, string localName)
    {
        var value = Text(parent, localName);
        return double.TryParse(
            value,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsed)
            && !double.IsNaN(parsed)
            && !double.IsInfinity(parsed)
            ? parsed
            : 0;
    }

    private static int? ParseInt(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;

    private static string? Truncate(string? value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maximumLength ? trimmed[..maximumLength] : trimmed;
    }

    private static string? GetAttributeLocal(this XElement element, string localName) =>
        element.Attributes()
            .FirstOrDefault(attribute => attribute.Name.LocalName == localName)
            ?.Value;

    private sealed record TaxValues(
        string? IcmsCst,
        double IcmsBase,
        double IcmsRate,
        double IcmsValue,
        string? IpiCst,
        double IpiBase,
        double IpiRate,
        double IpiValue,
        string? PisCst,
        double PisBase,
        double PisRate,
        double PisValue,
        string? CofinsCst,
        double CofinsBase,
        double CofinsRate,
        double CofinsValue);
}
