using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Purchases;
using Agilium.Manager.Application.Purchases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class NFeImportApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestPurchaseRepository _repository;

    public NFeImportApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestPurchaseRepository)_factory.Services
            .GetRequiredService<IPurchaseRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnNFeImportEndpoints()
    {
        using var client = _factory.CreateClient();

        using var preview = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe/preview",
            new { xml = SampleXml() });
        using var import = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new { xml = SampleXml(), createSupplier = false, acceptForeignCompany = false });
        using var manifest = await client.PostAsJsonAsync(
            "/api/v1/purchases/9001/manifest",
            new { status = 1 });

        Assert.Equal(HttpStatusCode.Unauthorized, preview.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, import.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, manifest.StatusCode);
    }

    [Fact]
    public async Task NFeImportEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenPreview = await viewer.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe/preview",
            new { xml = SampleXml() });
        using var forbiddenImport = await viewer.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new { xml = SampleXml(), createSupplier = false, acceptForeignCompany = false });

        Assert.Equal(HttpStatusCode.Forbidden, forbiddenPreview.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenImport.StatusCode);

        using var creator = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);
        using var preview = await creator.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe/preview",
            new { xml = SampleXml() });
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);

        using var forbiddenManifest = await creator.PostAsJsonAsync(
            "/api/v1/purchases/9001/manifest",
            new { status = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenManifest.StatusCode);

        using var updater = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag);
        using var manifest = await updater.PostAsJsonAsync(
            "/api/v1/purchases/9001/manifest",
            new { status = 1 });
        Assert.Equal(HttpStatusCode.OK, manifest.StatusCode);
    }

    [Fact]
    public async Task PreviewMatchesTheSupplierTheCompanyAndTheProducts()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe/preview",
            new { xml = SampleXml() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var preview = root.RootElement;
        Assert.Equal("43230714239748000156550010000131081557406941", preview.GetProperty("accessKey").GetString());
        Assert.Equal("13108", preview.GetProperty("number").GetString());
        Assert.Equal("1", preview.GetProperty("series").GetString());
        Assert.Equal(2023, preview.GetProperty("issuedAt").GetDateTime().Year);
        Assert.Equal("JR INDUSTRIA E COMERCIO DE PAPEL EIRELI", preview.GetProperty("supplierName").GetString());
        Assert.Equal("501", preview.GetProperty("supplier").GetProperty("id").GetString());
        Assert.True(preview.GetProperty("companyDocumentMatches").GetBoolean());
        Assert.Equal(JsonValueKind.Null, preview.GetProperty("duplicatePurchaseId").ValueKind);
        Assert.Equal(3, preview.GetProperty("itemsCount").GetInt32());
        Assert.Equal(2, preview.GetProperty("matchedItemsCount").GetInt32());
        Assert.Equal(1, preview.GetProperty("pendingItemsCount").GetInt32());

        var items = preview.GetProperty("items");
        Assert.Equal("801", items[0].GetProperty("productId").GetString());
        Assert.Equal("ean", items[0].GetProperty("matchedBy").GetString());
        Assert.Equal("000001", items[0].GetProperty("productCode").GetString());
        Assert.Equal("801", items[1].GetProperty("productId").GetString());
        Assert.Equal("supplierCode", items[1].GetProperty("matchedBy").GetString());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("productId").ValueKind);
        Assert.Equal(1, items[0].GetProperty("relation").GetDouble());
    }

    [Fact]
    public async Task PreviewFlagsUnknownSupplierForeignCompanyAndDuplicateKey()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe/preview",
            new
            {
                xml = SampleXml(
                    accessKey: "35240300000000000000550010000136911234567890",
                    issuerDocument: "99999999000199",
                    recipientDocument: "12345678000199")
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var preview = root.RootElement;
        Assert.Equal(JsonValueKind.Null, preview.GetProperty("supplier").ValueKind);
        Assert.False(preview.GetProperty("companyDocumentMatches").GetBoolean());
        Assert.Equal("9001", preview.GetProperty("duplicatePurchaseId").GetString());
        Assert.Equal("000106", preview.GetProperty("duplicatePurchaseCode").GetString());
    }

    [Fact]
    public async Task PreviewAndImportRejectInvalidXml()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);

        using var preview = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe/preview",
            new { xml = "<nfeProc><NFe>" });
        Assert.Equal(HttpStatusCode.BadRequest, preview.StatusCode);
        Assert.Contains("xml", await preview.Content.ReadAsStringAsync());

        using var import = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new { xml = "<other />", createSupplier = false, acceptForeignCompany = false });
        Assert.Equal(HttpStatusCode.BadRequest, import.StatusCode);
        Assert.Contains("xml", await import.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ImportCreatesTheImportedPurchaseWithItemsAndXml()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag, "TAG:1011");

        using var response = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new { xml = SampleXml(), createSupplier = false, acceptForeignCompany = false });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var purchaseId = created.RootElement.GetProperty("id").GetString()!;

        using var detailResponse = await client.GetAsync($"/api/v1/purchases/{purchaseId}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detailRoot = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        var detail = detailRoot.RootElement;
        Assert.True(detail.GetProperty("imported").GetBoolean());
        Assert.True(detail.GetProperty("hasXml").GetBoolean());
        Assert.Equal(0, detail.GetProperty("manifestStatus").GetInt32());
        Assert.Equal("501", detail.GetProperty("supplierId").GetString());
        Assert.Equal("13108", detail.GetProperty("invoiceNumber").GetString());
        Assert.Equal("1", detail.GetProperty("invoiceSerie").GetString());
        Assert.Equal("43230714239748000156550010000131081557406941", detail.GetProperty("invoiceKey").GetString());
        Assert.Equal(new DateTime(2023, 7, 25), detail.GetProperty("invoiceDate").GetDateTime());
        Assert.Equal(87.28, detail.GetProperty("totalProducts").GetDouble(), 3);
        Assert.Equal(99.28, detail.GetProperty("total").GetDouble(), 3);
        Assert.Equal(9.72 + 4.5 + 4.86, detail.GetProperty("icms").GetDouble(), 3);
        Assert.Equal(12, detail.GetProperty("freight").GetDouble(), 3);
        Assert.Equal("Pedido 999", detail.GetProperty("observation").GetString());
        Assert.Equal(3, detail.GetProperty("items").GetArrayLength());

        var items = detail.GetProperty("items");
        Assert.Equal("801", items[0].GetProperty("productId").GetString());
        var imported = _repository.ImportedDocuments.Single();
        Assert.Equal(3, imported.Items.Count);
        Assert.Equal("BK26", imported.Items[0].SupplierCode);
        Assert.Equal("00", imported.Items[0].IcmsCst);
        Assert.Equal(9.72, imported.Items[0].IcmsValue, 3);
        Assert.Equal("01", imported.Items[0].PisCst);
        Assert.Equal("01", imported.Items[0].CofinsCst);
        Assert.Equal("Pedido 999", imported.Observation);
    }

    [Fact]
    public async Task ImportRequiresSupplierCreationAndForeignCompanyConfirmation()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);

        using var missingSupplier = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new
            {
                xml = SampleXml(issuerDocument: "77777777000177"),
                createSupplier = false,
                acceptForeignCompany = false
            });
        Assert.Equal(HttpStatusCode.Conflict, missingSupplier.StatusCode);
        Assert.Contains("PURCHASE_SUPPLIER_NOT_FOUND", await missingSupplier.Content.ReadAsStringAsync());
        Assert.Empty(_repository.CreatedSuppliers);

        using var foreignCompany = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new
            {
                xml = SampleXml(issuerDocument: "77777777000177", recipientDocument: "12345678000199"),
                createSupplier = true,
                acceptForeignCompany = false
            });
        Assert.Equal(HttpStatusCode.Conflict, foreignCompany.StatusCode);
        Assert.Contains(
            "PURCHASE_FOREIGN_COMPANY_NOT_ACCEPTED",
            await foreignCompany.Content.ReadAsStringAsync());
        Assert.Empty(_repository.CreatedSuppliers);

        using var confirmed = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new
            {
                xml = SampleXml(issuerDocument: "77777777000177", recipientDocument: "12345678000199"),
                createSupplier = true,
                acceptForeignCompany = true
            });
        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
        Assert.Single(_repository.CreatedSuppliers);
        Assert.Equal("JR INDUSTRIA E COMERCIO DE PAPEL EIRELI", _repository.CreatedSuppliers[0]);
        Assert.Contains("2:5435193174", _repository.CreatedSupplierContacts);
    }

    [Fact]
    public async Task ImportRejectsDuplicateAccessKey()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);

        using var first = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new { xml = SampleXml(), createSupplier = false, acceptForeignCompany = false });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var duplicate = await client.PostAsJsonAsync(
            "/api/v1/purchases/import-nfe",
            new { xml = SampleXml(), createSupplier = false, acceptForeignCompany = false });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("PURCHASE_INVOICE_KEY_IN_USE", await duplicate.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ManifestMarksThePurchaseAsAcceptedOrRejected()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag, "TAG:1011");

        using var accepted = await client.PostAsJsonAsync(
            "/api/v1/purchases/9001/manifest",
            new { status = 1 });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        using var fiscalResponse = await client.GetAsync("/api/v1/purchases/9001/fiscal");
        using var fiscal = JsonDocument.Parse(await fiscalResponse.Content.ReadAsStringAsync());
        Assert.Equal(1, fiscal.RootElement.GetProperty("manifestStatus").GetInt32());

        using var rejected = await client.PostAsJsonAsync(
            "/api/v1/purchases/9001/manifest",
            new { status = 2 });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        using var rejectedFiscalResponse = await client.GetAsync("/api/v1/purchases/9001/fiscal");
        using var rejectedFiscal = JsonDocument.Parse(
            await rejectedFiscalResponse.Content.ReadAsStringAsync());
        Assert.Equal(2, rejectedFiscal.RootElement.GetProperty("manifestStatus").GetInt32());

        using var invalid = await client.PostAsJsonAsync(
            "/api/v1/purchases/9001/manifest",
            new { status = 3 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("status", await invalid.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ManifestRejectsManualCancelledAndUnknownPurchases()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag);

        using var withoutFiscal = await client.PostAsJsonAsync(
            "/api/v1/purchases/9002/manifest",
            new { status = 1 });
        Assert.Equal(HttpStatusCode.Conflict, withoutFiscal.StatusCode);
        Assert.Contains("PURCHASE_WITHOUT_FISCAL", await withoutFiscal.Content.ReadAsStringAsync());

        using var cancelled = await client.PostAsJsonAsync(
            "/api/v1/purchases/9003/manifest",
            new { status = 1 });
        Assert.Equal(HttpStatusCode.Conflict, cancelled.StatusCode);
        Assert.Contains("PURCHASE_NOT_MANIFESTABLE", await cancelled.Content.ReadAsStringAsync());

        using var unknown = await client.PostAsJsonAsync(
            "/api/v1/purchases/999999/manifest",
            new { status = 1 });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Contains("PURCHASE_NOT_FOUND", await unknown.Content.ReadAsStringAsync());
    }

    private static string SampleXml(
        string accessKey = "43230714239748000156550010000131081557406941",
        string issuerDocument = "11222333000181",
        string recipientDocument = TestPurchaseRepository.CompanyDocument)
    {
        return $$"""
            <?xml version="1.0" encoding="UTF-8"?>
            <nfeProc xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
              <NFe xmlns="http://www.portalfiscal.inf.br/nfe">
                <infNFe Id="NFe{{accessKey}}" versao="4.00">
                  <ide>
                    <mod>55</mod><serie>1</serie><nNF>13108</nNF>
                    <dhEmi>2023-07-25T15:35:51-03:00</dhEmi>
                  </ide>
                  <emit>
                    <CNPJ>{{issuerDocument}}</CNPJ>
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
                    <CNPJ>{{recipientDocument}}</CNPJ>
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
                  <det nItem="2">
                    <prod>
                      <cProd>GAS</cProd><cEAN>SEM GTIN</cEAN>
                      <xProd>GASOLINA COMUM</xProd><NCM>27101259</NCM>
                      <CFOP>6102</CFOP><uCom>UN</uCom><qCom>1</qCom>
                      <vUnCom>10.00</vUnCom><vProd>10.00</vProd>
                    </prod>
                    <imposto>
                      <ICMS><ICMS00><orig>0</orig><CST>00</CST><vBC>45.00</vBC>
                        <pICMS>10.00</pICMS><vICMS>4.50</vICMS></ICMS00></ICMS>
                    </imposto>
                  </det>
                  <det nItem="3">
                    <prod>
                      <cProd>NOVO</cProd><cEAN>7899999999999</cEAN>
                      <xProd>PRODUTO NOVO</xProd><NCM>39232190</NCM>
                      <CFOP>6102</CFOP><uCom>UN</uCom><qCom>1</qCom>
                      <vUnCom>5.00</vUnCom><vProd>5.00</vProd>
                    </prod>
                    <imposto>
                      <ICMS><ICMS00><orig>0</orig><CST>00</CST><vBC>37.00</vBC>
                        <pICMS>12.00</pICMS><vICMS>4.86</vICMS></ICMS00></ICMS>
                    </imposto>
                  </det>
                  <total>
                    <ICMSTot>
                      <vBC>1661.05</vBC><vICMS>19.08</vICMS><vICMSDeson>0.00</vICMSDeson>
                      <vBCST>0.00</vBCST><vST>0.00</vST><vProd>87.28</vProd>
                      <vFrete>12.00</vFrete><vSeg>0.00</vSeg><vDesc>0.00</vDesc>
                      <vIPI>0.00</vIPI><vOutro>0.00</vOutro><vNF>99.28</vNF>
                    </ICMSTot>
                  </total>
                  <infAdic><infCpl>Pedido 999</infCpl></infAdic>
                </infNFe>
              </NFe>
              <protNFe versao="4.00">
                <infProt>
                  <chNFe>{{accessKey}}</chNFe>
                  <cStat>100</cStat>
                </infProt>
              </protNFe>
            </nfeProc>
            """;
    }

    private HttpClient CreateAuthorizedClient(params string[] permissions)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permissions));
        return client;
    }

    private static string CreateToken(params string[] permissions)
    {
        var claims = permissions
            .Select(permission => new Claim("permission", permission))
            .ToList();
        claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
        claims.Add(new Claim(JwtRegisteredClaimNames.UniqueName, "tester"));
        claims.Add(new Claim("company_id", "1"));

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(UserDirectoryApiFactory.TestSigningKey));
        var token = new JwtSecurityToken(
            UserDirectoryApiFactory.TestIssuer,
            UserDirectoryApiFactory.TestAudience,
            claims,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
