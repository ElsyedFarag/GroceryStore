using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class CustomerService : ICustomerService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public CustomerService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<CustomerDto>> CreateAsync(CreateCustomerDto dto, CancellationToken ct = default)
    {
        var customer = new Customer { Name = dto.Name, Phone = dto.Phone, Address = dto.Address, CurrentBalance = 0 };
        await _uow.Customers.AddAsync(customer, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<CustomerDto>.Success(_mapper.Map<CustomerDto>(customer));
    }

    public async Task<Result<CustomerDto>> UpdateAsync(UpdateCustomerDto dto, CancellationToken ct = default)
    {
        var customer = await _uow.Customers.GetByIdAsync(dto.Id, ct);
        if (customer is null)
            return Result<CustomerDto>.Failure("Customer not found.");

        customer.Name = dto.Name;
        customer.Phone = dto.Phone;
        customer.Address = dto.Address;

        _uow.Customers.Update(customer);
        await _uow.SaveChangesAsync(ct);

        return Result<CustomerDto>.Success(_mapper.Map<CustomerDto>(customer));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var customer = await _uow.Customers.GetByIdAsync(id, ct);
        if (customer is null)
            return Result.Failure("Customer not found.");

        var hasInvoices = await _uow.SalesInvoices.ExistsAsync(s => s.CustomerId == id, ct);
        if (hasInvoices)
            return Result.Failure("This customer cannot be deleted because it has sales invoices.");

        _uow.Customers.Remove(customer);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<CustomerDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var customer = await _uow.Customers.GetByIdAsync(id, ct);
        return customer is null ? null : _mapper.Map<CustomerDto>(customer);
    }

    public async Task<PagedResult<CustomerDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.Customers.Query();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(c => c.Name.Contains(request.SearchTerm) || (c.Phone != null && c.Phone.Contains(request.SearchTerm)));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.Name)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<CustomerDto>
        {
            Items = _mapper.Map<List<CustomerDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    public async Task<CustomerStatementDto> GetStatementAsync(int customerId, ReportDateRangeDto? range = null, CancellationToken ct = default)
    {
        var customer = await _uow.Customers.Query().FirstAsync(c => c.Id == customerId, ct);

        var invoicesQuery = _uow.SalesInvoices.Query().Where(s => s.CustomerId == customerId && s.Status == InvoiceStatus.Approved);
        var paymentsQuery = _uow.CustomerPayments.Query().Where(p => p.CustomerId == customerId);

        if (range is not null)
        {
            invoicesQuery = invoicesQuery.Where(s => s.Date >= range.From && s.Date <= range.To);
            paymentsQuery = paymentsQuery.Where(p => p.Date >= range.From && p.Date <= range.To);
        }

        var invoices = await invoicesQuery.ToListAsync(ct);
        var payments = await paymentsQuery.ToListAsync(ct);

        // Debit = sale increases what the customer owes us; Credit = payment reduces it.
        var lines = invoices
            .Select(i => new StatementLineDto(i.Date, "Sales Invoice", i.InvoiceNumber, i.TotalAmount, 0, 0))
            .Concat(payments.Select(p => new StatementLineDto(p.Date, "Payment", null, 0, p.Amount, 0)))
            .OrderBy(l => l.Date)
            .ToList();

        decimal running = 0;
        var withRunningBalance = lines.Select(l => new StatementLineDto(l.Date, l.TransactionType, l.Reference, l.Debit, l.Credit, running += l.Debit - l.Credit)).ToList();

        return new CustomerStatementDto(customer.Id, customer.Name, customer.CurrentBalance, withRunningBalance);
    }

    public async Task<Result> RecordPaymentAsync(RecordCustomerPaymentDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            return Result.Failure("Payment amount must be greater than zero.");

        var customer = await _uow.Customers.GetByIdAsync(dto.CustomerId, ct);
        if (customer is null)
            return Result.Failure("Customer not found.");

        if (dto.Amount > customer.CurrentBalance)
            return Result.Failure($"Payment amount ({dto.Amount:C}) exceeds the outstanding balance ({customer.CurrentBalance:C}).");

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result.Failure("No cash box is open. Open the cash box before recording payments.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var payment = new CustomerPayment { CustomerId = dto.CustomerId, Amount = dto.Amount, Notes = dto.Notes, Date = DateTime.UtcNow };
            await _uow.CustomerPayments.AddAsync(payment, ct);
            await _uow.SaveChangesAsync(ct); // flush so payment.Id is available below

            customer.CurrentBalance -= dto.Amount;
            _uow.Customers.Update(customer);

            cashBox.CurrentBalance += dto.Amount; // customer paying us increases cash on hand
            _uow.CashBoxes.Update(cashBox);

            await _uow.CashTransactions.AddAsync(new CashTransaction
            {
                CashBoxId = cashBox.Id,
                Type = CashTransactionType.Income,
                Source = CashTransactionSource.CustomerPayment,
                Amount = dto.Amount,
                ReferenceType = nameof(CustomerPayment),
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
