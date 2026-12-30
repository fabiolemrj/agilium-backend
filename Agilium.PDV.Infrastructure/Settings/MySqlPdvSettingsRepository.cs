using System.Globalization;
using Agilium.PDV.Application.Settings;
using MySqlConnector;

namespace Agilium.PDV.Infrastructure.Settings;

public sealed class MySqlPdvSettingsRepository : IPdvSettingsRepository
{
    internal const string SelectConfigSql =
        "SELECT CHAVE, VALOR FROM config WHERE IDEMPRESA = @companyId";

    internal const string SelectMachineSql =
        "SELECT CDPDV, DSPDV, STPDV, NMIMPRESSORA, DSPORTAIMPRESSORA, STGAVETA, " +
        "DSCAMINHO_CERT, CDMODELOBAL, DSPORTABAL, NUBAUDRATEBAL, NUDATABITBAL, " +
        "CDPARITYBAL, CDSERIALSTOPBITBAL, CDHANDSHAKEBAL " +
        "FROM pdv WHERE IDEMPRESA = @companyId AND NMMAQUINA = @machineName LIMIT 1";

    internal const int ActivePdvStatus = 1;

    private static readonly IReadOnlyDictionary<string, string> PdvStatusOptions =
        new Dictionary<string, string>
        {
            ["0"] = "Inativo",
            ["1"] = "Ativo"
        };

    private static readonly IReadOnlyDictionary<string, string> YesNoOptions =
        new Dictionary<string, string>
        {
            ["0"] = "Não",
            ["1"] = "Sim"
        };

    private readonly string _connectionString;

    public MySqlPdvSettingsRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<PdvSettings> GetAsync(
        long companyId,
        string? machineName,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var values = await SelectConfigAsync(connection, companyId, cancellationToken);
        var groups = PdvSettingsCatalog.Groups
            .Select(definition => PdvSettingsCatalog.BuildGroup(definition, values))
            .ToList();

        var normalizedMachine = machineName?.Trim();
        if (!string.IsNullOrEmpty(normalizedMachine))
        {
            var machine = await SelectMachineAsync(
                connection,
                companyId,
                normalizedMachine,
                cancellationToken);
            groups.Add(BuildMachineGroup(normalizedMachine, machine));
        }

        return new PdvSettings(companyId.ToString(CultureInfo.InvariantCulture), groups);
    }

