using System.Globalization;
using System.Text;
using Agilium.Manager.Application.Audit;

namespace Agilium.Authentication.Tests;

internal sealed class TestAuditLogRepository : IAuditLogRepository
{
    private sealed class LogRow
    {
        public long Id { get; set; }

        public string? UserName { get; set; }

        public string? Description { get; set; }

        public string? Screen { get; set; }

        public string? Control { get; set; }

        public string? Machine { get; set; }

        public DateOnly? LogDate { get; set; }

        public string? LogTime { get; set; }

        public string? Sql { get; set; }

        public string? OperatingSystem { get; set; }
    }

    private sealed class ErrorRow
    {
        public long Id { get; set; }

        public string? UserName { get; set; }

        public string? Error { get; set; }

        public string? Kind { get; set; }

        public string? Screen { get; set; }

        public string? Control { get; set; }

        public string? Machine { get; set; }

        public DateOnly? LogDate { get; set; }

        public string? LogTime { get; set; }

        public string? Sql { get; set; }
    }

    private readonly List<LogRow> _rows = [];
    private readonly List<ErrorRow> _errors = [];
    private readonly Lock _gate = new();

    public TestAuditLogRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _errors.Clear();
            _rows.AddRange(
            [
                new LogRow
                {
                    Id = 1001,
                    UserName = "Operador",
                    Description = "Usuário alterou dados do Cadastro de Empresas.",
                    Screen = "empresa",
                    Control = "btnconfirma",
                    Machine = "PDV-01",
                    LogDate = new DateOnly(2020, 1, 5),
                    LogTime = "10:00:00",
                    Sql = null,
                    OperatingSystem = "62|9200|Windows NT / XP ou Superior|"
                },
                new LogRow
                {
                    Id = 1002,
                    UserName = "Gerente",
                    Description = "Usuário efetuou logon no sistema Agilium Manager.",
                    Screen = "login",
                    Control = "login",
                    Machine = "PDV-01",
                    LogDate = new DateOnly(2020, 1, 6),
                    LogTime = "08:15:00",
                    Sql = null,
                    OperatingSystem = "62|9200|Windows NT / XP ou Superior|"
                },
                new LogRow
                {
                    Id = 1003,
                    UserName = "Operador",
                    Description = "Usuário efetuou logoff no sistema Agilium Manager.",
                    Screen = "login",
                    Control = "login",
                    Machine = "PDV-02",
                    LogDate = new DateOnly(2020, 1, 7),
                    LogTime = "18:45:00",
                    Sql = null,
                    OperatingSystem = "62|9200|Windows NT / XP ou Superior|"
                },
                new LogRow
                {
                    Id = 1004,
                    UserName = "Operador",
                    Description = "Usuário inseriu dados do Cadastro de Produtos.",
                    Screen = "produto",
                    Control = "btnconfirma",
                    Machine = "PDV-01",
                    LogDate = DateOnly.FromDateTime(DateTime.Today),
                    LogTime = "09:30:00",
                    Sql = "INSERT INTO produto (NMPRODUTO) VALUES ('TESTE')",
                    OperatingSystem = "62|9200|Windows NT / XP ou Superior|"
                }
            ]);
            _errors.AddRange(
            [
                new ErrorRow
                {
                    Id = 2001,
                    UserName = "Operador",
                    Error = "Access violation at address 00401000",
                    Kind = "EAccessViolation",
                    Screen = "frmvenda",
                    Control = "btnfinaliza",
                    Machine = "PDV-01",
                    LogDate = new DateOnly(2020, 1, 5),
                    LogTime = "11:00:00",
                    Sql = null
                },
                new ErrorRow
                {
                    Id = 2002,
                    UserName = "Gerente",
                    Error = "Duplicate entry '1' for key 'PRIMARY'",
                    Kind = "EMySQLException",
                    Screen = "frmproduto",
                    Control = "btnconfirma",
                    Machine = "PDV-02",
                    LogDate = new DateOnly(2020, 1, 8),
                    LogTime = "12:00:00",
                    Sql = "INSERT INTO produto (IDPRODUTO) VALUES (1)"
                }
            ]);
        }
    }

    public Task<AuditLogPage> GetPageAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var filtered = FilterLogs(query.Search, query.User, query.From, query.To)
                .OrderByDescending(row => row.LogDate)
                .ThenByDescending(row => row.LogTime, StringComparer.Ordinal)
                .ThenByDescending(row => row.Id)
                .ToList();
            var items = filtered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(row => new AuditLogItem(
                    row.Id,
                    row.UserName,
                    row.Description,
                    row.Screen,
                    row.Control,
                    row.Machine,
                    row.LogDate,
                    row.LogTime,
                    !string.IsNullOrEmpty(row.Sql)))
                .ToList();
            return Task.FromResult(new AuditLogPage(items, query.Page, query.PageSize, filtered.Count));
        }
    }

    public Task<AuditLogDetail?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == id);
            return Task.FromResult(row is null
                ? null
                : new AuditLogDetail(
                    row.Id,
                    row.UserName,
                    row.Description,
                    row.Screen,
                    row.Control,
                    row.Machine,
                    row.LogDate,
                    row.LogTime,
                    row.Sql,
                    row.OperatingSystem));
        }
    }

    public Task<AuditErrorPage> GetErrorPageAsync(
        AuditErrorQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var filtered = FilterErrors(query.Search, query.User, query.From, query.To)
                .OrderByDescending(row => row.LogDate)
                .ThenByDescending(row => row.LogTime, StringComparer.Ordinal)
                .ThenByDescending(row => row.Id)
                .ToList();
            var items = filtered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(row => new AuditErrorItem(
                    row.Id,
                    row.UserName,
                    row.Error,
                    row.Kind,
                    row.Screen,
                    row.Control,
                    row.Machine,
                    row.LogDate,
                    row.LogTime,
                    !string.IsNullOrEmpty(row.Sql)))
                .ToList();
            return Task.FromResult(new AuditErrorPage(items, query.Page, query.PageSize, filtered.Count));
        }
    }

    public Task<AuditErrorDetail?> GetErrorByIdAsync(long id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _errors.FirstOrDefault(item => item.Id == id);
            return Task.FromResult(row is null
                ? null
                : new AuditErrorDetail(
                    row.Id,
                    row.UserName,
                    row.Error,
                    row.Kind,
                    row.Screen,
                    row.Control,
                    row.Machine,
                    row.LogDate,
                    row.LogTime,
                    row.Sql));
        }
    }

    public Task<AuditLogExport> ExportAsync(
        AuditLogExportQuery query,
        string? actorName,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var builder = new StringBuilder();
            builder.AppendLine("ID;USUARIO;DESCRICAO;TELA;CONTROLE;MAQUINA;DATA;HORA;SISTEMA_OPERACIONAL;SQL");
            foreach (var row in FilterLogs(query.Search, query.User, query.From, query.To))
            {
                builder.AppendLine(string.Join(';',
                    row.Id.ToString(CultureInfo.InvariantCulture),
                    row.UserName ?? string.Empty,
                    row.Description ?? string.Empty,
                    row.Screen ?? string.Empty,
                    row.Control ?? string.Empty,
                    row.Machine ?? string.Empty,
                    row.LogDate?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty,
                    row.LogTime ?? string.Empty,
                    row.OperatingSystem ?? string.Empty,
                    row.Sql ?? string.Empty));
            }

            return Task.FromResult(new AuditLogExport("log_sistema_test.csv", "text/csv", builder.ToString()));
        }
    }

    public Task<AuditLogClearResult> ClearAsync(
        string? actorName,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var cutoff = AuditLogRules.CurrentMonthCutoff(DateOnly.FromDateTime(DateTime.Today));
            var removable = _rows
                .Where(row => row.LogDate.HasValue
                    && row.LogDate.Value < cutoff
                    && !AuditLogRules.IsProtectedFromCleanup(row.Description))
                .OrderBy(row => row.LogDate)
                .ThenBy(row => row.LogTime, StringComparer.Ordinal)
                .ToList();

            var builder = new StringBuilder();
            builder.AppendLine($"10|log_sist|01/01/2020 00:00:00|{actorName}");
            builder.AppendLine("20|ID_LOG|USUARIO|DESCR|TELA|CONTROLE|MAQUINA|DATA_LOG|HORA_LOG|SQL_LOG|SO");
            builder.AppendLine("21|14|1|16|1|1|1|9|1|16|1");
            foreach (var row in removable)
            {
                builder.AppendLine(
                    $"25|{row.Id}|{row.UserName}|{row.Description}|{row.Screen}|{row.Control}|" +
                    $"{row.Machine}|{row.LogDate:dd/MM/yyyy}|{row.LogTime}|{row.Sql}|{row.OperatingSystem}");
            }

            builder.AppendLine($"90|{removable.Count}|00:00:00");

            _rows.RemoveAll(row => removable.Contains(row));
            return Task.FromResult(new AuditLogClearResult(
                cutoff,
                removable.Count,
                removable.Count,
                $"log_sistema_{cutoff:yyyyMMdd}.txt",
                builder.ToString()));
        }
    }

    public int LogCount
    {
        get
        {
            lock (_gate)
            {
                return _rows.Count;
            }
        }
    }

    private List<LogRow> FilterLogs(string? search, string? user, DateOnly? from, DateOnly? to)
    {
        IEnumerable<LogRow> query = _rows;
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(row =>
                Contains(row.Description, search) || Contains(row.UserName, search) || Contains(row.Screen, search));
        }

        if (!string.IsNullOrWhiteSpace(user))
        {
            query = query.Where(row => Contains(row.UserName, user));
        }

        if (from.HasValue)
        {
            query = query.Where(row => row.LogDate.HasValue && row.LogDate.Value >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(row => row.LogDate.HasValue && row.LogDate.Value <= to.Value);
        }

        return query.ToList();
    }

    private List<ErrorRow> FilterErrors(string? search, string? user, DateOnly? from, DateOnly? to)
    {
        IEnumerable<ErrorRow> query = _errors;
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(row =>
                Contains(row.Error, search)
                || Contains(row.Kind, search)
                || Contains(row.UserName, search)
                || Contains(row.Screen, search));
        }

        if (!string.IsNullOrWhiteSpace(user))
        {
            query = query.Where(row => Contains(row.UserName, user));
        }

        if (from.HasValue)
        {
            query = query.Where(row => row.LogDate.HasValue && row.LogDate.Value >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(row => row.LogDate.HasValue && row.LogDate.Value <= to.Value);
        }

        return query.ToList();
    }

    private static bool Contains(string? value, string term) =>
        value is not null && value.Contains(term.Trim(), StringComparison.OrdinalIgnoreCase);
}

internal sealed class TestAuditLogWriter : IAuditLogWriter
{
    private readonly List<AuditLogWriteEntry> _entries = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<AuditLogWriteEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    public Task WriteAsync(AuditLogWriteEntry entry, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _entries.Add(entry);
        }

        return Task.CompletedTask;
    }
}
