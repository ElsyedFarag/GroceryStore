using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class CashBoxService : ICashBoxService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public CashBoxService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<CashBoxDto?> GetMainCashBoxAsync(CancellationToken ct = default)
    {
        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        return cashBox is null ? null : _mapper.Map<CashBoxDto>(cashBox);
    }

    public async Task<Result<CashBoxDto>> OpenAsync(OpenCashBoxDto dto, CancellationToken ct = default)
    {
        var existing = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (existing is not null)
            return Result<CashBoxDto>.Failure("A cash box is already open. Close it before opening a new session.");

        var cashBox = new CashBox
        {
            Name = "Main Cash Box",
            OpeningBalance = dto.OpeningBalance,
            CurrentBalance = dto.OpeningBalance
        };

        await _uow.CashBoxes.AddAsync(cashBox, ct);
        await _uow.SaveChangesAsync(ct);

        await _uow.CashTransactions.AddAsync(new CashTransaction
        {
            CashBoxId = cashBox.Id,
            Type = CashTransactionType.Income,
            Source = CashTransactionSource.OpeningBalance,
            Amount = dto.OpeningBalance,
            Notes = "Opening balance"
        }, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<CashBoxDto>.Success(_mapper.Map<CashBoxDto>(cashBox));
    }

    public async Task<Result> RecordManualTransactionAsync(RecordManualCashTransactionDto dto, string? createdByUserId, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
            return Result.Failure("Transaction amount must be greater than zero.");

        var cashBox = await _uow.CashBoxes.GetByIdAsync(dto.CashBoxId, ct);
        if (cashBox is null)
            return Result.Failure("Cash box not found.");

        if (dto.Type == CashTransactionType.Expense && dto.Amount > cashBox.CurrentBalance)
            return Result.Failure("Insufficient cash on hand for this expense.");

        cashBox.CurrentBalance += dto.Type == CashTransactionType.Income ? dto.Amount : -dto.Amount;
        _uow.CashBoxes.Update(cashBox);

        await _uow.CashTransactions.AddAsync(new CashTransaction
        {
            CashBoxId = cashBox.Id,
            Type = dto.Type,
            Source = CashTransactionSource.Manual,
            Amount = dto.Amount,
            Notes = dto.Notes,
            CreatedBy = createdByUserId
        }, ct);

        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<PagedResult<CashTransactionDto>> GetTransactionsAsync(PagedRequest request, DateTime? date = null, CancellationToken ct = default)
    {
        var query = _uow.CashTransactions.Query().AsQueryable();

        if (date.HasValue)
            query = query.Where(t => t.Date.Date == date.Value.Date);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<CashTransactionDto>
        {
            Items = _mapper.Map<List<CashTransactionDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    public async Task<Result<DailyClosingResultDto>> CloseAsync(CloseCashBoxDto dto, CancellationToken ct = default)
    {
        var cashBox = await _uow.CashBoxes.GetByIdAsync(dto.CashBoxId, ct);
        if (cashBox is null)
            return Result<DailyClosingResultDto>.Failure("Cash box not found.");

        var sinceOpen = cashBox.LastClosedAt ?? DateTime.MinValue;
        var transactions = await _uow.CashTransactions.Query()
            .Where(t => t.CashBoxId == cashBox.Id && t.Date > sinceOpen)
            .ToListAsync(ct);

        var totalIncome = transactions.Where(t => t.Type == CashTransactionType.Income).Sum(t => t.Amount);
        var totalExpense = transactions.Where(t => t.Type == CashTransactionType.Expense).Sum(t => t.Amount);
        var expectedBalance = cashBox.CurrentBalance; // ledger-derived balance at this instant
        var variance = dto.CountedBalance - expectedBalance;

        cashBox.LastClosedAt = DateTime.UtcNow;
        _uow.CashBoxes.Update(cashBox);
        await _uow.SaveChangesAsync(ct);

        var result = new DailyClosingResultDto(
            cashBox.LastClosedAt.Value, cashBox.OpeningBalance, totalIncome, totalExpense,
            expectedBalance, dto.CountedBalance, variance);

        return Result<DailyClosingResultDto>.Success(result);
    }
}
