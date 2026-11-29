using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MomOi.API.Constants;
using MomOi.API.DTOs;
using MomOi.API.DTOs.Acquisition;
using MomOi.API.Models.Identity;
using MomOi.API.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MomOi.API.Services.Acquisition
{
    public interface IAcquisitionService
    {
        Task<ApiResponse<AcquisitionReportDto>> GetReportAsync(DateTime? from, DateTime? to);
        Task<ApiResponse<List<AcquisitionUserDto>>> GetUsersAsync(DateTime? from, DateTime? to, string? source, string? campaign);
        Task<ApiResponse<AcquisitionUserDto>> UpdateAsync(string adminId, string userId, UpdateAcquisitionDto dto);
        Task<ApiResponse<List<AcquisitionChangeDto>>> GetHistoryAsync(string userId);
    }

    /// <summary>
    /// Nguồn đăng ký của mẹ (UTM) và thống kê theo nguồn cho admin.
    /// Mọi con số đều đếm từ tài khoản và giao dịch thật trong database;
    /// admin chỉ sửa được nguồn của từng tài khoản, và mỗi lần sửa đều được ghi lịch sử.
    /// </summary>
    public class AcquisitionService : IAcquisitionService
    {
        /// <summary>Giá trị lọc "không rõ nguồn" trong danh sách người dùng.</summary>
        public const string UnknownSourceFilter = "__none__";

        private const int MaxValueLength = 100;
        private const int MaxUsersReturned = 1000;
        private static readonly TimeSpan MaxFirstSeenAge = TimeSpan.FromDays(90);

        private readonly IUnitOfWork _unitOfWork;

        public AcquisitionService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        // ─── Lúc đăng ký ────────────────────────────────────────────────────────

        /// <summary>
        /// Chuẩn hoá một giá trị UTM: chữ thường, chỉ giữ a-z 0-9 . _ -, tối đa 100 ký tự.
        /// Trả về null nếu rỗng sau khi chuẩn hoá.
        /// </summary>
        public static string? Clean(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var value = Regex.Replace(raw.Trim().ToLowerInvariant(), @"[^a-z0-9._\-]+", "-").Trim('-');
            if (value.Length == 0) return null;
            return value.Length > MaxValueLength ? value[..MaxValueLength] : value;
        }

        /// <summary>
        /// Dựng bản ghi nguồn từ UTM web gửi lúc đăng ký. Không có utm_source hợp lệ thì trả null
        /// (tài khoản được tính là "không rõ nguồn"). Giá trị lạ không bao giờ làm hỏng việc đăng ký.
        /// </summary>
        public static UserAcquisition? BuildForRegistration(string userId, RegisterAcquisitionDto? dto, DateTime now)
        {
            var source = Clean(dto?.Source);
            if (dto == null || source == null) return null;

            DateTime? firstSeen = dto.FirstSeenAt?.ToUniversalTime();
            if (firstSeen is { } seen && (seen > now.AddMinutes(5) || seen < now - MaxFirstSeenAge))
            {
                firstSeen = null;
            }

            return new UserAcquisition
            {
                UserId = userId,
                Source = source,
                Medium = Clean(dto.Medium),
                Campaign = Clean(dto.Campaign),
                Content = Clean(dto.Content),
                FirstSeenAt = firstSeen
            };
        }

        // ─── Thống kê ───────────────────────────────────────────────────────────

        private sealed record MomRow(string Id, string FullName, string Email, DateTime CreatedAt);
        private sealed record ReportRow(string? Source, string? Medium, string? Campaign, bool IsPaid, decimal Revenue);

        /// <summary>Tài khoản mẹ (vai trò Mom) đăng ký trong khoảng [from, to).</summary>
        private async Task<List<MomRow>> LoadMomsAsync(DateTime? from, DateTime? to)
        {
            var momRole = await _unitOfWork.Repository<IdentityRole>().FirstOrDefaultAsync(r => r.Name == AppRoles.Mom);
            if (momRole == null) return new List<MomRow>();

            var momIds = _unitOfWork.Repository<IdentityUserRole<string>>().Query(asNoTracking: true)
                .Where(ur => ur.RoleId == momRole.Id)
                .Select(ur => ur.UserId);

            var query = _unitOfWork.Repository<AppUser>().Query(asNoTracking: true)
                .Where(u => momIds.Contains(u.Id));
            if (from.HasValue) query = query.Where(u => u.CreatedAt >= from.Value);
            if (to.HasValue) query = query.Where(u => u.CreatedAt < to.Value);

            return await query
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new MomRow(u.Id, u.FullName, u.Email ?? string.Empty, u.CreatedAt))
                .ToListAsync();
        }

        private async Task<Dictionary<string, UserAcquisition>> LoadAcquisitionsAsync(List<string> userIds)
        {
            var rows = await _unitOfWork.Repository<UserAcquisition>().Query(asNoTracking: true)
                .Where(a => userIds.Contains(a.UserId))
                .ToListAsync();
            return rows.ToDictionary(a => a.UserId);
        }

        /// <summary>Doanh thu gói (không tính phí bác sĩ gọi lại) của từng tài khoản đã thanh toán thành công.</summary>
        private async Task<Dictionary<string, decimal>> LoadRevenueAsync(List<string> userIds)
        {
            var payments = await _unitOfWork.Repository<PaymentTransaction>().Query(asNoTracking: true)
                .Where(t => t.Status == PaymentStatus.Completed
                            && t.PlanCode != DoctorCallbackPricing.FeePlanCode
                            && t.UserId != null
                            && userIds.Contains(t.UserId))
                .Select(t => new { t.UserId, t.Amount })
                .ToListAsync();
            return payments.GroupBy(p => p.UserId!).ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
        }

        public async Task<ApiResponse<AcquisitionReportDto>> GetReportAsync(DateTime? from, DateTime? to)
        {
            var moms = await LoadMomsAsync(from, to);
            var ids = moms.Select(m => m.Id).ToList();
            var acquisitions = await LoadAcquisitionsAsync(ids);
            var revenue = await LoadRevenueAsync(ids);

            var rows = moms.Select(m =>
            {
                acquisitions.TryGetValue(m.Id, out var a);
                revenue.TryGetValue(m.Id, out var paid);
                return new ReportRow(a?.Source, a?.Medium, a?.Campaign, revenue.ContainsKey(m.Id), paid);
            }).ToList();

            static AcquisitionRowDto Summarise(IEnumerable<ReportRow> group, string? source, string? medium, string? campaign)
            {
                var list = group.ToList();
                return new AcquisitionRowDto
                {
                    Source = source,
                    Medium = medium,
                    Campaign = campaign,
                    Signups = list.Count,
                    PaidUsers = list.Count(r => r.IsPaid),
                    Revenue = list.Sum(r => r.Revenue)
                };
            }

            var report = new AcquisitionReportDto
            {
                From = from,
                To = to,
                Totals = new AcquisitionTotalsDto
                {
                    Signups = rows.Count,
                    Attributed = rows.Count(r => r.Source != null),
                    PaidUsers = rows.Count(r => r.IsPaid),
                    Revenue = rows.Sum(r => r.Revenue)
                },
                BySource = rows
                    .GroupBy(r => r.Source)
                    .Select(g => Summarise(g, g.Key, null, null))
                    .OrderByDescending(r => r.Signups)
                    .ToList(),
                ByCampaign = rows
                    .Where(r => r.Source != null)
                    .GroupBy(r => new { r.Source, r.Medium, r.Campaign })
                    .Select(g => Summarise(g, g.Key.Source, g.Key.Medium, g.Key.Campaign))
                    .OrderByDescending(r => r.Signups)
                    .ThenByDescending(r => r.PaidUsers)
                    .ToList()
            };

            return ApiResponse<AcquisitionReportDto>.SuccessResult(report, "Lấy thống kê nguồn người dùng thành công.");
        }

        public async Task<ApiResponse<List<AcquisitionUserDto>>> GetUsersAsync(
            DateTime? from, DateTime? to, string? source, string? campaign)
        {
            var moms = await LoadMomsAsync(from, to);
            var ids = moms.Select(m => m.Id).ToList();
            var acquisitions = await LoadAcquisitionsAsync(ids);
            var revenue = await LoadRevenueAsync(ids);

            IEnumerable<AcquisitionUserDto> users = moms.Select(m =>
            {
                acquisitions.TryGetValue(m.Id, out var a);
                revenue.TryGetValue(m.Id, out var paid);
                return new AcquisitionUserDto
                {
                    UserId = m.Id,
                    FullName = m.FullName,
                    Email = m.Email,
                    RegisteredAt = m.CreatedAt,
                    Source = a?.Source,
                    Medium = a?.Medium,
                    Campaign = a?.Campaign,
                    Content = a?.Content,
                    FirstSeenAt = a?.FirstSeenAt,
                    EditedByAdmin = a?.EditedByAdmin ?? false,
                    IsPaid = revenue.ContainsKey(m.Id),
                    Revenue = paid
                };
            });

            if (source == UnknownSourceFilter) users = users.Where(u => u.Source == null);
            else if (!string.IsNullOrWhiteSpace(source)) users = users.Where(u => u.Source == source);
            if (!string.IsNullOrWhiteSpace(campaign)) users = users.Where(u => u.Campaign == campaign);

            return ApiResponse<List<AcquisitionUserDto>>.SuccessResult(
                users.Take(MaxUsersReturned).ToList(), "Lấy danh sách người dùng theo nguồn thành công.");
        }

        // ─── Sửa nguồn (có lịch sử) ─────────────────────────────────────────────

        public async Task<ApiResponse<AcquisitionUserDto>> UpdateAsync(string adminId, string userId, UpdateAcquisitionDto dto)
        {
            var user = await _unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null)
            {
                return ApiResponse<AcquisitionUserDto>.FailureResult("Không tìm thấy tài khoản.", null, "USER_NOT_FOUND");
            }

            var source = Clean(dto.Source);
            if (source == null)
            {
                return ApiResponse<AcquisitionUserDto>.FailureResult(
                    "Nguồn chỉ gồm chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang.", null, "INVALID_SOURCE");
            }

            var reason = dto.Reason?.Trim() ?? string.Empty;
            if (reason.Length < 5)
            {
                return ApiResponse<AcquisitionUserDto>.FailureResult("Cần ghi lý do sửa nguồn.", null, "REASON_REQUIRED");
            }

            var repo = _unitOfWork.Repository<UserAcquisition>();
            var current = await repo.FirstOrDefaultAsync(a => a.UserId == userId);

            var change = new UserAcquisitionChange
            {
                UserId = userId,
                ChangedByUserId = adminId,
                OldSource = current?.Source,
                OldMedium = current?.Medium,
                OldCampaign = current?.Campaign,
                OldContent = current?.Content,
                NewSource = source,
                NewMedium = Clean(dto.Medium),
                NewCampaign = Clean(dto.Campaign),
                NewContent = Clean(dto.Content),
                Reason = reason.Length > 500 ? reason[..500] : reason
            };

            if (current == null)
            {
                current = new UserAcquisition { UserId = userId };
                await repo.AddAsync(current);
            }

            current.Source = change.NewSource;
            current.Medium = change.NewMedium;
            current.Campaign = change.NewCampaign;
            current.Content = change.NewContent;
            current.EditedByAdmin = true;

            await _unitOfWork.Repository<UserAcquisitionChange>().AddAsync(change);
            await _unitOfWork.SaveChangesAsync();

            var revenue = await LoadRevenueAsync(new List<string> { userId });
            revenue.TryGetValue(userId, out var paid);
            return ApiResponse<AcquisitionUserDto>.SuccessResult(new AcquisitionUserDto
            {
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                RegisteredAt = user.CreatedAt,
                Source = current.Source,
                Medium = current.Medium,
                Campaign = current.Campaign,
                Content = current.Content,
                FirstSeenAt = current.FirstSeenAt,
                EditedByAdmin = true,
                IsPaid = revenue.ContainsKey(userId),
                Revenue = paid
            }, "Đã cập nhật nguồn và lưu lịch sử thay đổi.");
        }

        public async Task<ApiResponse<List<AcquisitionChangeDto>>> GetHistoryAsync(string userId)
        {
            var changes = await _unitOfWork.Repository<UserAcquisitionChange>().Query(asNoTracking: true)
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            var adminIds = changes.Select(c => c.ChangedByUserId).Distinct().ToList();
            var admins = await _unitOfWork.Repository<AppUser>().Query(asNoTracking: true)
                .Where(u => adminIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.Email })
                .ToListAsync();
            var names = admins.ToDictionary(a => a.Id, a => string.IsNullOrWhiteSpace(a.FullName) ? a.Email ?? a.Id : a.FullName);

            var result = changes.Select(c => new AcquisitionChangeDto
            {
                ChangedAt = c.CreatedAt,
                ChangedBy = names.TryGetValue(c.ChangedByUserId, out var name) ? name : c.ChangedByUserId,
                OldSource = c.OldSource,
                OldMedium = c.OldMedium,
                OldCampaign = c.OldCampaign,
                OldContent = c.OldContent,
                NewSource = c.NewSource,
                NewMedium = c.NewMedium,
                NewCampaign = c.NewCampaign,
                NewContent = c.NewContent,
                Reason = c.Reason
            }).ToList();

            return ApiResponse<List<AcquisitionChangeDto>>.SuccessResult(result, "Lấy lịch sử sửa nguồn thành công.");
        }
    }
}
