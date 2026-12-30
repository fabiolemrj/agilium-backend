using System.Globalization;
using Agilium.Manager.Application.Products;

namespace Agilium.Authentication.Tests;

internal sealed class TestProductClassificationRepository : IProductClassificationRepository
{
    private sealed class GroupRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }
    }

    private sealed class SubGroupRow
    {
        public long Id { get; set; }

        public long GroupId { get; set; }

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }
    }

    private sealed class ClassificationRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }
    }

    private readonly List<GroupRow> _groups = [];
    private readonly List<SubGroupRow> _subGroups = [];
    private readonly List<ClassificationRow> _departments = [];
    private readonly List<ClassificationRow> _brands = [];
    private readonly Lock _gate = new();
    private long _nextId = 12000;

    public Dictionary<long, long> GroupProductCounts { get; } = [];

    public Dictionary<long, long> SubGroupProductCounts { get; } = [];

    public Dictionary<long, long> DepartmentProductCounts { get; } = [];

    public Dictionary<long, long> BrandProductCounts { get; } = [];

    public TestProductClassificationRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _groups.Clear();
            _subGroups.Clear();
            _departments.Clear();
            _brands.Clear();
            GroupProductCounts.Clear();
            SubGroupProductCounts.Clear();
            DepartmentProductCounts.Clear();
            BrandProductCounts.Clear();
            _nextId = 12000;

            _groups.Add(new GroupRow
            {
                Id = 7001, CompanyId = 1, Code = "010001", Name = "Bebidas", Status = 1
            });
            _groups.Add(new GroupRow
            {
                Id = 7002, CompanyId = 1, Code = "010002", Name = "Limpeza", Status = 1
            });
            _groups.Add(new GroupRow
            {
                Id = 7003, CompanyId = 1, Code = "010003", Name = "Desativado", Status = 0
            });
            _groups.Add(new GroupRow
            {
                Id = 7004, CompanyId = 2, Code = "020001", Name = "Outra Empresa", Status = 1
            });

            _subGroups.Add(new SubGroupRow
            {
                Id = 8001, GroupId = 7001, Name = "Refrigerantes", Status = 1
            });
            _subGroups.Add(new SubGroupRow
            {
                Id = 8002, GroupId = 7001, Name = "Cervejas", Status = 1
            });
            _subGroups.Add(new SubGroupRow
            {
                Id = 8003, GroupId = 7001, Name = "Inativo", Status = 0
            });

            _departments.Add(new ClassificationRow
            {
                Id = 9001, CompanyId = 1, Code = "010001", Name = "Mercearia", Status = 1
            });
            _departments.Add(new ClassificationRow
            {
                Id = 9002, CompanyId = 1, Code = "010002", Name = "Bebidas", Status = 1
            });
            _departments.Add(new ClassificationRow
            {
                Id = 9003, CompanyId = 2, Code = "020001", Name = "Outra Empresa", Status = 1
            });

            _brands.Add(new ClassificationRow
            {
                Id = 9501, CompanyId = 1, Code = "010001", Name = "Marca A", Status = 1
            });
            _brands.Add(new ClassificationRow
            {
                Id = 9502, CompanyId = 1, Code = "010002", Name = "Marca B", Status = 0
            });
            _brands.Add(new ClassificationRow
            {
                Id = 9503, CompanyId = 2, Code = "020001", Name = "Outra Empresa", Status = 1
            });

            GroupProductCounts[7001] = 3;
            SubGroupProductCounts[8001] = 2;
            DepartmentProductCounts[9001] = 4;
            BrandProductCounts[9501] = 1;
        }
    }

    public Task<ProductClassificationPage> GetGroupPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _groups.Where(group => group.CompanyId == companyId)
                .Select(group => new ProductClassificationItem(
                    Number(group.Id),
                    group.Code,
                    group.Name,
                    group.Status,
                    Count(GroupProductCounts, group.Id)));
            return Task.FromResult(Page(rows, query, orderByName: true));
        }
    }

    public Task<ProductGroupDetail?> GetGroupByIdAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var group = _groups.FirstOrDefault(row => row.Id == groupId && row.CompanyId == companyId);
            return Task.FromResult(
                group is null
                    ? null
                    : new ProductGroupDetail(
                        Number(group.Id),
                        group.Code,
                        group.Name,
                        group.Status,
                        Count(GroupProductCounts, group.Id),
                        _subGroups.Count(subGroup => subGroup.GroupId == group.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> CreateGroupAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var group = new GroupRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = NextCode(_groups.Where(row => row.CompanyId == companyId)
                    .Select(row => row.Code)),
                Name = input.Name,
                Status = input.Status ?? 1
            };
            _groups.Add(group);
            return Task.FromResult(new ProductClassificationWriteResult(
                ProductClassificationOutcome.Success,
                Number(group.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> UpdateGroupAsync(
        long companyId,
        long groupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var group = _groups.FirstOrDefault(row => row.Id == groupId && row.CompanyId == companyId);
            if (group is null)
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound));
            }

            group.Name = input.Name;
            group.Status = input.Status ?? group.Status;
            return Task.FromResult(new ProductClassificationWriteResult(
                ProductClassificationOutcome.Success,
                Number(group.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> DeleteGroupAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var group = _groups.FirstOrDefault(row => row.Id == groupId && row.CompanyId == companyId);
            if (group is null)
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound));
            }

            if (Count(GroupProductCounts, groupId) > 0
                || _subGroups.Any(subGroup => subGroup.GroupId == groupId))
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.InUse));
            }

            _groups.Remove(group);
            return Task.FromResult(
                new ProductClassificationWriteResult(ProductClassificationOutcome.Success));
        }
    }

    public Task<ProductSubGroupItem[]?> GetSubGroupsAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_groups.All(row => row.Id != groupId || row.CompanyId != companyId))
            {
                return Task.FromResult<ProductSubGroupItem[]?>(null);
            }

            var items = _subGroups
                .Where(subGroup => subGroup.GroupId == groupId)
                .OrderBy(subGroup => subGroup.Name, StringComparer.Ordinal)
                .Select(subGroup => new ProductSubGroupItem(
                    Number(subGroup.Id),
                    Number(subGroup.GroupId),
                    subGroup.Name,
                    subGroup.Status,
                    Count(SubGroupProductCounts, subGroup.Id)))
                .ToArray();
            return Task.FromResult<ProductSubGroupItem[]?>(items);
        }
    }

    public Task<ProductClassificationWriteResult> CreateSubGroupAsync(
        long companyId,
        long groupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_groups.All(row => row.Id != groupId || row.CompanyId != companyId))
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound));
            }

            var subGroup = new SubGroupRow
            {
                Id = _nextId++,
                GroupId = groupId,
                Name = input.Name,
                Status = input.Status ?? 1
            };
            _subGroups.Add(subGroup);
            return Task.FromResult(new ProductClassificationWriteResult(
                ProductClassificationOutcome.Success,
                Number(subGroup.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> UpdateSubGroupAsync(
        long companyId,
        long groupId,
        long subGroupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var subGroup = FindSubGroup(companyId, groupId, subGroupId);
            if (subGroup is null)
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound));
            }

            subGroup.Name = input.Name;
            subGroup.Status = input.Status ?? subGroup.Status;
            return Task.FromResult(new ProductClassificationWriteResult(
                ProductClassificationOutcome.Success,
                Number(subGroup.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> DeleteSubGroupAsync(
        long companyId,
        long groupId,
        long subGroupId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var subGroup = FindSubGroup(companyId, groupId, subGroupId);
            if (subGroup is null)
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound));
            }

            if (Count(SubGroupProductCounts, subGroupId) > 0)
            {
                return Task.FromResult(
                    new ProductClassificationWriteResult(ProductClassificationOutcome.InUse));
            }

            _subGroups.Remove(subGroup);
            return Task.FromResult(
                new ProductClassificationWriteResult(ProductClassificationOutcome.Success));
        }
    }

    public Task<ProductClassificationPage> GetDepartmentPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _departments.Where(row => row.CompanyId == companyId)
                .Select(row => new ProductClassificationItem(
                    Number(row.Id),
                    row.Code,
                    row.Name,
                    row.Status,
                    Count(DepartmentProductCounts, row.Id)));
            return Task.FromResult(Page(rows, query, orderByName: false));
        }
    }

    public Task<ProductClassificationItem?> GetDepartmentByIdAsync(
        long companyId,
        long departmentId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _departments.FirstOrDefault(
                item => item.Id == departmentId && item.CompanyId == companyId);
            return Task.FromResult(
                row is null
                    ? null
                    : new ProductClassificationItem(
                        Number(row.Id),
                        row.Code,
                        row.Name,
                        row.Status,
                        Count(DepartmentProductCounts, row.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> CreateDepartmentAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = new ClassificationRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = NextCode(_departments.Where(item => item.CompanyId == companyId)
                    .Select(item => item.Code)),
                Name = input.Name,
                Status = input.Status ?? 1
            };
            _departments.Add(row);
            return Task.FromResult(new ProductClassificationWriteResult(
                ProductClassificationOutcome.Success,
                Number(row.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> UpdateDepartmentAsync(
        long companyId,
        long departmentId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        Task.FromResult(UpdateClassification(_departments, companyId, departmentId, input));

    public Task<ProductClassificationWriteResult> DeleteDepartmentAsync(
        long companyId,
        long departmentId,
        CancellationToken cancellationToken) =>
        Task.FromResult(DeleteClassification(
            _departments,
            DepartmentProductCounts,
            companyId,
            departmentId));

    public Task<ProductClassificationPage> GetBrandPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _brands.Where(row => row.CompanyId == companyId)
                .Select(row => new ProductClassificationItem(
                    Number(row.Id),
                    row.Code,
                    row.Name,
                    row.Status,
                    Count(BrandProductCounts, row.Id)));
            return Task.FromResult(Page(rows, query, orderByName: false));
        }
    }

    public Task<ProductClassificationItem?> GetBrandByIdAsync(
        long companyId,
        long brandId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _brands.FirstOrDefault(item => item.Id == brandId && item.CompanyId == companyId);
            return Task.FromResult(
                row is null
                    ? null
                    : new ProductClassificationItem(
                        Number(row.Id),
                        row.Code,
                        row.Name,
                        row.Status,
                        Count(BrandProductCounts, row.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> CreateBrandAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = new ClassificationRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = NextCode(_brands.Where(item => item.CompanyId == companyId)
                    .Select(item => item.Code)),
                Name = input.Name,
                Status = input.Status ?? 1
            };
            _brands.Add(row);
            return Task.FromResult(new ProductClassificationWriteResult(
                ProductClassificationOutcome.Success,
                Number(row.Id)));
        }
    }

    public Task<ProductClassificationWriteResult> UpdateBrandAsync(
        long companyId,
        long brandId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        Task.FromResult(UpdateClassification(_brands, companyId, brandId, input));

    public Task<ProductClassificationWriteResult> DeleteBrandAsync(
        long companyId,
        long brandId,
        CancellationToken cancellationToken) =>
        Task.FromResult(DeleteClassification(_brands, BrandProductCounts, companyId, brandId));

    private SubGroupRow? FindSubGroup(long companyId, long groupId, long subGroupId)
    {
        if (_groups.All(row => row.Id != groupId || row.CompanyId != companyId))
        {
            return null;
        }

        return _subGroups.FirstOrDefault(
            subGroup => subGroup.Id == subGroupId && subGroup.GroupId == groupId);
    }

    private static ProductClassificationWriteResult UpdateClassification(
        List<ClassificationRow> rows,
        long companyId,
        long id,
        ProductClassificationWriteInput input)
    {
        var row = rows.FirstOrDefault(item => item.Id == id && item.CompanyId == companyId);
        if (row is null)
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        row.Name = input.Name;
        row.Status = input.Status ?? row.Status;
        return new ProductClassificationWriteResult(
            ProductClassificationOutcome.Success,
            Number(row.Id));
    }

    private static ProductClassificationWriteResult DeleteClassification(
        List<ClassificationRow> rows,
        Dictionary<long, long> productCounts,
        long companyId,
        long id)
    {
        var row = rows.FirstOrDefault(item => item.Id == id && item.CompanyId == companyId);
        if (row is null)
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        if (Count(productCounts, id) > 0)
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.InUse);
        }

        rows.Remove(row);
        return new ProductClassificationWriteResult(ProductClassificationOutcome.Success);
    }

    private static ProductClassificationPage Page(
        IEnumerable<ProductClassificationItem> rows,
        ProductClassificationQuery query,
        bool orderByName)
    {
        if (query.Status is not null)
        {
            rows = rows.Where(row => row.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(row =>
                row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || row.Code.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = orderByName
            ? rows.OrderBy(row => row.Name, StringComparer.Ordinal).ToList()
            : rows.OrderBy(row => row.Code, StringComparer.Ordinal)
                .ThenBy(row => row.Name, StringComparer.Ordinal)
                .ToList();
        var items = ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToArray();
        return new ProductClassificationPage(items, query.Page, query.PageSize, ordered.Count);
    }

    private static string NextCode(IEnumerable<string> codes)
    {
        var current = codes
            .Select(code => long.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0)
            .DefaultIfEmpty(0)
            .Max();
        return (current + 1).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static long Count(Dictionary<long, long> counts, long id) =>
        counts.TryGetValue(id, out var value) ? value : 0;

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
