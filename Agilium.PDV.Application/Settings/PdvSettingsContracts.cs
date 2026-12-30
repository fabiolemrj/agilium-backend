namespace Agilium.PDV.Application.Settings;

public static class PdvSettingsRules
{
    public const string ValueKindText = "text";
    public const string ValueKindNumber = "number";
    public const string ValueKindMoney = "money";
    public const string ValueKindFlag = "flag";
    public const string ValueKindOption = "option";
    public const string ValueKindSecret = "secret";

    public const string EmptyDisplayValue = "—";
    public const string SecretDisplayValue = "••••••";

    public const string MachineGroupId = "machine";
    public const string MachineGroupTitle = "PDV desta máquina";
    public const string MachineGroupDescription =
        "Cadastro do PDV associado ao nome desta máquina (tabela pdv).";

    public const int MaximumMachineNameLength = 100;

    public static bool IsSecretKey(string key) =>
        key.Contains("SENHA", StringComparison.OrdinalIgnoreCase)
        || key.Contains("PASSWORD", StringComparison.OrdinalIgnoreCase)
        || key.Contains("SECRET", StringComparison.OrdinalIgnoreCase);
}

public sealed record PdvSettingItem(
    string Key,
    string Label,
    string? Description,
    string Kind,
    string? Value,
    string DisplayValue,
    bool IsSecret,
    bool IsSet);

public sealed record PdvSettingsGroup(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<PdvSettingItem> Items);

public sealed record PdvSettings(
    string CompanyId,
    IReadOnlyList<PdvSettingsGroup> Groups);

public interface IPdvSettingsRepository
{
    Task<PdvSettings> GetAsync(
        long companyId,
        string? machineName,
        CancellationToken cancellationToken);
}

