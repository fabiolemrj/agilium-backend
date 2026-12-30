namespace Agilium.Manager.Application.Settings;

public static class ManagerSettingsRules
{
    public const string ValueKindText = "text";
    public const string ValueKindNumber = "number";
    public const string ValueKindMoney = "money";
    public const string ValueKindFlag = "flag";
    public const string ValueKindOption = "option";
    public const string ValueKindStatus = "status";

    public const string EmptyDisplayValue = "—";
    public const string ConfiguredDisplayValue = "Configurado";
    public const string NotConfiguredDisplayValue = "Não configurado";

    public static bool IsSecretKey(string key) =>
        key.Contains("SENHA", StringComparison.OrdinalIgnoreCase)
        || key.Contains("PASSWORD", StringComparison.OrdinalIgnoreCase)
        || key.Contains("SECRET", StringComparison.OrdinalIgnoreCase);
}

public sealed record ManagerSettingItem(
    string Key,
    string Label,
    string? Description,
    string Kind,
    string? Value,
    string DisplayValue,
    bool IsSecret,
    bool IsSet);

public sealed record ManagerSettingsGroup(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<ManagerSettingItem> Items);

public sealed record ManagerSettings(
    string CompanyId,
    IReadOnlyList<ManagerSettingsGroup> Groups);

public interface IManagerSettingsRepository
{
    Task<ManagerSettings> GetAsync(long companyId, CancellationToken cancellationToken);
}

public sealed record ManagerSettingDefinition(
    string Key,
    string Label,
    string? Description,
    string Kind,
    IReadOnlyDictionary<string, string>? Options = null,
    IReadOnlyList<string>? StatusKeys = null);

public sealed record ManagerSettingsGroupDefinition(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<ManagerSettingDefinition> Items);

public static class ManagerSettingsFormatter
{
    public static string Format(
        string kind,
        string? raw,
        IReadOnlyDictionary<string, string>? options = null)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return ManagerSettingsRules.EmptyDisplayValue;
        }

        if (kind == ManagerSettingsRules.ValueKindFlag)
        {
            return value.ToUpperInvariant() switch
            {
                "S" or "SIM" or "1" or "TRUE" => "Sim",
                "N" or "NAO" or "NÃO" or "0" or "FALSE" => "Não",
                _ => value
            };
        }

        if (kind == ManagerSettingsRules.ValueKindOption && options is not null)
        {
            foreach (var option in options)
            {
                if (string.Equals(option.Key, value, StringComparison.OrdinalIgnoreCase))
                {
                    return option.Value;
                }
            }
        }

        return value;
    }

    public static ManagerSettingItem BuildItem(
        ManagerSettingDefinition definition,
        IReadOnlyDictionary<string, string?> values)
    {
        if (definition.Kind == ManagerSettingsRules.ValueKindStatus)
        {
            var configured = (definition.StatusKeys ?? []).Any(key =>
                values.TryGetValue(key, out var statusRaw)
                && !string.IsNullOrWhiteSpace(statusRaw));
            return new ManagerSettingItem(
                definition.Key,
                definition.Label,
                definition.Description,
                ManagerSettingsRules.ValueKindStatus,
                null,
                configured
                    ? ManagerSettingsRules.ConfiguredDisplayValue
                    : ManagerSettingsRules.NotConfiguredDisplayValue,
                false,
                configured);
        }

        var isSet = values.TryGetValue(definition.Key, out var raw)
            && !string.IsNullOrWhiteSpace(raw);
        var isSecret = ManagerSettingsRules.IsSecretKey(definition.Key);
        var normalized = isSet ? raw!.Trim() : null;

        if (isSecret)
        {
            return new ManagerSettingItem(
                definition.Key,
                definition.Label,
                definition.Description,
                ManagerSettingsRules.ValueKindStatus,
                null,
                isSet
                    ? ManagerSettingsRules.ConfiguredDisplayValue
                    : ManagerSettingsRules.NotConfiguredDisplayValue,
                false,
                isSet);
        }

        return new ManagerSettingItem(
            definition.Key,
            definition.Label,
            definition.Description,
            definition.Kind,
            normalized,
            Format(definition.Kind, normalized, definition.Options),
            false,
            isSet);
    }
}

public static class ManagerSettingsCatalog
{
    private static readonly IReadOnlyDictionary<string, string> YesNo = new Dictionary<string, string>
    {
        ["0"] = "Não",
        ["1"] = "Sim"
    };

    private static readonly IReadOnlyDictionary<string, string> CashOpeningType =
        new Dictionary<string, string>
        {
            ["1"] = "Saldo anterior",
            ["2"] = "Saldo zerado"
        };

