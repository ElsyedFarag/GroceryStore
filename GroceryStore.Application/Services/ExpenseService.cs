using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class ExpenseService : IExpenseService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public ExpenseService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<ExpenseDto>> CreateAsync(CreateExpenseDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            return Result<ExpenseDto>.Failure("Expense amount must be greater than zero.");

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result<ExpenseDto>.Failure("No cash box is open. Open the cash box before recording expenses.");

        if (dto.Amount > cashBox.CurrentBalance)
            return Result<ExpenseDto>.Failure("Insufficient cash on hand for this expense.");

        var expense = new Expense
        {
            Category = dto.Category,
            Amount = dto.Amount,
            Date = dto.Date,
            Notes = dto.Notes
        };

        await _uow.Expenses.AddAsync(expense, ct);
        await _uow.SaveChangesAsync(ct); // flush so expense.Id is available for the ledger reference below

        cashBox.CurrentBalance -= dto.Amount;
        _uow.CashBoxes.Update(cashBox);

        await _uow.CashTransactions.AddAsync(new CashTransaction
        {
            CashBoxId = cashBox.Id,
            Type = CashTransactionType.Expense,
            Source = CashTransactionSource.Expense,
            Amount = dto.Amount,
            ReferenceType = nameof(Expense),
            ReferenceId = expense.Id,
            Notes = dto.Notes
        }, ct);

        await _uow.SaveChangesAsync(ct);
        return Result<ExpenseDto>.Success(_mapper.Map<ExpenseDto>(expense));
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var expense = await _uow.Expenses.GetByIdAsync(id, ct);
        if (expense is null)
            return Result.Failure("Expense not found.");

        // Note: intentionally does NOT reverse the cash transaction automatically;
        // deleting a historical financial record silently would break the audit trail.
        // A correcting manual cash transaction should be recorded if the expense was in error.
        _uow.Expenses.Remove(expense);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<PagedResult<ExpenseDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.Expenses.Query().AsQueryable();

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<ExpenseDto>
        {
            Items = _mapper.Map<List<ExpenseDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }
}
