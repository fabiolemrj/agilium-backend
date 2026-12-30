using Agilium.PDV.Application.Settings;

namespace Agilium.Pdv.Tests;

internal sealed class TestPdvSettingsRepository : IPdvSettingsRepository
{
    public long? LastCompanyId { get; private set; }

    public string? LastMachineName { get; private set; }

    public PdvSettings Settings { get; set; } = CreateSettings();

    public void Reset()
    {
        LastCompanyId = null;
        LastMachineName = null;
        Settings = CreateSettings();
    }

    public Task<PdvSettings> GetAsync(
        long companyId,
        string? machineName,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastMachineName = machineName;
        return Task.FromResult(Settings);
    }

    public static PdvSettings CreateSettings() => new(
        "1",
        [
            new PdvSettingsGroup(
                "pdv",
                "PDV",
                "Configurações gerais da frente de loja e do espelho da venda.",
                [
                    new PdvSettingItem(
                        "PDV_TAMANHO_FONTE",
                        "Tamanho da fonte do espelho da venda",
                        "Tamanho (em pontos) da fonte usada no espelho da venda no PDV.",
                        PdvSettingsRules.ValueKindNumber,
                        "12",
                        "12",
                        false,
                        true),
                    new PdvSettingItem(
                        "PDV_PREVENDA",
                        "Sou MEI e não sou obrigado a emitir nota fiscal",
                        "Quando 'Sim', a venda é concluída sem emissão de documento fiscal.",
                        PdvSettingsRules.ValueKindFlag,
                        "S",
                        "Sim",
                        false,
                        true),
                    new PdvSettingItem(
                        "PDV_IMPRESSORA_COZINHA",
                        "Impressora de cupom da cozinha",
                        "Impressora usada para os cupons de cozinha/pedidos.",
                        PdvSettingsRules.ValueKindText,
                        null,
                        PdvSettingsRules.EmptyDisplayValue,
                        false,
                        false)
                ]),
            new PdvSettingsGroup(
                "certificado",
                "Certificado digital",
                "Uso do certificado digital na emissão fiscal.",
                [
                    new PdvSettingItem(
                        "CERTIFICADO_STATUS",
                        "Certificado digital",
                        "Indica apenas se o certificado digital está configurado; os dados do certificado não são exibidos.",
                        PdvSettingsRules.ValueKindStatus,
                        null,
                        PdvSettingsRules.ConfiguredDisplayValue,
                        false,
                        true)
                ])
        ]);
}
