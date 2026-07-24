using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Application.Services;

public class LoyaltyService : ILoyaltyService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly ILogger<LoyaltyService> _logger;
    private readonly LoyaltyOptions _options;

    public LoyaltyService(
        IUnitOfWork uow,
        IMapper mapper,
        ILogger<LoyaltyService> logger,
        IOptionsSnapshot<LoyaltyOptions> options)
    {
        _uow = uow;
        _mapper = mapper;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<LoyaltyAccountDto?> GetAccountAsync(int customerId, CancellationToken ct = default)
    {
        var account = await _uow.LoyaltyAccounts.Query()
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        return account is null ? null : _mapper.Map<LoyaltyAccountDto>(account);
    }

    public async Task<Result<LoyaltyAccountDto>> EnrollAsync(int customerId, CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return Result<LoyaltyAccountDto>.Failure("برنامج الولاء معطّل حالياً.");

        var existing = await _uow.LoyaltyAccounts.Query()
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        if (existing is not null)
            return Result<LoyaltyAccountDto>.Failure("العميل مسجل بالفعل في برنامج الولاء.");

        var account = new LoyaltyAccount
        {
            CustomerId = customerId,
            PointsBalance = 0,
            IsActive = true,
            EnrolledAt = DateTime.UtcNow,
            PointsExpiryDate = _options.PointsExpiryDays > 0 ? DateTime.UtcNow.AddDays(_options.PointsExpiryDays) : null
        };

        await _uow.LoyaltyAccounts.AddAsync(account, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Customer {CustomerId} enrolled in loyalty program.", customerId);
        return Result<LoyaltyAccountDto>.Success(_mapper.Map<LoyaltyAccountDto>(account));
    }

    public async Task<Result> EarnPointsAsync(int customerId, decimal purchaseAmount, int? salesInvoiceId, CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return Result.Success();

        var account = await _uow.LoyaltyAccounts.Query()
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        if (account is null || !account.IsActive)
            return Result.Success(); // Loyalty disabled or account inactive — silently skip

        var pointsEarned = purchaseAmount * _options.PointsPerCurrencyUnit;
        if (pointsEarned <= 0)
            return Result.Success();

        account.PointsBalance += pointsEarned;
        _uow.LoyaltyAccounts.Update(account);

        var transaction = new LoyaltyTransaction
        {
            LoyaltyAccountId = account.Id,
            PointsAmount = pointsEarned,
            TransactionType = "Sale",
            SalesInvoiceId = salesInvoiceId,
            Notes = $"تم كسب النقاط من عملية شراء بقيمة {purchaseAmount:C}"
        };
        await _uow.LoyaltyTransactions.AddAsync(transaction, ct);

        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Customer {CustomerId} earned {Points} loyalty points on purchase {InvoiceId}.", 
            customerId, pointsEarned, salesInvoiceId);

        return Result.Success();
    }

    public async Task<Result<decimal>> PreviewRedemptionAsync(int customerId, decimal pointsToRedeem, CancellationToken ct = default)
    {
        var (result, _) = await ValidateRedemptionAsync(customerId, pointsToRedeem, ct);
        return result;
    }

    public async Task<Result<decimal>> RedeemPointsAsync(int customerId, decimal pointsToRedeem, int? salesInvoiceId = null, CancellationToken ct = default)
    {
        var (validation, account) = await ValidateRedemptionAsync(customerId, pointsToRedeem, ct);
        if (!validation.Succeeded || account is null)
            return validation;

        var discountAmount = validation.Data;

        account.PointsBalance -= pointsToRedeem;
        _uow.LoyaltyAccounts.Update(account);

        var transaction = new LoyaltyTransaction
        {
            LoyaltyAccountId = account.Id,
            PointsAmount = -pointsToRedeem,
            TransactionType = "Redemption",
            SalesInvoiceId = salesInvoiceId,
            Notes = $"تم استبدال النقاط للحصول على خصم بقيمة {discountAmount:C}"
        };
        await _uow.LoyaltyTransactions.AddAsync(transaction, ct);

        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Customer {CustomerId} redeemed {Points} points for {Discount:C} discount.", 
            customerId, pointsToRedeem, discountAmount);

        return Result<decimal>.Success(discountAmount);
    }

    /// <summary>Shared read-only validation for both PreviewRedemptionAsync and RedeemPointsAsync,
    /// so the two can never drift apart. Returns the loaded account too (null on failure) so the
    /// caller doesn't have to query it again.</summary>
    private async Task<(Result<decimal> Result, LoyaltyAccount? Account)> ValidateRedemptionAsync(
        int customerId, decimal pointsToRedeem, CancellationToken ct)
    {
        if (!_options.Enabled)
            return (Result<decimal>.Failure("برنامج الولاء معطّل."), null);

        if (pointsToRedeem <= 0)
            return (Result<decimal>.Failure("يجب تحديد عدد نقاط أكبر من صفر."), null);

        if (pointsToRedeem < _options.MinimumPointsToRedeem)
            return (Result<decimal>.Failure($"يجب تحديد {_options.MinimumPointsToRedeem} نقاط على الأقل للاستبدال."), null);

        var account = await _uow.LoyaltyAccounts.Query()
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        if (account is null || !account.IsActive)
            return (Result<decimal>.Failure("العميل غير مسجل في برنامج الولاء."), null);

        if (account.PointsBalance < pointsToRedeem)
            return (Result<decimal>.Failure($"رصيد النقاط غير كافي. المتوفر: {account.PointsBalance}"), null);

        var discountAmount = pointsToRedeem * _options.CurrencyPerPoint;
        return (Result<decimal>.Success(discountAmount), account);
    }

    public async Task<PagedResult<LoyaltyTransactionDto>> GetTransactionHistoryAsync(
        int customerId, PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.LoyaltyTransactions.Query()
            .Where(t => t.LoyaltyAccount.CustomerId == customerId)
            .OrderByDescending(t => t.CreatedAt);

        var total = await query.CountAsync(ct);
        var transactions = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<LoyaltyTransactionDto>
        {
            Items = _mapper.Map<List<LoyaltyTransactionDto>>(transactions),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    public async Task<Result> AdjustPointsAsync(int customerId, decimal pointsChange, string reason, CancellationToken ct = default)
    {
        var account = await _uow.LoyaltyAccounts.Query()
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        if (account is null)
            return Result.Failure("العميل غير مسجل في برنامج الولاء.");

        var newBalance = account.PointsBalance + pointsChange;
        if (newBalance < 0)
            return Result.Failure("لا يمكن أن يصبح الرصيد سالباً.");

        account.PointsBalance = newBalance;
        _uow.LoyaltyAccounts.Update(account);

        var transaction = new LoyaltyTransaction
        {
            LoyaltyAccountId = account.Id,
            PointsAmount = pointsChange,
            TransactionType = "Adjustment",
            Notes = reason
        };
        await _uow.LoyaltyTransactions.AddAsync(transaction, ct);

        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Loyalty points for customer {CustomerId} adjusted by {Points}. Reason: {Reason}.", 
            customerId, pointsChange, reason);

        return Result.Success();
    }

    public async Task<Result> ReverseEarnedPointsForReturnAsync(int customerId, int salesInvoiceId, decimal returnAmount, decimal invoiceTotal, CancellationToken ct = default)
    {
        if (!_options.Enabled || returnAmount <= 0 || invoiceTotal <= 0)
            return Result.Success();

        var account = await _uow.LoyaltyAccounts.Query()
            .FirstOrDefaultAsync(a => a.CustomerId == customerId, ct);

        if (account is null || !account.IsActive)
            return Result.Success();

        // Net points earned on this specific invoice so far (earnings minus any prior reversals),
        // not the account's overall balance — the customer may have earned/spent points elsewhere too.
        var earnedNet = await _uow.LoyaltyTransactions.Query()
            .Where(t => t.SalesInvoiceId == salesInvoiceId && t.LoyaltyAccountId == account.Id
                     && (t.TransactionType == "Sale" || t.TransactionType == "SaleReturnReversal"))
            .SumAsync(t => (decimal?)t.PointsAmount, ct) ?? 0m;

        if (earnedNet <= 0)
            return Result.Success();

        var proportion = Math.Min(1m, returnAmount / invoiceTotal);
        var pointsToReverse = Math.Min(earnedNet * proportion, account.PointsBalance);
        if (pointsToReverse <= 0)
            return Result.Success();

        account.PointsBalance -= pointsToReverse;
        _uow.LoyaltyAccounts.Update(account);

        await _uow.LoyaltyTransactions.AddAsync(new LoyaltyTransaction
        {
            LoyaltyAccountId = account.Id,
            PointsAmount = -pointsToReverse,
            TransactionType = "SaleReturnReversal",
            SalesInvoiceId = salesInvoiceId,
            Notes = $"عكس نقاط بسبب مرتجع بقيمة {returnAmount:C}"
        }, ct);

        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Reversed {Points} loyalty points for customer {CustomerId} due to a return on invoice {InvoiceId}.",
            pointsToReverse, customerId, salesInvoiceId);

        return Result.Success();
    }
}
