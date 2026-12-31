using System.Globalization;
using Agilium.Manager.Application.Finance;
using Agilium.Manager.Infrastructure.Finance;

namespace Agilium.Authentication.Tests;

internal sealed class TestPlanAccountRepository : IPlanAccountRepository
{
    private sealed class AccountRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public long? ParentId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Type { get; set; }

        public int Status { get; set; }

        public decimal Balance { get; set; }
    }

    private sealed class MovementRow
    {
        public long Id { get; set; }

        public long AccountId { get; set; }

        public DateOnly ReferenceDate { get; set; }

        public string Description { get; set; } = string.Empty;

        public decimal Amount { get; set; }

        public int Type { get; set; }

        public int Status { get; set; } = 1;
    }

    private readonly List<AccountRow> _accounts = [];
    private readonly List<MovementRow> _movements = [];
    private readonly Lock _gate = new();
    private long _nextId = 7000;

    public TestPlanAccountRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _accounts.Clear();
            _movements.Clear();
            _nextId = 7000;

            _accounts.AddRange(
            [
                new AccountRow { Id = 5001, CompanyId = 1, Code = "1", Name = "ATIVO", Type = 1, Status = 1, Balance = 1000 },
                new AccountRow { Id = 5002, CompanyId = 1, ParentId = 5001, Code = "1.01", Name = "CAIXA", Type = 1, Status = 1, Balance = 250 },
                new AccountRow { Id = 5003, CompanyId = 1, ParentId = 5001, Code = "1.02", Name = "BANCOS", Type = 1, Status = 1, Balance = 750 },
                new AccountRow { Id = 5004, CompanyId = 1, Code = "2", Name = "PASSIVO", Type = 2, Status = 1, Balance = 0 },
                new AccountRow { Id = 5005, CompanyId = 1, ParentId = 5004, Code = "2.01", Name = "FORNECEDORES", Type = 2, Status = 1, Balance = 0 },
                new AccountRow { Id = 5006, CompanyId = 1, Code = "3", Name = "RECEITAS", Type = 2, Status = 1, Balance = 0 },
                new AccountRow { Id = 5007, CompanyId = 1, Code = "4", Name = "INATIVA", Type = 1, Status = 0, Balance = 0 },
                new AccountRow { Id = 6001, CompanyId = 2, Code = "1", Name = "OUTRA EMPRESA", Type = 1, Status = 1, Balance = 0 }
            ]);

            _movements.AddRange(
            [
                new MovementRow { Id = 9001, AccountId = 5002, ReferenceDate = new DateOnly(2026, 12, 1), Description = "ABERTURA", Amount = 250, Type = 1 },
                new MovementRow { Id = 9002, AccountId = 5003, ReferenceDate = new DateOnly(2026, 12, 5), Description = "DEPOSITO", Amount = 800, Type = 1 },
                new MovementRow { Id = 9003, AccountId = 5003, ReferenceDate = new DateOnly(2026, 12, 10), Description = "PAGAMENTO", Amount = 50, Type = 2 }
            ]);
        }
    }

    public Task<PlanAccountPage> GetPageAsync(
        long companyId,
        PlanAccountQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _accounts.Where(account => account.CompanyId == companyId).ToList();
            if (query.Status is not null)
            {
                rows = rows.Where(account => account.Status == query.Status.Value).ToList();
            }

            if (query.Type is not null)
            {
                rows = rows.Where(account => account.Type == query.Type.Value).ToList();
            }

            if (query.ParentId is not null)
            {
                rows = rows.Where(account => account.ParentId == query.ParentId.Value).ToList();
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows
                    .Where(account =>
                        account.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                        || account.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var ordered = rows
                .OrderBy(account => account.Code, StringComparer.Ordinal)
                .ThenBy(account => account.Id)
                .ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(account => ToItem(account, depth: 0))
                .ToArray();
            return Task.FromResult(
                new PlanAccountPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<IReadOnlyList<PlanAccountItem>> GetTreeAsync(
        long companyId,
        int? status,
        bool selectableOnly,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _accounts
                .Where(account => account.CompanyId == companyId)
                .Where(account => status is null || account.Status == status.Value)
                .OrderBy(account => account.Code, StringComparer.Ordinal)
                .ThenBy(account => account.Id)
                .ToList();
            var items = new List<PlanAccountItem>();
            var visited = new HashSet<long>();

            void Append(long? parentId, int depth)
            {
                foreach (var row in rows.Where(row => row.ParentId == parentId))
                {
                    if (!visited.Add(row.Id))
                    {
                        continue;
                    }

                    items.Add(ToItem(row, depth));
                    Append(row.Id, depth + 1);
                }
            }

            Append(null, 0);
            foreach (var orphan in rows.Where(row => !visited.Contains(row.Id)))
            {
                items.Add(ToItem(orphan, 0));
            }

            if (selectableOnly)
            {
                return Task.FromResult<IReadOnlyList<PlanAccountItem>>(
                    items
                        .Where(item => item.Selectable)
                        .Select(item => item with { Depth = 0 })
                        .ToArray());
            }

            return Task.FromResult<IReadOnlyList<PlanAccountItem>>(items);
        }
    }

    public Task<PlanAccountItem?> GetByIdAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _accounts.FirstOrDefault(account =>
                account.CompanyId == companyId && account.Id == accountId);
            return Task.FromResult(row is null ? null : ToItem(row, depth: 0));
        }
    }

    public Task<PlanAccountMovementsPage?> GetMovementsAsync(
        long companyId,
        long accountId,
        PlanAccountMovementsQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var account = _accounts.FirstOrDefault(item =>
                item.CompanyId == companyId && item.Id == accountId);
            if (account is null)
            {
                return Task.FromResult<PlanAccountMovementsPage?>(null);
            }

            var subtree = SubtreeAccounts(companyId, account.Code);
            var subtreeIds = subtree.Select(item => item.Id).ToHashSet();
            var rows = _movements
                .Where(movement => subtreeIds.Contains(movement.AccountId))
                .Where(movement => movement.Status == 1)
                .Where(movement => query.From is null || movement.ReferenceDate >= query.From.Value)
                .Where(movement => query.To is null || movement.ReferenceDate <= query.To.Value)
                .OrderBy(movement => movement.ReferenceDate)
                .ThenBy(movement => movement.Id)
                .ToList();
            var totalDebit = rows.Where(movement => movement.Type == 1).Sum(movement => movement.Amount);
            var totalCredit = rows.Where(movement => movement.Type == 2).Sum(movement => movement.Amount);
            var balance = account.Type == 1 ? totalDebit - totalCredit : totalCredit - totalDebit;
            var items = rows
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(movement =>
                {
                    var movementAccount = _accounts.First(item => item.Id == movement.AccountId);
                    return new PlanAccountMovement(
                        Number(movement.Id),
                        Number(movement.AccountId),
                        movementAccount.Code,
                        movementAccount.Name,
                        null,
                        movement.ReferenceDate,
                        (movement.ReferenceDate.Year * 100) + movement.ReferenceDate.Month,
                        movement.Description,
                        movement.Amount,
                        movement.Type == 1 ? "debit" : "credit",
                        movement.Status);
                })
                .ToArray();
            return Task.FromResult<PlanAccountMovementsPage?>(
                new PlanAccountMovementsPage(
                    items,
                    query.Page,
                    query.PageSize,
                    rows.Count,
                    totalDebit,
                    totalCredit,
                    balance));
        }
    }

    public Task<PlanAccountWriteResult> CreateAsync(
        long companyId,
        PlanAccountWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            int type;
            string code;
            long? parentId = null;

            if (input.ParentId is not null)
            {
                if (!long.TryParse(
                        input.ParentId,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out var parsedParentId))
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.InvalidParent));
                }

                var parent = _accounts.FirstOrDefault(account =>
                    account.CompanyId == companyId && account.Id == parsedParentId);
                if (parent is null)
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.ParentNotFound));
                }

                if (parent.Status != 1)
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.ParentNotActive));
                }

                if (input.Type is not null && input.Type != parent.Type)
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.InvalidType));
                }

                parentId = parent.Id;
                type = parent.Type;
                if (!string.IsNullOrWhiteSpace(input.Code))
                {
                    code = MySqlPlanAccountRepository.NormalizeCode(input.Code);
                }
                else
                {
                    var maxChild = _accounts
                        .Where(account => account.CompanyId == companyId)
                        .Where(account =>
                            account.Code == parent.Code
                            || account.Code.StartsWith(parent.Code + ".", StringComparison.Ordinal))
                        .Select(account => account.Code)
                        .OrderBy(value => value, StringComparer.Ordinal)
                        .LastOrDefault();
                    code = MySqlPlanAccountRepository.BuildChildCode(parent.Code, maxChild);
                }

                if (!code.StartsWith(parent.Code + ".", StringComparison.Ordinal))
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.InvalidCode));
                }
            }
            else
            {
                code = MySqlPlanAccountRepository.NormalizeCode(input.Code ?? string.Empty);
                if (!MySqlPlanAccountRepository.IsValidCode(code))
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.InvalidCode));
                }

                if (input.Type is not (1 or 2))
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.InvalidType));
                }

                type = input.Type.Value;
            }

            if (_accounts.Any(account =>
                    account.CompanyId == companyId && account.Code == code))
            {
                return Task.FromResult(
                    new PlanAccountWriteResult(PlanAccountOutcome.CodeInUse));
            }

            var row = new AccountRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                ParentId = parentId,
                Code = code,
                Name = input.Name,
                Type = type,
                Status = input.Status ?? 1,
                Balance = 0
            };
            _accounts.Add(row);
            return Task.FromResult(
                new PlanAccountWriteResult(
                    PlanAccountOutcome.Success,
                    Number(row.Id),
                    row.Code));
        }
    }

    public Task<PlanAccountWriteResult> UpdateAsync(
        long companyId,
        long accountId,
        PlanAccountWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _accounts.FirstOrDefault(account =>
                account.CompanyId == companyId && account.Id == accountId);
            if (row is null)
            {
                return Task.FromResult(
                    new PlanAccountWriteResult(PlanAccountOutcome.NotFound));
            }

            var type = input.Type ?? row.Type;
            if (type != row.Type)
            {
                var hasChildren = _accounts.Any(account => account.ParentId == row.Id);
                if (row.ParentId is not null || hasChildren || type is not (1 or 2))
                {
                    return Task.FromResult(
                        new PlanAccountWriteResult(PlanAccountOutcome.InvalidType));
                }
            }

            row.Name = input.Name;
            row.Type = type;
            row.Status = input.Status ?? row.Status;
            return Task.FromResult(
                new PlanAccountWriteResult(PlanAccountOutcome.Success, Number(row.Id), row.Code));
        }
    }

    public Task<PlanAccountWriteResult> DeleteAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _accounts.FirstOrDefault(account =>
                account.CompanyId == companyId && account.Id == accountId);
            if (row is null)
            {
                return Task.FromResult(
                    new PlanAccountWriteResult(PlanAccountOutcome.NotFound));
            }

            if (_accounts.Any(account => account.ParentId == row.Id))
            {
                return Task.FromResult(
                    new PlanAccountWriteResult(PlanAccountOutcome.HasChildren));
            }

            if (_movements.Any(movement => movement.AccountId == row.Id))
            {
                return Task.FromResult(
                    new PlanAccountWriteResult(PlanAccountOutcome.InUse));
            }

            _accounts.Remove(row);
            return Task.FromResult(
                new PlanAccountWriteResult(PlanAccountOutcome.Success));
        }
    }

    public Task<PlanAccountRefreshResult> RefreshBalanceAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var account = _accounts.FirstOrDefault(item =>
                item.CompanyId == companyId && item.Id == accountId);
            if (account is null)
            {
                return Task.FromResult(
                    new PlanAccountRefreshResult(PlanAccountOutcome.NotFound));
            }

            var subtree = SubtreeAccounts(companyId, account.Code);
            foreach (var item in subtree)
            {
                var descendants = SubtreeAccounts(companyId, item.Code)
                    .Select(descendant => descendant.Id)
                    .ToHashSet();
                var balance = _movements
                    .Where(movement => descendants.Contains(movement.AccountId))
                    .Sum(movement =>
                    {
                        var movementAccount = _accounts.FirstOrDefault(row => row.Id == movement.AccountId);
                        if (movementAccount is null)
                        {
                            return 0m;
                        }

                        return movementAccount.Type == movement.Type
                            ? movement.Amount
                            : movement.Amount * -1;
                    });
                item.Balance = balance;
            }

            return Task.FromResult(
                new PlanAccountRefreshResult(PlanAccountOutcome.Success, subtree.Count));
        }
    }

    private List<AccountRow> SubtreeAccounts(long companyId, string code) =>
        _accounts
            .Where(account => account.CompanyId == companyId)
            .Where(account =>
                account.Code == code
                || account.Code.StartsWith(code + ".", StringComparison.Ordinal))
            .ToList();

    private PlanAccountItem ToItem(AccountRow account, int depth)
    {
        var hasChildren = _accounts.Any(child => child.ParentId == account.Id);
        return new PlanAccountItem(
            Number(account.Id),
            account.ParentId is null ? null : Number(account.ParentId.Value),
            account.Code,
            account.Name,
            account.Type == 1 ? "debit" : account.Type == 2 ? "credit" : "unknown",
            account.Status,
            account.Balance,
            hasChildren,
            depth,
            account.Status == 1 && !hasChildren);
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
