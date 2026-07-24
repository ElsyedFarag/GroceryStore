using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class SupplierService : ISupplierService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public SupplierService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<SupplierDto>> CreateAsync(CreateSupplierDto dto, CancellationToken ct = default)
    {
        var supplier = new Supplier
        {
            Name = dto.Name,
            Phone = dto.Phone,
            Address = dto.Address,
            Email = dto.Email,
            CurrentBalance = 0
        };

        await _uow.Suppliers.AddAsync(supplier, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<SupplierDto>.Success(_mapper.Map<SupplierDto>(supplier));
    }

    public async Task<Result<SupplierDto>> UpdateAsync(UpdateSupplierDto dto, CancellationToken ct = default)
    {
        var supplier = await _uow.Suppliers.GetByIdAsync(dto.Id, ct);
        if (supplier is null)
            return Result<SupplierDto>.Failure("المورد غير موجود.");

        supplier.Name = dto.Name;
        supplier.Phone = dto.Phone;
        supplier.Address = dto.Address;
        supplier.Email = dto.Email;

        _uow.Suppliers.Update(supplier);
        await _uow.SaveChangesAsync(ct);

        return Result<SupplierDto>.Success(_mapper.Map<SupplierDto>(supplier));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var supplier = await _uow.Suppliers.GetByIdAsync(id, ct);
        if (supplier is null)
            return Result.Failure("المورد غير موجود.");

        var hasInvoices = await _uow.PurchaseInvoices.ExistsAsync(p => p.SupplierId == id, ct);
        if (hasInvoices)
            return Result.Failure("لا يمكن حذف هذا المورد لأن لديه فواتير شراء.");

        _uow.Suppliers.Remove(supplier);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<SupplierDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var supplier = await _uow.Suppliers.GetByIdAsync(id, ct);
        return supplier is null ? null : _mapper.Map<SupplierDto>(supplier);
    }

    public async Task<PagedResult<SupplierDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.Suppliers.Query();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(s => s.Name.Contains(request.SearchTerm) || (s.Phone != null && s.Phone.Contains(request.SearchTerm)));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(s => s.Name)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SupplierDto>
        {
            Items = _mapper.Map<List<SupplierDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    public async Task<SupplierStatementDto> GetStatementAsync(int supplierId, ReportDateRangeDto? range = null, CancellationToken ct = default)
    {
        var supplier = await _uow.Suppliers.Query().FirstAsync(s => s.Id == supplierId, ct);

        var invoicesQuery = _uow.PurchaseInvoices.Query().Where(p => p.SupplierId == supplierId && p.Status == InvoiceStatus.Approved);
        var paymentsQuery = _uow.SupplierPayments.Query().Where(p => p.SupplierId == supplierId);
        // PurchaseReturnService reduces Supplier.CurrentBalance when a return is processed, so
        // returns must appear here too or the statement won't reconcile with CurrentBalance.
        var returnsQuery = _uow.PurchaseReturns.Query().Where(r => r.PurchaseInvoice.SupplierId == supplierId);

        if (range is not null)
        {
            invoicesQuery = invoicesQuery.Where(p => p.Date >= range.From && p.Date <= range.To);
            paymentsQuery = paymentsQuery.Where(p => p.Date >= range.From && p.Date <= range.To);
            returnsQuery = returnsQuery.Where(r => r.Date >= range.From && r.Date <= range.To);
        }

        var invoices = await invoicesQuery.ToListAsync(ct);
        var payments = await paymentsQuery.ToListAsync(ct);
        var returns = await returnsQuery.ToListAsync(ct);

        // Debit = invoice increases what we owe the supplier; Credit = payment or return reduces it.
        var lines = invoices
            .Select(i => new StatementLineDto(i.Date, "فاتورة مشتريات", i.InvoiceNumber, i.TotalAmount, 0, 0))
            .Concat(payments.Select(p => new StatementLineDto(p.Date, "سداد", null, 0, p.Amount, 0)))
            .Concat(returns.Select(r => new StatementLineDto(r.Date, "مرتجع مشتريات", r.ReturnNumber, 0, r.TotalAmount, 0)))
            .OrderBy(l => l.Date)
            .ToList();

        decimal running = 0;
        var withRunningBalance = lines.Select(l => new StatementLineDto(l.Date, l.TransactionType, l.Reference, l.Debit, l.Credit, running += l.Debit - l.Credit)).ToList();

        return new SupplierStatementDto(supplier.Id, supplier.Name, supplier.CurrentBalance, withRunningBalance);
    }

    public async Task<Result> RecordPaymentAsync(RecordSupplierPaymentDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            return Result.Failure("يجب أن تكون قيمة الدفعة أكبر من صفر.");

        var supplier = await _uow.Suppliers.GetByIdAsync(dto.SupplierId, ct);
        if (supplier is null)
            return Result.Failure("المورد غير موجود.");

        if (dto.Amount > supplier.CurrentBalance)
            return Result.Failure($"قيمة الدفعة ({dto.Amount:C}) تتجاوز الرصيد المستحق ({supplier.CurrentBalance:C}).");

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result.Failure("لا يوجد درج مفتوح. افتح الدرج قبل تسجيل الدفعات.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var payment = new SupplierPayment { SupplierId = dto.SupplierId, Amount = dto.Amount, Notes = dto.Notes, Date = DateTime.UtcNow };
            await _uow.SupplierPayments.AddAsync(payment, ct);
            await _uow.SaveChangesAsync(ct); // flush now so payment.Id is available for the CashTransaction reference below

            supplier.CurrentBalance -= dto.Amount;
            _uow.Suppliers.Update(supplier);

            cashBox.CurrentBalance -= dto.Amount; // paying a supplier reduces cash on hand
            _uow.CashBoxes.Update(cashBox);

            await _uow.CashTransactions.AddAsync(new CashTransaction
            {
                CashBoxId = cashBox.Id,
                Type = CashTransactionType.Expense,
                Source = CashTransactionSource.SupplierPayment,
                Amount = dto.Amount,
                ReferenceType = nameof(SupplierPayment),
                ReferenceId = payment.Id,
                Notes = dto.Notes
            }, ct);

            await _uow.CommitTransactionAsync(ct);
            return Result.Success();
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }
}
