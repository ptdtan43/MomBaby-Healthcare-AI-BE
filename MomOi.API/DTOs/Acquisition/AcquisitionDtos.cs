using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MomOi.API.DTOs.Acquisition
{
    /// <summary>UTM web gửi kèm form đăng ký. Mọi trường đều không bắt buộc.</summary>
    public class RegisterAcquisitionDto
    {
        [MaxLength(200)] public string? Source { get; set; }
        [MaxLength(200)] public string? Medium { get; set; }
        [MaxLength(200)] public string? Campaign { get; set; }
        [MaxLength(200)] public string? Content { get; set; }
        public DateTime? FirstSeenAt { get; set; }
    }

    /// <summary>Admin sửa nguồn của một tài khoản. Bắt buộc ghi lý do để lưu vào lịch sử.</summary>
    public class UpdateAcquisitionDto
    {
        [Required(ErrorMessage = "Nguồn không được để trống.")]
        [MaxLength(100)]
        public string Source { get; set; } = string.Empty;

        [MaxLength(100)] public string? Medium { get; set; }
        [MaxLength(100)] public string? Campaign { get; set; }
        [MaxLength(100)] public string? Content { get; set; }

        [Required(ErrorMessage = "Cần ghi lý do sửa nguồn.")]
        [MinLength(5, ErrorMessage = "Lý do cần ít nhất 5 ký tự.")]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;
    }

    public class AcquisitionTotalsDto
    {
        public int Signups { get; set; }
        public int Attributed { get; set; }
        public int PaidUsers { get; set; }
        public decimal Revenue { get; set; }
    }

    /// <summary>Một dòng thống kê. Source = null nghĩa là "không rõ nguồn".</summary>
    public class AcquisitionRowDto
    {
        public string? Source { get; set; }
        public string? Medium { get; set; }
        public string? Campaign { get; set; }
        public int Signups { get; set; }
        public int PaidUsers { get; set; }
        public decimal Revenue { get; set; }
    }

    public class AcquisitionReportDto
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public AcquisitionTotalsDto Totals { get; set; } = new();
        public List<AcquisitionRowDto> BySource { get; set; } = new();
        public List<AcquisitionRowDto> ByCampaign { get; set; } = new();
    }

    public class AcquisitionUserDto
    {
        public string UserId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime RegisteredAt { get; set; }
        public string? Source { get; set; }
        public string? Medium { get; set; }
        public string? Campaign { get; set; }
        public string? Content { get; set; }
        public DateTime? FirstSeenAt { get; set; }
        public bool EditedByAdmin { get; set; }
        public bool IsPaid { get; set; }
        public decimal Revenue { get; set; }
    }

    public class AcquisitionChangeDto
    {
        public DateTime ChangedAt { get; set; }
        public string ChangedBy { get; set; } = string.Empty;
        public string? OldSource { get; set; }
        public string? OldMedium { get; set; }
        public string? OldCampaign { get; set; }
        public string? OldContent { get; set; }
        public string NewSource { get; set; } = string.Empty;
        public string? NewMedium { get; set; }
        public string? NewCampaign { get; set; }
        public string? NewContent { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}
