using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class ShiftService : IShiftService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public ShiftService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<ShiftDto?> GetOpenShiftForCashierAsync(string cashierId, CancellationToken ct = default)
    {
        var shift = await _uow.Shifts.Query()
            .FirstOrDefaultAsync(s => s.CashierId == cashierId && s.Status == ShiftStatus.Open, ct);

        return shift is null ? null : _mapper.Map<ShiftDto>(shift);
    }

    public async Task<Result<ShiftDto>> OpenAsync(string cashierId, OpenShiftDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cashierId))
            return Result<ShiftDto>.Failure("لم يتم التعرف على الكاشير؛ برجاء تسجيل الدخول مرة أخرى.");

        var alreadyOpen = await _uow.Shifts.ExistsAsync(s => s.CashierId == cashierId && s.Status == ShiftStatus.Open, ct);
        if (alreadyOpen)
            return Result<ShiftDto>.Failure("لديك بالفعل وردية مفتوحة. أغلقها قبل بدء وردية جديدة.");

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result<ShiftDto>.Failure("لا يوجد درج مفتوح. اطلب من المدير فتح الدرج الرئيسي أولاً.");

        var shift = new Shift
        {
            CashierId = cashierId,
            CashBoxId = cashBox.Id,
            OpeningCash = dto.OpeningCash,
            ExpectedClosingCash = dto.OpeningCash,
            OpeningNotes = dto.OpeningNotes,
            Status = ShiftStatus.Open
        };

        await _uow.Shifts.AddAsync(shift, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<ShiftDto>.Success(_mapper.Map<ShiftDto>(shift));
    }

    public async Task<Result<ShiftReportDto>> CloseAsync(string cashierId, CloseShiftDto dto, CancellationToken ct = default)
    {
        var shift = await _uow.Shifts.GetByIdAsync(dto.ShiftId, ct);
        if (shift is null)
            return Result<ShiftReportDto>.Failure("الوردية غير موجودة.");

        if (shift.Status == ShiftStatus.Closed)
            return Result<ShiftReportDto>.Failure("هذه الوردية مغلقة بالفعل.");

        if (shift.CashierId != cashierId)
            return Result<ShiftReportDto>.Failure("لا يمكنك إغلاق إلا الوردية الخاصة بك.");

        var (salesCount, salesTotal, cashCollected) = await GetSalesSummaryAsync(shift.Id, ct);
        var (returnsCount, returnsTotal, returnsCashOut) = await GetReturnsSummaryAsync(shift.Id, ct);

        var expectedClosingCash = shift.OpeningCash + cashCollected - returnsCashOut;

        shift.Status = ShiftStatus.Closed;
        shift.ClosedAt = DateTime.UtcNow;
        shift.ExpectedClosingCash = expectedClosingCash;
        shift.CountedClosingCash = dto.CountedClosingCash;
        shift.ClosingNotes = dto.ClosingNotes;

        _uow.Shifts.Update(shift);
        await _uow.SaveChangesAsync(ct);

        var report = new ShiftReportDto(
            _mapper.Map<ShiftDto>(shift),
            salesCount, salesTotal, cashCollected,
            returnsCount, returnsTotal,
            expectedClosingCash);

        return Result<ShiftReportDto>.Success(report);
    }

    public async Task<ShiftReportDto?> GetReportAsync(int shiftId, CancellationToken ct = default)
    {
        var shift = await _uow.Shifts.GetByIdAsync(shiftId, ct);
        if (shift is null) return null;

        var (salesCount, salesTotal, cashCollected) = await GetSalesSummaryAsync(shift.Id, ct);
        var (returnsCount, returnsTotal, returnsCashOut) = await GetReturnsSummaryAsync(shift.Id, ct);

        var expectedClosingCash = shift.Status == ShiftStatus.Closed
            ? shift.ExpectedClosingCash
            : shift.OpeningCash + cashCollected - returnsCashOut;

        return new ShiftReportDto(
            _mapper.Map<ShiftDto>(shift),
            salesCount, salesTotal, cashCollected,
            returnsCount, returnsTotal,
            expectedClosingCash);
    }

    public async Task<IReadOnlyList<ShiftDto>> GetOpenShiftsAsync(CancellationToken ct = default)
    {
        var shifts = await _uow.Shifts.Query()
            .Where(s => s.Status == ShiftStatus.Open)
            .OrderByDescending(s => s.OpenedAt)
            .ToListAsync(ct);

        return _mapper.Map<List<ShiftDto>>(shifts);
    }

    public async Task<PagedResult<ShiftDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.Shifts.Query().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(s => s.CashierId.Contains(request.SearchTerm));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.OpenedAt)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<ShiftDto>
        {
            Items = _mapper.Map<List<ShiftDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    /// <summary>Cash actually taken in during the shift: sum of amounts paid on sales, minus nothing here (returns handled separately).</summary>
    private async Task<(int count, decimal total, decimal cashCollected)> GetSalesSummaryAsync(int shiftId, CancellationToken ct)
    {
        var sales = await _uow.SalesInvoices.Query()
            .Where(s => s.ShiftId == shiftId)
            .Select(s => new { s.TotalAmount, s.PaidAmount, s.PaymentMethod })
            .ToListAsync(ct);

        var count = sales.Count;
        var total = sales.Sum(s => s.TotalAmount);
        // Only cash payments affect what should physically be in the drawer.
        var cashCollected = sales.Where(s => s.PaymentMethod == PaymentMethod.Cash).Sum(s => s.PaidAmount);

        return (count, total, cashCollected);
    }

    /// <summary>
    /// Gross return value plus the cash actually paid out of the drawer for those returns.
    /// The two differ whenever a return was against a customer's account: SalesReturnService
    /// applies the refund to reduce the customer's debt first and only pays out cash for any
    /// excess, so summing SalesReturn.TotalAmount directly would overstate the drawer's cash outflow.
    /// </summary>
    private async Task<(int count, decimal total, decimal cashOut)> GetReturnsSummaryAsync(int shiftId, CancellationToken ct)
    {
        var returns = await _uow.SalesReturns.Query()
            .Where(r => r.ShiftId == shiftId)
            .Select(r => new { r.Id, r.TotalAmount })
            .ToListAsync(ct);

        var returnIds = returns.Select(r => r.Id).ToList();
        var cashOut = returnIds.Count == 0 ? 0m : await _uow.CashTransactions.Query()
            .Where(t => t.Source == CashTransactionSource.SaleReturn
                     && t.ReferenceType == nameof(SalesReturn)
                     && t.ReferenceId.HasValue && returnIds.Contains(t.ReferenceId.Value))
            .SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;

        return (returns.Count, returns.Sum(r => r.TotalAmount), cashOut);
    }
}