    private static async Task<Dictionary<string, string?>> SelectConfigAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectConfigSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.IsDBNull(0))
            {
                continue;
            }

            var key = reader.GetString(0).Trim();
            if (key.Length == 0)
            {
                continue;
            }

            values[key] = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        return values;
    }

    private static async Task<MachineRecord?> SelectMachineAsync(
        MySqlConnection connection,
        long companyId,
        string machineName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectMachineSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@machineName", MySqlDbType.VarChar, 100).Value = machineName;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new MachineRecord(
            ReadString(reader, 0),
            ReadString(reader, 1),
            reader.IsDBNull(2) ? null : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture),
            ReadString(reader, 3),
            ReadString(reader, 4),
            reader.IsDBNull(5) ? null : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture),
            ReadString(reader, 6),
            reader.IsDBNull(7) ? null : Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture),
            ReadString(reader, 8),
            reader.IsDBNull(9) ? null : Convert.ToInt32(reader.GetValue(9), CultureInfo.InvariantCulture),
            reader.IsDBNull(10) ? null : Convert.ToInt32(reader.GetValue(10), CultureInfo.InvariantCulture),
            reader.IsDBNull(11) ? null : Convert.ToInt32(reader.GetValue(11), CultureInfo.InvariantCulture),
            reader.IsDBNull(12) ? null : Convert.ToInt32(reader.GetValue(12), CultureInfo.InvariantCulture),
            reader.IsDBNull(13) ? null : Convert.ToInt32(reader.GetValue(13), CultureInfo.InvariantCulture));
    }

    internal static PdvSettingsGroup BuildMachineGroup(
        string machineName,
        MachineRecord? machine)
    {
        var items = new List<PdvSettingItem>
        {
            TextItem(
                "NMMAQUINA",
                "Máquina do caixa",
                "Nome da máquina usado para associar o PDV.",
                machineName),
            OptionItem(
                "STPDV",
                "Situação do PDV",
                machine is null ? null : machine.ActiveStatus?.ToString(CultureInfo.InvariantCulture),
                PdvStatusOptions),
            TextItem("CDPDV", "Código do PDV", null, machine?.Code),
            TextItem("DSPDV", "Nome do PDV", null, machine?.Name),
            TextItem(
                "NMIMPRESSORA",
                "Impressora de cupom",
                "Impressora associada ao PDV desta máquina.",
                machine?.Printer),
            TextItem(
                "DSPORTAIMPRESSORA",
                "Porta da impressora de cupom",
                null,
                machine?.PrinterPort),
            OptionItem(
                "STGAVETA",
                "Gaveta de dinheiro",
                machine?.CashDrawer?.ToString(CultureInfo.InvariantCulture),
                YesNoOptions),
            CertificateStatusItem(machine?.CertificatePath)
        };

        if (machine is not null && machine.ScaleModel is > 0)
        {
            items.Add(TextItem("CDMODELOBAL", "Balança — modelo", null, machine.ScaleModel?.ToString(CultureInfo.InvariantCulture)));
            items.Add(TextItem("DSPORTABAL", "Balança — porta", null, machine.ScalePort));
            items.Add(TextItem("NUBAUDRATEBAL", "Balança — baud rate", null, machine.ScaleBaudRate?.ToString(CultureInfo.InvariantCulture)));
            items.Add(TextItem("NUDATABITBAL", "Balança — data bits", null, machine.ScaleDataBits?.ToString(CultureInfo.InvariantCulture)));
            items.Add(TextItem("CDPARITYBAL", "Balança — paridade", null, machine.ScaleParity?.ToString(CultureInfo.InvariantCulture)));
            items.Add(TextItem("CDSERIALSTOPBITBAL", "Balança — stop bits", null, machine.ScaleStopBits?.ToString(CultureInfo.InvariantCulture)));
            items.Add(TextItem("CDHANDSHAKEBAL", "Balança — handshake", null, machine.ScaleHandshake?.ToString(CultureInfo.InvariantCulture)));
        }
        else if (machine is not null)
        {
            items.Add(new PdvSettingItem(
                "CDMODELOBAL",
                "Balança",
                "Balança integrada ao PDV desta máquina.",
                PdvSettingsRules.ValueKindText,
                null,
                "Não configurada",
                false,
                false));
        }

        return new PdvSettingsGroup(
            PdvSettingsRules.MachineGroupId,
            PdvSettingsRules.MachineGroupTitle,
            machine is null
                ? "Não há PDV associado ao nome desta máquina no cadastro."
                : PdvSettingsRules.MachineGroupDescription,
            items);
    }

    private static PdvSettingItem CertificateStatusItem(string? certificatePath)
    {
        var configured = !string.IsNullOrWhiteSpace(certificatePath);
        return new PdvSettingItem(
            "DSCAMINHO_CERT",
            "Certificado digital",
            "Indica apenas se o certificado digital está associado ao PDV desta máquina; os dados do certificado não são exibidos.",
            PdvSettingsRules.ValueKindStatus,
            null,
            configured
                ? PdvSettingsRules.ConfiguredDisplayValue
                : PdvSettingsRules.NotConfiguredDisplayValue,
            false,
            configured);
    }

    private static PdvSettingItem TextItem(
        string key,
        string label,
        string? description,
        string? value)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return new PdvSettingItem(
            key,
            label,
            description,
            PdvSettingsRules.ValueKindText,
            normalized,
            PdvSettingsFormatter.Format(PdvSettingsRules.ValueKindText, normalized),
            false,
            normalized is not null);
    }

    private static PdvSettingItem OptionItem(
        string key,
        string label,
        string? value,
        IReadOnlyDictionary<string, string> options)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return new PdvSettingItem(
            key,
            label,
            null,
            PdvSettingsRules.ValueKindOption,
            normalized,
            PdvSettingsFormatter.Format(PdvSettingsRules.ValueKindOption, normalized, options),
            false,
            normalized is not null);
    }

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    internal sealed record MachineRecord(
        string? Code,
        string? Name,
        int? ActiveStatus,
        string? Printer,
        string? PrinterPort,
        int? CashDrawer,
        string? CertificatePath,
        int? ScaleModel,
        string? ScalePort,
        int? ScaleBaudRate,
        int? ScaleDataBits,
        int? ScaleParity,
        int? ScaleStopBits,
        int? ScaleHandshake);
}
