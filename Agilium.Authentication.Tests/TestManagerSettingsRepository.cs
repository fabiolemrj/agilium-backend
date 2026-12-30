using Agilium.Manager.Application.Settings;

namespace Agilium.Authentication.Tests;

internal sealed class TestManagerSettingsRepository : IManagerSettingsRepository
{
    public long? LastCompanyId { get; private set; }

    public ManagerSettings Settings { get; set; } = CreateSettings();

    public void Reset()
    {
        LastCompanyId = null;
        Settings = CreateSettings();
    }

    public Task<ManagerSettings> GetAsync(long companyId, CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        return Task.FromResult(Settings);
    }

    public static ManagerSettings CreateSettings() => new(
        "1",
        [
            new ManagerSettingsGroup(
                "estoque",
                "Estoque",
                "Configurações de estoque da empresa (aba Gerais das configurações do legado).",
                [
                    new ManagerSettingItem(
                        "ESTOQUE_PERMITENEGATIVO",
                        "Permite estoque negativo",
                        "Quando 'Sim', o sistema permite vender produtos sem saldo em estoque.",
                        ManagerSettingsRules.ValueKindFlag,
                        "S",
                        "Sim",
                        false,
                        true)
                ]),
            new ManagerSettingsGroup(
                "certificado",
                "Certificado digital",
                "Uso do certificado digital na emissão fiscal.",
                [
                    new ManagerSettingItem(
                        "CERTIFICADO_STATUS",
                        "Certificado digital",
                        "Indica apenas se o certificado digital está configurado; os dados do certificado não são exibidos.",
                        ManagerSettingsRules.ValueKindStatus,
                        null,
                        ManagerSettingsRules.ConfiguredDisplayValue,
                        false,
                        true)
                ])
        ]);
}