public static class PdvSettingsFormatter
{
    public static string Format(
        string kind,
        string? raw,
        IReadOnlyDictionary<string, string>? options = null)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return PdvSettingsRules.EmptyDisplayValue;
        }

        if (kind == PdvSettingsRules.ValueKindSecret)
        {
            return PdvSettingsRules.SecretDisplayValue;
        }

        if (kind == PdvSettingsRules.ValueKindFlag)
        {
            return value.ToUpperInvariant() switch
            {
                "S" or "SIM" or "1" or "TRUE" => "Sim",
                "N" or "NAO" or "NÃO" or "0" or "FALSE" => "Não",
                _ => value
            };
        }

        if (kind == PdvSettingsRules.ValueKindOption && options is not null)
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

    public static PdvSettingItem BuildItem(
        PdvSettingDefinition definition,
        IReadOnlyDictionary<string, string?> values)
    {
        var isSet = values.TryGetValue(definition.Key, out var raw)
            && !string.IsNullOrWhiteSpace(raw);
        var isSecret = definition.Kind == PdvSettingsRules.ValueKindSecret
            || PdvSettingsRules.IsSecretKey(definition.Key);
        var normalized = isSet ? raw!.Trim() : null;

        if (isSecret)
        {
            return new PdvSettingItem(
                definition.Key,
                definition.Label,
                definition.Description,
                PdvSettingsRules.ValueKindSecret,
                null,
                isSet ? PdvSettingsRules.SecretDisplayValue : PdvSettingsRules.EmptyDisplayValue,
                true,
                isSet);
        }

        return new PdvSettingItem(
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

public sealed record PdvSettingDefinition(
    string Key,
    string Label,
    string? Description,
    string Kind,
    IReadOnlyDictionary<string, string>? Options = null);

public sealed record PdvSettingsGroupDefinition(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<PdvSettingDefinition> Items);

public static class PdvSettingsCatalog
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

    public static readonly IReadOnlyList<PdvSettingsGroupDefinition> Groups =
    [
        new(
            "pdv",
            "PDV",
            "Configurações gerais da frente de loja e do espelho da venda.",
            [
                new(
                    "PDV_TAMANHO_FONTE",
                    "Tamanho da fonte do espelho da venda",
                    "Tamanho (em pontos) da fonte usada no espelho da venda no PDV.",
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "PDV_PREVENDA",
                    "Sou MEI e não sou obrigado a emitir nota fiscal",
                    "Quando 'Sim', a venda é concluída sem emissão de documento fiscal.",
                    PdvSettingsRules.ValueKindFlag),
                new(
                    "ESTOQUE_PERMITENEGATIVO",
                    "Permite estoque negativo",
                    "Quando 'Sim', o PDV permite vender produtos sem saldo em estoque.",
                    PdvSettingsRules.ValueKindFlag),
                new(
                    "PDV_IMPRESSORA_COZINHA",
                    "Impressora de cupom da cozinha",
                    "Impressora usada para os cupons de cozinha/pedidos.",
                    PdvSettingsRules.ValueKindText),
                new(
                    "PDV_PORTA_IMPRESSORA_COZINHA",
                    "Porta da impressora da cozinha",
                    "Porta em que a impressora da cozinha está instalada.",
                    PdvSettingsRules.ValueKindText)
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
                    PdvSettingsRules.ValueKindOption,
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
                    PdvSettingsRules.ValueKindOption,
                    CashOpeningType),
                new(
                    "CAIXA_VLSUPRIMENTO",
                    "Valor do suprimento inicial",
                    "Valor sugerido de suprimento ao abrir o caixa.",
                    PdvSettingsRules.ValueKindMoney),
                new(
                    "CAIXA_DSSUPRIMENTO",
                    "Descrição do suprimento inicial",
                    "Descrição padrão do movimento de suprimento na abertura do caixa.",
                    PdvSettingsRules.ValueKindText)
            ]),
        new(
            "fiscal",
            "Documento fiscal (NFC-e)",
            "Parâmetros de emissão e ambiente da NFC-e.",
            [
                new(
                    "VENDAS_DOC_FISCAL_PADRAO_STR",
                    "Documento fiscal padrão",
                    "Documento fiscal usado por padrão nas vendas (NFC-e ou NF-e).",
                    PdvSettingsRules.ValueKindText),
                new(
                    "VENDAS_DOC_FISCAL_PADRAO",
                    "Código do documento fiscal padrão",
                    "1 = NFC-e; 2 = NF-e.",
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "NFCE_AMBIENTE",
                    "Ambiente da NFC-e",
                    "1 = Produção; 2 = Homologação.",
                    PdvSettingsRules.ValueKindOption,
                    NfceEnvironment),
                new(
                    "NFCE_MODELO",
                    "Modelo (produção)",
                    "Modelo do documento fiscal no ambiente de produção.",
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "NFCE_SERIE",
                    "Série (produção)",
                    "Série do documento fiscal no ambiente de produção.",
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "NFCE_NATOP",
                    "Natureza da operação (produção)",
                    "Natureza da operação usada na NFC-e em produção.",
                    PdvSettingsRules.ValueKindText),
                new(
                    "NFCE_MODELO_HOMOL",
                    "Modelo (homologação)",
                    "Modelo do documento fiscal no ambiente de homologação.",
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "NFCE_SERIE_HOMOL",
                    "Série (homologação)",
                    "Série do documento fiscal no ambiente de homologação.",
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "NFCE_NATOP_HOMOL",
                    "Natureza da operação (homologação)",
                    "Natureza da operação usada na NFC-e em homologação.",
                    PdvSettingsRules.ValueKindText)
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
                    PdvSettingsRules.ValueKindOption,
                    YesNo),
                new(
                    "TXENTREGA_FORMA",
                    "Forma de cobrança da entrega",
                    "1 = Valor fixo; 2 = Por km de distância.",
                    PdvSettingsRules.ValueKindOption,
                    DeliveryChargeType),
                new(
                    "TXENTREGA_VALOR",
                    "Valor da taxa de entrega",
                    "Valor fixo ou valor por km, conforme a forma de cobrança.",
                    PdvSettingsRules.ValueKindMoney),
                new(
                    "TXENTREGA_VLMINIMO",
                    "Valor mínimo do pedido para entrega",
                    "Valor mínimo do pedido para permitir entrega.",
                    PdvSettingsRules.ValueKindMoney)
            ]),
        new(
            "email",
            "E-mail",
            "Configuração de envio de e-mails.",
            [
                new(
                    "MAIL_AUTENTICA",
                    "Exige autenticação",
                    "Indica se o servidor de e-mail exige autenticação.",
                    PdvSettingsRules.ValueKindFlag),
                new(
                    "MAIL_SSL",
                    "Usa SSL",
                    "Indica se a conexão com o servidor de e-mail usa SSL.",
                    PdvSettingsRules.ValueKindFlag),
                new(
                    "MAIL_SMTP",
                    "Servidor SMTP",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "MAIL_PORTA_SMTP",
                    "Porta SMTP",
                    null,
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "MAIL_POP",
                    "Servidor POP",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "MAIL_PORTA_POP",
                    "Porta POP",
                    null,
                    PdvSettingsRules.ValueKindNumber),
                new(
                    "MAIL_EMAIL",
                    "E-mail",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "MAIL_REMETENTE",
                    "Remetente",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "MAIL_USUARIO",
                    "Usuário",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "MAIL_SENHA",
                    "Senha",
                    "Senha do servidor de e-mail (não exibida).",
                    PdvSettingsRules.ValueKindSecret)
            ]),
        new(
            "certificado",
            "Certificado digital",
            "Certificado usado na emissão fiscal.",
            [
                new(
                    "CERTIFICADO_CAMINHO",
                    "Caminho do certificado (empresa)",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "CERTIFICADO_SENHA",
                    "Senha do certificado (empresa)",
                    "Senha do certificado digital (não exibida).",
                    PdvSettingsRules.ValueKindSecret),
                new(
                    "MONITOR_ARQUIVO_CERTIFICADO",
                    "Arquivo do certificado (monitor)",
                    null,
                    PdvSettingsRules.ValueKindText),
                new(
                    "MONITOR_SENHA_CERTIFICADO",
                    "Senha do certificado (monitor)",
                    "Senha do certificado digital do monitor (não exibida).",
                    PdvSettingsRules.ValueKindSecret)
            ])
    ];

    public static PdvSettingsGroup BuildGroup(
        PdvSettingsGroupDefinition definition,
        IReadOnlyDictionary<string, string?> values) =>
        new(
            definition.Id,
            definition.Title,
            definition.Description,
            definition.Items
                .Select(item => PdvSettingsFormatter.BuildItem(item, values))
                .ToArray());
}
