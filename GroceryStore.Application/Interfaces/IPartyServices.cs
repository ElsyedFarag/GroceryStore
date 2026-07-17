using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface ISupplierService
{
    Task<Result<SupplierDto>> CreateAsync(CreateSupplierDto dto, CancellationToken ct = default);
    Task<Result<SupplierDto>> UpdateAsync(UpdateSupplierDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<SupplierDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<SupplierDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
    Task<SupplierStatementDto> GetStatementAsync(int supplierId, ReportDateRangeDto? range = null, CancellationToken ct = default);
    Task<Result> RecordPaymentAsync(RecordSupplierPaymentDto dto, CancellationToken ct = default);
}

public interface ICustomerService
{
    Task<Result<CustomerDto>> CreateAsync(CreateCustomerDto dto, CancellationToken ct = default);
    Task<Result<CustomerDto>> UpdateAsync(UpdateCustomerDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<CustomerDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<CustomerDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
    Task<CustomerStatementDto> GetStatementAsync(int customerId, ReportDateRangeDto? range = null, CancellationToken ct = default);
    Task<Result> RecordPaymentAsync(RecordCustomerPaymentDto dto, CancellationToken ct = default);
}
