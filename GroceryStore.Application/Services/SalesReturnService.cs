using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class SalesReturnService : ISalesReturnService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public SalesReturnService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<SalesReturnDto>> CreateAsync(CreateSalesReturnDto dto, string? createdByUserId, CancellationToken ct = default)
    {
        var numberTaken = await _uow.SalesReturns.ExistsAsync(r => r.ReturnNumber == dto.ReturnNumber, ct);
        if (numberTaken)
            return Result<SalesReturnDto>.Failure("A return with this number already exists.");

        var invoice = await _uow.SalesInvoices.Query()
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == dto.SalesInvoiceId, ct);

        if (invoice is null)
            return Result<SalesReturnDto>.Failure("Sales invoice not found.");

        if (invoice.Status != InvoiceStatus.Approved)
            return Result<SalesReturnDto>.Failure("Only items from a completed sale can be returned.");

        foreach (var line in dto.Items)
        {
            if (line.Quantity <= 0)
                return Result<SalesReturnDto>.Failure($"Return quantity for product {line.ProductId} must be greater than zero.");

            var soldQty = invoice.Items.Where(i => i.ProductId == line.ProductId).Sum(i => i.Quantity);
            if (line.Quantity > soldQty)
                return Result<SalesReturnDto>.Failure($"Cannot return {line.Quantity} of product {line.ProductId}; only {soldQty} was sold on this invoice.");
        }

        // Refund at the price actually charged on the original invoice, not the current selling price.
        var priceByProduct = invoice.Items.ToDictionary(i => i.ProductId, i => i.Price);
        var total = dto.Items.Sum(i => priceByProduct[i.ProductId] * i.Quantity);

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result<SalesReturnDto>.Failure("No cash box is open. Open the cash box before processing returns.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var shift = createdByUserId is null ? null : await _uow.Shifts.Query()
                .FirstOrDefaultAsync(s => s.CashierId == createdByUserId && s.Status == ShiftStatus.Open, ct);

            var salesReturn = new SalesReturn
            {
                ReturnNumber = dto.ReturnNumber,
                SalesInvoiceId = dto.SalesInvoiceId,
                Date = dto.Date,
                Notes = dto.Notes,
                TotalAmount = total,
                ShiftId = shift?.Id,
                Items = dto.Items.Select(i => new SalesReturnItem
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity,
                    Price = priceByProduct[i.ProductId]
                }).ToList()
            };

            await _uow.SalesReturns.AddAsync(salesReturn, ct);
            await _uow.SaveChangesAsync(ct); // flush so salesReturn.Id is available for ledger references

            foreach (var line in dto.Items)
            {
                var product = await _uow.Products.GetByIdAsync(line.ProductId, ct)
                    ?? throw new InvalidOperationException($"Product {line.ProductId} not found during return.");

                product.CurrentStock += line.Quantity; // restore inventory
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.SaleReturn,
                    QuantityChange = line.Quantity,
                    StockBalanceAfter = product.CurrentStock,
                    ReferenceType = nameof(SalesReturn),
                    ReferenceId = salesReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            // If the sale was on a customer's account, reduce what they owe first;
            // any excess (they'd already paid it) is refunded as cash out.
            decimal cashRefund = total;
            if (invoice.CustomerId.HasValue)
            {
                var customer = await _uow.Customers.GetByIdAsync(invoice.CustomerId.Value, ct)
                    ?? throw new InvalidOperationException("Customer not found during return.");

                var reduceDebt = Math.Min(total, customer.CurrentBalance);
                customer.CurrentBalance -= reduceDebt;
                _uow.Customers.Update(customer);
                cashRefund = total - reduceDebt;
            }

            if (cashRefund > 0)
            {
                cashBox.CurrentBalance -= cashRefund;
                _uow.CashBoxes.Update(cashBox);

                await _uow.CashTransactions.AddAsync(new CashTransaction
                {
                    CashBoxId = cashBox.Id,
                    Type = CashTransactionType.Expense,
                    Source = CashTransactionSource.SaleReturn,
                    Amount = cashRefund,
                    ReferenceType = nameof(SalesReturn),
                    ReferenceId = salesReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            await _uow.CommitTransactionAsync(ct);

            return Result<SalesReturnDto>.Success(await LoadDtoAsync(salesReturn.Id, ct));
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    public async Task<SalesReturnDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var salesReturn = await _uow.SalesReturns.Query()
            .Include(r => r.SalesInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        return salesReturn is null ? null : _mapper.Map<SalesReturnDto>(salesReturn);
    }

    public async Task<PagedResult<SalesReturnDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.SalesReturns.Query()
            .Include(r => r.SalesInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(r => r.ReturnNumber.Contains(request.SearchTerm));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SalesReturnDto>
        {
            Items = _mapper.Map<List<SalesReturnDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private async Task<SalesReturnDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var salesReturn = await _uow.SalesReturns.Query()
            .Include(r => r.SalesInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .FirstAsync(r => r.Id == id, ct);

        return _mapper.Map<SalesReturnDto>(salesReturn);
    }
}