    private static readonly IReadOnlyDictionary<string, string> NfceEnvironment =
        new Dictionary<string, string>
        {
            ["1"] = "Produção",
            ["2"] = "Homologação"
        };

    private static readonly IReadOnlyDictionary<string, string> DeliveryChargeType =
        new Dictionary<string, string>
        {
            ["1"] = "Valor fixo",
            ["2"] = "Por km de distância"
        };

    public static readonly IReadOnlyList<ManagerSettingsGroupDefinition> Groups =
    [
        new(
            "estoque",
            "Estoque",
            "Configurações de estoque da empresa (aba Gerais das configurações do legado).",
            [
                new(
                    "ESTOQUE_PERMITENEGATIVO",
                    "Permite estoque negativo",
                    "Quando 'Sim', o sistema permite vender produtos sem saldo em estoque.",
                    ManagerSettingsRules.ValueKindFlag)
            ]),
        new(
            "pdv",
            "PDV",
            "Configurações gerais da frente de loja e do espelho da venda.",
            [
                new(
                    "PDV_TAMANHO_FONTE",
                    "Tamanho da fonte do espelho da venda",
                    "Tamanho (em pontos) da fonte usada no espelho da venda no PDV.",
                    ManagerSettingsRules.ValueKindNumber),
                new(
                    "PDV_PREVENDA",
                    "Sou MEI e não sou obrigado a emitir nota fiscal",
                    "Quando 'Sim', a venda é concluída sem emissão de documento fiscal.",
                    ManagerSettingsRules.ValueKindFlag),
                new(
                    "PDV_IMPRESSORA_COZINHA",
                    "Impressora de cupom da cozinha",
                    "Impressora usada para os cupons de cozinha/pedidos.",
                    ManagerSettingsRules.ValueKindText),
                new(
                    "PDV_PORTA_IMPRESSORA_COZINHA",
                    "Porta da impressora da cozinha",
                    "Porta em que a impressora da cozinha está instalada.",
                    ManagerSettingsRules.ValueKindText)
            ]),
        new(
            "pre-venda",
            "Pré-venda",
            "Controle de pré-venda/pedidos no PDV.",
            [
                new(
                    "PREVENDA_ATIVO",
                    "Trabalhar com controle de pré-venda",
                    "Ativa o controle de pré-venda e a emissão do documento fiscal na venda.",
                    ManagerSettingsRules.ValueKindOption,
                    YesNo)
            ]),
        new(
            "caixa",
            "Caixa",
            "Abertura de caixa e suprimento inicial.",
            [
                new(
                    "CAIXA_TPABERTURA",
                    "Tipo de abertura de caixa",
                    "Define se o caixa abre com o saldo anterior ou zerado.",
                    ManagerSettingsRules.ValueKindOption,
                    CashOpeningType),
                new(
                    "CAIXA_VLSUPRIMENTO",
                    "Valor do suprimento inicial",
                    "Valor sugerido de suprimento ao abrir o caixa.",
                    ManagerSettingsRules.ValueKindMoney),
                new(
                    "CAIXA_DSSUPRIMENTO",
                    "Descrição do suprimento inicial",
                    "Descrição padrão do movimento de suprimento na abertura do caixa.",
                    ManagerSettingsRules.ValueKindText)
            ]),
        new(
            "fiscal",
            "NFC-e",
            "Parâmetros de emissão e ambiente da NFC-e.",
            [
                new(
                    "VENDAS_DOC_FISCAL_PADRAO_STR",
                    "Documento fiscal padrão",
                    "Documento fiscal usado por padrão nas vendas (NFC-e ou NF-e).",
                    ManagerSettingsRules.ValueKindText),
                new(
                    "VENDAS_DOC_FISCAL_PADRAO",
                    "Código do documento fiscal padrão",
                    "1 = NFC-e; 2 = NF-e.",
                    ManagerSettingsRules.ValueKindNumber),
                new(
                    "NFCE_AMBIENTE",
                    "Ambiente da NFC-e",
                    "1 = Produção; 2 = Homologação.",
                    ManagerSettingsRules.ValueKindOption,
                    NfceEnvironment),
                new(
                    "NFCE_MODELO",
                    "Modelo (produção)",
                    "Modelo do documento fiscal no ambiente de produção.",
                    ManagerSettingsRules.ValueKindNumber),
                new(
                    "NFCE_SERIE",
                    "Série (produção)",
                    "Série do documento fiscal no ambiente de produção.",
                    ManagerSettingsRules.ValueKindNumber),
                new(
                    "NFCE_NATOP",
                    "Natureza da operação (produção)",
                    "Natureza da operação usada na NFC-e em produção.",
                    ManagerSettingsRules.ValueKindText),
                new(
                    "NFCE_MODELO_HOMOL",
                    "Modelo (homologação)",
                    "Modelo do documento fiscal no ambiente de homologação.",
                    ManagerSettingsRules.ValueKindNumber),
                new(
                    "NFCE_SERIE_HOMOL",
                    "Série (homologação)",
                    "Série do documento fiscal no ambiente de homologação.",
                    ManagerSettingsRules.ValueKindNumber),
                new(
                    "NFCE_NATOP_HOMOL",
                    "Natureza da operação (homologação)",
                    "Natureza da operação usada na NFC-e em homologação.",
                    ManagerSettingsRules.ValueKindText)
            ]),
        new(
            "entrega",
            "Taxa de entrega",
            "Cobrança de entrega dos pedidos.",
            [
                new(
                    "TXENTREGA_COBRAR",
                    "Cobra taxa de entrega",
                    "Indica se a taxa de entrega é cobrada nos pedidos.",
                    ManagerSettingsRules.ValueKindOption,
                    YesNo),
                new(
                    "TXENTREGA_FORMA",
                    "Forma de cobrança da entrega",
                    "1 = Valor fixo; 2 = Por km de distância.",
                    ManagerSettingsRules.ValueKindOption,
                    DeliveryChargeType),
                new(
                    "TXENTREGA_VALOR",
                    "Valor da taxa de entrega",
                    "Valor fixo ou valor por km, conforme a forma de cobrança.",
                    ManagerSettingsRules.ValueKindMoney),
                new(
                    "TXENTREGA_VLMINIMO",
                    "Valor mínimo do pedido para entrega",
                    "Valor mínimo do pedido para permitir entrega.",
                    ManagerSettingsRules.ValueKindMoney)
            ]),
        new(
            "financeiro",
            "Contas contábeis",
            "Contas usadas no controle de lançamentos contábeis.",
            [
                new(
                    "CONTA_REALIZARCONTROLE",
                    "Realizar controle de lançamentos contábeis",
                    "Ativa o controle de lançamentos contábeis da empresa.",
                    ManagerSettingsRules.ValueKindFlag),
                new(
                    "CONTA_NMCONTAESTOQUE",
                    "Conta de estoque",
                    null,
                    ManagerSettingsRules.ValueKindText),
                new(
                    "CONTA_NMCONTAFORNECEDOR",
                    "Conta de fornecedores",
                    null,
                    ManagerSettingsRules.ValueKindText),
                new(
                    "CONTA_NMCONTACLIENTE",
                    "Conta de clientes",
                    null,
                    ManagerSettingsRules.ValueKindText),
                new(
                    "CONTA_IDCONTAESTOQUE",
                    "Código da conta de estoque",
                    null,
                    ManagerSettingsRules.ValueKindText),
                new(
                    "CONTA_IDCONTAFORNECEDOR",
                    "Código da conta de fornecedores",
                    null,
                    ManagerSettingsRules.ValueKindText),
                new(
                    "CONTA_IDCONTACLIENTE",
                    "Código da conta de clientes",
                    null,
                    ManagerSettingsRules.ValueKindText)
            ]),
        new(
            "email",
            "E-mail",
            "Envio de e-mails da empresa.",
            [
                new(
                    "MAIL_STATUS",
                    "Envio de e-mails",
                    "Indica apenas se o envio de e-mails está configurado; os dados do servidor não são exibidos.",
                    ManagerSettingsRules.ValueKindStatus,
                    StatusKeys: ["MAIL_SMTP", "MAIL_EMAIL", "MAIL_USUARIO"])
            ]),
        new(
            "certificado",
            "Certificado digital",
            "Uso do certificado digital na emissão fiscal.",
            [
                new(
                    "CERTIFICADO_STATUS",
                    "Certificado digital",
                    "Indica apenas se o certificado digital está configurado; os dados do certificado não são exibidos.",
                    ManagerSettingsRules.ValueKindStatus,
                    StatusKeys:
                    [
                        "CERTIFICADO_CAMINHO",
                        "CERTIFICADO_SENHA",
                        "MONITOR_ARQUIVO_CERTIFICADO",
                        "MONITOR_SENHA_CERTIFICADO"
                    ])
            ])
    ];

    public static ManagerSettingsGroup BuildGroup(
        ManagerSettingsGroupDefinition definition,
        IReadOnlyDictionary<string, string?> values) =>
        new(
            definition.Id,
            definition.Title,
            definition.Description,
            definition.Items
                .Select(item => ManagerSettingsFormatter.BuildItem(item, values))
                .ToArray());
}
